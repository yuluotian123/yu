"""Register the painted guard poses and draw the six offline Aseprite in-betweens."""
import json
from dataclasses import dataclass
from functools import cached_property
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.interpolate import PchipInterpolator


HEIGHT, WIDTH = 384, 320
Y, X = np.indices((HEIGHT, WIDTH), dtype=np.float32)

# Coordinates on the original 320 x 384 artwork. Elbows, waist and tail follow
# different paths from the blade. The two feet have their own contact positions.
@dataclass(frozen=True)
class Marks:
    guard: tuple
    head: tuple
    elbow: tuple
    rear_elbow: tuple
    waist: tuple
    tail: tuple
    rear_foot: tuple
    front_foot: tuple


KEYS = {
    'high':       Marks((180,166),(158,199),(191,214),(174,223),(160,253),(136,326),(114,347),(205,345)),
    'mid':        Marks((128,214),(162,201),(134,236),(143,229),(160,254),(135,324),(114,346),(205,343)),
    'low':        Marks((140,226),(160,200),(139,233),(146,242),(160,253),(109,303),(111,335),(208,346)),
    'high-mid-4': Marks((154,183),(157,199),(174,223),(145,213),(159,253),(137,327),(114,347),(205,345)),
    'mid-low-6':  Marks((141,217),(161,199),(142,233),(151,238),(160,253),(111,302),(111,335),(208,346)),
    'high-low-2': Marks((187,192),(158,199),(187,222),(166,227),(160,253),(137,325),(114,347),(205,345)),
    'high-low-4': Marks((179,210),(157,199),(151,228),(172,225),(160,253),(126,326),(111,344),(205,344)),
    'high-low-6': Marks((164,220),(159,199),(147,229),(169,234),(160,253),(111,304),(111,336),(207,346)),
}

# Source positions increase on each original take. A reversal uses the same
# physical corridor with its own acceleration and settling drawings.
ROUTES = {
    'high-mid': (('high','high-mid-4','mid'), (0, .54, 1)),
    'mid-low': (('mid','mid-low-6','low'), (0, .65, 1)),
    'high-low': (('high','high-low-2','high-low-4','high-low-6','low'), (0, .245, .50, .70, 1)),
}
PACING = {
    'high-mid': (.08,.38,.77,.95), 'mid-high': (.055,.28,.68,.925),
    'mid-low':  (.09,.37,.75,.955), 'low-mid': (.062,.30,.70,.94),
    'high-low': (.145,.37,.63,.855), 'low-high': (.13,.345,.605,.835),
}
HAND_PATHS = {
    'high-mid': [(180,166),(174,174),(157,190),(139,205),(128,214)],
    'mid-low': [(128,214),(125,218),(129,223),(135,226),(140,226)],
    'high-low': [(180,166),(186,184),(175,207),(153,222),(140,226)],
}


def unit(x):
    return x / np.linalg.norm(x)


def smoothstep(x):
    x = np.clip(x, 0, 1)
    return x*x*(3-2*x)


def sdf(mask):
    return (ndimage.distance_transform_edt(mask) - ndimage.distance_transform_edt(~mask)).astype(np.float32)


def sword_geometry(rgba, guard):
    """Locate the steel itself, including the pale point missed by a colour centroid."""
    r,g,b,a = rgba.astype(np.int16).transpose(2,0,1)
    steel = (a>0) & (b>=r+5) & (b>=g+2) & (g>=r-11)
    labels,_ = ndimage.label(ndimage.binary_dilation(steel), np.ones((3,3)))
    main = labels == 1+np.argmax(np.bincount(labels.ravel())[1:])
    y,x = np.where(main & steel)
    points = np.column_stack((x,y))
    axis = np.linalg.eigh(np.cov(points.T))[1][:,-1]
    if np.dot(points.mean(0)-guard,axis)<0:
        axis = -axis
    along = (X-guard[0])*axis[0] + (Y-guard[1])*axis[1]
    across = -(X-guard[0])*axis[1] + (Y-guard[1])*axis[0]
    distant = (a>0) & (along>70) & (np.abs(across)<13)
    top = distant & (along>=along[distant].max()-1)
    tip = np.array([X[top].mean(),Y[top].mean()])
    axis = unit(tip-guard)
    # Keep skin, sleeves and golden fittings on the body/hand cel. Only the
    # blade and its bright edge move on the rigid steel cel.
    distance = ndimage.distance_transform_edt(~steel)
    steel_mask = (a>0) & (along>2) & (np.abs(across)<14) & (distance<=2.25)
    return tip, axis, steel_mask


