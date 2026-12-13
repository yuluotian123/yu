"""Build the two reference-driven greatsword animations from full-body video and one rigid prop."""
import argparse
from functools import lru_cache
from pathlib import Path

import av
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage
from scipy.interpolate import PchipInterpolator
from scipy.spatial import cKDTree

from fullbody_sword_forms import Cel, regions
from greatsword_projection import CAMERA, LENGTH, direction, render
from high_attack_video import ROOT, META, TEX, archive, boots_of, endpoints, native_frame, read, save


WORK = ROOT/".godot/mid-sweep-v39"
ART = TEX/"greatsword_stance_attack/high/sources/sword-forms-v39"
RECIPE = META/"greatsword_stance_attack/sword-forms-v39.json"
VIDEO = ROOT/"assets/videos/characters/amber_fox_style_v2/greatsword_stance_attack/sword-forms-v39.mkv"
VIEW = (128, 96, 448, 384)
ZOOM = 2
SIZE = (640, 576)
CYAN = (18, 201, 227)
PINK = (224, 35, 131)

# Points on the original paintings, before any crop: both ankle cuffs and balls
# of the feet, followed by the blade socket and pommel. Aisles are not crop lines.
PAINT = {
    "load": ("poses", .383, (141,422,157,480), (369,420,409,478), (146,321), (216,350)),
    "apex": ("poses", .383, (701,425,711,481), (837,309,848,380), (656,79), (726,48)),
    "impact": ("poses", .386, (1119,428,1097,478), (1296,426,1346,478), (1402,420),(1334,420)),
    "wind": ("poses", .376, (139,934,149,989), (396,933,445,989), (96,734),(163,766)),
    "toward": ("poses", .376, (632,935,646,988), (842,934,873,989), (736,769),(734,794)),
    "extend": ("poses", .378, (1043,940,1046,989), (1328,934,1372,989), (1429,759),(1365,768)),
    "vertical": ("links", .294, (146,480,151,551), (497,482,559,552), (452,63),(469,170)),
    "lift": ("links", .294, (729,469,716,552), (1017,467,1084,553), (1136,386),(1046,380)),
    "carry": ("links", .294, (111,1126,116,1209), (475,1127,539,1209), (568,873),(486,888)),
    "ready": ("links", .294, (782,1126,802,1208), (1022,1124,1088,1209), (870,788),(946,892)),
    "descending": ("passing", .297, (152,483,163,542), (482,477,540,543), (584,185),(518,284)),
    "brace": ("passing", .295, (826,477,843,545), (1086,480,1135,545), (934,322),(892,326)),
    "release-left": ("passing", .293, (183,1071,207,1143), (490,1071,553,1143), (157,861),(261,894)),
    "reach": ("passing", .292, (778,1071,789,1144), (1074,1071,1140,1143), (1166,864),(1086,888)),
}

# Same camera for both stances. Each pose is placed by its weight-bearing sole.
SUPPORT = {"load":(0,233), "apex":(0,230), "vertical":(1,326), "impact":(1,326),
           "lift":(1,326), "ready":(1,308), "wind":(1,305), "toward":(1,305),
           "extend":(1,305), "carry":(1,305),"descending":(1,326),"brace":(1,305),
           "release-left":(1,305),"reach":(1,305)}


@lru_cache
def paintings(name):
    image = np.asarray(Image.open(ART/(name+".png")).convert("RGBA"))
    labels, _ = ndimage.label(image[:,:,3] >= 145, np.ones((3,3),bool))
    return image, labels


def markers(raw):
    r,g,b,a = raw.astype(np.int16).transpose(2,0,1)
    return (a>0)&(g>r+38)&(b>r+45), (a>0)&(r>g+49)&(b>g+35)&(b>72)


def paint_pose(name):
    sheet,scale,*points = PAINT[name]
    image, labels = paintings(sheet)
    side, goal = SUPPORT[name]
    ankle = points[side]
    label = labels[ankle[1], ankle[0]]
    assert label > 0, (name, ankle)
    ys,xs = ndimage.find_objects(labels==label,max_label=1)[0]
    raw = image[ys,xs].copy()
    raw[:,:,3] = np.where(labels[ys,xs]==label,255,0)
    cyan,pink = markers(raw)
    raw[cyan,:3] = (113,72,60)
    raw[pink,:3] = (125,77,60)
    # Authored registration colors exist only in diffusion conditioning and tracking.
    dx = goal-scale*ankle[2]
    dy = (348 if name=="impact" else 346)-scale*ankle[3]
    def place(point):
        return [int(round(value*scale+(dx if i%2==0 else dy))) for i,value in enumerate(point)]
    native = Image.new("RGBA",(512,384))
    extent = (round(raw.shape[1]*scale), round(raw.shape[0]*scale))
    native.paste(Image.fromarray(raw).resize(extent,Image.Resampling.NEAREST),place((xs.start,ys.start)))
    return native, [place(p) for p in points[:2]], [place(p) for p in points[2:]]


