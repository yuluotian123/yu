"""Build the three guards, three primary attacks and six directed guard changes."""
import argparse
import binascii
import hashlib
import json
import os
import re
import shutil
import struct
import subprocess
import time
from pathlib import Path

from PIL import Image
from fullbody_sword_forms import FORMS, ORIGIN, draw as draw_fullbody


ROOT=Path(__file__).resolve().parents[3]
HERE=Path(__file__).resolve().parent
GROUP=Path("sprites/amber_fox_style_v2")
TEX=ROOT/"assets/textures"/GROUP
META=ROOT/"assets/resources"/GROUP
WORK=ROOT/".godot/fullbody-v35"
DOC=ROOT/"docs/characters/media/protagonist"
BUILDER="scripts/tools/art/build_sword_forms.py"
KEYS="scripts/tools/art/fullbody_sword_forms.py"
NAMES={"high":"举剑下砸","mid":"转身横扫","low":"低架上挑"}


def relative(p): return p.relative_to(ROOT).as_posix()
def read(p): return json.loads(p.read_text("utf8"))
def write(p,value): p.write_text(json.dumps(value,ensure_ascii=False,indent=2)+"\n",encoding="utf8")
def group(kind): return "greatsword_stance_"+kind
def millis(n,fps): return round((n+1)*1000/fps)-round(n*1000/fps)


def publish_file(staged,path):
    for attempt in range(6):
        try:
            staged.replace(path)
            return
        except OSError:
            if attempt==5: raise
            time.sleep(.2*(attempt+1))


def publish_atlas(im,path):
    # Finish encoding before the editor's file watcher can open the destination.
    staged=WORK/(path.parent.name+"-"+path.name)
    im.save(staged,compress_level=7)
    publish_file(staged,path)


def aseprite(exe,stage):
    subprocess.run([exe,"-b","--script-param","project="+ROOT.as_posix(),"--script-param",
                    "work="+WORK.as_posix(),"--script-param","stage="+stage,
                    "--script",str(HERE/"sword_forms_aseprite.lua")],check=True)


def draw():
    draw_fullbody(ROOT,TEX,META,WORK)


def png_chunks(png):
    pos=8
    while pos<len(png):
        size=struct.unpack_from(">I",png,pos)[0]
        yield png[pos+4:pos+8],png[pos+8:pos+8+size]
        pos+=size+12


def png_chunk(f,kind,data):
    f.write(struct.pack(">I",len(data))+kind+data+struct.pack(">I",binascii.crc32(kind+data)&0xffffffff))


