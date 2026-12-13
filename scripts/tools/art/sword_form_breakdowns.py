"""Prepare guided whole-figure motion shots and ingest their generated breakdown cels."""
from pathlib import Path
import argparse
import json

import av
import numpy as np
from PIL import Image
from fullbody_sword_forms import ATTACK_KEYS, FORMS, PaintBank, register, video_figure


ROOT = Path(__file__).resolve().parents[3]
TEX = ROOT/"assets/textures/sprites/amber_fox_style_v2"
META = ROOT/"assets/resources/sprites/amber_fox_style_v2"
WORK = ROOT/".godot/fullbody-v35"
VIEW = (72, 112, 504, 368)
HOLD = {"high": {10,15}, "mid": {8,19}, "low": {16,23}}
PROMPT = ("Traditional full-body game animation in a fixed side-view camera. Bridge the exact first "
          "and last drawings with ONE small continuous motion of this amber fox swordswoman. "
          "Gradually change the pose, carry the weight through the hips and knees. Preserve her face, "
          "two hands, one solid straight two-handed greatsword, and both ordinary human ankle boots. "
          "Clearly drawn low leather heels, supporting soles and round projecting toes. Maintain the "
          "same size, outfit and green background. Planted foot stays down. No added actions, "
          "camera movement, extra swords, effects or trails.")


def intervals(stance):
    keys = ATTACK_KEYS[stance]
    shots = [(a,b) for (a,_),(b,_) in zip(keys,keys[1:]) if b-a>=3 and a not in HOLD[stance]]
    if stance=="mid":
        shots.extend([(13,16),(16,19)])
    return shots


def make_wide(cel):
    if cel.image.width == 512: return cel.image
    im = Image.new("RGBA",(512,384))
    im.paste(cel.image,(96,0))
    return im


def prepare(bank):
    directory = WORK/"comfy/input"
    directory.mkdir(parents=True,exist_ok=True)
    template = META/"greatsword_stance_transition/high-to-mid-workflow.json"
    jobs = {}
    for group,s in enumerate(FORMS):
        for t,key in ATTACK_KEYS[s]:
            image = make_wide(bank.attack(s,t,key)).crop(VIEW)
            green = Image.new("RGB",image.size,(0,255,0))
            green.paste(image,mask=image.getchannel("A"))
            green.resize((864,512),Image.Resampling.NEAREST).save(directory/f"yu35-{s}-{t}.png")
        for a,b in intervals(s):
            graph = json.loads(template.read_text("utf8"))
            def inputs(n): return graph[n]["inputs"]
            inputs("114")["image"], inputs("115")["image"] = (f"yu35-{s}-{t}.png" for t in (a,b))
            inputs("105:126")["value"] = True
            inputs("105:125")["value"] = 8
            inputs("105:15")["noise_seed"] = 202611290000+100*group+a
            inputs("105:104").update(width=864,height=512,length=22,prompt=PROMPT)
            name = f"{s}-{a:02d}-{b:02d}"
            if name in ("mid-13-16","mid-16-19"):
                inputs("105:104").update(length=39,prompt=PROMPT+" The forward boot is firmly planted. "
                    "Gradually reach further right through the entire shot, turning the blade on edge. "
                    "The rear ankle rolls and opens the stance while the front sole stays in place.")
            inputs("92")["filename_prefix"] = "yu-v35-breakdowns/"+name
            jobs[name] = graph
    (WORK/"breakdown-graphs.json").write_text(json.dumps(jobs),"utf8")


def ingest(bank, stances=FORMS):
    for s in stances:
        folder = TEX/f"greatsword_stance_attack/{s}/sources"
        atlas = Image.new("RGBA",(8*512,8*384))
        specs = {}
        keys = dict(ATTACK_KEYS[s])
        for a,b in intervals(s):
            name = f"{s}-{a:02d}-{b:02d}"
            source = sorted((WORK/"comfy/output/yu-v35-breakdowns").glob(name+"_*.mov"))[-1]
            with av.open(str(source)) as video:
                movie = list(video.decode(video=0))
            assert len(movie)==(39 if name in ("mid-13-16","mid-16-19") else 22)
            endpoints = [bank.attack(s,t,keys[t]) for t in (a,b)]
            anchors = []
            blades = []
            for cel in endpoints:
                offset = (512-cel.image.width)//2
                anchors.append(np.array([f["cuff"] for f in cel.info["boots"]]) + [offset,0])
                blades.append(np.array([cel.info["guard"],cel.info["tip"]])+[offset,0])
            for tick in range(a+1,b):
                u = (tick-a)/(b-a)
                idx = round(u*(len(movie)-1))
                if name=="low-09-16":
                    # This take opens the rear foot early. Expose its actual heel roll.
                    idx = (1,2,3,6,11,16)[tick-a-1]
                drawing = video_figure(movie[idx],source.name,idx)
                ox,oy = drawing.origin
                guess = anchors[0]*(1-u)+anchors[1]*u
                drawing.cuff_hints = ((guess-[VIEW[0],VIEW[1]])*2-[ox,oy]).tolist()
                blade = blades[0]*(1-u)+blades[1]*u
                drawing.weapon_hints = ((blade-VIEW[:2])*2-[ox,oy]).tolist()
                cel = register(drawing,.5, VIEW[0]-96+ox*.5, VIEW[1]+oy*.5,bank.palette,96)
                atlas.paste(cel.image,((tick%8)*512,(tick//8)*384))
                specs[str(tick)] = dict(cel.info,source_art=(folder/"fullbody-breakdowns-v35.png").relative_to(ROOT).as_posix(),
                                        source_drawing=tick,shot=name,video_frame=idx)
        atlas.save(folder/"fullbody-breakdowns-v35.png",compress_level=8)
        (folder/"fullbody-breakdowns-v35.json").write_text(json.dumps(specs,ensure_ascii=False,indent=2)+"\n","utf8")
        print(s,len(specs),flush=True)


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("stage",choices=("prepare","ingest"))
    args=cli.parse_args()
    (prepare if args.stage=="prepare" else ingest)(PaintBank(ROOT,TEX))
