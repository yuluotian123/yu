"""Independent raster reference for the Aseprite character stability pass.

The input is the authored pose. Only an anatomical drawing guides the planted
soles, torso, facial landmarks and the short cream trim on the moving cape.
"""
from functools import lru_cache
import json
from pathlib import Path
import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parents[3]
META = ROOT / 'assets/resources/sprites/amber_fox_style_v2/greatsword_stance_attack/character-stability.json'
IDLE = ROOT / 'assets/textures/sprites/amber_fox_style_v2/greatsword_stance_idle/mid/frames'


@lru_cache
def guides(path=META):
    return json.loads(path.read_text('utf8'))['clips']


@lru_cache
def reference_face(focused):
    return np.asarray(Image.open(IDLE / ('idle_045.png' if focused else 'idle_000.png')).convert('RGBA'))

@lru_cache
def reference_guard(stance):
    return np.asarray(Image.open(IDLE.parents[1] / stance / 'frames/idle_000.png').convert('RGBA'))

SOLES = {'high':((114,347),(205,345)), 'mid':((113.5,346),(205.5,343)), 'low':((111,335),(207.5,346))}

def calf_x(source, foot, sole):
    y=int(sole)-36
    left=max(0,int(foot)-42)
    line=source[y,left:int(foot)+43].astype(int)
    r,g,b,a=line.T
    indices=np.flatnonzero((a>0)&(r<181)&(r>g+12)&(r>b+15))
    if not len(indices): return foot
    runs=np.split(indices,np.where(np.diff(indices)>1)[0]+1)
    run=max(runs,key=lambda s: len(s)-.14*abs(left+(s[0]+s[-1])*.5-foot))
    return left+(run[0]+run[-1])*.5

@lru_cache
def boot_piece(guard, index):
    art=reference_guard(guard)
    fx,fy=SOLES[guard][index]
    y,x=np.indices(art.shape[:2])
    r,g,b,a=np.moveaxis(art.astype(int),-1,0)
    mask=(a>0)&(abs(x-fx)<=42)&(y>=fy-39)&(y<=fy)&~((r>217)&(g>194)&(b>150))
    labels,_=ndimage.label(mask,np.ones((3,3),int))
    roots=labels[(abs(x-fx)<=7)&(y>=fy-3)&mask]
    out=np.zeros_like(art)
    valid=labels==np.bincount(roots).argmax()
    out[valid]=art[valid]
    return out


def smooth(t):
    t = np.clip(t, 0., 1.)
    return t*t*(3.-2.*t)


