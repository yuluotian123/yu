"""Register sixteen full-body paintings to source PTS and extract the generated video cels."""
import argparse
from functools import lru_cache
from pathlib import Path

import av
import numpy as np
from PIL import Image
from scipy import ndimage

from fullbody_sword_forms import Cel
from greatsword_projection import CAMERA, LENGTH, direction, render
from high_attack_video import BASE, META, ROOT, archive, boots_of, native_frame, read, save


ART = BASE/"sources/downstroke-v40"
RECIPE = META/"greatsword_stance_attack/high-downstroke-v40.json"
VIDEO = ROOT/"assets/videos/characters/amber_fox_style_v2/greatsword_stance_attack/high-downstroke-v40.mkv"
WORK = ROOT/".godot/high-trace-v40"
VIEW = (128, 96, 448, 384)
SIZE = (640, 576)


@lru_cache
def recipe():
    return read(RECIPE)


def marks(index):
    spec = recipe()
    pose = spec["poses"][index]
    camera = spec["camera"]
    art = {k:np.array(v,float) for k,v in pose["painting"].items()}
    target = {k:(np.array(v)-camera["reference_origin"])*camera["scale"]+camera["native_origin"]
              for k,v in pose["source"].items()}
    # The reference prop has a much longer grip. Keep its midpoint and direction
    # while seating both hands at the correct spacing on Yu's existing sword.
    hand = target["blade_hand"]-target["pommel_hand"]
    theta = np.rad2deg(np.arctan2(hand[1],hand[0]))
    mid = (target["blade_hand"]+target["pommel_hand"])*.5
    if index in (11,12,13):
        # The reference contacts the floor with a curved edge. Yu's straight
        # blade meets the same ground plane at its tip.
        mid[1] = min(mid[1],338)
        depth = np.deg2rad(pose["depth_deg"])
        projected = LENGTH*np.cos(depth)/(1-LENGTH*np.sin(depth)/CAMERA)+17*np.cos(depth)
        theta = np.rad2deg(np.arcsin((346-mid[1])/projected))
    axis = direction(theta,pose["depth_deg"])
    target["blade_hand"] = mid+axis[:2]*9
    target["pommel_hand"] = mid-axis[:2]*9
    return art,target,mid+axis[:2]*17,axis


