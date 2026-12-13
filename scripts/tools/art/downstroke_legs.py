"""Repose the high guard's painted leggings and boots, in native sprite pixels."""
import numpy as np
from scipy import ndimage
from scipy.interpolate import PchipInterpolator


# The two trouser hems on each source cel. The foreground coat, pouch and
# hands cross these lines in different places as the upper body turns.
HEMS = {
    0: (((228,274),(247,283),(254,283)), ((259,287),(267,286),(282,278))),
    4: (((216,281),(237,286),(244,284)), ((246,286),(256,284),(268,278))),
    7: (((212,282),(232,286),(238,285)), ((244,285),(251,283),(264,278))),
   10: (((215,283),(234,286),(240,286)), ((246,285),(255,285),(266,279))),
   12: (((219,278),(236,285),(244,282)), ((250,285),(263,285),(275,279))),
   13: (((218,278),(236,286),(244,286)), ((249,284),(260,280),(267,278),(277,280))),
   14: (((223,282),(234,286),(243,293)), ((258,291),(269,278),(274,276),(284,280),(298,287))),
   15: (((225,283),(235,286),(245,292)), ((260,291),(268,285),(272,277),(277,277),(288,281),(300,288))),
   40: (((226,285),(238,290),(248,293)), ((258,292),(268,281),(274,277),(280,280),(292,287))),
   45: (((229,282),(240,285),(249,291)), ((260,287),(269,283),(276,276),(286,281))),
   51: (((226,279),(242,285),(249,286)), ((258,287),(266,284),(279,281))),
   58: (((228,275),(245,283),(251,283)), ((259,287),(267,286),(282,279))),
}

# Tail outline behind the original trousers. These are horizontal spans in
# the native key, used only where an old thigh used to hide the fur.
TAIL_ROWS = {
    0: [(281,252,266),(289,249,270),(298,239,272),(309,230,268),(320,229,254),(330,230,233)],
    4: [(284,237,253),(292,231,261),(301,226,264),(309,223,263),(319,226,255),(330,231,240),(335,231,232)],
    7: [(285,226,241),(294,220,246),(304,218,251),(312,220,256),(320,227,258),(328,242,250)],
   10: [(286,222,231),(292,215,235),(299,210,239),(306,211,242),(312,215,244),(320,227,246),(327,239,252)],
   12: [(269,226,227),(278,217,223),(286,212,231),(296,207,232),(304,211,229),(313,218,227),(323,222,225)],
   13: [(263,220,224),(269,199,224),(277,190,224),(286,188,225),(295,190,217),(302,207,211)],
   14: [(263,205,223),(272,189,226),(278,186,227),(286,195,230),(294,203,222),(298,212,215)],
   15: [(258,213,227),(265,198,229),(271,187,228),(278,195,228),(285,210,223)],
   40: [(258,210,226),(266,192,226),(273,185,227),(280,193,229),(287,210,225)],
   45: [(268,194,196),(275,195,204),(282,195,232),(289,198,237),(298,203,231),(308,210,217)],
   51: [(283,247,261),(290,243,261),(295,234,262),(300,205,262),(310,212,259),(316,220,253),(322,230,243)],
   58: [(282,251,266),(291,248,269),(300,242,273),(310,231,270),(319,227,261),(327,235,249),(331,245,247)],
}

# Hip pivots sit under the coat. Both knees track the posture of the pelvis,
# including the single compression after the blade reaches the ground.
HIP_KEYS = [
    (0, 246,266, 265,265), (1, 245.6,266.2, 264.7,265.2),
    (4, 237,269, 255,272), (7, 229,273, 249,276.5),
    (10, 230,274, 250,275), (11, 230,274, 250,275), (12, 235,271, 256,272),
    (13, 235,274, 259,277), (14, 240,277, 262,276), (15, 243,279, 264,278),
    (21, 244,282, 265,281), (25, 244,282, 265,281), (40, 244,278, 264,277),
    (45, 245,274, 265,273), (51, 244,269, 265,269), (58, 245,267, 265,266),
    (63, 246,266, 265,265),
]
_hips = PchipInterpolator([k[0] for k in HIP_KEYS], [k[1:] for k in HIP_KEYS])
REST = np.array([[(246,266),(232,298.5),(211,334)],
                 [(265,265),(282.5,298.5),(298,333)]], dtype=float)
# The rear knee bends partly toward the viewer in this three-quarter stance.
# Projection narrows the screen-space arc; the spatial link lengths are fixed.
_pole = PchipInterpolator([0,6,11,13,15,25,40,52,63],
                          [[1,1],[.36,.95],[.34,.95],[.33,.85],[.39,.72],
                           [.41,.67],[.37,.72],[.58,.88],[1,1]])