def guard_pose(stance):
    cel = endpoints(stance)
    raw = np.array(cel.image)
    r,g,b,a = raw.astype(np.int16).transpose(2,0,1)
    y,x = np.ogrid[:384,:512]
    if stance=="high":
        # The original shoulder blade passes behind the head. Its visible steel
        # ends at the ponytail; the real crossguard is beside the cheek.
        steel = (a>0)&(b>=r+4)&(x<256)&(y<216)
        ivory = (a>0)&(r>174)&(g>b-7)&(r-g<45)&(x<247)&(y<207)
        blade = ndimage.binary_propagation(steel,mask=steel|ivory,structure=np.ones((3,3)))
        socket,pommel = [267,214],[288,237]
    else:
        blade = (x>=288)&(y>=229)&(y<=270)
        socket,pommel = [292,250],[261,250]
    raw[blade] = 0
    marks = [[*f["cuff"],*f["toe"]] for f in cel.info["boots"]]
    return Image.fromarray(raw),marks,[socket,pommel]


@lru_cache
def pose(name):
    return guard_pose(name[:name.index("-")]) if name.endswith("-guard") else paint_pose(name)


def plates(folder):
    folder.mkdir(parents=True,exist_ok=True)
    for name in [*PAINT, "high-guard", "mid-guard"]:
        figure,_,ends = pose(name)
        figure = figure.copy()
        draw = ImageDraw.Draw(figure)
        for (x,y),color in zip(ends,(CYAN,PINK)):
            draw.ellipse((x-3,y-3,x+3,y+3),fill=(*color,255))
        mask = figure.crop(VIEW).resize(SIZE,Image.Resampling.NEAREST)
        canvas = Image.new("RGB",SIZE,(0,255,0))
        canvas.paste(mask, mask=mask.getchannel("A"))
        canvas.save(folder/f"yu-forms-v39-{name}.png")


def workflow(recipe,take):
    graph = read(ROOT/recipe["workflow_template"])
    for node,key in (("114","from"),("115","to")):
        graph[node]["inputs"]["image"] = "yu-forms-v39-"+take[key]+".png"
    graph["105:104"]["inputs"].update(width=SIZE[0],height=SIZE[1],length=take["frames"],
        prompt=recipe["style_prompt"]+" "+take["action_prompt"])
    graph["105:15"]["inputs"]["noise_seed"] = take["seed"]
    graph["105:126"]["inputs"]["value"] = False
    graph["105:124"]["inputs"]["value"] = 20
    graph["92"]["inputs"]["filename_prefix"] = "yu-forms-v39/"+take["name"]
    return graph


# Frame, screen angle/depth for the overhead, yaw/elevation for the sweep, and roll.
# The camera always uses the same length, width, thickness and focal distance.
ANGLES = {
    "high":[(0,217,-26,12),(3,221,-29,12),(6,203,-30,19),(7,100,-43,23),(8,144,-26,20),
            (11,156,-28,15),(12,197,-31,38),(13,263,-34,62),(14,314,-39,40),
            (15,370,-43,20),(24,371,-43,19),(39,364,-38,22),(45,322,-33,24),
            (52,232,-24,14),(58,220,-27,10),(63,218,-26,12)],
    "mid":[(0,62,0,12),(3,92,-5,18),(6,145,-13,26),(8,167,-17,33),
           (10,165,-17,36),(12,136,-11,43),(14,89,-5,54),(16,49,-2,60),
           (19,3,0,71),(20,1,0,72),(24,-15,-1,70),(32,-30,-3,63),
           (38,-10,-1,55),(43,48,-3,42),(47,83,-5,33),(55,77,-2,20),(63,62,0,12)]}


@lru_cache
def angles(stance):
    data = np.array(ANGLES[stance])
    return PchipInterpolator(data[:,0],data[:,1:],axis=0)