def body_paint(index,art):
    row = recipe()["poses"][index]
    sheet,cell = row.get("sheet",f"poses-{index//4+1}.png"),row.get("cell",index%4)
    with Image.open(ART/sheet) as source:
        w,h = source.size
        x,y = cell%2*w//2,cell//2*h//2
        raw = np.array(source.crop((x,y,x+w//2,y+h//2)).convert("RGBA"))
    labels,_ = ndimage.label(raw[:,:,3]>=144,np.ones((3,3),bool))
    hist = np.bincount(labels.ravel())
    hist[0] = 0
    raw[labels!=hist.argmax()] = 0
    raw[:,:,3] = (raw[:,:,3]>0)*np.uint8(255)
    scale = np.array([raw.shape[1],raw.shape[0]])/320
    hands = np.array([art["blade_hand"],art["pommel_hand"]])*scale
    r,g,b,a = raw.astype(np.int16).transpose(2,0,1)
    caps = ((g>r+20)&(b>r+22))|((r>g+30)&(b>g+20))
    yy,xx = np.mgrid[:raw.shape[0],:raw.shape[1]]
    for cap_label in range(2):
        mask = caps & (a>0) & ((g>r) if cap_label==0 else (r>g))
        if not mask.any(): continue
        cy,cx = np.median(np.argwhere(mask),axis=0)
        cap = np.array([cx,cy])
        hand = min(hands,key=lambda h:np.linalg.norm(h-cap))
        ray = cap-hand
        distance = np.linalg.norm(ray)
        if distance<2: continue
        unit = ray/distance
        along = (xx-hand[0])*unit[0]+(yy-hand[1])*unit[1]
        side = abs((xx-hand[0])*unit[1]-(yy-hand[1])*unit[0])
        raw[(along>6*scale[0])&(along<distance+7*scale[0])&(side<6*scale[0])&(r<165)] = 0
    raw[caps] = 0
    return raw,scale


@lru_cache
def registration(index):
    art,target,_,axis = marks(index)
    body = ["head","shoulder","hip","left_knee","right_knee","left_toe","right_toe"]
    original = np.array([art[k] for k in body])
    traced = np.array([target[k] for k in body])
    # A single common scale keeps the painted head, ears, and boots coherent.
    a = original-original.mean(axis=0)
    b = traced-traced.mean(axis=0)
    scale = np.clip((a*b).sum()/(a*a).sum(),.64,.85)
    shift = np.median(traced-original*scale,axis=0)
    keys = list(art)
    src = np.array([art[k] for k in keys])*scale+shift
    goal = np.array([target[k] for k in keys])
    # The long source grip can cross behind the torso; Yu's short grip stays
    # with the hands that are actually visible on her narrower shoulders.
    midpoint = src[-2:].mean(axis=0)
    delta = goal[-2:].mean(axis=0)-midpoint
    grip = midpoint+delta*min(1,33/max(np.linalg.norm(delta),.001))
    goal[-2:] = [grip+axis[:2]*9,grip-axis[:2]*9]
    controls,goals = list(src),list(goal)
    for name,offsets in (("head",[(14,0),(-14,0),(0,-15)]),
                         ("hip",[(9,0),(-9,0)]),
                         ("left_toe",[(5,0),(-5,0)]),("right_toe",[(6,0),(-6,0)])):
        j = keys.index(name)
        for offset in offsets:
            controls.append(src[j]+offset)
            goals.append(goal[j]+offset)
    current = np.asarray(controls)
    goals = np.asarray(goals)
    # Compose small, smooth displacement fields in forward order. A large
    # one-pass inverse fit can fold over an elbow or make a second ear.
    radius = 22.0
    fields = []
    for step in range(12):
        diff = current[:,None]-current[None,:]
        kernel = np.exp(-np.sum(diff*diff,axis=-1)/(2*radius**2))
        residual = (goals-current)/(12-step)
        residual *= np.minimum(1,3/np.maximum(.001,np.linalg.norm(residual,axis=1)))[:,None]
        coef = np.linalg.solve(kernel+.31*np.eye(len(current)),residual)
        fields.append((current.copy(),coef))
        current += kernel@coef
    return scale,shift,fields,{k:p for k,p in zip(keys,current)}


def conditioned(index):
    art,_,_,_ = marks(index)
    raw,sheet_scale = body_paint(index,art)
    scale,shift,fields,_ = registration(index)
    # A four-pixel displacement lattice is finer than the smallest smooth
    # correction. Sample the original painting once to retain its line edges.
    yy,xx = np.mgrid[VIEW[1]:VIEW[3]+1:4,VIEW[0]:VIEW[2]+1:4]
    q = np.stack((xx,yy),axis=-1).astype(float)
    for centers,coef in reversed(fields):
        dist = q[...,None,:]-centers
        weights = np.exp(-np.sum(dist*dist,axis=-1)/(2*22.0**2))
        q -= weights@coef
    ny,nx = np.mgrid[:VIEW[3]-VIEW[1],:VIEW[2]-VIEW[0]]
    coords = [ny/4,nx/4]
    sx,sy = [ndimage.map_coordinates((q[...,i]-shift[i])/scale*sheet_scale[i],coords,order=1)
             for i in range(2)]
    sx,sy = np.rint(sx).astype(int),np.rint(sy).astype(int)
    ok = (sx>=0)&(sy>=0)&(sx<raw.shape[1])&(sy<raw.shape[0])
    result = np.zeros((384,512,4),np.uint8)
    result[VIEW[1]:VIEW[3],VIEW[0]:VIEW[2]][ok] = raw[sy[ok],sx[ok]]
    return Image.fromarray(result)

def prepare(folder):
    folder.mkdir(parents=True,exist_ok=True)
    for index in range(len(recipe()["poses"])):
        plate = conditioned(index).crop(VIEW).resize(SIZE,Image.Resampling.NEAREST)
        green = Image.new("RGB",SIZE,(0,255,0))
        green.paste(plate,mask=plate.getchannel("A"))
        green.save(folder/f"yu-traced-v40-{index:02}.png")
    for take in recipe()["takes"]:
        graph = read(ROOT/recipe()["workflow_template"])
        for node,end in (("114","from"),("115","to")):
            graph[node]["inputs"]["image"] = f"yu-traced-v40-{take[end]:02}.png"
        graph["105:104"]["inputs"].update(width=SIZE[0],height=SIZE[1],length=take["frames"],
            prompt=recipe()["style_prompt"]+" "+take["action_prompt"])
        graph["105:15"]["inputs"]["noise_seed"] = take["seed"]
        graph["105:126"]["inputs"]["value"] = False
        graph["105:124"]["inputs"]["value"] = 20
        graph["92"]["inputs"]["filename_prefix"] = "yu-traced-v40/"+take["name"]
        save(WORK/"graphs"/(take["name"]+".json"),graph)


def timings():
    ticks = [p["exposure_ticks"] for p in recipe()["poses"]]
    ms = np.rint(np.cumsum([0,*ticks])*1000/recipe()["source_fps"]).astype(int)
    return ticks,np.diff(ms).tolist()


def track(template,raw,point,radius=8):
    """Locate a painted landmark in the decoded moving picture by local patch matching."""
    x,y = np.rint(point).astype(int)
    def chip(image,xx,yy):
        p = image[yy-radius:yy+radius+1,xx-radius:xx+radius+1]
        return np.where(p[:,:,3:4]>0,p[:,:,:3],45).astype(np.float32)
    patch = chip(template,x,y)
    return np.array(min(((np.mean(abs(patch-chip(raw,x+i,y+j)))+.34*np.hypot(i,j),x+i,y+j)
                    for j in range(-7,8) for i in range(-7,8)))[1:])


def decoded_cel(index,raw,take,video_index):
    template = np.array(conditioned(index))
    scale,shift,fields,centers = registration(index)
    actual = {k:track(template,raw,p) for k,p in centers.items()}
    rt = recipe()["poses"][index]
    _,_,_,axis = marks(index)
    mid = (actual["blade_hand"]+actual["pommel_hand"])*.5
    prop_depth = rt.get("blade_depth_deg",rt["depth_deg"])
    axis = direction(np.rad2deg(np.arctan2(axis[1],axis[0])),prop_depth)
    depth = np.deg2rad(prop_depth)
    if index in (11,12,13):
        length = LENGTH*np.cos(depth)/(1-LENGTH*np.sin(depth)/CAMERA)+17*np.cos(depth)
        axis = direction(np.rad2deg(np.arcsin((346-mid[1])/length)),prop_depth)
    socket = mid+17*axis[:2]
    back,front,tip = render(socket,axis,rt["roll_deg"])
    body = Image.fromarray(raw)
    full = Image.alpha_composite(Image.alpha_composite(back,body),front)
    footmarks = []
    for cuff,side in zip(rt["painted_cuffs"],("left_toe","right_toe")):
        point = np.array(cuff)*scale+shift
        for c,coef in fields:
            weights = np.exp(-np.sum((point-c)**2,axis=-1)/(2*22.0**2))
            point += weights@coef
        footmarks.append([*track(template,raw,point),*actual[side]])
    info = dict(boots=boots_of(raw,footmarks),guard=np.rint(socket).astype(int).tolist(),tip=tip,
                body_box=list(body.getbbox()),landmarks={k:v.tolist() for k,v in actual.items()},
                source_frame=rt["source_frame"],exposure_ticks=rt["exposure_ticks"],source_kind="comfyui",
                source_art=VIDEO.relative_to(ROOT).as_posix(),source_drawing=video_index,video_frame=video_index,
                video_take=take,blade_axis_xyz=axis.round(7).tolist(),blade_roll_deg=rt["roll_deg"])
    return Cel(full,info,(back,body,front))


def sequence():
    result = []
    source_index = 0
    with av.open(str(VIDEO)) as movie:
        stream = iter(movie.decode(video=0))
        for take in recipe()["takes"]:
            length = take["source_frames"]
            samples = take["samples"]
            for j in range(length):
                frame = next(stream)
                if j in samples:
                    n = take["from"] if j==samples[0] else take["to"]
                    result.append(decoded_cel(n,native_frame(frame,VIEW,2),take["name"],source_index+j))
            source_index += length
    assert len(result)==16
    return result


def describe(manifest):
    spec = recipe()
    clip = next(c for c in manifest["clips"] if c["key"]=="high")
    ticks,ms = timings()
    offsets = np.cumsum([0,*ticks[:-1]])
    curve = np.array(spec["root_ticks"])
    root = np.interp(offsets,curve[:,0],curve[:,1]).round().astype(int).tolist()
    clip.update(frames=len(ticks),runtime_frames=len(ticks),fps=30,runtime_fps=30,duration=sum(ticks)/30,
        art_revision=40,art_recipe=RECIPE.relative_to(ROOT).as_posix(),source_video=VIDEO.relative_to(ROOT).as_posix(),
        authoring_mode="comfyui",phases=spec["phases"],holds={"windup_frame":7,"release_frame":8,
        "impact_frame":11,"recovery_frame":13,"windup_hold_frames":1,"impact_hold_frames":2},
        root_motion=dict(clip["root_motion"],brake_frame=10,forward_pixels=root,source_forward_pixels=[0]*len(root),
                         method="Advance with the raised knee, reaching full travel at source tick 78."),
        blade_model={"length":LENGTH,"camera_distance":CAMERA},source_clock={"fps":30,"first":2970,"end_exclusive":3108,"contact":3050})
    assert len(clip["records"])==len(ticks)
    for n,row in enumerate(clip["records"]):
        row.update(duration_ms=ms[n],runtime_duration_ms=ticks[n]*1000/30,runtime_first_frame=n,
                   runtime_frames=1,root_motion_pixels=0,runtime_forward_pixels=root[n],source_kind="comfyui")
    manifest["art_revision_by_stance"]["high"] = 40
    manifest.update(revision=40,art_revision=40,preview="greatsword-stance-attacks-v40.gif",
        art_sources=clip["art_recipe"],art_sources_by_stance={c["key"]:c["art_recipe"] for c in manifest["clips"]},
        timing="Upper uses 16 source-timed cels at 30 Hz. Middle and low retain their uniform playback.")
    path = Path(__file__).relative_to(ROOT).as_posix()
    if path not in manifest["authoring_steps"]: manifest["authoring_steps"].append(path)


def build(executable):
    from high_attack_video import master,publish,stage
    _,ms = timings()
    tags = [[start,end-1,name] for name,(start,end) in recipe()["phases"].items()]
    work = stage(WORK/"master",sequence(),ms,tags)
    master(work,executable)
    publish(work,"high",describe)


def review(reference_video):
    """Compare the actual Godot viewport with every PTS of the side replay."""
    from contextlib import ExitStack
    from PIL import ImageDraw,ImageFont,ImageOps
    from sword_form_previews import runtime_preview
    doc = ROOT/"docs/characters/media/protagonist"
    data = recipe()
    count = data["end_exclusive"]-data["first"]
    runtime_preview(WORK,doc)
    trace = read(WORK/"right/frames.json")
    actors = [row["actors"][0] for row in trace]
    start = next(i for i,state in enumerate(actors) if state["animation"]=="attack_high")
    # The capture takes its first picture after one physics tick. FrameProgress
    # gives the exact time already elapsed in the initial drawing.
    clock = start-round(actors[start]["progress"]*data["poses"][0]["exposure_ticks"]*2)
    stop = next(i for i in range(start+1,len(actors)) if actors[i]["animation"]!="attack_high")
    assert stop-clock==count*2
    source = {}
    with av.open(str(reference_video)) as film:
        stream = film.streams.video[0]
        film.seek(int((data["first"]/30-1)/stream.time_base),stream=stream)
        for frame in film.decode(stream):
            i=round(frame.pts*stream.time_base*30)
            if i>=data["end_exclusive"]: break
            if i>=data["first"]: source[i]=ImageOps.mirror(frame.to_image())
    assert len(source)==count
    fonts = [ImageFont.truetype("C:/Windows/Fonts/msyh.ttc",s) for s in (15,20,24)]
    bg,ink,muted,gold = (27,30,36),(241,238,232),(181,184,190),(246,187,97)
    card = Image.new("RGB",(1056,494),bg)
    pen = ImageDraw.Draw(card)
    pen.text((22,13),"上段下砸",font=fonts[2],fill=ink)
    pen.text((22,52),"动作参考  ·  天_月《怪物猎人：世界：冰原》",font=fonts[0],fill=muted)
    pen.text((542,52),"Yu  ·  Godot 实机",font=fonts[0],fill=muted)
    stamps = [p["source_frame"]-data["first"] for p in data["poses"]]
    phase = ["起手","前引","转背","后绕","蓄势","举剑","换重心","抬膝","挥落","下压","贴近地面","触地","低姿停留","抬头","起身","低位收势"]
    def viewport(i):
        with Image.open(WORK/"right"/f"frame-{trace[i]['capture_frame']:03}.png") as im:
            return im.crop((120,190,428,411)).convert("RGB")
    with ExitStack() as stack:
        def movie(path,size,fps):
            out = stack.enter_context(av.open(str(path),"w",options={"movflags":"+faststart"}))
            st = out.add_stream("libx264",rate=fps)
            st.width,st.height=size
            st.pix_fmt="yuv420p"
            st.options={"crf":"14","preset":"medium"}
            return out,st
        def emit(pair,pic=None):
            out,st = pair
            for packet in st.encode(av.VideoFrame.from_image(pic) if pic is not None else None):
                out.mux(packet)
        comparison = movie(doc/"greatsword-high-reference-v40.mp4",card.size,30)
        game = movie(doc/"greatsword-high-runtime-v40.mp4",(616,442),60)
        for t in range(count*2):
            i = max(start,clock+t)
            state = actors[i]
            assert state["animation"]=="attack_high"
            live = viewport(i)
            emit(game,live.resize((616,442),Image.Resampling.NEAREST))
            if t%2: continue
            tick = t//2
            n = state["frame"]
            assert n==np.searchsorted(stamps,tick,side="right")-1
            canvas = card.copy()
            ref = source[data["first"]+tick].crop((65,0,735,480)).resize((506,362),Image.Resampling.LANCZOS)
            canvas.paste(ref,(18,82))
            canvas.paste(live.resize((506,362),Image.Resampling.NEAREST),(532,82))
            d = ImageDraw.Draw(canvas)
            stamp = (data["first"]+tick)/30
            d.text((22,452),f"{int(stamp)//60:02}:{stamp%60:06.3f}",font=fonts[1],fill=ink)
            d.text((542,452),f"{tick/30:.3f} s     F{n:02} / F15     {phase[n]}",font=fonts[1],fill=gold if n in (11,12) else ink)
            emit(comparison,canvas)
        emit(game)
        emit(comparison)


if __name__=="__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("action",choices=["prepare","archive","build","review"])
    cli.add_argument("directory",type=Path,nargs="?")
    cli.add_argument("--aseprite",default="D:/Steam/steamapps/common/Aseprite/Aseprite.exe")
    args = cli.parse_args()
    if args.action=="build":
        build(args.aseprite)
    elif not args.directory:
        cli.error("Specify an input or output directory")
    elif args.action=="review":
        review(args.directory)
    elif args.action=="prepare":
        prepare(args.directory)
    else:
        archive(args.directory,RECIPE,VIDEO,WORK,SIZE)