@dataclass
class Pose:
    rgba: np.ndarray
    marks: Marks

    def __post_init__(self):
        self.guard = np.array(self.marks.guard,dtype=float)
        self.tip,self.axis,steel = sword_geometry(self.rgba,self.guard)
        self.length = np.linalg.norm(self.tip-self.guard)
        self.angle = np.arctan2(self.axis[1],self.axis[0])
        body = (self.rgba[:,:,3]>0) & ~steel
        self.body = Plate(self.rgba,body)
        self.blade = Plate(self.rgba,steel)

    def clear_portrait_and_grip(self,portrait):
        dx,dy=self.head_offset
        _,head_dist=sample(portrait,(X-dx,Y-dy))
        # Rebuild the portrait at its own angle. Painting it twice produced
        # duplicate eyes when the hilt travelled across the face.
        rx,ry=X-self.guard[0],Y-self.guard[1]
        u=rx*self.axis[0]+ry*self.axis[1]
        v=-rx*self.axis[1]+ry*self.axis[0]
        # Remove the old ears and ponytail out to their former silhouette.
        local_y=Y-dy
        left=np.interp(local_y,[162,201,212,218,222],[122,122,128,142,150])
        right=np.interp(local_y,[162,201,212,218,222],[187,187,184,178,168])
        head=(head_dist>0)|((local_y>=162)&(local_y<=222)&(X-dx>=left)&(X-dx<=right))
        fittings=((u>=-35)&(u<=8)&(abs(v)<10))|((abs(u)<6)&(abs(v)<18))
        free_blade=(u>6)&(u<=self.length+4)&(abs(v)<14)&((Y<168)|(X>192))
        self.body=Plate(self.rgba,self.body.mask & ~(head|fittings|free_blade))

    @cached_property
    def landmarks(self):
        m=self.marks
        head=np.array(m.head);waist=np.array(m.waist);tail=np.array(m.tail)
        left=np.array(m.rear_foot);right=np.array(m.front_foot)
        p=self.guard;u=self.axis;v=np.array([-u[1],u[0]])
        # Three pins along the hilt prevent the sleeve from pulling the hands
        # away from the crossguard. Extra face pins only control the portrait.
        return np.array([head,head+[-11,-18],head+[11,-16],head+[7,10],head+[-22,-3],
                         waist,waist+[-16,18],waist+[17,18],waist+[0,26],
                         left,left+[3,-19],left+[16,-42],right,right+[-5,-23],right+[-15,-43],
                         tail,tail*.63+waist*.37+[-5,0],m.elbow,m.rear_elbow,
                         p,p-11*u,p-23*u,p+9*v,p-9*v],dtype=float)


class Plate:
    def __init__(self,rgba,mask):
        self.mask=mask
        self.distance=sdf(mask)
        # Extend the nearest painted colour outside the silhouette. Rounding
        # the interpolated outline then cannot introduce a dark or clear seam.
        near=ndimage.distance_transform_edt(~mask,return_distances=False,return_indices=True)
        self.colors=rgba[near[0],near[1],:3]


