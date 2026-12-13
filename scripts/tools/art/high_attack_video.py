"""Build Yu's overhead strike from full-body paintings and generated video takes."""
import argparse
import hashlib
import json
import os
import shutil
import subprocess
from pathlib import Path

import av
import numpy as np
from PIL import Image
from scipy import ndimage

from fullbody_sword_forms import Cel, Drawing, SWORD_LAYERS, layer_files, regions, sheet_drawings
from idle_video import chroma_figure


ROOT = Path(__file__).resolve().parents[3]
GROUP = Path("sprites/amber_fox_style_v2")
TEX = ROOT/"assets/textures"/GROUP
META = ROOT/"assets/resources"/GROUP
BASE = TEX/"greatsword_stance_attack/high"
ART = BASE/"sources/downstroke-v38"
WORK = ROOT/".godot/high-reference-v38"
VIDEO = ROOT/"assets/videos/characters/amber_fox_style_v2/greatsword_stance_attack/high-downstroke-v38.mkv"
RECIPE = META/"greatsword_stance_attack/high-downstroke-v38.json"
VIEW = (100,96,452,384)
ZOOM = 3
SIZE = ((VIEW[2]-VIEW[0])*ZOOM,(VIEW[3]-VIEW[1])*ZOOM)

# Positions are in the tight full-resolution painted cel, before camera registration.
# Each boot mark is the centre of its cuff and the ball of its foot.
PAINT = {
    "back": ("backswing.png",0,.232, ((338,583,359,674),(674,585,737,671)), 0,233,346),
    "load": ("keys.png",0,.324, ((179,380,186,440),(472,377,523,440)), 0,233,346),
    "heave": ("backswing.png",1,.245, ((390,650,443,740),(611,494,599,605)), 0,231,346),
    "apex": ("keys.png",1,.333, ((283,510,320,580),(440,368,416,443)), 0,230,346),
    "vertical": ("release.png",0,.154, ((73,1128,89,1249),(691,1133,795,1250)), 1,326,346),
    "impact": ("keys.png",2,.335, ((41,231,45,285),(287,257,300,298)), 1,326,348),
    "lift": ("keys.png",3,.334, ((26,355,45,394),(310,341,357,397)), 1,326,346),
    "front": ("return.png",0,.165, ((252,993,275,1110),(700,1004,794,1108)), 1,311,346),
}


def read(path):
    return json.loads(path.read_text(encoding="utf8"))


def save(path, data):
    path.parent.mkdir(exist_ok=True,parents=True)
    path.write_text(json.dumps(data,ensure_ascii=False,indent=2)+"\n",encoding="utf8")


def keys():
    idle = Image.open(TEX/"greatsword_stance_idle/high/frames/idle_000.png").convert("RGBA")
    anchor = read(META/"greatsword_stance_idle/high-frames.json")[0]
    with_pad = lambda pt: [pt[0]+96,pt[1]]
    plate = Image.new("RGBA",(512,384))
    plate.paste(idle,(96,0))
    view = plate.crop(VIEW).resize(SIZE,Image.Resampling.NEAREST)
    marks = [[*with_pad(f["cuff"]),*with_pad(f["toe"])] for f in anchor["boots"]]
    yield "guard",view,marks,[with_pad(anchor[k]) for k in ("guard","tip")]
    sheets = {"keys.png":sheet_drawings(ART/"keys.png",2,2),
              "backswing.png":sheet_drawings(ART/"backswing.png",2,1)}
    for name,(file,idx,scale,boots,support,tx,ty) in PAINT.items():
        drawing = sheets[file][idx] if file in sheets else sheet_drawings(ART/file,1,1)[0]
        pixels = Image.fromarray(drawing.pixels)
        x,y = tx-scale*boots[support][2],ty-scale*boots[support][3]
        pos = (round((x-VIEW[0])*ZOOM),round((y-VIEW[1])*ZOOM))
        extent = tuple(round(n*scale*ZOOM) for n in pixels.size)
        assert min(pos)>=0 and all(a+b<=c for a,b,c in zip(pos,extent,SIZE)),(name,pos,extent,SIZE)
        view = Image.new("RGBA",SIZE)
        view.paste(pixels.resize(extent,Image.Resampling.NEAREST),pos)
        def point(px,py):
            return [round(x+px*scale),round(y+py*scale)]
        marks = [[*point(cx,cy),*point(bx,by)] for cx,cy,bx,by in boots]
        weapon = [point(*drawing.weapon[k]) for k in ("guard","tip")]
        yield name,view,marks,weapon