def blade_pose(stance,n,ends):
    first,second,roll = angles(stance)(n)
    if stance=="mid":
        yaw,pitch = np.deg2rad([first,second])
        axis = np.array([np.cos(pitch)*np.cos(yaw),np.sin(pitch),np.cos(pitch)*np.sin(yaw)])
        theta = np.rad2deg(np.arctan2(axis[1],axis[0]))
        psi = np.rad2deg(np.arcsin(axis[2]))
    else:
        theta,psi = first,second
    delta = ends[0]-ends[1]
    # Full side-on landmarks carry a useful direction. End-on grips do not.
    observed = np.rad2deg(np.arctan2(delta[1],delta[0]))
    error = (observed-theta+180)%360-180
    if np.linalg.norm(delta)>10 and abs(error)<65:
        endpoint_weight = min(1,n/4,(63-n)/4)
        theta += error*.90*endpoint_weight
    if stance=="high" and 15<=n<=27:
        depth = np.deg2rad(psi)
        length = LENGTH*np.cos(depth)/(1-LENGTH*np.sin(depth)/CAMERA)
        ground_angle = np.rad2deg(np.arcsin(np.clip((346-ends[0,1])/length,-1,1)))
        if n<=24 or np.sin(np.deg2rad(theta))>np.sin(np.deg2rad(ground_angle)):
            theta = ground_angle
    if stance=="mid" and n in (19,20):
        theta = .25
    return direction(theta,psi),roll


@lru_cache
def palette():
    # Sample the registered paintings together. One palette prevents generated
    # shading, changing cheeks and grey/green spill from flickering in a small sprite.
    samples = []
    for name in [*PAINT,"high-guard","mid-guard"]:
        raw = np.asarray(pose(name)[0])
        samples.append(raw[raw[:,:,3]>0,:3])
    colors = np.concatenate(samples)
    swatch = Image.fromarray(colors.reshape((-1,1,3))).quantize(56)
    values = np.array(swatch.getpalette(),dtype=np.uint8).reshape((-1,3))[:56]
    return values,cKDTree(values.astype(float))


def measured_ends(raw,expected):
    points = []
    for mask,hint in zip(markers(raw),expected):
        choices = []
        for size,(ys,xs),part in regions(mask,3):
            yy,xx = np.nonzero(part)
            centre = np.array([np.median(xx)+xs.start,np.median(yy)+ys.start])
            distance = np.linalg.norm(centre-hint)
            if distance<=95:
                choices.append((distance*.42-2*min(size,40)**.5,centre))
        points.append(min(choices,key=lambda c:c[0])[1] if choices else [np.nan,np.nan])
    return np.asarray(points)


def registered_body(raw,stance,n,marks):
    feet = boots_of(raw,marks)
    if stance=="mid":
        side,goal,floor = 1,305,347
    elif n<14:
        side,goal,floor = 0,np.interp(n,[0,5,11,12,13],[233,233,230,220,205]),346
    else:
        side,goal = 1,np.interp(n,[14,39,50,63],[326,326,311,304])
        floor = np.interp(n,[14,15,24,39,63],[346,348,348,346,346])
    shift = np.rint([goal-feet[side]["toe"][0],floor-feet[side]["box"][3]+1]).astype(int)
    # Remove both tracking caps, extending the neighbouring skin, sleeve or
    # transparent silhouette up to the metal. Only the mesh supplies a pommel.
    cyan,pink = markers(raw)
    ink = cyan|pink
    if ink.any():
        iy,ix = np.nonzero(ink)
        area = np.s_[max(0,iy.min()-5):iy.max()+6,max(0,ix.min()-5):ix.max()+6]
        local = ink[area]
        nearest = ndimage.distance_transform_edt(local,return_distances=False,return_indices=True)
        raw[area][local] = raw[area][nearest[0][local],nearest[1][local]]
    solid = raw[:,:,3]>0
    colors,tree = palette()
    raw[solid,:3] = colors[tree.query(raw[solid,:3])[1]]
    # The bright outsole varies in thickness on the planted shoe. Keep the actual
    # leather heel within contact range, including the toe-off before the high drop.
    x,y,right,bottom = feet[side]["box"]
    r,g,b,a = raw[y:bottom+2,x:right].astype(np.int16).transpose(2,0,1)
    brown_y = np.nonzero((a>0)&(r>g+4)&(g>=b-5)&(r<185))[0]
    if len(brown_y):
        shift[1] += max(0,344-(y+brown_y.max()+shift[1]))
    image = Image.new("RGBA",(512,384))
    image.paste(Image.fromarray(raw),tuple(shift))
    def move(v):
        return [int(val+shift[i%2]) for i,val in enumerate(v)]
    feet = [{k:move(v) for k,v in foot.items()} for foot in feet]
    return image,feet,shift