class Tail:
    def __init__(self, rgba):
        mask=rgba[:,:,3]>0
        labels,_=ndimage.label(mask,np.ones((3,3)))
        mask=labels==1+np.argmax(np.bincount(labels.ravel())[1:])
        # Reconstruct the flank behind the boots. Some sheets contain thin
        # exposed slivers from an adjoining leg in the separated tail cel.
        robust=ndimage.binary_opening(mask,iterations=2)
        ys=np.where(robust)[0]
        self.top,self.bottom=int(ys.min()),int(ys.max())
        centers=[];widths=[]
        for y in range(self.top,self.bottom+1):
            xs=np.flatnonzero(robust[y])
            centers.append((xs[0]+xs[-1])*.5)
            widths.append((xs[-1]-xs[0]+1)*.5)
        self.center=ndimage.gaussian_filter1d(centers,.85)
        self.half=ndimage.gaussian_filter1d(widths,.85)
        self.plate=Plate(rgba,mask)
        self.extra=(rgba[:,:,3]>0)&~mask

    def rows(self,v):
        row=np.arange(len(self.center))
        return np.interp(v*(len(row)-1),row,self.center),np.interp(v*(len(row)-1),row,self.half)


def tail_frame(a,b,t):
    # The base leads the tip slightly. Both ends arrive exactly at each guard.
    v=(Y-((1-t)*a.top+t*b.top))/((1-t)*(a.bottom-a.top)+t*(b.bottom-b.top))
    phase=t-.065*np.sin(np.pi*t)*np.clip(v,0,1)
    top=(1-phase)*a.top+phase*b.top
    height=(1-phase)*(a.bottom-a.top)+phase*(b.bottom-b.top)
    v=(Y-top)/height
    ac,aw=a.rows(v);bc,bw=b.rows(v)
    center=ac*(1-phase)+bc*phase
    half=aw*(1-phase)+bw*phase
    local=(X-center)/np.maximum(half,.75)
    first=sample(a.plate,(ac+local*aw,a.top+v*(a.bottom-a.top)))
    second=sample(b.plate,(bc+local*bw,b.top+v*(b.bottom-b.top)))
    result=between(first,second,t)
    result[(v<-.025)|(v>1.025)]=0
    return result


def head_reference(rgba):
    mask=rgba[:,:,3]>0
    labels,_=ndimage.label(mask,np.ones((3,3)))
    return Plate(rgba,labels==1+np.argmax(np.bincount(labels.ravel())[1:]))


def head_location(reference,rgba):
    y,x=np.where(reference.mask)
    colors=reference.colors[y,x].astype(float)
    best=(float('inf'),0,0)
    for dy in range(-7,8):
        for dx in range(-8,9):
            layer=rgba[y+dy,x+dx].astype(float)
            diff=np.mean(abs(layer[:,:3]-colors),axis=1)
            diff[layer[:,3]==0]=100
            score=np.minimum(diff,55).mean()
            if score<best[0]: best=(score,dx,dy)
    return np.array(best[1:])


def outfit(pose,name,folder):
    def image(file):
        return np.array(Image.open(folder/f'{file}.png').convert('RGBA'))
    tail=image(f'{name}-idle-1')
    limbs=image(f'{name}-idle-2')
    if name=='low':
        # The original tail is partly baked into the lower guard's body cel.
        # Transfer the exposed tuft at the hip onto the moving tail.
        r,g,b,a=limbs.astype(int).transpose(2,0,1)
        hem=np.interp(Y,[244,252,263,280,302],[147,140,135,124,112])
        tuft=(Y>=245)&(Y<303)&(X<hem)&(a>0)&(r>193)&(g>132)&(g-b>28)
        tail[tuft]=limbs[tuft]
        limbs[tuft]=0
    pose.tail=Tail(tail)
    preserve=pose.tail.extra & (limbs[:,:,3]==0)
    limbs[preserve]=tail[preserve]
    pose.lower=Plate(limbs,(limbs[:,:,3]>0)&~pose.blade.mask)
    weapon=image(f'{name}-weapon')
    gloves=image(f'{name}-overlap')
    if name=='mid':
        components,_=ndimage.label(gloves[:,:,3]>0,np.ones((3,3)))
        gloves[components==1+np.argmax(np.bincount(components.ravel())[1:])]=0
    pose.weapon=Plate(weapon,weapon[:,:,3]>0)
    glove_mask=gloves[:,:,3]>0
    # The overlap cel only contains the fingertips over the wood. Recover the
    # adjoining palm pixels from the actual idle drawing before transforming it.
    r,g,b,a=pose.rgba.astype(int).transpose(2,0,1)
    skin=(a>0)&(r>172)&(g>103)&(r>g+10)&(g>=b)&(g-b<62)
    nearby=ndimage.binary_dilation(glove_mask,iterations=2)&skin
    painted=gloves.copy()
    painted[nearby]=pose.rgba[nearby]
    pose.gloves=Plate(painted,glove_mask|nearby)


