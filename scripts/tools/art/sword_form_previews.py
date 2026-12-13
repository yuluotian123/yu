"""Compose the art-review plates from the same native PNGs as the game."""
from pathlib import Path
import json
import re
from bisect import bisect_right
from itertools import accumulate
from PIL import Image, ImageDraw, ImageFont, ImageOps


INK=(239,232,215)
MUTED=(166,175,178)
PAPER=(37,43,50)
PANEL=(43,49,56)
RULE=(70,77,81)
FORMS=("high","mid","low")
TITLES=("上段   举剑下砸","中段   转身横扫","下段   低架上挑")
EN=("HIGH   OVERHEAD SLAM","MID   HORIZONTAL SWEEP","LOW   RISING CUT")

def save_gif(path,frames,ms):
    # A shared palette avoids shimmer on the fox's eyes, cuff highlights and sword edge.
    samples=frames[::max(1,len(frames)//6)]
    strip=Image.new("RGB",(max(i.width for i in samples),sum(i.height for i in samples)))
    y=0
    for im in samples: strip.paste(im,(0,y));y+=im.height
    palette=strip.quantize(256,method=Image.Quantize.MEDIANCUT)
    q=[im.quantize(palette=palette,dither=Image.Dither.NONE) for im in frames]
    q[0].save(path,save_all=True,append_images=q[1:],duration=ms,loop=0,disposal=1,optimize=False)


def sword_keyframes(tex,doc,typeface):
    """Compare the source portrait and native cels at a fixed character scale."""
    width,cell = 1400,280
    board = Image.new("RGB",(width,752),PAPER)
    ink = ImageDraw.Draw(board)
    head_font,label_font = typeface(20),typeface(16)
    def art(stance,n):
        return Image.open(tex/"greatsword_stance_attack"/stance/"frames"/f"attack_{n:03}.png").convert("RGBA")
    def group(y,title):
        ink.text((17,y),title,font=head_font,fill=INK)
        ink.line((17,y+32,width-17,y+32),fill=RULE)
    group(7,"人物对照")
    portraits = [("主角原画",None,0,(0,0)),("上段待机","high",0,(254,207)),
                 ("上段抬膝","high",11,(257,202)),("上段触地","high",15,(321,271)),
                 ("中段转向镜头","mid",14,(253,213))]
    for i,(name,stance,n,(x,y)) in enumerate(portraits):
        left=i*cell
        if stance:
            src = art(stance,n).crop((x-51,y-42,x+30,y+24))
        else:
            original = tex/"greatsword_stance_idle/sources/maincharacter-optimized-v2.png"
            with Image.open(original) as im: src = im.crop((30,25,542,443)).convert("RGBA")
        src=src.resize((178,145),Image.Resampling.NEAREST)
        board.paste(src,(left+51,45),src)
        ink.text((left+51,190),name,font=label_font,fill=INK)
    rows = [("high",221,"上段 · 举剑下砸",[(0,"后肩架"),(6,"沉胯"),(11,"抬膝"),(14,"落脚"),(15,"触地")]),
            ("mid",487,"中段 · 第一下横扫",[(0,"平架"),(8,"引回"),(14,"剑尖朝向镜头"),(16,"向右展开"),(19,"横扫触点")])]
    for stance,top,title,keys in rows:
        group(top,title)
        for i,(n,label) in enumerate(keys):
            im=art(stance,n)
            x0,y0,x1,y1=im.getbbox()
            # All poses in both strips share scale and floor. Centre the visible
            # silhouette horizontally so the tip stays inside every tile.
            scale=.73
            tile=im.crop((x0,y0,x1,y1)).resize((round((x1-x0)*scale),round((y1-y0)*scale)),Image.Resampling.NEAREST)
            left=i*cell
            floor=top+213
            ink.line((left+9,floor,left+cell-9,floor),fill=RULE)
            board.paste(tile,(left+(cell-tile.width)//2,floor+round((y0-347)*scale)),tile)
            ink.text((left+15,floor+8),f"F{n:02d}  {label}",font=label_font,fill=INK)
    board.save(doc/"greatsword-high-mid-keyframes-v39.png")


def write_previews(tex,doc,manifest,attacks_only=False):
    fontfile=next((p for p in (Path("C:/Windows/Fonts/msyh.ttc"),
                        Path("/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc")) if p.is_file()),None)
    def typeface(size):
        return ImageFont.truetype(str(fontfile),size) if fontfile else ImageFont.load_default(size=size)
    title=typeface(19); small=typeface(13)
    if manifest.get("art_revision")==39:
        sword_keyframes(tex,doc,typeface)
    labels=TITLES if fontfile else EN
    guard_labels=(("上段 · 后肩架","中段 · 平架","下段 · 低架") if fontfile else
                  ("High shoulder guard","Middle guard","Low guard"))
    cells=414; ground=306

    def load(kind,stance,name,n):
        folder=tex/("greatsword_stance_"+kind)/stance/"frames"
        return Image.open(folder/f"{name}_{n:03}.png").convert("RGBA")
    idle=[[load("idle",s,"idle",n) for n in range(72)] for s in FORMS]
    clips=[next(c for c in manifest["clips"] if c["key"]==s) for s in FORMS]
    attacks=[[load("attack",s,"attack",n) for n in range(c["frames"])] for s,c in zip(FORMS,clips)]
    from idle_video import METADATA
    active_idle=json.loads((METADATA/'manifest.json').read_text('utf8'))
    if active_idle.get('revision')==37 and not attacks_only:
        # Centre the two lash lines at the same distance in all four ungraded crops.
        from idle_video import ART
        with Image.open(ART.parent/"maincharacter-optimized-v2.png") as original, Image.open(ART/"guards.png") as poses:
            samples=[(original,(112,45,520,520),(356.75,294.5),81.5),
                     (poses,(247,16,574,291),(420,158),43),
                     (poses,(818,21,1090,281),(996.75,158.25),42.5),
                     (poses,(1725,101,2010,378),(1903,245),43)]
            names=(("角色原画","上段","中段","下段") if fontfile else ("Original","High","Middle","Low"))
            board=Image.new("RGB",(288*4,310),(213,214,216))
            ink=ImageDraw.Draw(board)
            for i,(source,box,centre,distance) in enumerate(samples):
                # Use a separate tile so a protruding sword cannot paint over a neighbouring crop.
                tile=Image.new("RGBA",(288,272),(213,214,216,255))
                pix=source.crop(box).convert("RGBA")
                scale=48/distance
                pix=pix.resize((round(pix.width*scale),round(pix.height*scale)),Image.Resampling.NEAREST)
                pos=(round(178-(centre[0]-box[0])*scale),round(148-(centre[1]-box[1])*scale))
                tile.alpha_composite(pix,pos)
                board.paste(tile,(i*288,38))
                ink.text((i*288+13,7),names[i],font=title,fill=(67,57,56))
                if i: ink.line((i*288,8,i*288,298),fill=(185,183,184))
            board.save(doc/"greatsword-idle-original-v37.png")

    def panel(frames,names,attack=False,notes=None):
        sheet=Image.new("RGB",(cells*len(frames),ground+28),PAPER)
        d=ImageDraw.Draw(sheet)
        for i,(im,name) in enumerate(zip(frames,names)):
            x=cells*i
            d.rectangle((x+2,0,x+cells-2,ground),fill=PANEL)
            d.text((x+15,9),name,font=title,fill=INK)
            if notes: d.text((x+15,41),notes[i],font=small,fill=MUTED)
            d.line((x+12,ground+1,x+cells-12,ground+1),fill=RULE)
            shift=96 if attack else 0
            # Align the identical foot origin in each column independently of the sword bbox.
            sheet.paste(im,(x+4-shift,ground-347),im)
        return sheet

    notes=(("后肩收剑","身前平架","低身拖剑") if fontfile else ("Rear shoulder","Forward guard","Low rear guard"))
    hits=[c["holds"]["impact_frame"] for c in clips]
    ends=[list(accumulate(r["runtime_duration_ms"]/1000 for r in c["records"])) for c in clips]
    impacts=[f"F{n:02d}  /  {round(times[n-1]*1000)} ms" for n,times in zip(hits,ends)]
    resting=panel([row[0] for row in idle],guard_labels,notes=notes)
    strike=panel([row[n] for row,n in zip(attacks,hits)],labels,True,impacts)
    plate=Image.new("RGB",(resting.width,resting.height*2-11),PAPER)
    plate.paste(resting);plate.paste(strike,(0,resting.height-11))
    plate.save(doc/"greatsword-stances.png")
    idle_times=[round((n+1)*100/24)*10-round(n*100/24)*10 for n in range(72)]
    # Use the same pixel scale and floor across stances and throughout the loop.
    midpoints=[(min(im.getbbox()[0] for im in row)+max(im.getbbox()[2] for im in row))//2 for row in idle]
    def idle_plate(n,stances):
        width=452
        sheet=Image.new("RGB",(width*len(stances),510),PANEL)
        ink=ImageDraw.Draw(sheet)
        for column,i in enumerate(stances):
            left=midpoints[i]-112
            roi=(left,124,left+224,354)
            bounds=idle[i][n].getbbox()
            assert bounds[0]>=roi[0] and bounds[1]>=roi[1] and bounds[2]<=roi[2] and bounds[3]<=roi[3]
            body=idle[i][n].crop(roi).resize((448,460),Image.Resampling.NEAREST)
            x=column*width
            if column: ink.line((x,13,x,495),fill=RULE)
            ink.text((x+21,12),guard_labels[i],font=title,fill=INK)
            ink.line((x+16,490,x+width-16,490),fill=RULE)
            sheet.paste(body,(x+2,44),body)
        return sheet
    if not attacks_only:
        save_gif(doc/"greatsword-stance-idle-current.gif",[idle_plate(n,range(3)) for n in range(72)],idle_times)
        for i,s in enumerate(FORMS):
            save_gif(doc/("greatsword-idle-"+s+".gif"),[idle_plate(n,(i,)) for n in range(72)],idle_times)
    # Independent real-time clocks. The quicker low attack returns to its own guard first.
    drawings=[]
    steps = sorted({0,.25,*[.25+t for times in ends for t in times],.55+max(e[-1] for e in ends)})
    times=[]
    for start,finish in zip(steps,steps[1:]):
        delay=10*(round(finish*100)-round(start*100))
        if not delay: continue
        t=start-.25
        poses=[]
        for bank,clock,standing in zip(attacks,ends,idle):
            if t<0 or t>=clock[-1]-1e-8:
                cel=Image.new("RGBA",(512,384))
                cel.paste(standing[0],(96,0))
            else:
                cel=bank[bisect_right(clock,t+1e-8)]
            poses.append(cel)
        drawings.append(panel(poses,labels,True))
        times.append(delay)
    save_gif(doc/manifest["preview"],drawings,times)
    boots=[]
    def window(boxes):
        return (min(b[0] for b in boxes)-6,min(b[1] for b in boxes)-6,
                max(b[2] for b in boxes)+6,max(b[3] for b in boxes)+6)
    full_window=window([r["bounds"] for r in clips[0]["records"]])
    foot_window=window([boot["box"] for r in clips[0]["records"] for boot in r["boots"]])
    for n,im in enumerate(attacks[0]):
        board=Image.new("RGB",(870,299),PAPER)
        ink=ImageDraw.Draw(board)
        for x,end in ((10,277),(301,855)):
            ink.rectangle((x,45,end,282),fill=PANEL)
        ink.text((16,9),"上段下砸" if fontfile else "Overhead slam",font=title,fill=INK)
        ink.text((306,9),"双脚近景" if fontfile else "Footwork",font=title,fill=INK)
        ink.text((786,11),f"F{n:02d}",font=title,fill=MUTED)
        raw=ImageOps.contain(im.crop(full_window),(264,218),Image.Resampling.NEAREST)
        board.paste(raw,(12+(264-raw.width)//2,279-raw.height),raw)
        detail=ImageOps.contain(im.crop(foot_window),(543,216),Image.Resampling.NEAREST)
        board.paste(detail,(305+(543-detail.width)//2,279-detail.height),detail)
        boots.append(board)
    clock=[round(t*100)*10 for t in [0,*ends[0]]]
    save_gif(doc/f"greatsword-footwork-v{manifest['art_revision']}.gif",boots,[b-a for a,b in zip(clock,clock[1:])])
    if attacks_only: return
    transitions=[]
    for reverse in (False,True):
        pairs=("high-mid","mid-low","high-low")
        paths=[tuple(pair.split("-")) for pair in pairs]
        if reverse: paths=[(b,a) for a,b in paths]
        names={s:label.split(" ")[0] for s,label in zip(FORMS,labels)}
        captions=[names[a]+"  →  "+names[b] for a,b in paths]
        bank=[[load("transition",pair,"return" if reverse else "transition",n) for n in range(16)] for pair in pairs]
        for n in [0]*8+list(range(16))+[15]*10:
            transitions.append(panel([row[n] for row in bank],captions))
    save_gif(doc/"greatsword-stance-transitions-v35.gif",transitions,40)


def runtime_preview(work,doc):
    """Cut one complete take per facing from the project's instrumented combat scene."""
    frames=[]
    from high_attack_video import META
    current=json.loads((META/"greatsword_stance_attack/manifest.json").read_text("utf8"))
    art=next(c["records"] for c in current["clips"] if c["key"]=="high")
    root_scale=0.198620688 / 48
    for side,facing in (("right",1),("left",-1)):
        folder=work/side
        trace=json.loads((folder/"frames.json").read_text("utf8"))
        for actor,stance in enumerate(FORMS):
            clip=next(c for c in current["clips"] if c["key"]==stance)
            hit=clip["holds"]["impact_frame"]
            states=[line["actors"][actor] for line in trace]
            active=[s["animation"]=="attack_"+stance for s in states]
            starts=[i for i,on in enumerate(active) if on and (not i or not active[i-1])]
            assert len(starts)==2 and not active[-1]
            for start in starts:
                stop=next(i for i in range(start+1,len(active)) if not active[i])
                take=states[start:stop]
                assert take[0]["frame"]<=1 and take[-1]["frame"]>=clip["frames"]-3
                assert min(abs(s["frame"]-hit) for s in take)<=1
                assert all(s["facing"]==facing for s in take)
                assert states[stop]["animation"]=="idle_"+stance
                dx=take[-1]["position"][0]-take[0]["position"][0]
                assert abs(dx-(.19862*facing if stance=="high" else 0))<.008
                if stance=="high" and "source_clock" in clip:
                    starts_by_frame=[next(i for i,s in enumerate(take) if s["frame"]==n) for n in range(clip["frames"])]
                    reference=[r["source_frame"]-clip["source_clock"]["first"] for r in clip["records"]]
                    elapsed=round(take[0]["progress"]*clip["records"][0]["exposure_ticks"]*2)
                    assert take[0]["frame"]==0 and 0<=elapsed<=1
                    assert all(viewport+elapsed==tick*2 for viewport,tick in zip(starts_by_frame[1:],reference[1:]))
                    assert len(take)+elapsed==276
                elif stance=="high":
                    def world_sole(state,index):
                        delta=(state["position"][0]-take[0]["position"][0])*facing/root_scale
                        return art[state["frame"]]["boots"][index]["toe"][0]+delta
                    plant=[world_sole(state,1) for state in take if 14<=state["frame"]<=24]
                    assert max(plant)-min(plant)<=4, (side,"lead shoe slides after landing",plant)
                    step=[state for state in take if 11<=state["frame"]<=14]
                    for a,b in zip(step,step[1:]):
                        travel=world_sole(b,0)-world_sole(a,0)
                        # The 25 ms lunge advances at most 32 px per 60 Hz physics tick.
                        limit=32.1 if a["frame"]==b["frame"] else 24
                        assert -12<=travel<=limit, (side,"rear shoe jumps during push-off",a["frame"],b["frame"],travel)
            if actor==0:
                first=starts[0]
                end=next(i for i in range(first+1,len(active)) if not active[i])
        for i in range(first-8,min(end+12,len(trace))):
            with Image.open(folder/f"frame-{i:03}.png") as rendered:
                # The original HUD labels and the actors come from the same viewport.
                header=rendered.crop((110,20,850,62))
                action=rendered.crop((110,185,850,415))
            composed=Image.new("RGB",(740,42+action.height+23),action.getpixel((0,0))[:3])
            composed.paste(header,(0,0));composed.paste(action,(0,42))
            d=ImageDraw.Draw(composed)
            d.text((15,action.height+44),"GODOT   /   "+side.upper(),fill=MUTED,font=ImageFont.load_default(size=12))
            frames.append(composed)
    clock=[(round((n+1)*100/60)-round(n*100/60))*10 for n in range(len(frames))]
    save_gif(doc/current["preview"].replace("attacks-v","attacks-runtime-v"),frames,clock)


def update_viewer(root,work,records,jobs,switch):
    file=root/"docs/art/protagonist-anatomy-frames.html"
    html=file.read_text("utf8")
    pattern=r'(<script id="frame-data" type="application/json">)(.*?)(</script>)'
    data=json.loads(re.search(pattern,html).group(2))
    for job,(key,rows) in zip(jobs,records.items(),strict=True):
        c=data["clips"][key]
        def union(rects): return [min(r[0] for r in rects),min(r[1] for r in rects),
                                  max(r[2] for r in rects),max(r[3] for r in rects)]
        c.update(body=union([r["body_box"] for r in rows]),full=union([r["bounds"] for r in rows]),
                 boots=[r["boots"] for r in rows],flags=[])
        if key.startswith("attack_") or key.startswith("idle_"):
            s=key.split("_")[-1]; idx=FORMS.index(s)
            c["name"]=(["上段后肩架","中段平架","下段低架"] if key.startswith("idle_") else
                       ["上段举剑下砸","中段转身横扫","下段低架上挑"])[idx]
            c["note"]=(["剑收在后肩，脸和耳尖露出。","在身前平架，双手随胸肩呼吸。","腰带最低，剑尖指向身后。"]
                       if key.startswith("idle_") else ["F14 前脚踩稳，F15 剑尖触地，随后身体继续下沉。",
                       "F16–19 从缩短的投影打开剑刃，F19 横向触敌。","F20 剑尖在腰部下方，F23 挑到头部上方。"])[idx]
            if key=="attack_high" and "exposure_ticks" in rows[0]:
                c["frames"]=c["frames"][:len(rows)]
                for i,(frame,r) in enumerate(zip(c["frames"],rows)):
                    frame[1:5]=r["atlas_region"]
                    frame[8:10]=[i,r["exposure_ticks"]*1000/30]
                c["note"]="原片 01:39.000–01:43.600。16 张全身画按原片曝光，F11 触地，F12 低姿停留 1.100 秒。"
        else:
            spec=next(s for s in switch["clips"] if s["name"]==key)
            c["note"]="从起势到目标待机各有独立过剑路径。第 5–11 帧可弹反。"
            for old,reg in zip(c["entry"],spec["entry_regions"]):
                for frame,area in zip(old,reg): frame[1:7]=area
    data.pop("knees",None)
    payload=json.dumps(data,ensure_ascii=False,separators=(",",":"))
    html=re.sub(pattern,lambda match:match[1]+payload+match[3],html,count=1)
    file.write_text(html,encoding="utf8")