def prepare(folder):
    folder.mkdir(exist_ok=True,parents=True)
    result = {}
    for name,view,marks,weapon in keys():
        plate = Image.new("RGB",SIZE,(0,255,0))
        plate.paste(view,mask=view.getchannel("A"))
        plate.save(folder/f"yu-down-v38-{name}.png")
        result[name] = {"boots":marks,"weapon":weapon}
    save(folder/"marks.json",result)
    return result


def stage(workspace=None, sequence_frames=None, times=None, tags=None):
    workspace = workspace or WORK/"attack-output"
    frames = workspace/"frames"
    frames.mkdir(exist_ok=True,parents=True)
    (workspace/"cels").mkdir(exist_ok=True)
    sequence_frames = sequence_frames or sequence()
    job = {"width":512,"layers":SWORD_LAYERS if sequence_frames[0].layers else ["全身视频原画"],
           "master":(workspace/"attack.aseprite").relative_to(ROOT).as_posix(),
           "tags":tags or [[0,11,"蓄势举剑"],[12,14,"挥出"],[15,15,"触地"],[16,63,"缓冲收势"]],"frames":[]}
    rows = []
    for n,cel in enumerate(sequence_frames):
        bounds = cel.image.getbbox()
        filename = frames/f"attack_{n:03}.png"
        job["frames"].append(dict(ms=times[n] if times else 25,export=filename.relative_to(ROOT).as_posix(),
                                  cels=layer_files(cel,workspace)))
        rows.append(dict(cel.info,frame=n,bounds=list(bounds),opaque_pixels=cel.image.getchannel("A").histogram()[255],
                         rgba_sha256=hashlib.sha256(cel.image.tobytes()).hexdigest()))
    save(workspace/"jobs.json",[job])
    save(workspace/"drawings.json",rows)
    return workspace


def master(work,exe):
    subprocess.run([exe,"-b","--script-param","project="+ROOT.as_posix(),"--script-param",
                    "work="+work.as_posix(),"--script-param","stage=masters","--script",
                    str(Path(__file__).with_name("sword_forms_aseprite.lua"))],check=True)


def describe(manifest):
    clip = next(c for c in manifest["clips"] if c["key"]=="high")
    clip.update(design="举剑下砸",authoring_mode="comfyui",art_revision=38,
                art_recipe=RECIPE.relative_to(ROOT).as_posix(),source_video=VIDEO.relative_to(ROOT).as_posix())
    for row in clip["records"]:
        row["source_kind"] = "comfyui" if "video_take" in row else "idle_endpoint"
    manifest["reference_design"]["high"] = clip["design"]
    manifest.update(revision=38,art_revision=38,art_revision_by_stance={"high":38,"mid":35,"low":35},
                    authoring_mode="mixed",preview="greatsword-stance-attacks-v38.gif")
    manifest["authoring_steps"] = list(dict.fromkeys(manifest["authoring_steps"]+[Path(__file__).relative_to(ROOT).as_posix()]))
    return clip