def leg_mattes(n, image, shoes):
    """Separate the source paint at the hem without cutting away the tail."""
    yy,xx = np.indices(image.shape[:2])
    r,g,b,a = image.astype(np.int16).transpose(2,0,1)
    hems = HEMS[0 if n==63 else n]
    pants = (r>86)&(r<178)&(g<113)&(b<109)&(r-g>23)&(a>0)
    rows,left,right = zip(*TAIL_ROWS[0 if n==63 else n])
    envelope = (yy>=rows[0])&(yy<=rows[-1])&(xx>=np.interp(yy,rows,left))&(xx<=np.interp(yy,rows,right))
    warm = (r>=211)&(g>=125)&(r>g+7)&(g>b+5)&(a>0)
    tail = warm&envelope
    regions = []
    behind = envelope.copy()
    for side,seam in enumerate(hems):
        hx,hy = zip(*seam)
        roof = np.interp(xx,hx,hy)
        if side==0:
            zone = (xx>185)&(xx<=np.interp(yy,[275,294,315,350],[hx[-1],hx[-1],238,231]))
        else:
            zone = (xx>=np.interp(yy,[275,294,313,350],[hx[0],hx[0],266,274]))&(
                xx<=np.interp(yy,[275,289,303,315,350],[hx[-1]+1,300,298,308,318]))
        below = zone&(yy>=roof)&(a>0)
        behind |= zone&(yy>=roof)
        core = below&pants
        edge = ndimage.binary_dilation(core,iterations=2)&below
        # Keep garment trim and the bright metal crossguard at the wrist.
        seam_edge = (yy>roof+1)|(r<181)
        erase = core|(edge&seam_edge&((r<193)|(g<113)))
        if side==0:
            erase |= edge&(yy>roof+3)&~tail
        # Remove opaque fringes and the old cuff/splice below the knee.
        erase |= below&(yy>=300)&~tail&((r<201)|(g<125))
        erase |= shoes[side]&~tail
        regions.append(erase)
    return regions,tail,envelope,behind


def uncover_tail(image, removed, tail, envelope):
    """Restore previously occluded fur only inside the old leg silhouette."""
    result = image.copy()
    result[removed] = 0
    repair = removed&envelope
    clean = tail&(image[:,:,0]>=229)&(image[:,:,1]>=137)
    nearest = ndimage.distance_transform_edt(~clean,return_distances=False,return_indices=True)
    for y in np.where(repair.any(axis=1))[0]:
        x = np.flatnonzero(repair[y])
        good = np.flatnonzero(clean[y])
        if len(good):
            for ch in range(3):
                result[y,x,ch] = np.rint(np.interp(x,good,image[y,good,ch]))
            result[y,x,3] = 255
        else:
            result[y,x] = image[nearest[0,y,x],nearest[1,y,x]]
    return result,tail|repair


def joints(n, side, offset):
    rest = REST[side]
    upper,lower = np.linalg.norm(np.diff(rest,axis=0),axis=1)
    hip = _hips(n).reshape(2,2)[side]
    ankle = rest[2]+offset
    delta = ankle-hip
    reach = np.linalg.norm(delta)
    if reach>upper+lower+1e-6 or reach<=abs(upper-lower):
        raise ValueError(f'High frame {n}, leg {side}: hip is out of reach ({reach:.2f})')
    axis = delta/reach
    along = (reach*reach+upper*upper-lower*lower)/(2*reach)
    bend = np.sqrt(max(0,upper*upper-along*along))
    knee = hip+along*axis+bend*_pole(n)[side]*np.array([axis[1],-axis[0]])
    return np.array([hip,knee,ankle])


def ribbon(j, pitch=0):
    """Cross-sections of the native paint, with rounded knee and ankle bends."""
    hip,knee,ankle = j
    thigh = (knee-hip)/np.linalg.norm(knee-hip)
    shin = (ankle-knee)/np.linalg.norm(ankle-knee)
    stations = []
    def band(p, tangent):
        normal = np.array([tangent[1],-tangent[0]])/np.linalg.norm(tangent)
        stations.append([p-18*normal,p+18*normal])
    def turn(start,mid,end,steps):
        for t in steps:
            p = (1-t)**2*start+2*t*(1-t)*mid+t*t*end
            band(p,(1-t)*(mid-start)+t*(end-mid))
    band(hip-8*thigh,thigh)
    band(hip+8*thigh,thigh)
    turn(knee-6*thigh,knee,knee+6*shin,np.linspace(0,1,9))
    foot_axis = np.array([-np.sin(np.deg2rad(pitch)), np.cos(np.deg2rad(pitch))])
    turn(ankle-10*shin,ankle-3*foot_axis,ankle,np.linspace(0,1,7))
    band(ankle+17*foot_axis,foot_axis)
    return np.array(stations)