def inverse_body(source,target):
    """Moving least-squares translation, local to each anatomical landmark."""
    weight=np.zeros_like(X)
    dx=np.zeros_like(X);dy=np.zeros_like(Y)
    for src,dst in zip(source,target):
        d2=(X-dst[0])**2+(Y-dst[1])**2
        w=1/(d2+4)**1.6
        weight+=w;dx+=w*(src[0]-dst[0]);dy+=w*(src[1]-dst[1])
    return X+dx/weight,Y+dy/weight


def inverse_sword(pose,guard,angle,length):
    co,si=np.cos(angle),np.sin(angle)
    rx,ry=X-guard[0],Y-guard[1]
    along=(rx*co+ry*si)*pose.length/length
    across=-rx*si+ry*co
    sx,sy=pose.axis
    return pose.guard[0]+along*sx-across*sy,pose.guard[1]+along*sy+across*sx


def sample(plate,coordinates):
    x,y=coordinates
    color=plate.colors[np.clip(np.rint(y).astype(int),0,HEIGHT-1),np.clip(np.rint(x).astype(int),0,WIDTH-1)]
    distance=ndimage.map_coordinates(plate.distance,(y,x),order=1,mode='constant',cval=-100,prefilter=False)
    return color,distance


def between(a,b,t):
    ca,da=a;cb,db=b
    out=np.zeros((HEIGHT,WIDTH,4),dtype=np.uint8)
    inside=(da*(1-t)+db*t)>0
    weight=(t*np.maximum(db+.9,.15))/((1-t)*np.maximum(da+.9,.15)+t*np.maximum(db+.9,.15))
    weight=np.clip(weight,0,1)[:,:,None]
    rgb=np.rint(ca*(1-weight)+cb*weight).astype(np.uint8)
    out[inside,:3]=rgb[inside]
    out[inside,3]=255
    return out


def over(front,back):
    return np.where(front[:,:,3:4]>0,front,back)


def thigh_underlap(lower,foot,hip,cloth,side):
    # The side-view skirt hides the top of each thigh in both guard paintings.
    # Continue the fabric just inside its hem when a bent leg changes angle.
    knee=foot+np.array([-side*16,-42])
    vx,vy=knee-hip
    f=np.clip(((X-hip[0])*vx+(Y-hip[1])*vy)/(vx*vx+vy*vy),0,1)
    cx=hip[0]+f*vx;cy=hip[1]+f*vy
    inside=(Y<=hip[1]+21)&((X-cx)**2+(Y-cy)**2<=3.7**2)&(lower[:,:,3]==0)
    fabric=cloth[292,177 if side>0 else 136,:3]
    lower[inside,:3]=fabric
    lower[inside,3]=255