def assemble(stance,n,raw,marks,ends,take,index):
    body,feet,shift = registered_body(raw.copy(),stance,n,marks)
    ends = ends+shift
    axis,roll = blade_pose(stance,n,ends)
    back,front,tip = render(ends[0],axis,roll)
    full = Image.alpha_composite(Image.alpha_composite(back,body),front)
    info = dict(boots=feet,guard=np.rint(ends[0]).astype(int).tolist(),tip=tip,
                body_box=list(body.getbbox()),source_art=VIDEO.relative_to(ROOT).as_posix(),
                source_drawing=index,video_frame=index,video_take=take,
                registration_xy=shift.tolist(),blade_axis_xyz=axis.round(7).tolist(),blade_roll_deg=round(float(roll),3))
    return Cel(full,info,(back,body,front))


def guard_cel(stance):
    cel = endpoints(stance)
    body,_,ends = guard_pose(stance)
    raw = np.array(cel.image)
    raw[np.asarray(body)[:,:,3]>0] = 0
    info = dict(cel.info,guard=ends[0],body_box=list(body.getbbox()))
    return Cel(cel.image,info,(Image.fromarray(raw),body,Image.new("RGBA",body.size)))


def sequence(stance,folder=None):
    recipe = read(RECIPE)
    takes = recipe["takes"]
    raw_frames,requested = {},{}
    frames_total = 0
    for take in takes:
        if folder:
            path = sorted(Path(folder).glob(take["name"]+"_*.mov"))
            if not path and take["stance"]==stance: raise FileNotFoundError(take["name"])
            count = 0
            if path:
                with av.open(str(path[-1])) as src:
                    count = sum(1 for _ in src.decode(video=0))
        else:
            count = take["source_frames"]
        if take["stance"]==stance:
            first,last = take["game_frames"]
            samples = take.get("samples",np.rint(np.linspace(0,count-1,last-first+1)).astype(int))
            assert len(samples)==last-first+1 and max(samples)<count
            for n,sample in zip(range(first,last+1),samples):
                t = (n-first)/(last-first)
                keys = (take["from"],take["to"])
                a,b = [pose(key)[1:] for key in (keys[::-1] if samples[-1]<samples[0] else keys)]
                marks,ends = [np.asarray(p)+(np.asarray(q)-p)*t for p,q in zip(a,b)]
                requested[n] = (frames_total+int(sample),take["name"],marks,ends)
            if folder:
                with av.open(str(path[-1])) as src:
                    for i,frame in enumerate(src.decode(video=0)):
                        if i in samples: raw_frames[frames_total+i] = native_frame(frame,VIEW,ZOOM)
        frames_total += count
    if not folder:
        wanted = {q[0] for q in requested.values()}
        with av.open(str(VIDEO)) as src:
            for i,frame in enumerate(src.decode(video=0)):
                if i in wanted: raw_frames[i] = native_frame(frame,VIEW,ZOOM)
    points = np.array([measured_ends(raw_frames[i],ends) for i,_,_,ends in requested.values()])
    for j in range(2):
        ok = np.isfinite(points[:,j,0])
        assert ok.any(), "Missing marked hilt in the source video"
        for k in range(2):
            points[:,j,k] = np.interp(np.arange(64),np.where(ok)[0],points[ok,j,k])
    result = []
    for n,(index,take,marks,_) in requested.items():
        if n in (0,63):
            result.append(guard_cel(stance))
        else:
            result.append(assemble(stance,n,raw_frames[index],marks,points[n],take,index))
    assert len(result)==64
    return result