def paint_triangle(layer, source, src, dst):
    """Inverse-map one triangle, using nearest native pixels everywhere."""
    x0,y0 = np.ceil(dst.min(axis=0)).astype(int)
    x1,y1 = np.floor(dst.max(axis=0)).astype(int)
    if x1<x0 or y1<y0:
        return
    y,x = np.mgrid[y0:y1+1,x0:x1+1]
    xy = np.stack((x-dst[0,0],y-dst[0,1]),axis=-1)
    basis = dst[1:]-dst[0]
    if abs(np.linalg.det(basis))<1e-6:
        return
    uv = xy@np.linalg.inv(basis)
    inside = (uv.min(axis=2)>=-1e-7)&(uv.sum(axis=2)<=1+1e-7)
    sx,sy = np.rint(src[0]+uv[inside]@(src[1:]-src[0])).astype(int).T
    colors = source[sy,sx]
    ink = colors[:,3]>0
    layer[y[inside][ink],x[inside][ink]] = colors[ink]


def check_painted_leg(layer, n, side, offset):
    """Check the visible trouser and boot, after jacket and hand occlusion."""
    hip,knee,ankle = joints(n,side,offset)
    samples = ((.22*hip+.78*knee,knee-hip), (knee,ankle-hip),
               ((knee+ankle)/2,ankle-knee), (.16*knee+.84*ankle,ankle-knee))
    for center,axis in samples:
        normal = np.array([axis[1],-axis[0]])/np.linalg.norm(axis)
        points = np.rint(center+np.arange(-14,15)[:,None]*normal).astype(int)
        ink = layer[points[:,1],points[:,0],3]>0
        if not ink[12:17].any() or not 7<=ink.sum()<=18:
            raise ValueError(f'High frame {n}, leg {side}: missing or distorted contour at {center.round(1)}')


class BootTurn:
    """Register the generated side view to the guard, then turn about the same footprint."""
    def __init__(self, side, guard, view):
        self.guard = guard
        self.turned = guard.copy()
        self.top = (312,310)[side]
        sole = int(np.where(guard[:,:,3])[0].max())
        new_rows, _ = np.nonzero(view[:,:,3])
        new_top, new_bottom = int(new_rows.min()), int(new_rows.max())
        top = sole - new_bottom + new_top
        old_contact = np.median(np.nonzero(guard[sole-3:sole+1,:,3])[1])
        new_contact = np.median(np.nonzero(view[new_bottom-3:new_bottom+1,:,3])[1])
        left = int(np.rint(old_contact-new_contact))
        self.turned[self.top:] = 0

        # Continue the actual trouser colour into the opening between the two cuff flaps.
        sample_y = self.top-3
        trouser = np.flatnonzero(guard[sample_y,:,3])
        _,knee,ankle = REST[side]
        slope = (ankle[0]-knee[0])/(ankle[1]-knee[1])
        for y in range(self.top,top+6):
            x = trouser+int(np.rint((y-sample_y)*slope))
            self.turned[y,x] = guard[sample_y,trouser]
        cuff = np.flatnonzero(view[new_top+2,:,3])
        cuff_shift = np.median(trouser)+(top-sample_y)*slope-left-np.median(cuff)
        for row in range(new_top,new_bottom+1):
            y = sole+row-new_bottom
            follow_shin = np.clip((ankle[1]-y)/(ankle[1]-top),0,1)
            x = np.flatnonzero(view[row,:,3])
            self.turned[y,left+x+int(np.rint(follow_shin*cuff_shift))] = view[row,x]
        self.rows = []
        for y in range(self.top,sole+1):
            old = np.flatnonzero(guard[y,:,3])
            new = np.flatnonzero(self.turned[y,:,3])
            assert old.size and new.size, (side,y,'disconnected boot')
            self.rows.append((y,old[[0,-1]],new[[0,-1]]))

    def at(self, turn):
        if turn <= 0:
            return self.guard
        if turn >= 1:
            return self.turned
        paint = self.guard.copy()
        paint[self.top:] = 0
        for y,old,new in self.rows:
            first,last = np.rint(old+(new-old)*turn).astype(int)
            x = np.arange(first,last+1)
            t = (x-first)/max(1,last-first)
            a = self.guard[y,np.rint(old[0]+t*(old[1]-old[0])).astype(int)]
            b = self.turned[y,np.rint(new[0]+t*(new[1]-new[0])).astype(int)]
            ink = a[:,3]>0 if turn<.5 else b[:,3]>0
            both = (a[:,3]>0)&(b[:,3]>0)
            color = np.where((a[:,3]>0)[:,None],a,b).copy()
            color[both] = np.rint((1-turn)*a[both]+turn*b[both]).astype(np.uint8)
            paint[y,x[ink]] = color[ink]
        return paint