def sleeve(elbow,wrist,cloth,far=False):
    """Paint a tapered bent sleeve with the native mid-guard fabric and cuff."""
    # Limit the raster work to the arm itself. The nearest point on the curved
    # centre line supplies longitudinal and transverse coordinates on the cloth.
    x0,y0=np.maximum(0,np.floor(np.minimum(elbow,wrist)-12).astype(int))
    x1,y1=np.minimum((WIDTH,HEIGHT),np.ceil(np.maximum(elbow,wrist)+13).astype(int))
    xx=X[y0:y1,x0:x1];yy=Y[y0:y1,x0:x1]
    tangent=unit(wrist-elbow);side=np.array([-tangent[1],tangent[0]])
    bend=side*(1.75 if far else -1.75)
    closest=np.full_like(xx,np.inf)
    position=np.zeros_like(xx);side_dist=np.zeros_like(xx)
    for u in np.linspace(0,1,28):
        point=elbow*(1-u)+wrist*u+bend*4*u*(1-u)
        delta=(wrist-elbow)+bend*4*(1-2*u)
        normal=unit(np.array([-delta[1],delta[0]]))
        dx=xx-point[0];dy=yy-point[1]
        d2=dx*dx+dy*dy
        resolve=d2<closest
        closest[resolve]=d2[resolve];position[resolve]=u
        side_dist[resolve]=(dx*normal[0]+dy*normal[1])[resolve]
    radius=(5.5 if far else 6.4)*(1-.29*position)+.65*np.sin(position*np.pi)
    solid=closest<=radius**2
    # The sample strip crosses the existing near forearm below the middle hilt.
    src_x=140-21*position+side_dist*.33
    src_y=235-9*position-side_dist*.78
    patch=cloth[np.rint(src_y).astype(int),np.rint(src_x).astype(int)].copy()
    colors=patch[:,:,:3].astype(int)
    neutral=(patch[:,:,3]==0)|(colors[:,:,0]<160)|(colors[:,:,2]>colors[:,:,0]+6)
    patch[neutral,:3]=[225,193,174] if far else [245,217,196]
    if far:
        patch[:,:,:3]=np.clip(patch[:,:,:3].astype(float)*[.93,.89,.88],0,255).astype(np.uint8)
    cuff=(position>.78)&(position<.97)
    patch[cuff,:3]=np.where((side_dist[cuff]>.5)[:,None],[141,88,66],[170,112,77])
    patch[:,:,3]=np.where(solid,255,0)
    out=np.zeros((HEIGHT,WIDTH,4),dtype=np.uint8)
    out[y0:y1,x0:x1]=patch
    return out