def publish(workspace=None,stance="high",describer=describe):
    from build_sword_forms import pack_apng, publish_file
    from sword_form_previews import update_viewer
    workspace = workspace or WORK/"attack-output"
    base = TEX/"greatsword_stance_attack"/stance
    rows = read(workspace/"drawings.json")
    job = read(workspace/"jobs.json")[0]
    manifest_file = META/"greatsword_stance_attack/manifest.json"
    manifest = read(manifest_file)
    clip = next(c for c in manifest["clips"] if c["key"]==stance)
    traced = bool(rows and "exposure_ticks" in rows[0])
    columns = 4 if traced else 6
    atlas = Image.new("RGBA",(columns*512,((len(rows)+columns-1)//columns)*384))
    files = []
    keep = ("duration_ms","root_motion_pixels","runtime_duration_ms","runtime_first_frame",
            "runtime_forward_pixels","runtime_frames")
    baseline = None if traced else endpoints(stance).image.tobytes()
    for n,row in enumerate(rows):
        path = workspace/"frames"/f"attack_{n:03}.png"
        with Image.open(path) as source:
            image = source.convert("RGBA")
        assert image.size==(512,384) and sum(image.getchannel("A").histogram()[1:255])==0
        assert hashlib.sha256(image.tobytes()).hexdigest()==row.pop("rgba_sha256")
        if not traced and n in (0,len(rows)-1): assert image.tobytes()==baseline
        image.save(path,compress_level=6)
        row["sha256"] = hashlib.sha256(path.read_bytes()).hexdigest()
        x,y = (n%columns)*512,(n//columns)*384
        row["atlas_region"] = [x,y,512,384]
        atlas.paste(image,(x,y))
        old = clip["records"][n]
        clip["records"][n] = {**{key:old[key] for key in keep if key in old},**row}
        files.append(path)
    clip["records"] = clip["records"][:len(files)]
    clip["distinct_drawings"] = len({r["sha256"] for r in rows})
    assert clip["distinct_drawings"]>=(len(files) if traced else 48)
    atlas.save(workspace/"attack-atlas.png",compress_level=7)
    timing = [(r["exposure_ticks"],30) for r in rows] if traced else [(f["ms"],1000) for f in job["frames"]]
    pack_apng(workspace/"attack.apng",files,timing,1)
    with Image.open(workspace/"attack.apng") as animation:
        assert animation.n_frames==len(files)
        for n,path in enumerate(files):
            animation.seek(n)
            assert animation.convert("RGBA").tobytes()==Image.open(path).convert("RGBA").tobytes()
    describer(manifest)
    for path in files+[workspace/"attack.aseprite",workspace/"attack-atlas.png",workspace/"attack.apng"]:
        dest = (base/"frames" if path.parent.name=="frames" else base/"sources" if path.suffix==".aseprite" else base)/path.name
        temp = workspace/("publish-"+path.name)
        shutil.copyfile(path,temp)
        publish_file(temp,dest)
    save(manifest_file,manifest)
    update_viewer(ROOT,workspace,{"attack_"+stance:rows},[job],{})
    print(f"Published {len(files)} frames, {clip['distinct_drawings']} distinct, exact Aseprite/APNG pixels")


def previews():
    from sword_form_previews import save_gif, write_previews
    doc = ROOT/"docs/characters/media/protagonist"
    manifest = read(META/"greatsword_stance_attack/manifest.json")
    write_previews(TEX,doc,manifest)
    clip = next(c for c in manifest["clips"] if c["key"]=="high")
    display = []
    for n in range(64):
        with Image.open(BASE/"frames"/f"attack_{n:03}.png") as src:
            rgba = src.convert("RGBA")
        # World-space preview includes the same non-reversing step as the game.
        tile = Image.new("RGB",(388,256),(43,48,57))
        move = clip["root_motion"]["forward_pixels"][n]
        tile.paste(rgba,(int(move)-96,-103),rgba)
        display.append(tile.resize((776,512),Image.Resampling.NEAREST))
    duration = [10*(round((n+1)*2.5)-round(n*2.5)) for n in range(64)]
    save_gif(doc/"greatsword-high-downstroke-v38.gif",display,duration)


def runtime_film(capture):
    doc = ROOT/"docs/characters/media/protagonist"
    trace = read(capture/"frames.json")
    states = [line["actors"][0] for line in trace]
    hits = [s["animation"]=="attack_high" for s in states]
    start = next(n for n,a in enumerate(hits) if a)
    stop = next(n for n in range(start+1,len(hits)) if not hits[n])
    assert states[start]["frame"]<=1 and states[stop-1]["frame"]>=61
    assert states[stop]["animation"]=="idle_high"
    path = doc/"greatsword-high-downstroke-runtime-v38.mp4"
    with av.open(str(path),"w",options={"movflags":"+faststart"}) as out:
        stream = out.add_stream("libx264",rate=60)
        stream.width,stream.height = 576,400
        stream.pix_fmt = "yuv420p"
        stream.options = {"crf":"14","preset":"medium"}
        for n in range(max(0,start-10),min(len(trace),stop+14)):
            with Image.open(capture/f"frame-{trace[n]['capture_frame']:03}.png") as im:
                crop = im.crop((112,208,400,408)).convert("RGB")
                frame = av.VideoFrame.from_image(crop.resize((576,400),Image.Resampling.NEAREST))
            for packet in stream.encode(frame): out.mux(packet)
        for packet in stream.encode(): out.mux(packet)
    print(path.name,"attack samples",stop-start,"facing",states[start]["facing"])


def workflow(take):
    recipe = read(RECIPE)
    graph = read(ROOT/recipe["workflow_template"])
    for node,name in zip(("114","115"),(take["from"],take["to"])):
        graph[node]["inputs"]["image"] = f"yu-down-v38-{name}.png"
    graph["105:104"]["inputs"].update(width=SIZE[0],height=SIZE[1],length=take["frames"],
                                     prompt=recipe["style_prompt"]+" "+take["action_prompt"])
    graph["105:15"]["inputs"]["noise_seed"] = take["seed"]
    graph["105:126"]["inputs"]["value"] = False
    graph["105:124"]["inputs"]["value"] = 20
    graph["92"]["inputs"]["filename_prefix"] = "yu-down-v38/"+take["name"]
    return graph


def archive(folder, recipe_path=RECIPE, destination=VIDEO, workspace=WORK, size=SIZE):
    """Archive all native generator samples, verifying the RGB used for matting."""
    digests = []
    staged = workspace/destination.name
    recipe = read(recipe_path)
    with av.open(str(staged),"w") as out:
        stream = out.add_stream("libx264rgb",rate=24)
        stream.width,stream.height = size
        stream.pix_fmt = "rgb24"
        stream.options = {"crf":"0","preset":"medium"}
        for take in recipe["takes"]:
            matches = sorted(folder.glob(take["name"]+"_*.mov"))
            if not matches: raise FileNotFoundError(take["name"])
            with av.open(str(matches[-1])) as src:
                count = 0
                for frame in src.decode(video=0):
                    rgb = frame.to_ndarray(format="rgb24")
                    assert rgb.shape==(size[1],size[0],3)
                    digests.append(hashlib.sha256(rgb.tobytes()).digest())
                    for packet in stream.encode(av.VideoFrame.from_ndarray(rgb,format="rgb24")):
                        out.mux(packet)
                    count += 1
                # The temporal VAE pads some requested durations to its next group.
                assert count>=take["frames"],(take["name"],count)
                take["source_frames"] = count
        for packet in stream.encode(): out.mux(packet)
    with av.open(str(staged)) as decoded:
        check = [hashlib.sha256(f.to_ndarray(format="rgb24").tobytes()).digest() for f in decoded.decode(video=0)]
    assert check==digests, "Generated film changed during archival"
    staged.replace(destination)
    save(recipe_path,recipe)
    print(f"{len(check)} source frames verified, {destination.stat().st_size:,} bytes")


def native_frame(frame, view=VIEW, zoom=ZOOM):
    rgb = frame.to_ndarray(format="rgb24")
    rgba,origin = chroma_figure(rgb)
    offset = np.array(origin)
    phase = (zoom//2-offset)%zoom
    grid = rgba[phase[1]::zoom,phase[0]::zoom]
    x,y = (offset+phase)//zoom+view[:2]
    native = np.zeros((384,512,4),np.uint8)
    native[y:y+grid.shape[0],x:x+grid.shape[1]] = grid
    solid = native[:,:,3]>0
    # Remove isolated emission specks the generator sometimes adds to its green plate.
    connected,_ = ndimage.label(ndimage.binary_dilation(solid,iterations=2),np.ones((3,3)))
    counts = np.bincount(connected[solid])
    counts[0] = 0
    native[connected!=np.argmax(counts)] = 0
    return native


def boots_of(pixels,marks):
    r,g,b,a = pixels.astype(np.int16).transpose(2,0,1)
    y,x = np.ogrid[:r.shape[0],:r.shape[1]]
    leather = (a>0)&(r>g+5)&(g>=b-6)&(r<185)
    gold = (a>0)&(r>148)&(g>83)&(r-g>18)&(g-b>22)
    feet = []
    for cx,cy,tx,ty in marks:
        # The cuff separates the boot upper from the stocking. Match its actual
        # leather component even when a raised foot is oblique to the camera.
        window = (abs(x-cx)<34)&(abs(y-ty)<39)&(y>cy-13)
        candidates = []
        for mass,(ys,xs),mask in regions(leather&window,6):
            w,h = xs.stop-xs.start,ys.stop-ys.start
            if w<4 or h<3: continue
            cost = abs(xs.start+w*.76-tx)+abs(ys.stop-1-ty)*1.5
            cost += max(0,h-28)*1.5+max(0,17-w)*.7
            candidates.append((cost,(ys,xs),mask))
        if not candidates: raise ValueError(f"No boot near {cx,cy,tx,ty}")
        _,(ys,xs),mask = min(candidates,key=lambda v:v[0])
        left,right = xs.start,xs.stop
        bottom = ys.stop-1
        leather_mask = np.zeros_like(leather)
        leather_mask[ys,xs] = mask
        # The highlight across a leather upper may separate its toe and heel.
        # Their shared gold outsole reconnects both without including the stocking.
        lower = (x>=left-10)&(x<=right+12)&(y>=max(cy-2,bottom-23))&(y<=bottom+6)
        sole_mask = (lower&(leather|gold))|leather_mask
        sole = ndimage.binary_propagation(leather_mask,structure=np.ones((3,3)),mask=sole_mask)
        yy,xx = np.nonzero(sole)
        left,right = int(xx.min()),int(xx.max())+1
        footbed = yy>=yy.max()-max(3,(yy.max()-ys.start)*.30)
        rear,front = int(xx[footbed].min()),int(xx[footbed].max())
        def footpoint(fraction):
            col = round(rear+(front-rear)*fraction)
            yy = np.nonzero(sole[:,max(0,col-1):col+2])[0]
            return [col,int(yy.max()) if len(yy) else bottom]
        top = int(round(cy))
        cuff = gold&(abs(x-cx)<=13)&(abs(y-cy)<=11)
        cyy,cxx = np.nonzero(cuff)
        centre = [round(cx),top] if not len(cxx) else [int(np.median(cxx)),int(np.median(cyy))]
        upper = min(ys.start,centre[1])
        heel,toe = footpoint(.13),footpoint(.86)
        if tx<cx-2:
            # On the lifted foreleg the toe points down and a little backwards.
            tip = yy>=yy.max()-1
            toe = [int(np.median(xx[tip])),int(yy.max())]
        feet.append(dict(heel=heel,toe=toe,cuff=centre,box=[left,upper,right,int(yy.max())+1]))
    return feet


def endpoints(stance="high"):
    src = TEX/f"greatsword_stance_idle/{stance}/frames/idle_000.png"
    row = read(META/f"greatsword_stance_idle/{stance}-frames.json")[0]
    image = Image.new("RGBA",(512,384))
    with Image.open(src) as im: image.paste(im.convert("RGBA"),(96,0))
    def shift(v): return [n+96 if i%2==0 else n for i,n in enumerate(v)]
    info = {k:shift(row[k]) for k in ("body_box","guard","tip")}
    info["boots"] = [{k:shift(v) for k,v in b.items()} for b in row["boots"]]
    return Cel(image,dict(info,source_art=src.relative_to(ROOT).as_posix(),source_drawing=0))


def measure(raw,n,marks,weapon,take,index):
    feet = boots_of(raw,marks)
    drawing = Drawing("overhead strike",n,raw)
    # The project's cool steel is separable from the warm body throughout the arc.
    grip,tip = (drawing.weapon[k] for k in ("guard","tip"))
    if np.linalg.norm(np.array(tip)-weapon[0])<np.linalg.norm(np.array(grip)-weapon[0]):
        grip,tip = tip,grip
    side = int(n>=14)
    foot = feet[side]
    if n<14:
        goal = np.interp(n,[0,5,11,12,13],[233,233,230,220,205])
    else:
        goal = np.interp(n,[14,39,50,63],[326,326,311,304])
    floor = np.interp(n,[0,14,15,24,39,63],[346,346,348,348,346,346])
    dx,dy = round(goal-foot["toe"][0]),round(floor-(foot["box"][3]-1))
    image = Image.new("RGBA",(512,384))
    image.paste(Image.fromarray(raw),(dx,dy))
    def shift(v): return [int(value+(dx if i%2==0 else dy)) for i,value in enumerate(v)]
    feet = [{k:shift(v) for k,v in b.items()} for b in feet]
    r,g,b,active = drawing.colors
    yy,xx = np.nonzero(ndimage.binary_opening(active&(r>g+17)&(g>b+5),np.ones((3,3))))
    body = [int(xx.min()),int(yy.min()),int(xx.max()+1),int(yy.max()+1)]
    return Cel(image,dict(boots=feet,guard=shift(grip),tip=shift(tip),body_box=shift(body),
                          source_art=VIDEO.relative_to(ROOT).as_posix(),source_drawing=index,
                          video_frame=index,video_take=take,registration_xy=[dx,dy]))


def sequence(path=VIDEO):
    poses = {key:(np.array(boots),np.array(weapon)) for key,_,boots,weapon in keys()}
    recipe = read(RECIPE)
    targets = {}
    offsets = {}
    offset = 0
    for take in recipe["takes"]:
        offsets[take["name"]] = offset
        first,last = take["game_frames"]
        for n in range(first,last+1):
            t = (n-first)/(last-first)
            samples = take.get("samples")
            sample = samples[n-first] if samples else round(t*(take["source_frames"]-1))
            a,b = poses[take["from"]],poses[take["to"]]
            marks,weapon = (p+(q-p)*t for p,q in zip(a,b))
            # Adjacent takes share a conditioning frame. Use the new take's
            # first sample for the game key, keeping one occurrence on its clock.
            targets[n] = (offset+sample,take["name"],marks,weapon)
        offset += take["source_frames"]
    for n,override in recipe.get("sample_overrides",{}).items():
        take = override["take"]
        landmarks = poses[override["pose"]]
        targets[int(n)] = (offsets[take]+override["sample"],take,*landmarks)
    needed = {}
    for n,(index,*_) in targets.items():
        if n not in (0,63): needed.setdefault(index,[]).append(n)
    guard = endpoints()
    result = [None]*64
    result[0] = result[-1] = guard
    with av.open(str(path)) as film:
        for index,frame in enumerate(film.decode(video=0)):
            if index not in needed: continue
            raw = native_frame(frame)
            for n in needed[index]:
                _,take,marks,weapon = targets[n]
                result[n] = measure(raw,n,marks,weapon,take,index)
    assert all(result), "Generated source is incomplete"
    return result


if __name__=="__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("stage",choices=["prepare","workflows","archive","draw","build","publish","previews","runtime"])
    cli.add_argument("--directory",type=Path)
    cli.add_argument("--aseprite",default=os.environ.get("ASEPRITE_BIN") or shutil.which("aseprite")
                     or "D:/Steam/steamapps/common/Aseprite/Aseprite.exe")
    args = cli.parse_args()
    if args.stage=="prepare": prepare(args.directory or WORK/"attack-plates")
    elif args.stage=="workflows":
        folder = args.directory or WORK/"workflows"
        for take in read(RECIPE)["takes"]: save(folder/(take["name"]+".json"),workflow(take))
    elif args.stage=="archive":
        if not args.directory: cli.error("archive requires --directory with the generated takes")
        archive(args.directory)
    elif args.stage=="draw": stage()
    elif args.stage=="build":
        master(stage(),args.aseprite)
        publish()
        previews()
    elif args.stage=="publish": publish()
    elif args.stage=="previews": previews()
    else: runtime_film(args.directory or WORK/"right")
