"""Author the overhead cut, planted catch and recovery from the character's native poses."""
from functools import lru_cache
from pathlib import Path
import json

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.interpolate import PchipInterpolator
from downstroke_legs import Leg, check_painted_leg, leg_mattes, uncover_tail


ROOT = Path(__file__).resolve().parents[3]
GROUP = Path('sprites/amber_fox_style_v2/greatsword_stance_attack')
KEY_DIR = ROOT/'assets/textures'/GROUP/'high/sources/downstroke-keys'
WORK = ROOT/'.godot/art-validation/high_downstroke'
KEYS = (0,4,7,10,12,13,14,15,40,45,51,58,63)
# Crossguard and approximate tip identify the blade's axis even when the
# sleeve passes in front of the hilt. Coordinates are on the 512 x 384 canvas.
STEEL = {0:((276,166),(241,60)),4:((256,166),(181,80)),7:((240,170),(139,135)),
         10:((233,172),(132,154)),12:((248,163),(161,96)),
         13:((308,207),(357,88)),14:((322,288),(424,315)),15:((307,293),(393,346)),
         40:((280,268),(393,262)),45:((309,226),(350,122)),51:((301,187),(315,75)),
         58:((287,169),(277,58)),63:((276,166),(241,60))}
Y,X = np.indices((384,512),dtype=np.float32)


def curve(keys):
    return PchipInterpolator([k[0] for k in keys],np.array([k[1:] for k in keys]),axis=0)


def unit(vector):
    return vector / np.linalg.norm(vector)


def shoe(image,side,offset=(0,0)):
    """The connected boot below its trouser seam, excluding the hanging tail."""
    dx,dy=offset
    lo,hi=(178,242) if side==0 else (268,327)
    join=311+dy
    area=(Y>=join)&(X>=lo+dx)&(X<=hi+dx)&(image[:,:,3]>0)
    labels,_=ndimage.label(area,np.ones((3,3)))
    at_sole=labels[(Y>=332+dy)&area]
    component=np.bincount(at_sole)[1:].argmax()+1
    mask=labels==component
    sy=int(Y[mask].max())
    foot=np.array([np.median(X[mask&(Y>=sy-3)]),sy])
    cuff=mask&(Y<=join+3)
    ankle=np.array([np.median(X[cuff]),join+1])
    return mask,foot,ankle


# Each ankle is placed in native sprite pixels. Positive pitch lifts the heel.
# The lead foot swings first. The rear foot rolls over its toe, then catches up.
STEP_POSES = {
    9:  ((0,0,0),    (0,-1,6)),
    10: ((0,0,0),    (0,-2,9)),
    11: ((0,0,0),    (2,-4,4)),
    12: ((3,-1,10),  (4,-5,-8)),
    13: ((-20,-1,18),(7,-3,-5)),
    14: ((-9,-4,7),  (0,0,0)),
}
def foot_pose(n):
    return np.array(STEP_POSES.get(n,((0,0,0),(0,0,0))),dtype=int)


def upper_body_pins(n):
    # These are baked warp landmarks of the approved torso keys, independent
    # of the feet that are now painted on separate foreground layers.
    return np.array({13:((-11,0),(12,-4)),14:((-11,-3),(11,0))}.get(n,((0,0),(0,0))))


class Paint:
    def __init__(self,image,mask):
        distance,nearest = ndimage.distance_transform_edt(~mask,return_indices=True)
        self.colors = image[nearest[0],nearest[1],:3]
        self.distance = (ndimage.distance_transform_edt(mask)-distance).astype(np.float32)

    def sample(self,x,y):
        colors = self.colors[np.clip(np.rint(y).astype(int),0,383),np.clip(np.rint(x).astype(int),0,511)]
        distance = ndimage.map_coordinates(self.distance,(y,x),order=1,mode='constant',cval=-200,prefilter=False)
        return colors,distance