def raster(source, row, focused=False, guard='mid'):
    hx,hy,tx,ty,angle,scale,lx,ly,rx,ry,lt,lb,rt,rb,detail,ground,ax,ay,bx,by,bagx,bagy,bagwidth,wx,wy,twx,twy,wrist = row
    h,w = source.shape[:2]
    # Work in a tight padded rectangle. Coordinates stay in the fixed native canvas.
    fy,fx=np.nonzero(source[:,:,3])
    pad=55
    x0,x1=max(0,int(fx.min())-pad),min(w,int(fx.max())+pad+1)
    y0,y1=max(0,int(fy.min())-pad),min(h,int(fy.max())+pad+1)
    y,x=np.mgrid[y0:y1,x0:x1]
    side=smooth((x-lt-7.)/max(32.,rt-lt-14.))
    guard_image=reference_guard(guard)
    ankle=[]
    for (rfx,rfy),(oldx,oldy) in zip(SOLES[guard],((lx,ly),(rx,ry))):
        ankle.append(calf_x(source,oldx,oldy)-oldx-calf_x(guard_image,rfx,rfy)+rfx)
    foot_x=(lx-lt+ankle[0]*smooth((y-lb+82.)/46.))*(1-side)+(rx-rt+ankle[1]*smooth((y-rb+82.)/46.))*side
    foot_y=(ly-lb)*(1-side)+(ry-rb)*side
    # Two separate lower legs connect to their own sole. The steel beyond the
    # hands travels as one rigid piece; the planted high blade stays at its pin.
    lower=smooth((y-(ty+52.))/(np.maximum(16.,(lb*(1-side)+rb*side)-16.-(ty+52.))))
    line_x,line_y=bx-ax,by-ay
    line_length=max(1.,np.hypot(line_x,line_y))
    line_x/=line_length
    line_y/=line_length
    line_t=np.clip((x-ax)*line_x+(y-ay)*line_y,-15.,line_length+15.)
    distance=np.hypot(x-ax-line_t*line_x,y-ay-line_t*line_y)
    blade=1-smooth((distance-12.)/14.)
    leg=lower*(1-blade)
    preserve=1-ground*blade
    waist=smooth((y-ty-14.)/max(22.,twy-ty-14.))*(1-blade)+wrist*blade
    upper_x=(hx-tx)*(1-waist)+(wx-twx)*waist
    upper_y=(hy-ty)*(1-waist)+(wy-twy)*waist
    sx=x+upper_x*(1-leg)*preserve+foot_x*leg
    sy=y+upper_y*(1-leg)*preserve+foot_y*leg
    # Keep the crown at the same native scale while allowing the scarf and
    # ponytail to follow their source drawing. Occluded faces use scale 1.
    size=1.+(scale-1.)*.52
    radial=((x-tx)/42.)**2+((y-ty)/39.)**2
    core=(1-smooth((radial-.45)/.95))*detail
    sx+=(x-tx)*(size-1.)*core
    sy+=(y-ty)*(size-1.)*core
    ix=np.floor(sx+.5).astype(int); iy=np.floor(sy+.5).astype(int)
    valid=(ix>=0)&(iy>=0)&(ix<w)&(iy<h)
    pixels=source[np.clip(iy,0,h-1),np.clip(ix,0,w-1)].copy()
    pixels[~valid]=0
    r,g,b,alpha=np.moveaxis(pixels.astype(np.int16),-1,0)
    warm=(alpha>0)&(r>g+9)&(g>=b-2)
    # Recover the approved two eyes, nose, cheek and short fringe. Existing
    # hands, steel, ponytail, ear silhouettes and eyelid acting remain separate.
    ph=np.deg2rad(angle)
    u=np.cos(ph)*(x-tx)+np.sin(ph)*(y-ty)
    v=-np.sin(ph)*(x-tx)+np.cos(ph)*(y-ty)
    oval=((u-10.4)/12.)**2+((v-9.5)/10.)**2
    mix=detail*(1-smooth((oval-.58)/.44))
    face=reference_face(focused)
    ax=np.clip(np.floor(158.+u+.5).astype(int),0,face.shape[1]-1)
    ay=np.clip(np.floor((193. if focused else 197.)+v+.5).astype(int),0,face.shape[0]-1)
    color=face[ay,ax]
    # Original steel is cooler than skin. Pale cuffs can obscure the face.
    skin_or_fringe=warm&~((r>193)&(r-g<23)&(g-b<23))
    fm=mix*np.logical_and(skin_or_fringe,color[:,:,3]>0)
    pixels[:,:,:3]=np.floor(pixels[:,:,:3]*(1-fm[:,:,None])+color[:,:,:3]*fm[:,:,None]+.5).astype('uint8')
    # The scarf trim follows the actual lower edge of the moving cloth.
    golden=(alpha>0)&(r>202)&(r-g>23)&(r-g<99)&(g-b>49)
    below=np.zeros_like(golden)
    below[:-2]=golden[2:]
    trim=golden&~below&(x>tx-33)&(x<tx+12)&(y>ty+21)&(y<ty+47)
    tm=trim*detail*.64
    pixels[:,:,:3]=np.floor(pixels[:,:,:3]*(1-tm[:,:,None])+np.array([250,216,167])*tm[:,:,None]+.5).astype('uint8')
    # A single model-sheet leather pouch and brass stud remain on the same
    # flank. Its projection narrows as the torso turns; a crossing blade wins.
    px=np.floor(178.+(x-bagx)/bagwidth+.5).astype(int)
    py=np.floor(261.+y-bagy+.5).astype(int)
    bag=reference_guard('high')[np.clip(py,0,383),np.clip(px,0,319)]
    cr,cg,cb,ca=np.moveaxis(bag.astype(int),-1,0)
    oval=((px-177.6)/8.6)**2+((py-260.9)/9.5)**2
    leather=(ca>0)&(cr>cg+14)&((cr<194)|((px>=177)&(px<=182)&(py>=258)&(py<=264)))
    bm=detail*.91*(1-smooth((oval-.82)/.20))*leather*(alpha>0)*(1-blade)
    pixels[:,:,:3]=np.floor(pixels[:,:,:3]*(1-bm[:,:,None])+bag[:,:,:3]*bm[:,:,None]+.5).astype('uint8')
    # Remove residual chroma green on the outside of moving ears and hair.
    spill=(alpha>0)&(g>r+3)&(g>b+20)&((x-tx)**2+(y-ty)**2<52**2)
    if np.any(spill):
        yy,xx=np.where(spill)
        for j,i in zip(yy,xx):
            colours=[]
            for dy,dx in ((0,-1),(0,1),(-1,0),(1,0),(-1,-1),(-1,1),(1,-1),(1,1)):
                py,px=iy[j,i]+dy,ix[j,i]+dx
                if 0<=px<w and 0<=py<h:
                    cr,cg,cb,ca=map(int,source[py,px])
                    if ca and cr>cg+10 and cg>=cb-3: colours.append((cr,cg,cb))
            if colours: pixels[j,i,:3]=np.floor(np.mean(colours,axis=0)+.5).astype('uint8')
            else: pixels[j,i]=0
    # Each stance has an approved pair of boots. Reseat the ankle bands and
    # the contacting soles together, with the calf still driven by the action.
    for idx,((ref_x,ref_y),(foot,sole)) in enumerate(zip(SOLES[guard],((lt,lb),(rt,rb)))):
        near=(np.abs(x-foot)<=42)&(y>=sole-34)&(y<=sole+9)&(blade<.5)
        ry0=np.clip(np.floor(ref_y+y-sole+.5).astype(int),0,guard_image.shape[0]-1)
        rx0=np.clip(np.floor(ref_x+x-foot+.5).astype(int),0,guard_image.shape[1]-1)
        boot=boot_piece(guard,idx)[ry0,rx0]
        # Preserve pale and orange tail pixels passing behind an ankle.
        take=near&((boot[:,:,3]>0)|(alpha==0)|(r<193)|((np.abs(x-foot)<26)&(g<205)&(b<133)))
        pixels[take]=boot[take]
    result=np.zeros_like(source)
    result[y0:y1,x0:x1]=pixels
    # Small disjoint matte/cuff fragments can be exposed by planting a boot.
    labels,_=ndimage.label(result[:,:,3]>0,np.ones((3,3),int))
    sizes=np.bincount(labels.ravel())
    for index,box in enumerate(ndimage.find_objects(labels),1):
        if box[0].start>int(min(lb,rb)-64) and sizes[index]<=160:
            result[box][labels[box]==index]=0
    return result
