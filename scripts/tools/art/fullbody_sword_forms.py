"""Register and expose complete painted figures on the game's native pixel grid."""
from dataclasses import dataclass
from functools import cached_property
from pathlib import Path
import hashlib
import json

import numpy as np
from PIL import Image
from scipy import ndimage


FORMS = ("high", "mid", "low")
FLOOR = 346
ORIGIN = 96
CANVAS_H = 384
CONNECTED = np.ones((3, 3), dtype=bool)


def regions(mask, minimum):
    labels, _ = ndimage.label(mask, CONNECTED)
    sizes = np.bincount(labels.ravel())
    return [(int(sizes[i]), sl, labels[sl] == i)
            for i, sl in enumerate(ndimage.find_objects(labels), 1)
            if sizes[i] >= minimum]


def rgba_array(img):
    return np.array(img.convert("RGBA"), dtype=np.uint8)


@dataclass
class Drawing:
    name: str
    index: int
    pixels: np.ndarray
    origin: tuple[int, int] = (0, 0)
    cuff_hints: list | None = None
    weapon_hints: list | None = None

    @cached_property
    def colors(self):
        r, g, b, a = self.pixels.astype(np.int16).transpose(2, 0, 1)
        return r, g, b, a > 0

    @cached_property
    def boots(self):
        """Find each golden ankle cuff, then the brown leather and outsole below it."""
        r, g, b, solid = self.colors
        h, w = r.shape
        y, x = np.ogrid[:h, :w]
        gold = solid & (r > 148) & (g > 86) & (r - g > 20) & (g - b > 22)
        cuff_mask = gold & (y > h * .58)
        cuffs = []
        for mass, (sy, sx), _ in regions(cuff_mask, 12):
            cw, ch = sx.stop - sx.start, sy.stop - sy.start
            if cw < ch * .80 or ch > h * .16:
                continue
            cuffs.append((sy.stop, mass, sx, sy))
        cuffs.sort(key=lambda c: (c[0], c[1]), reverse=True)
        selected = []
        for _, _, sx, sy in cuffs:
            cx = (sx.start + sx.stop) / 2
            if any(abs(cx - q[0]) < h * .115 for q in selected):
                continue
            selected.append((cx, sx, sy))
            if len(selected) == 2:
                break
        # The trailing cuff overlaps the golden tail in these three low wind-ups.
        # This mark is in the original full-cel pixels, above the leather upper.
        if "stance_attack/low/sources/fullbody-attack" in self.name.replace("\\", "/"):
            cuff = {1: (120, 219), 2: (114, 187), 3: (97, 207)}.get(self.index)
            if cuff:
                cx, cy = cuff
                selected = [(cx, slice(cx-15, cx+16), slice(cy-8, cy+9)),
                            max(selected, key=lambda part: part[0])]
        if self.cuff_hints:
            selected = []
            split = sum(p[0] for p in self.cuff_hints)*.5
            brown = solid & (r>g+5) & (g>=b-5) & (r<172)
            for side,(px,py) in enumerate(self.cuff_hints):
                radius = max(7,round(h*.041))
                bottom = brown & (y>h*.865) & ((x<split) if side==0 else (x>split))
                patches = regions(bottom,12)
                if patches:
                    _,(ys,xs),_ = max(patches,key=lambda patch:patch[0])
                    bx = (xs.start+xs.stop)*.5
                    if abs(px-bx)>radius:
                        # Video timing is nonlinear. Locate the real ankle above its outsole.
                        px,py = bx,ys.stop-h*.094
                local = gold & (np.abs(x-px)<=radius) & (np.abs(y-py)<=radius*.80)
                yy,xx = np.nonzero(local)
                cx,cy = (int(np.median(xx)),int(np.median(yy))) if len(xx)>10 else (int(px),int(py))
                selected.append((cx,slice(cx-radius,cx+radius+1),slice(cy-radius//2,cy+radius//2+1)))
        if len(selected) != 2:
            raise ValueError(f"{self.name} {self.index}: missing ankle cuffs")
        feet = []
        for cx, sx, sy in sorted(selected, key=lambda q: q[0]):
            cw = sx.stop - sx.start
            cy = (sy.start + sy.stop - 1) / 2
            leather = (solid & (r > g + 4) & (g > b - 5) & (r < 183)
                       & (y >= cy) & (x >= cx - cw * 1.65) & (x <= cx + cw * 2.55))
            candidates = regions(leather, max(10, int(cw*cw*.15)))
            if not candidates:
                raise ValueError(f"{self.name} drawing {self.index}: no leather below cuff {(cx,cy)}")
            def distance(item):
                _, (ys, xs), _ = item
                dx = max(xs.start-cx, cx-xs.stop, 0)
                return dx + abs(ys.start-sy.stop)*1.3
            _, (ys, xs), mask = min(candidates, key=distance)
            ly, lx = np.nonzero(mask)
            xx, yy = lx + xs.start, ly + ys.start
            bottom = int(yy.max())
            # Sample at the heel and ball separately, so a heel lift reads as rotation.
            left, right = int(xx.min()), int(xx.max())
            vamp = yy >= bottom-max(4,(bottom-cy)*.48)
            back, front = int(xx[vamp].min()), int(xx[vamp].max())
            def sole_point(frac):
                px = back + round((front-back) * frac)
                band = np.abs(xx - px) <= max(1, round(cw * .09))
                return [int(px), int(yy[band].max())]
            feet.append({"cuff": [round(cx), round(cy)], "heel": sole_point(.13),
                         "toe": sole_point(.88), "box": [left, int(cy), right+1, bottom+1]})
        return feet

    @cached_property
    def weapon(self):
        """The steel is the only blue-grey paint in the warm character palette."""
        r, g, b, solid = self.colors
        steel = solid & (b >= r + 4) & (b >= g + 1)
        y, x = np.ogrid[:r.shape[0], :r.shape[1]]
        if self.weapon_hints is not None:
            grip, point = np.asarray(self.weapon_hints)
            direction = point-grip
            length = max(1.0,float(np.linalg.norm(direction)))
            ux,uy = direction/length
            normal_dist = abs((x-grip[0])*uy-(y-grip[1])*ux)
            along = (x-grip[0])*ux+(y-grip[1])*uy
            near_blade = ((normal_dist < max(16,length*.35)) & (along > -length*.22)
                          & (along < length*1.45+10))
            neutral_steel = (abs(r-b)<27) & (abs(r-g)<25) & (b>=g-8) & (b>50)
            steel = solid & near_blade & (steel | neutral_steel)
        pieces = regions(steel, 5)
        if not pieces and self.weapon_hints is not None:
            pieces = regions(solid & neutral_steel,5)
        if not pieces:
            raise ValueError(f"{self.name} drawing {self.index}: steel blade not visible")
        _, (ys, xs), mask = max(pieces, key=lambda p: p[0])
        yy, xx = np.nonzero(mask)
        points = np.column_stack((xx + xs.start, yy + ys.start))
        _, axis = np.linalg.eigh(np.cov(points, rowvar=False))
        projection = points @ axis[:, -1]
        endpoints = [points[projection <= projection.min()+1.6].mean(axis=0),
                     points[projection >= projection.max()-1.6].mean(axis=0)]
        # The attached end is surrounded by warm fingers and crossguard paint.
        warm = solid & (r > g + 14) & (g > b + 12)
        radius = max(7, int(np.sqrt(len(points))*.47))
        density = [np.sum(warm & ((x-ex)**2+(y-ey)**2 < radius**2)) for ex, ey in endpoints]
        hand = int(np.argmax(density))
        if self.weapon_hints is not None:
            hand = int(np.argmin([np.linalg.norm(e-grip) for e in endpoints]))
        steel_tip = endpoints[1-hand]
        along = steel_tip-endpoints[hand]
        along /= np.linalg.norm(along)
        dy, dx = np.nonzero(solid)
        sx, sy = dx-steel_tip[0], dy-steel_tip[1]
        forward, side = sx*along[0]+sy*along[1], -sx*along[1]+sy*along[0]
        nearby = (np.abs(side) <= 4) & (forward <= 1+len(r)*.07) & (forward >= -2)
        edge = nearby & (forward >= forward[nearby].max()-1.0)
        return {"guard": endpoints[hand].round().astype(int).tolist(),
                "tip": [round(float(dx[edge].mean())), round(float(dy[edge].mean()))]}

    @cached_property
    def body_box(self):
        r, g, b, solid = self.colors
        thick = ndimage.binary_opening(solid & (r > g+20) & (g > b+8), np.ones((3, 3)))
        yy, xx = np.nonzero(thick)
        boots = self.boots
        return [min(int(xx.min()), boots[0]["box"][0]), int(yy.min()),
                max(int(xx.max()+1), boots[1]["box"][2]), max(f["box"][3] for f in boots)]


def sheet_drawings(path, columns, rows):
    with Image.open(path) as sheet:
        data = rgba_array(sheet)
    parts = regions(data[:, :, 3] >= 128, 1500)
    if len(parts) != columns * rows:
        raise ValueError(f"{path}: expected {columns * rows} full figures, found {len(parts)}")
    parts.sort(key=lambda p: p[1][0].stop)
    figures = []
    for k in range(0, len(parts), columns):
        row = sorted(parts[k:k+columns], key=lambda p: p[1][1].start)
        for _, slices, mask in row:
            pixels = data[slices].copy()
            pixels[~mask] = 0
            pixels[:, :, 3] = mask.astype(np.uint8)*255
            sy, sx = slices
            figures.append(Drawing(str(path), len(figures), pixels, (sx.start, sy.start)))
    return figures


# Exposures refer to a complete painted drawing: A is the action, R the recovery,
# G the shared full-body guard. Frame numbers are the existing Godot action clock.
ATTACK_KEYS = {
    "high": [(0,"G"),(2,"A0"),(5,"A1"),(10,"A2"),(12,"A3"),(13,"A4"),(14,"A5"),
             (15,"A6"),(17,"A7"),(22,"A8"),(25,"R0"),(28,"R1"),(31,"R2"),
             (35,"R3"),(38,"R4"),(41,"R5"),(44,"R6"),(47,"R7"),(50,"R8"),
             (53,"R9"),(56,"R10"),(59,"R11"),(61,"A11"),(63,"G")],
    "mid": [(0,"G"),(2,"A0"),(5,"A1"),(7,"A2"),(8,"A3"),(10,"A4"),
            (13,"A5"),(15,"C0"),(16,"C1"),(18,"C2"),(19,"C3"),(22,"C4"),(25,"C5"),(28,"R2"),
            (30,"R3"),(33,"R4"),(36,"R5"),(39,"R6"),(42,"R7"),(45,"R8"),
            (48,"R9"),(51,"R10"),(54,"R11"),(58,"A10"),(61,"A11"),(63,"G")],
    "low": [(0,"G"),(3,"A0"),(9,"A1"),(16,"A3"),(20,"A4"),
            (21,"A5"),(22,"A6"),(23,"A7"),(26,"A8"),(29,"R0"),(32,"R1"),
            (35,"R2"),(37,"R3"),(39,"R4"),(42,"R5"),(45,"R6"),(48,"R7"),
            (51,"R8"),(54,"R9"),(57,"R10"),(59,"R11"),(61,"A11"),(63,"G")],
}
ATTACK_SCALES = {"high": (.62,.56), "mid": (.54,.515), "low": (.53,.535)}
SWITCH_SCALES = {"high-mid": .605, "high-low": .581, "mid-low": .537}
SWITCH_KEYS = {
    "high-mid": ([0,1,"upright",3,4,5,6], [7,8,9,"upright",10,11]),
    "mid-low": ([0,1,2,4,5,6], [7,8,9,4,2,10,11]),
    "high-low": ([0,1,2,3,4,5,6], [7,8,3,9,10,11]),
}
GUARD_ROOTS = (375, 1017, 1784)


def artist_palette(figures):
    colors = np.concatenate([p.pixels[p.pixels[:,:,3]>0,:3][::10] for p in figures])
    color_sample = Image.fromarray(colors[:len(colors)//64*64].reshape(-1,64,3))
    return color_sample.quantize(96,method=Image.Quantize.MEDIANCUT)


def native_paint(source, size, palette):
    if palette is None:
        return source.resize(size,Image.Resampling.NEAREST)
    sampled = np.array(source.resize(size, Image.Resampling.LANCZOS))
    mask = sampled[:,:,3] >= 128
    color = Image.fromarray(sampled[:,:,:3]).quantize(palette=palette,dither=Image.Dither.NONE)
    sampled[:,:,:3] = np.asarray(color.convert("RGB"))
    sampled[~mask] = 0
    sampled[:,:,3] = mask.astype(np.uint8)*255
    return Image.fromarray(sampled)


@dataclass
class Cel:
    image: Image.Image
    info: dict
    layers: tuple | None = None


SWORD_LAYERS = ["剑 · 后景","全身视频原画","剑 · 前景"]


def layer_files(cel,work):
    parts = []
    for layer in cel.layers or (cel.image,):
        bounds = layer.getbbox()
        if not bounds:
            parts.append([])
            continue
        tile = layer.crop(bounds)
        ident = hashlib.sha256(bytes(str(tile.size),"ascii")+tile.tobytes()).hexdigest()
        name = f"cels/{ident}.png"
        if not (work/name).is_file():
            tile.save(work/name,compress_level=3)
        parts.append([name,*bounds[:2]])
    return parts


def register(drawing, scale, x, y, palette, pad=0):
    source = Image.fromarray(drawing.pixels)
    width, height = round(source.width*scale), round(source.height*scale)
    painted = native_paint(source, (width,height), palette)
    x, y = round(x)+pad, round(y)
    assert x >= 0 and y >= 0 and x+width <= 320+pad*2 and y+height <= CANVAS_H, (drawing.name, drawing.index, x,y,width,height)
    frame = Image.new("RGBA",(320+pad*2,CANVAS_H))
    frame.paste(painted,(x,y))
    def point(p):
        return [x+round(p[0]*width/source.width), y+round(p[1]*height/source.height)]
    def rect(p):
        return point(p[:2])+point(p[2:])
    feet = [{k: rect(v) if k=="box" else point(v) for k,v in f.items()} for f in drawing.boots]
    return Cel(frame,dict(source_art=drawing.name,source_drawing=drawing.index,
                         boots=feet,body_box=rect(drawing.body_box),
                         **{k:point(v) for k,v in drawing.weapon.items()}))


def shoe_x(boot):
    # The ball stays in ground contact as the heel rolls up behind it.
    return boot["toe"][0]


class PaintBank:
    def __init__(self, root, tex):
        self.root = root
        self.tex = tex
        def source(kind, subpath, columns=4, rows=3):
            p = tex/("greatsword_stance_"+kind)/subpath
            figures = sheet_drawings(p,columns,rows)
            for drawing in figures: drawing.name = p.relative_to(root).as_posix()
            return figures
        rest = source("idle","sources/fullbody-v35/guards.png",3,1)
        self.actions = {s: [source("attack",f"{s}/sources/fullbody-{k}-v35.png")
                           for k in ("attack","recovery")] for s in FORMS}
        self.contact = source("attack","mid/sources/fullbody-contact-v35.png",2,3)
        self.switches = {p: source("transition",p+"/sources/fullbody-switch-v35.png") for p in SWITCH_KEYS}
        self.palette = artist_palette(rest+[d for banks in self.actions.values() for bank in banks for d in bank])
        self.guards = {}
        for i,(stance,d) in enumerate(zip(FORMS,rest)):
            ox,oy = d.origin
            self.guards[stance] = register(d,.30,160+(ox-GUARD_ROOTS[i])*.30,FLOOR+(oy-689)*.30,self.palette)

    def attack(self, stance, tick, key):
        guard = self.guards[stance]
        if key == "G": return guard
        bank = int(key[0]=="R")
        d = self.actions[stance][bank][int(key[1:])]
        scale = ATTACK_SCALES[stance][bank]
        if key.startswith("C"):
            d, scale = self.contact[int(key[1:])], .50
        side = 0 if stance=="high" and tick<14 else 1
        stride = 0
        if stance=="high" and side==1:
            stride = np.interp(tick,[14,27,58,63],[22,22,0,0])
        foot = d.boots[side]
        target = shoe_x(guard.info["boots"][side])+stride
        if stance=="high":
            # F12 spans two possible physics samples (0 or 32 px of the lunge).
            # F13 reaches 48 px. Keep the trailing shoe continuous at both phases.
            target += {12:-10,13:-28}.get(tick,0)
        floor = max(f["box"][3]-1 for f in d.boots)
        return register(d,scale,target-shoe_x(foot)*scale,FLOOR-floor*scale,self.palette,ORIGIN)

    def switch(self, start, end, key, progress, pair):
        # Both heels stay on the same ground plane. Wider guards open symmetrically.
        if key=="upright":
            d = self.actions["high"][1][8]
            scale = ATTACK_SCALES["high"][1]
        else:
            d = self.switches[pair][key]
            scale = SWITCH_SCALES[pair]
        def center(feet):
            return sum(shoe_x(f) for f in feet)*.5
        targets = [center(self.guards[s].info["boots"]) for s in (start,end)]
        target = targets[0]+progress*(targets[1]-targets[0])
        floor = max(f["box"][3]-1 for f in d.boots)
        return register(d,scale,target-center(d.boots)*scale,FLOOR-floor*scale,self.palette)

    def idle(self, stance):
        from idle_video import decode_loop
        clip = next(c for c in self.idle_manifest["clips"] if c["key"]==stance)
        return decode_loop(self.root/clip["source_video"],self.idle_guards[stance])[:72]

    @cached_property
    def idle_manifest(self):
        from idle_video import METADATA
        return json.loads((METADATA/"manifest.json").read_text("utf8"))

    @cached_property
    def idle_guards(self):
        from idle_video import guard_drawings
        return guard_drawings(self.guards,Path(self.idle_manifest["keyposes"]).parent.name)


def video_figure(frame, source, index):
    data = frame.to_ndarray(format="rgb24")
    r,g,b = data.astype(np.int16).transpose(2,0,1)
    mask = (g-np.maximum(r,b) < 40) & ~((g>218)&(r<140)&(b<145))
    _, (sy,sx), component = max(regions(mask,700),key=lambda p:p[0])
    rgb = data[sy,sx].copy()
    rgb[:,:,1] = np.minimum(rgb[:,:,1],np.maximum(rgb[:,:,0],rgb[:,:,2]))
    raw = np.dstack((rgb,component.astype(np.uint8)*255))
    raw[~component] = 0
    return Drawing(source,index,raw,(sx.start,sy.start))


def draw(root, tex, meta, work):
    from bisect import bisect_right
    work.mkdir(exist_ok=True,parents=True)
    (work/"cels").mkdir(exist_ok=True)
    bank = PaintBank(root,tex)
    load = lambda p: json.loads(p.read_text("utf8"))
    save = lambda p,obj: p.write_text(json.dumps(obj,ensure_ascii=False,indent=2)+"\n","utf8")
    rel = lambda p: p.relative_to(root).as_posix()
    timings = lambda duration,count: [round((n+1)*duration/count)-round(n*duration/count) for n in range(count)]
    jobs,metrics = [],{}
    def clip(name, master, prefix, width, artwork, times, tags):
        frames,rows = [],[]
        for n,(cel,ms) in enumerate(zip(artwork,times,strict=True)):
            offset = (width-cel.image.width)//2
            full = Image.new("RGBA",(width,CANVAS_H))
            full.paste(cel.image,(offset,0))
            bounds = full.getbbox()
            parts = layer_files(cel,work)
            for part in parts:
                if part: part[1] += offset
            def shift(v):
                return [x+offset if j%2==0 else x for j,x in enumerate(v)]
            info = dict(cel.info)
            for label in ("body_box","tip","guard"):
                info[label] = shift(info[label])
            info["boots"] = [{label:shift(v) for label,v in foot.items()} for foot in info["boots"]]
            rows.append(dict(info,frame=n,bounds=list(bounds),opaque_pixels=full.getchannel("A").histogram()[255],
                             rgba_sha256=hashlib.sha256(full.tobytes()).hexdigest()))
            frames.append({"ms":ms,"export":rel(prefix.with_name(prefix.name+f"_{n:03}.png")),
                           "cels":parts})
        layers = SWORD_LAYERS if artwork[0].layers else ["全身原画"]
        jobs.append({"width":width,"layers":layers,"master":rel(master),"tags":tags,"frames":frames})
        metrics[name]=rows
        print(name,len(rows),len({r["rgba_sha256"] for r in rows}),flush=True)

    idles = {}
    for stance in FORMS:
        base = tex/"greatsword_stance_idle"/stance
        idles[stance] = bank.idle(stance)
        clip("idle_"+stance,base/"sources/idle.aseprite",base/"frames/idle",320,
             idles[stance],timings(3000,72),[[0,71,"呼吸循环"]])
    for spec in load(meta/"greatsword_stance_attack/production.json")["clips"]:
        s = spec["key"]
        base = tex/"greatsword_stance_attack"/s
        if s=="high":
            from traced_downstroke import sequence as traced_sequence, timings as traced_timings
            sequence = traced_sequence()
        elif s=="mid":
            from stance_video import sequence as video_sequence
            sequence = video_sequence(s)
        else:
            keys = ATTACK_KEYS[s]
            ticks = [t for t,_ in keys]
            drawings = [idles[s][0] if k=="G" else bank.attack(s,t,k) for t,k in keys]
            sequence = [drawings[bisect_right(ticks,n)-1] for n in range(64)]
            breakdowns = base/"sources/fullbody-breakdowns-v35"
            with Image.open(breakdowns.with_suffix(".png")) as sheet:
                for frame,info in load(breakdowns.with_suffix(".json")).items():
                    n = int(frame)
                    x,y = (n%8)*512,(n//8)*384
                    sequence[n] = Cel(sheet.crop((x,y,x+512,y+384)).convert("RGBA"),info)
        clip("attack_"+s,base/"sources/attack.aseprite",base/"frames/attack",512,sequence,
             traced_timings()[1] if s=="high" else timings(spec["duration_ms"],len(sequence)),
             [[start,end-1,name] for name,(start,end) in spec["phases"].items()])
    sw = load(meta/"greatsword_stance_transition/manifest.json")
    for spec in sw["clips"]:
        a,b,pair = spec["from"],spec["to"],spec["pair"]
        base = tex/"greatsword_stance_transition"
        keys = SWITCH_KEYS[pair][int(spec["prefix"]=="return")]
        ticks = np.rint(np.linspace(1,14,len(keys))).astype(int).tolist()
        poses = [bank.switch(a,b,k,t/15,pair) for t,k in zip(ticks,keys)]
        sequence = [idles[a][0]]+[poses[bisect_right(ticks,n)-1] for n in range(1,15)]+[idles[b][0]]
        clip(spec["name"],base/spec["editable"],base/pair/"frames"/spec["prefix"],320,
             sequence,timings(16000/60,16),[[0,4,"换势"],[5,11,"弹反窗口"],[12,15,"到位"]])
        for i,phase in enumerate(sw["entry_idle_phases"][1:],1):
            for n,cel in enumerate((idles[a][phase+1],sequence[2]),1):
                cel.image.save(work/f"{spec['name']}-entry-{i}-{n}.png")
    save(work/"jobs.json",jobs)
    save(work/"drawings.json",metrics)