class Pose:
    def __init__(self,n,guide):
        if n in (0,63):
            idle=ROOT/'assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/high/frames/idle_000.png'
            image=np.zeros((384,512,4),dtype=np.uint8)
            image[:,96:416]=np.asarray(Image.open(idle).convert('RGBA'))
        else:
            image=np.array(Image.open(KEY_DIR/f'{n:02d}.png').convert('RGBA'))
        self.rgba = image
        guard,approx = np.array(STEEL[n],dtype=float)
        self.guard = guard
        axis=unit(approx-guard)
        u=(X-guard[0])*axis[0]+(Y-guard[1])*axis[1]
        v=-(X-guard[0])*axis[1]+(Y-guard[1])*axis[0]
        solid=image[:,:,3]>0
        cap=solid&(u>60)&(abs(v)<12)
        edge=cap&(u>=u[cap].max()-.75)
        self.tip=np.array([X[edge].mean(),Y[edge].mean()])
        self.axis=unit(self.tip-guard)
        self.angle=np.degrees(np.arctan2(self.axis[1],self.axis[0]))
        self.length=np.linalg.norm(self.tip-guard)
        # The upright key is seen edge-on near the guard but has a wide
        # painted outer rim at its point. Remove that rim from the body too.
        blade=solid&(u>2)&(abs(v)<13+np.clip((u-2)*.85,0,21))
        self.blade=Paint(image,blade)
        self.head=np.array(guide[2:4])
        self.waist=np.array(guide[25:27])
        shoes=[shoe(image,side) for side in (0,1)]
        self.shoes=[s[0] for s in shoes]
        self.feet=np.array([s[1] for s in shoes])
        self.ankles=np.array([s[2] for s in shoes])
        self.legs,tail,envelope,behind=leg_mattes(n,image,self.shoes)
        clean,tail=uncover_tail(image,self.legs[0]|self.legs[1],tail,envelope)
        remaining=(clean[:,:,3]>0)&~blade
        self.body=Paint(clean,remaining)
        # The original distance field controls pigment mixing between two
        # upper-body cels. Keep it above the first altered trouser hem.
        first_hem=int(np.nonzero(self.legs[0]|self.legs[1])[0].min())
        original=Paint(image,solid&~blade)
        self.body.distance[:first_hem]=original.distance[:first_hem]
        self.body.colors[:first_hem]=original.colors[:first_hem]
        hilt=((u>=-27)&(u<=3)&(abs(v)<7))|((abs(u)<4)&(abs(v)<19))
        front=remaining&(~(behind|tail)|hilt)
        self.front=(ndimage.distance_transform_edt(front)-ndimage.distance_transform_edt(~front)).astype(np.float32)

    def pins(self,head,waist,guard,axis,feet,ankles):
        left,right=feet
        return np.array([head,head+[-17,-12],head+[12,10],waist,waist+[0,19],
                         left,ankles[0],right,ankles[1],guard,guard-12*axis,guard-24*axis])

    def draw_body(self,head,waist,guard,axis,feet,ankles):
        source=self.pins(self.head,self.waist,self.guard,self.axis,self.feet,self.ankles)
        target=self.pins(head,waist,guard,axis,feet,ankles)
        weight=np.zeros_like(X);dx=np.zeros_like(X);dy=np.zeros_like(Y)
        for src,dst in zip(source,target):
            w=((X-dst[0])**2+(Y-dst[1])**2+9)**-1.6
            weight+=w;dx+=w*(src[0]-dst[0]);dy+=w*(src[1]-dst[1])
        x,y=X+dx/weight,Y+dy/weight
        return self.body.sample(x,y),ndimage.map_coordinates(self.front,(y,x),order=1,mode='constant',cval=-200,prefilter=False)


def rgba(colors,inside):
    out=np.zeros((*inside.shape,4),dtype=np.uint8)
    out[inside,:3]=colors[inside];out[inside,3]=255
    return out


def blend(a,b,t):
    ca,da=a;cb,db=b
    w=(t*np.maximum(db+1,.1))/((1-t)*np.maximum(da+1,.1)+t*np.maximum(db+1,.1))
    return rgba(np.rint(ca*(1-w[:,:,None])+cb*w[:,:,None]),(1-t)*da+t*db>0)