class Leg:
    def __init__(self, side, image, mask, boot_view):
        self.side = side
        self.rest = REST[side]
        self.bands = ribbon(self.rest)
        yy,xx = np.indices(mask.shape)
        hip,knee,_ = self.rest
        axis = (knee-hip)/np.linalg.norm(knee-hip)
        along = (xx-hip[0])*axis[0]+(yy-hip[1])*axis[1]
        across = (xx-hip[0])*axis[1]-(yy-hip[1])*axis[0]
        # Extend the hidden fabric under the skirt using clean interior paint.
        # Keeping the coloured skirt fringe in the leg would print that edge
        # a second time along the thigh after a change of direction.
        upper = (along>=-4)&(np.abs(across)<7.5-.05*along)
        old = mask&(yy>=287)
        # The tail brushes the inside of the leading leg in the guard.
        # Follow the contiguous trouser silhouette across each scanline.
        for y in range(287,316):
            ends = np.flatnonzero(np.diff(np.r_[False,old[y],False].astype(int))).reshape(-1,2)
            lo,hi = max(ends,key=lambda span: span[1]-span[0])
            old[y,:lo] = False
            old[y,hi:] = False
        self.paint = np.where((old|(upper&(yy<287)))[:,:,None],image,0)
        r,g,b = image[:,:,:3].astype(np.int16).transpose(2,0,1)
        fabric = mask&(yy>=286)&(yy<=315)&(r>111)&(r<159)&(g<99)&(g>b+1)&(r-g>35)
        closest = ndimage.distance_transform_edt(~fabric,return_distances=False,return_indices=True)
        patch = (upper&(yy<287))|(old&(yy<314)&~fabric)
        self.paint[patch] = image[closest[0][patch],closest[1][patch]]
        self.sole_row = int(self.rest[2,1])
        self.boot = BootTurn(side,self.paint,boot_view)

    def draw(self, n, offset, pitch):
        pose = joints(n,self.side,offset)
        bands = ribbon(pose,pitch)
        lift_start, facing_forward = ((9,14),(7,13))[self.side]
        turn = np.clip(min((n-lift_start)/(facing_forward-lift_start),(62-n)/15),0,1)
        paint = self.boot.at(turn*turn*(3-2*turn))
        layer = np.zeros_like(self.paint)
        for i in range(len(bands)-1):
            a = self.bands[i:i+2].reshape(4,2)
            b = bands[i:i+2].reshape(4,2)
            for corners in ([0,1,2],[1,3,2]):
                paint_triangle(layer,paint,a[corners],b[corners])
        # A single facet in the cloth describes the kneecap and the fold
        # underneath it. Both follow the bend and disappear in the tall guard.
        hip,knee,ankle = pose
        thigh = (knee-hip)/np.linalg.norm(knee-hip)
        shin = (ankle-knee)/np.linalg.norm(ankle-knee)
        flex = np.clip((1-np.dot(thigh,shin)-.018)/.34,0,1)
        py,px = np.nonzero((layer[:,:,3]>0)&(layer[:,:,0]<174))
        along = (px-knee[0])*shin[0]+(py-knee[1])*shin[1]
        across = (px-knee[0])*shin[1]-(py-knee[1])*shin[0]
        lit = (along>-6)&(along<1.5)&(across>-.4*along)&(across<5.5)
        fold = (along>1)&(along<6)&(across<.6*(along-2))&(across>-5)
        tint = ((lit[:,None]*[13,7,5]-fold[:,None]*[9,6,4])*flex)
        layer[py,px,:3] = np.rint(layer[py,px,:3]+tint).clip(0,255).astype(np.uint8)
        # Rotation of a wide cross-section can overhang the hinge by a pixel.
        # The whole toe box/heel below the hinge stays rigid through the step.
        if pitch == 0:
            dx,dy = offset
            layer[self.sole_row+dy:] = np.roll(paint,(dy,dx),axis=(0,1))[self.sole_row+dy:]
        return layer