def pack_apng(path,files,times,loops):
    """Preserve every frame and its exact clock, including identical consecutive drawings."""
    WORK.mkdir(parents=True,exist_ok=True)
    seq=0; header=None
    staged=WORK/(path.parent.name+"-"+path.name)
    with staged.open("wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        for n,(frame,milliseconds) in enumerate(zip(files,times,strict=True)):
            parts=dict(); data=[]
            for kind,payload in png_chunks(frame.read_bytes()):
                if kind==b"IDAT": data.append(payload)
                else: parts[kind]=payload
            if header is None:
                header=parts[b"IHDR"]; w,h=struct.unpack_from(">II",header)
                png_chunk(f,b"IHDR",header);png_chunk(f,b"acTL",struct.pack(">II",len(files),loops))
            assert parts[b"IHDR"]==header and header[9]==6
            png_chunk(f,b"fcTL",struct.pack(">IIIIIHHBB",seq,w,h,0,0,*milliseconds,0,0));seq+=1
            if n:
                png_chunk(f,b"fdAT",struct.pack(">I",seq)+b"".join(data));seq+=1
            else: png_chunk(f,b"IDAT",b"".join(data))
        png_chunk(f,b"IEND",b"")
    publish_file(staged,path)


def package():
    from idle_video import ART, EDITION
    jobs=read(WORK/"jobs.json"); records=read(WORK/"drawings.json")
    idle_meta=META/group("idle"); attack_meta=META/group("attack"); switch_meta=META/group("transition")
    idle_manifest=read(idle_meta/"manifest.json"); attack_manifest=read(attack_meta/"manifest.json"); switch=read(switch_meta/"manifest.json")
    profiles={c["key"]:c for c in read(attack_meta/"production.json")["clips"]}
    sheets={}; cells=[]; endpoints={}
    for job, (name,rows) in zip(jobs,records.items(),strict=True):
        width=job["width"]; files=[ROOT/f["export"] for f in job["frames"]]
        base=files[0].parent.parent; prefix=files[0].stem[:-4]
        kind="idle" if name.startswith("idle_") else "attack" if name.startswith("attack_") else "transition"
        col=6 if kind=="attack" else 8
        if kind=="attack" and "exposure_ticks" in rows[0]: col=4
        atlas=base/(kind+"-atlas.png")
        if atlas not in sheets:
            height=32 if kind=="transition" else len(files)
            sheets[atlas]=Image.new("RGBA",(col*width,((height+col-1)//col)*384))
        for n,(f,record) in enumerate(zip(files,rows,strict=True)):
            im=Image.open(f).convert("RGBA")
            assert hashlib.sha256(im.tobytes()).hexdigest()==record.pop("rgba_sha256"),(name,n,"Aseprite composite differs")
            assert im.getchannel("A").getextrema()==(0,255) and sum(im.getchannel("A").histogram()[1:255])==0
            # Standard RGBA PNG also fixes identical compression settings across Aseprite versions.
            im.save(f,compress_level=6)
            record["sha256"]=hashlib.sha256(f.read_bytes()).hexdigest()
            slot=n+(16 if prefix=="return" else 0); x=slot%col*width; y=slot//col*384
            sheets[atlas].paste(im,(x,y)); record["atlas_region"]=[x,y,width,384]
            if n in (0,len(files)-1): endpoints[name,n]=im
        timing=([(r["exposure_ticks"],30) for r in rows] if "exposure_ticks" in rows[0] else
                [(1,24) if kind=="idle" else (r["ms"],1000) for r in job["frames"]])
        pack_apng(base/(prefix+".apng"),files,timing,0 if kind=="idle" else 1)
        with Image.open(base/(prefix+".apng")) as animation:
            assert animation.n_frames==len(files)
            for n,f in enumerate(files):
                animation.seek(n)
                assert animation.convert("RGBA").tobytes()==Image.open(f).convert("RGBA").tobytes()
        if kind=="idle":
            write(idle_meta/(base.name+"-frames.json"),rows)
            c=next(v for v in idle_manifest["clips"] if v["key"]==base.name)
            c["distinct_drawings"]=len({r["sha256"] for r in rows})
            c["source_video"]=rows[0]["source_art"]
            if Path(c["source_video"]).parent.name==EDITION:
                c["workflow"]=relative(idle_meta/EDITION/(base.name+"-workflow.json"))
            c["editable"]=job["master"]
        elif kind=="attack":
            c=next(v for v in attack_manifest["clips"] if v["name"]==name)
            c["records"]=c["records"][:len(rows)]
            for old,new in zip(c["records"],rows):
                for k in ("source_pose","video_frame","pose","belt","shot"): old.pop(k,None)
                old.update(new,source_kind="aseprite")
            for k in ("seed","prompt_id","source_video","source_parts"): c.pop(k,None)
            c["editable"]=job["master"]; c["design"]=NAMES[c["key"]]
            c["distinct_drawings"]=len({r["sha256"] for r in rows})
            c["contact_reach"]=profiles[c["key"]]["contact_reach"]
            c["phases"]=profiles[c["key"]]["phases"]
        else:
            c=next(v for v in switch["clips"] if v["name"]==name)
            c["records"]=rows;c["keys"]=[c["from"],"pass",c["to"]];c["source"]=c["editable"];c["entry_regions"]=[]
            c["distinct_drawings"]=len({r["sha256"] for r in rows})
            for phase in (1,2):
                values=[]
                for n in (1,2):
                    im=Image.open(WORK/f"{name}-entry-{phase}-{n}.png").convert("RGBA")
                    box=im.getbbox(); tile=im.crop(box)
                    # Each cel has its own native-size margin in the Godot AtlasTexture.
                    x=1+sum(part[0].width+2 for part in cells[-(len(cells)%4):]) if len(cells)%4 else 1
                    y=1+(len(cells)//4)*384
                    values.append([x,y,*tile.size,*box[:2]]);cells.append((tile,x,y))
                c["entry_regions"].append(values)
    for atlas,im in sheets.items(): publish_atlas(im,atlas)
    for s in ("mid","low"):
        standing=endpoints["idle_"+s,0].tobytes()
        for n in (0,63): assert endpoints["attack_"+s,n].crop((ORIGIN,0,ORIGIN+320,384)).tobytes()==standing
    text=(switch_meta/"breath_entries.tres").read_text("utf8")
    for c in switch["clips"]:
        for n,stance in [(0,c["from"]),(15,c["to"])]:
            assert endpoints[c["name"],n].tobytes()==endpoints["idle_"+stance,0].tobytes()
        for i,phase in enumerate(c["entry_regions"],1):
            for j,(x,y,w,h,l,t) in enumerate(phase,1):
                block=f'id="{c["name"]}_breath_{i}_{j}"'
                text,count=re.subn(r'('+re.escape(block)+r'\]\natlas = [^\n]+\n)region = [^\n]+\nmargin = [^\n]+',
                            lambda m:m.group(1)+f"region = Rect2({x}, {y}, {w}, {h})\nmargin = Rect2({l}, {t}, {320-w}, {384-h})",text)
                assert count==1
    (switch_meta/"breath_entries.tres").write_text(text,encoding="utf8")
    entries=Image.new("RGBA",(max(x+c.width for c,x,y in cells)+1,max(y+c.height for c,x,y in cells)+1))
    for tile,x,y in cells: entries.paste(tile,(x,y))
    publish_atlas(entries,TEX/group("transition")/"breath-entries.png")
    for man in (attack_manifest,switch):
        man.update(date="2026-11-29",revision=35,builder=BUILDER,motion_source=KEYS)
    for k in ("sources","motion"): idle_manifest.pop(k,None)
    if Path(idle_manifest["clips"][0]["source_video"]).parent.name==EDITION:
        idle_manifest.update(revision=37,authoring_mode="comfyui",motion_source="scripts/tools/art/idle_video.py",
        method="按角色原画绘制三种全身持剑姿势，从原画分辨率生成三段视频，再按游戏像素网格提取透明帧。",
        note="全部 216 张 PNG 已与 Godot 导入图集核对可见颜色和透明度。原视频的色彩、轮廓和脚底测量记录见 art_sources。",
        character_reference=relative(ART.parent/"maincharacter-optimized-v2.png"),
        keyposes=relative(ART/"guards.png"),
        art_sources=relative(idle_meta/"art-v37.json"),
        previews={"idle":"greatsword-stance-idle-current.gif","static":"greatsword-stances.png",
                  "runtime":"greatsword-stance-idle-runtime-v37.mp4",
                  "original_comparison":"greatsword-idle-original-v37.png"})
    attack_manifest["idle_endpoint_revision"]=idle_manifest["revision"]
    switch["idle_endpoint_revision"]=idle_manifest["revision"]
    for k in ("model","character_stability","stability_revision","keyposes"): attack_manifest.pop(k,None)
    attack_manifest.update(art_revision=35,authoring_sources=[c["editable"] for c in attack_manifest["clips"]],
        authoring_steps=[KEYS,"scripts/tools/art/sword_form_breakdowns.py","scripts/tools/art/sword_forms_aseprite.lua",BUILDER],
        reference_design=NAMES,art_sources=relative(attack_meta/"fullbody-art-v35.json"),
        alpha="Fully opaque native RGBA paint on transparent ground.",
        timing="Uniform gameplay frames. Aseprite and APNG round cumulative boundaries to milliseconds; phase ends are exclusive.",
        preview="greatsword-stance-attacks-v35.gif")
    from stance_video import describe
    describe(attack_manifest)
    from traced_downstroke import describe as describe_traced_high
    describe_traced_high(attack_manifest)
    switch.pop("portrait_frames_verified",None)
    switch.update(authoring="在三张双向换势全身原画表上选择过渡姿势，两端衔接架势待机。",
                  whole_figure_frames_verified=96,preview="greatsword-stance-transitions-v35.gif")
    switch.pop("runtime_comparison",None)
    for p,m in ((idle_meta,idle_manifest),(attack_meta,attack_manifest),(switch_meta,switch)): write(p/"manifest.json",m)
    from sword_form_previews import write_previews,update_viewer
    write_previews(TEX,DOC,attack_manifest)
    update_viewer(ROOT,WORK,records,jobs,switch)
    print(f"Aseprite round-trip: {sum(len(job['frames']) for job in jobs)} frames, {len(jobs)} editable masters.")


def route_packager(kind,argv):
    """Keep the project's existing art commands on the active recipe."""
    if "-h" in argv or "--help" in argv: return False
    args=argparse.ArgumentParser(add_help=False)
    args.add_argument("--config",type=Path)
    args.add_argument("--aseprite")
    for flag in ("prepare","assemble","build"): args.add_argument("--"+flag,action="store_true")
    opt,unknown=args.parse_known_args(argv)
    if unknown: return False
    cfg=opt.config or META/group(kind)/"manifest.json"
    if not cfg.is_file() or read(cfg).get("builder")!=BUILDER: return False
    exe=["--aseprite",opt.aseprite] if opt.aseprite else []
    if opt.build: main(["--stage","all",*exe]); return True
    if opt.prepare or opt.assemble or not (WORK/"jobs.json").is_file(): main(["--stage","draw"])
    if opt.prepare: return True
    if not opt.assemble: main(["--stage","pack"])
    return True


def main(argv=None):
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument("--stage",choices=("all","extract","draw","masters","pack","runtime"),default="all")
    default_exe=os.environ.get("ASEPRITE_BIN") or shutil.which("aseprite")
    local_install=Path("D:/Steam/steamapps/common/Aseprite/Aseprite.exe")
    if not default_exe and local_install.is_file(): default_exe=str(local_install)
    cli.add_argument("--aseprite",default=default_exe)
    args=cli.parse_args(argv); WORK.mkdir(parents=True,exist_ok=True)
    if args.stage in ("all","masters") and not args.aseprite: cli.error("supply --aseprite or put aseprite on PATH")
    if args.stage in ("all","draw","extract"): draw()
    if args.stage in ("all","masters"): aseprite(args.aseprite,"masters")
    if args.stage in ("all","pack"): package()
    if args.stage=="runtime":
        from sword_form_previews import runtime_preview
        runtime_preview(WORK,DOC)


if __name__=="__main__": main()
