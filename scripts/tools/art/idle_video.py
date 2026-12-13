"""Prepare the three guards from the character sheet and extract their generated video loops."""
import argparse
import json
from functools import cached_property
from pathlib import Path

import av
import numpy as np
from PIL import Image
from scipy import ndimage

from fullbody_sword_forms import Cel, Drawing, FLOOR, FORMS, PaintBank, regions, register, sheet_drawings


ROOT = Path(__file__).resolve().parents[3]
GROUP = Path("sprites/amber_fox_style_v2")
IDLE = "greatsword_stance_idle"
EDITION = "fullbody-v37"
ART = ROOT/"assets/textures"/GROUP/IDLE/"sources"/EDITION
MOVIES = ROOT/"assets/videos/characters/amber_fox_style_v2"/IDLE/EDITION
VIEW = (32,112,288,368)
ZOOM = 3
STATIC_SCALE = .25
METADATA = ROOT/"assets/resources"/GROUP/IDLE


class PaintedGuard(Drawing):
    @cached_property
    def boots(self):
        # The original design has ochre outsoles as well as ochre ankle cuffs.
        # The bottom of the brown upper alone is above the actual floor contact.
        r,g,b,solid = self.colors
        height = r.shape[0]
        y,x = np.ogrid[:height,:r.shape[1]]
        gold = solid & (r>155) & (g>94) & (r-g>20) & (g-b>28)
        soles = [part for part in regions(gold & (y>height*.93),12)
                 if part[1][1].stop-part[1][1].start>height*.046]
        soles = sorted(sorted(soles,key=lambda part:part[0],reverse=True)[:2],
                       key=lambda part:part[1][1].start)
        if len(soles)!=2:
            raise ValueError(f"{self.name} frame {self.index}: two gold outsoles required")
        result = []
        for _,(ys,xs),mask in soles:
            width = xs.stop-xs.start
            cx = xs.start+width*.35
            cuff = gold & (np.abs(x-cx)<width*.46) & (y>ys.stop-height*.20) & (y<ys.stop-height*.073)
            candidates = regions(cuff,10)
            if not candidates:
                raise ValueError(f"{self.name} frame {self.index}: ankle cuff missing")
            _,(cy,cx),_ = max(candidates,key=lambda part:part[0])
            ankle = [(cx.start+cx.stop-1)//2,(cy.start+cy.stop-1)//2]
            def contact(fraction):
                col = round((width-1)*fraction)
                band = max(1,round(width*.028))
                rows = np.nonzero(mask[:,max(0,col-band):col+band+1])[0]
                return [xs.start+col,ys.start+int(rows.max())]
            result.append(dict(cuff=ankle,heel=contact(.14),toe=contact(.84),
                               box=[xs.start,ankle[1],xs.stop,ys.stop]))
        return result


def guard_layout(previous_guards,edition=EDITION):
    sheet = ART.parent/edition/"guards.png"
    legacy = edition=="fullbody-v36"
    scale = .29 if legacy else STATIC_SCALE
    for stance,part in zip(FORMS,sheet_drawings(sheet,3,1),strict=True):
        model = Drawing if legacy else PaintedGuard
        drawing = model(sheet.relative_to(ROOT).as_posix(),part.index,part.pixels,part.origin)
        target = np.mean([f["toe"][0] for f in previous_guards[stance].info["boots"]])
        toes = np.mean([f["toe"][0] for f in drawing.boots])
        bottom = max(f["box"][3]-1 for f in drawing.boots)
        yield stance,drawing,round(target-toes*scale),round(FLOOR-bottom*scale)


def guard_drawings(previous_guards,edition=EDITION):
    scale = .29 if edition=="fullbody-v36" else STATIC_SCALE
    return {s:register(d,scale,x,y,None) for s,d,x,y in guard_layout(previous_guards,edition)}


def chroma_figure(rgb):
    r,g,b = rgb.astype(np.int16).transpose(2,0,1)
    spill = g-np.maximum(r,b)
    labels,_ = ndimage.label(spill<80,structure=np.ones((3,3),bool))
    counts = np.bincount(labels.ravel())
    counts[0] = 0
    alpha = counts[labels]>=12
    ys,xs = np.nonzero(alpha)
    x,y = xs.min(),ys.min()
    area = np.s_[y:ys.max()+1,x:xs.max()+1]
    mask = alpha[area]
    colors = rgb[area].copy()
    # Change spill only where the foreground meets the moving chroma matte.
    edge = mask & ~ndimage.binary_erosion(mask,iterations=3)
    mixed = edge & (spill[area]>5)
    if np.any(mixed):
        clean = mask & (spill[area]<=5)
        nearest = ndimage.distance_transform_edt(~clean,return_distances=False,return_indices=True)
        colors[mixed] = colors[nearest[0][mixed],nearest[1][mixed]]
    rgba = np.dstack((colors,mask.astype(np.uint8)*255))
    rgba[~mask] = 0
    return rgba,(int(x),int(y))


def native_video_cel(frame, index, source, guard,model=PaintedGuard):
    rgb = frame.to_ndarray(format="rgb24")
    assert rgb.shape==(768,768,3), (source, rgb.shape)
    rgba,origin = chroma_figure(rgb)
    drawing = model(source,index,rgba,origin)
    view = np.array(VIEW[:2])
    origin = np.array(origin)
    def from_native(points):
        return ((np.array(points)-view)*ZOOM-origin).tolist()
    if model is Drawing:
        drawing.cuff_hints = from_native([f["cuff"] for f in guard.info["boots"]])
    drawing.weapon_hints = from_native([guard.info["guard"],guard.info["tip"]])
    def position(p):
        return (origin+np.array(p))//ZOOM+view
    # Translate the entire frame on the native grid. Keep both legs and their
    # silhouettes from the video, including small changes in weight distribution.
    desired = np.array([f[k] for f in guard.info["boots"] for k in ("heel","toe")])
    measured = np.array([position(f[k]) for f in drawing.boots for k in ("heel","toe")])
    delta = np.rint(np.median(desired-measured,axis=0)).astype(int)
    if np.max(np.abs(delta))>5:
        raise ValueError(f"{source} {index}: feet drifted by {delta.tolist()} native pixels")
    def point(p):
        return (position(p)+delta).tolist()
    def box(rect):
        return point(rect[:2])+point(rect[2:])
    # Fixed pixel centres across all frames; a varying tight crop must not move
    # the sampling grid when the ponytail or the sword expands the silhouette.
    phase = (ZOOM//2-origin)%ZOOM
    pixels = rgba[phase[1]::ZOOM,phase[0]::ZOOM]
    left,top = point(phase)
    im = Image.new("RGBA",(320,384))
    im.paste(Image.fromarray(pixels),(left,top))
    feet = [{k:box(v) if k=="box" else point(v) for k,v in f.items()} for f in drawing.boots]
    return Cel(im,dict(source_art=source,source_drawing=index,video_frame=index,
                       registration_xy=delta.tolist(),boots=feet,body_box=box(drawing.body_box),
                       **{k:point(v) for k,v in drawing.weapon.items()}))


def decode_loop(path,guard):
    source = path.relative_to(ROOT).as_posix()
    frames = []
    with av.open(str(path)) as decoder:
        stream = decoder.streams.video[0]
        assert stream.average_rate==24, (path,stream.average_rate)
        model = Drawing if path.parent.name=="fullbody-v36" else PaintedGuard
        for i,frame in enumerate(decoder.decode(stream)):
            frames.append(native_video_cel(frame,i,source,guard,model))
    assert len(frames)==73, (source,len(frames))
    return frames


def prepare(recipes=METADATA/EDITION):
    tex = ROOT/"assets/textures"/GROUP
    size = ((VIEW[2]-VIEW[0])*ZOOM,(VIEW[3]-VIEW[1])*ZOOM)
    for s,drawing,x,y in guard_layout(PaintBank(ROOT,tex).guards):
        # Feed the original painted eye and hair detail into the video model.
        # Sample to native game pixels only after the video has been generated.
        paint = Image.fromarray(drawing.pixels)
        extent = (round(paint.width*STATIC_SCALE)*ZOOM,round(paint.height*STATIC_SCALE)*ZOOM)
        paint = paint.resize(extent,Image.Resampling.NEAREST)
        green = Image.new("RGB",size,(0,255,0))
        pos = ((x-VIEW[0])*ZOOM,(y-VIEW[1])*ZOOM)
        assert min(pos)>=0 and all(i+j<=k for i,j,k in zip(pos,extent,size))
        green.paste(paint,pos,paint.getchannel("A"))
        graph = json.loads((recipes/(s+"-workflow.json")).read_text("utf8"))
        input_name = graph["114"]["inputs"]["image"]
        assert graph["115"]["inputs"]["image"]==input_name
        options = graph["105:104"]["inputs"]
        assert size==(options["width"],options["height"]) and options["length"]==73
        green.save(ART/input_name)


def runtime_preview():
    captures = ROOT/".godot/stance-actions/runtime-idles"
    trace = json.loads((captures/"frames.json").read_text("utf8"))
    assert len(trace)>=181
    screenshots = {}
    for row in trace:
        actors = row["actors"]
        assert len(actors)==3 and all(a["animation"]=="idle_"+s for a,s in zip(actors,FORMS))
        assert all(a["position"]==start["position"] for a,start in zip(actors,trace[0]["actors"]))
        assert all(a["frame"]==actors[0]["frame"] for a in actors)
        screenshots.setdefault(actors[0]["frame"],captures/f"frame-{row['capture_frame']:03}.png")
    assert list(screenshots)==list(range(72)) and trace[-1]["actors"][0]["frame"]<=1
    # Crop one fixed window around all three actors; preserve the engine's pixel grid.
    bounds = []
    for path in screenshots.values():
        with Image.open(path) as screenshot:
            rgb = np.array(screenshot.convert("RGB"),dtype=np.int16)
        foreground = np.abs(rgb-rgb[0,0]).max(axis=2)>40
        y,x = np.nonzero(foreground)
        bounds.append([x.min(),y.min(),x.max()+1,y.max()+1])
    bounds = np.array(bounds)
    x0,y0 = np.maximum(0,bounds[:,:2].min(axis=0)-16)//2*2
    x1,y1 = np.minimum([rgb.shape[1],rgb.shape[0]],bounds[:,2:].max(axis=0)+17)//2*2
    manifest = json.loads((METADATA/"manifest.json").read_text("utf8"))
    out = ROOT/"docs/characters/media/protagonist"/manifest["previews"]["runtime"]
    with av.open(str(out),"w",options={"movflags":"+faststart"}) as output:
        stream = output.add_stream("libx264",rate=24)
        stream.width,stream.height = int(x1-x0),int(y1-y0)
        stream.pix_fmt = "yuv420p"
        stream.options = {"crf":"14","preset":"slow"}
        for path in screenshots.values():
            with Image.open(path) as screenshot:
                frame = av.VideoFrame.from_image(screenshot.crop((x0,y0,x1,y1)).convert("RGB"))
            for packet in stream.encode(frame): output.mux(packet)
        for packet in stream.encode(): output.mux(packet)
    with av.open(str(out)) as playback:
        track = playback.streams.video[0]
        assert track.average_rate==24 and sum(1 for _ in playback.decode(track))==72
        assert track.duration*track.time_base==3
        print(out.name,track.codec_context.width,track.codec_context.height,"72 frames, 3 seconds")


if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("stage",choices=["prepare","runtime"])
    args=parser.parse_args()
    if args.stage=="prepare": prepare()
    else: runtime_preview()