def create_frames(keys, positions, direction, pair, start, end, portrait, cloth):
    positions=np.array(positions)
    progress=PchipInterpolator([0,.2,.4,.6,.8,1],[0,*PACING[direction],1])(np.arange(16)/15)
    coords=PchipInterpolator(positions,np.stack([pose.landmarks for pose in keys]),axis=0)
    waypoints=HAND_PATHS[pair] if direction==pair else HAND_PATHS[pair][::-1]
    guards=PchipInterpolator(np.linspace(0,1,len(waypoints)),waypoints,axis=0)
    head_start=start.head_offset;head_end=end.head_offset
    result=[]
    for n,t in enumerate(progress):
        k=np.clip(np.searchsorted(positions,t,'right')-1,0,len(keys)-2)
        u=float(np.clip((t-positions[k])/(positions[k+1]-positions[k]),0,1))
        guard=guards(t)
        angle=(1-t)*start.angle+t*end.angle
        length=(1-t)*start.length+t*end.length
        pins=coords(t)
        # The hilt points rotate with the steel rather than cutting a chord.
        axis=np.array([np.cos(angle),np.sin(angle)]);normal=np.array([-axis[1],axis[0]])
        pins[-5:]=[guard,guard-11*axis,guard-23*axis,guard+9*normal,guard-9*normal]
        bodies=[]
        for pose in keys[k:k+2]:
            bodies.append(sample(pose.body,inverse_body(pose.landmarks,pins)))
        upper=between(*bodies,u)

        # The hips and legs shift once, with each boot planted on its own path.
        # All lower-body pixels come directly from the two approved idle cels.
        lower_pins=(1-t)*start.landmarks+t*end.landmarks
        lower_keys=[sample(p.lower,inverse_body(p.landmarks[5:15],lower_pins[5:15])) for p in (start,end)]
        lower=between(*lower_keys,t)
        thigh_underlap(lower,lower_pins[9],lower_pins[5]+[-12,21],cloth,-1)
        thigh_underlap(lower,lower_pins[12],lower_pins[5]+[11,21],cloth,1)
        tail=tail_frame(start.tail,end.tail,t)
        body=np.where(lower[:,:,3:4]>0,lower,tail)
        belt_y=lower_pins[5,1]
        body=np.where((Y<belt_y-5)[:,:,None],upper,body)

        # The blade is one painted object. Its hidden section behind the
        # middle-guard head must travel with the head, not rotate with the tip.
        blade_uv=[inverse_sword(p,guard,angle,length) for p in (start,end)]
        steel=between(sample(start.weapon,blade_uv[0]),sample(end.weapon,blade_uv[1]),t)
        hands=between(sample(start.gloves,blade_uv[0]),sample(end.gloves,blade_uv[1]),t)
        shift=np.rint(head_start*(1-t)+head_end*t).astype(int)
        hx,hy=158+shift[0],198+shift[1]
        rx,ry=X-hx,Y-hy
        show=np.roll(portrait.mask,(shift[1],shift[0]),axis=(0,1))
        hc=np.roll(portrait.colors,(shift[1],shift[0]),axis=(0,1))
        head=np.zeros_like(body)
        head[show,:3]=hc[show];head[show,3]=255
        # Underlap the collar and both articulated sleeves. The cropped hand
        # and head artwork intentionally contains no fabric behind these parts.
        neck=np.zeros_like(body)
        neck_mask=((X-hx-3)/12)**2+((Y-hy-24)/10)**2<1
        nx=np.clip(np.rint(162+rx).astype(int),0,WIDTH-1)
        ny=np.clip(np.rint(201+ry).astype(int),0,HEIGHT-1)
        neck[neck_mask]=cloth[ny[neck_mask],nx[neck_mask]]
        missing=neck_mask&(neck[:,:,3]==0)
        neck[missing]=[222,159,86,255]
        far=sleeve(pins[18],guard-10*axis,cloth,far=True)
        near=sleeve(pins[17],guard-23*axis,cloth)
        if pair=='high-low':
            # The original low-pose glove must vacate the space behind the
            # travelling rear wrist before the articulated sleeve is painted.
            rear_extent=min(pins[17,0],pins[18,0],guard[0]-23*axis[0])-6
            body[(X<rear_extent)&(Y>=213)&(Y<=238)]=0
        body=over(body,over(near,over(far,neck)))
        body[show]=0
        along=(X-guard[0])*axis[0]+(Y-guard[1])*axis[1]
        steel[show&(along>4)]=0
        if n==0 or n==15:
            pose=keys[0 if n==0 else -1]
            hand_mask=pose.gloves.mask&(pose.rgba[:,:,3]>0)
            body=pose.rgba.copy()
            body[hand_mask|pose.blade.mask]=0
            steel=np.where(pose.blade.mask[:,:,None],pose.rgba,0)
            hands=np.where(hand_mask[:,:,None],pose.rgba,0)
            # Restore the paint that sits in front of the lower guard's chin.
            front=show&np.any(head!=pose.rgba,axis=2)
            hands[front]=pose.rgba[front]
            body[show]=0
        else:
            # Small fringe remnants from the source cel can become visible
            # when formerly occluded shoulders and boots move apart.
            silhouette=(body[:,:,3]>0)|show|(steel[:,:,3]>0)|(hands[:,:,3]>0)
            labels,_=ndimage.label(silhouette,np.ones((3,3)))
            tiny=np.bincount(labels.ravel())[labels]<=72
            body[tiny]=0;steel[tiny]=0;hands[tiny]=0
        tip=guard+axis*length
        record={'frame':n,'key_a':int(k),'key_b':int(k+1),'fraction':round(u,5),
                'guard':np.round(guard,3).tolist(),'tip':np.round(tip,3).tolist(),'head_offset':shift.tolist()}
        result.append((body,head,steel,hands,record))
    return result