@lru_cache(maxsize=1)
def drawings():
    data=json.loads((ROOT/'assets/resources'/GROUP/'character-stability.json').read_text(encoding='utf8'))
    guides=data['clips']['attack_high']
    poses={n:Pose(n,guides[n]) for n in KEYS}
    boot_sheet=np.asarray(Image.open(KEY_DIR.parent/'downstroke-boots-native.png').convert('RGBA'))
    legs=[Leg(side,poses[0].rgba,mask,boot_sheet[:,side*32:(side+1)*32])
          for side,mask in enumerate(poses[0].legs)]
    impact=poses[15]
    g=impact.guard
    angle=curve([(n,poses[n].angle) for n in (0,4,7,10)]+[(11,poses[10].angle),
                 (12,poses[12].angle),(13,-64),(14,14),(15,impact.angle),(24,impact.angle),
                 (31,27),(35,21),(40,-7),(45,-46),(51,-75),(58,-94),(63,poses[63].angle)])
    grip=curve([(n,*poses[n].guard) for n in (0,4,7,10)]+[(11,*poses[10].guard),
                (12,*poses[12].guard),(13,292,201),(14,302,279),(15,*g),(24,*g),
                (30,298,287),(35,286,277),(40,280,268),(45,296,233),(51,297,194),(58,286,169),(63,*poses[63].guard)])
    length=curve([(0,poses[0].length),(7,poses[7].length),(12,impact.length),(24,impact.length),(55,poses[63].length),(63,poses[63].length)])
    head=curve([(n,*poses[n].head) for n in (0,4,7,10,12,13,14,15)]+
               [(21,impact.head[0]+1,impact.head[1]+4),(25,impact.head[0]+1,impact.head[1]+4)]+
               [(n,*poses[n].head) for n in (40,45,51,58,63)])
    waist=curve([(n,*poses[n].waist) for n in (0,4,7,10,12,13,14,15)]+
                [(21,impact.waist[0]+1,impact.waist[1]+3),(25,impact.waist[0]+1,impact.waist[1]+3)]+
                [(n,*poses[n].waist) for n in (40,45,51,58,63)])
    # One impact painting performs the entire catch. The next drawing begins
    # to take over only after the point leaves the floor.
    source_slots=[0,4,7,10,11,12,13,14,15,25,40,45,51,58,63]
    source_keys=[0,4,7,10,10,12,13,14,15,15,40,45,51,58,63]
    result={}
    for n in range(1,63):
        k=np.searchsorted(source_slots,n,side='right')-1
        a,b=poses[source_keys[k]],poses[source_keys[k+1]]
        t=(n-source_slots[k])/(source_slots[k+1]-source_slots[k])
        t=t*t*(3-2*t)
        theta=np.deg2rad(angle(n)[0]);axis=np.array([np.cos(theta),np.sin(theta)])
        guard=grip(n)
        step=foot_pose(n)
        offsets=step[:,:2]
        pins=upper_body_pins(n)
        feet=poses[0].feet+pins
        ankles=poses[0].ankles+pins
        paint_a,front=a.draw_body(head(n),waist(n),guard,axis,feet,ankles)
        if a is b or t==0:
            body=rgba(paint_a[0],paint_a[1]>0)
        else:
            paint_b,front_b=b.draw_body(head(n),waist(n),guard,axis,feet,ankles)
            body=blend(paint_a,paint_b,t)
            front=(1-t)*front+t*front_b
        rear,lead=[leg.draw(n,offset,pitch) for leg,offset,pitch in zip(legs,offsets,step[:,2])]
        occluded=(front>0)&(body[:,:,3]>0)
        rear[occluded]=0
        lead[occluded]=0
        for side,leg in enumerate((rear,lead)):
            check_painted_leg(leg,n,side,offsets[side])
        u=((X-guard[0])*axis[0]+(Y-guard[1])*axis[1])/length(n)[0]
        v=-(X-guard[0])*axis[1]+(Y-guard[1])*axis[0]
        # Continuous leather between the pommel, both palms and crossguard.
        # The existing painted fingers sit above the narrow backing strip.
        shaft=(u*length(n)[0]>=-27)&(u*length(n)[0]<=2)&(abs(v)<=2.2)&(body[:,:,3]==0)
        body[shaft]=[119,73,56,255]
        def steel(pose):
            sx,sy=pose.axis;gx,gy=pose.guard
            return pose.blade.sample(gx+sx*u*pose.length-sy*v,gy+sy*u*pose.length+sx*v)
        painted=steel(impact)
        guard_mix=max(np.clip(1-n/9,0,1),np.clip((n-40)/19,0,1))
        if guard_mix>0:
            blade=blend(painted,steel(poses[0]),guard_mix)
        else:
            blade=rgba(painted[0],painted[1]>0)
        result[n]=(body,rear,lead,blade)
    return result


def composite(n):
    body,rear,lead,blade=drawings()[n]
    return np.where(blade[:,:,3:4]>0,blade,np.where(lead[:,:,3:4]>0,lead,np.where(rear[:,:,3:4]>0,rear,body)))


if __name__=='__main__':
    WORK.mkdir(parents=True,exist_ok=True)
    for n,(body,rear,lead,blade) in drawings().items():
        Image.fromarray(body).save(WORK/f'body-{n:02d}.png')
        Image.fromarray(rear).save(WORK/f'rear-leg-{n:02d}.png')
        Image.fromarray(lead).save(WORK/f'lead-leg-{n:02d}.png')
        Image.fromarray(blade).save(WORK/f'blade-{n:02d}.png')
    print('Prepared 62 registered in-betweens between the two exact high-guard idle endpoints.')