def describe(manifest):
    designs = {"high":"举剑下砸","mid":"转身横扫"}
    revisions = dict(manifest.get("art_revision_by_stance",{}))
    video = VIDEO.relative_to(ROOT).as_posix()
    recipe = RECIPE.relative_to(ROOT).as_posix()
    for clip in manifest["clips"]:
        key = clip["key"]
        if key=="low":
            clip.setdefault("art_recipe",(META/"greatsword_stance_attack/fullbody-art-v35.json").relative_to(ROOT).as_posix())
        if key not in designs or not any(r.get("source_art")==video for r in clip["records"]): continue
        clip.update(design=designs[key],authoring_mode="comfyui",art_revision=39,
                    art_recipe=recipe,source_video=video,
                    blade_model={"length":LENGTH,"camera_distance":CAMERA})
        manifest["reference_design"][key] = designs[key]
        revisions[key] = 39
        for row in clip["records"]:
            row["source_kind"] = "comfyui" if "video_take" in row else "idle_endpoint"
    revisions.setdefault("low",35)
    manifest.update(revision=39,art_revision=39,art_revision_by_stance=revisions,art_sources=recipe,
                    authoring_mode="mixed",preview="greatsword-stance-attacks-v39.gif")
    steps = [Path(__file__).relative_to(ROOT).as_posix(),"scripts/tools/art/greatsword_projection.py"]
    manifest["authoring_steps"] = list(dict.fromkeys(manifest["authoring_steps"]+steps))


def build(executable):
    from high_attack_video import master,publish,stage
    from sword_form_previews import write_previews
    from traced_downstroke import build as build_traced_high, describe as describe_traced_high
    production = read(META/"greatsword_stance_attack/production.json")
    for profile in production["clips"]:
        stance = profile["key"]
        if stance=="high":
            build_traced_high(executable)
            continue
        if stance!="mid": continue
        ms = profile["duration_ms"]
        times = [round((n+1)*ms/64)-round(n*ms/64) for n in range(64)]
        tags = [[start,end-1,name] for name,(start,end) in profile["phases"].items()]
        work = stage(WORK/stance,sequence(stance),times,tags)
        master(work,executable)
        def describe_current(manifest):
            describe(manifest)
            describe_traced_high(manifest)
        publish(work,stance,describe_current)
    write_previews(TEX,ROOT/"docs/characters/media/protagonist",read(META/"greatsword_stance_attack/manifest.json"))


def runtime_movie(capture):
    """Two complete attacks on the game clock, filmed together in the same viewport."""
    from sword_form_previews import runtime_preview
    runtime_preview(capture.parent,ROOT/"docs/characters/media/protagonist")
    trace = read(capture/"frames.json")
    states = [t["actors"][0] for t in trace]
    start = next(n for n,s in enumerate(states) if s["animation"]=="attack_high")
    stop = next(n for n in range(start+1,len(states)) if states[n]["animation"]=="idle_high")
    assert any(frame["actors"][1]["animation"]=="attack_mid" for frame in trace[start:stop])
    path = ROOT/"docs/characters/media/protagonist/greatsword-high-mid-runtime-v39.mp4"
    crop = (108,213,632,415)
    with av.open(str(path),"w",options={"movflags":"+faststart"}) as movie:
        stream = movie.add_stream("libx264",rate=60)
        stream.width,stream.height = (crop[2]-crop[0])*2,(crop[3]-crop[1])*2
        stream.pix_fmt = "yuv420p"
        stream.options = {"crf":"13","preset":"medium"}
        for item in trace[start-9:stop+13]:
            with Image.open(capture/f"frame-{item['capture_frame']:03}.png") as image:
                tile = image.crop(crop).convert("RGB").resize((stream.width,stream.height),Image.Resampling.NEAREST)
                for packet in stream.encode(av.VideoFrame.from_image(tile)): movie.mux(packet)
        for packet in stream.encode(): movie.mux(packet)
    print(path.name,stop-start,"upper-attack samples in viewport")


if __name__=="__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("stage",choices=["plates","workflows","archive","build","runtime"])
    cli.add_argument("--directory",type=Path)
    cli.add_argument("--aseprite",default="D:/Steam/steamapps/common/Aseprite/Aseprite.exe")
    args = cli.parse_args()
    if args.stage=="plates":
        plates(args.directory or WORK/"plates")
    elif args.stage=="workflows":
        recipe = read(RECIPE)
        for take in recipe["takes"]:
            save((args.directory or WORK/"graphs")/(take["name"]+".json"),workflow(recipe,take))
    elif args.stage=="archive":
        if not args.directory: cli.error("archive requires the directory of completed video takes")
        archive(args.directory,RECIPE,VIDEO,WORK,SIZE)
    elif args.stage=="build":
        build(args.aseprite)
    else:
        runtime_movie(args.directory or WORK/"right")