def breath_entries(start, name, portrait, keys):
    """Carry the already-visible idle rise and tail sway into the first two drawings."""
    def load(stem):
        return np.asarray(Image.open(keys/f'{name}-{stem}.png').convert('RGBA'))
    original_tail=Tail(load('idle-1'))
    v=np.clip((Y-original_tail.top)/(original_tail.bottom-original_tail.top),0,1)
    center,half=original_tail.rows(v)
    tail_weight=smoothstep(v)*smoothstep((half+8-abs(X-center))/8)
    tail_weight*=np.clip((original_tail.bottom+4-Y)/4,0,1)
    upper_weight=smoothstep((330-Y)/35)
    along=(X-start.guard[0])*start.axis[0]+(Y-start.guard[1])*start.axis[1]
    blade_weight=smoothstep(along/start.length)
    for phase in (1,2):
        idle=load(f'breath-{phase}')
        face_shift=head_location(portrait,idle)-start.head_offset
        tip_shift=sword_geometry(idle,start.guard)[0]-start.tip
        tail=Tail(load(f'tail-{phase}'))
        dx=upper_weight*(face_shift[0]+blade_weight*(tip_shift[0]-face_shift[0]))
        dy=upper_weight*(face_shift[1]+blade_weight*(tip_shift[1]-face_shift[1]))
        # The visible tuft has its own horizontal movement in the source idle.
        dx+=tail_weight*(tail.rows(v)[0]-center-face_shift[0]*upper_weight)
        head_area=(X>=117)&(X<=189)&(Y>=160)&(Y<=226)
        dx[head_area]=face_shift[0];dy[head_area]=face_shift[1]
        yield phase,dx,dy


def prepare(folder):
    folder=Path(folder)
    poses={key:Pose(np.asarray(Image.open(folder/'keys'/f'{key}.png').convert('RGBA')),marks) for key,marks in KEYS.items()}
    portrait=head_reference(np.asarray(Image.open(folder/'keys/head.png').convert('RGBA')))
    master=np.zeros((HEIGHT,WIDTH,4),dtype=np.uint8)
    master[portrait.mask,:3]=portrait.colors[portrait.mask];master[portrait.mask,3]=255
    Image.fromarray(master).save(folder/'keys/portrait-master.png')
    for name,pose in poses.items():
        pose.head_offset=head_location(portrait,pose.rgba)
        if name in ('high','mid','low'):
            outfit(pose,name,folder/'keys')
        pose.clear_portrait_and_grip(portrait)
    entries={name:list(breath_entries(poses[name],name,portrait,folder/'keys')) for name in ('high','mid','low')}
    report={}
    for pair,(names,positions) in ROUTES.items():
        a,b=pair.split('-')
        for direction,order,stops in ((pair,names,positions),(f'{b}-{a}',names[::-1],1-np.array(positions[::-1]))):
            output=folder/direction
            output.mkdir(parents=True,exist_ok=True)
            frames=create_frames([poses[key] for key in order],stops,direction,pair,
                                 poses[order[0]],poses[order[-1]],portrait,poses['mid'].rgba)
            for n,(body,head,steel,hands,_) in enumerate(frames):
                Image.fromarray(body).save(output/f'body-{n:02d}.png')
                Image.fromarray(head).save(output/f'portrait-{n:02d}.png')
                Image.fromarray(steel).save(output/f'blade-{n:02d}.png')
                Image.fromarray(hands).save(output/f'hands-{n:02d}.png')
            for phase,dx,dy in entries[order[0]]:
                for n,weight in ((1,.68),(2,.30)):
                    body,head,blade,hands,_=frames[n]
                    image=over(hands,over(blade,over(head,body)))
                    xx=np.clip(np.rint(X-weight*dx).astype(int),0,WIDTH-1)
                    yy=np.clip(np.rint(Y-weight*dy).astype(int),0,HEIGHT-1)
                    Image.fromarray(image[yy,xx]).save(output/f'entry-{phase}-{n:02d}.png')
            report[direction]={'keys':list(order),'records':[item[-1] for item in frames]}
    (folder/'drawings.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf8')
