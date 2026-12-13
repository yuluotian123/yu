"""Pose the native painted head, kit, fur and steel on articulated pixel silhouettes."""
from math import ceil, cos, floor, hypot, radians, sin, sqrt
from PIL import Image, ImageDraw


ORIGIN = 96
SIZE = (512, 384)
LAYERS = ["尾巴与披肩后摆", "远腿与后靴", "近腿与前靴", "上衣、腰带与腰包",
          "双袖与肘褶", "大剑", "狐耳、马尾与面部", "护腕与双手"]


def plus(a,b): return (a[0]+b[0],a[1]+b[1])
def minus(a,b): return (a[0]-b[0],a[1]-b[1])
def scale(a,k): return (a[0]*k,a[1]*k)
def mix(a,b,t): return plus(a,scale(minus(b,a),t))
def normal(a): return (-a[1],a[0])
def unit(a): return scale(a,1/max(.001,hypot(*a)))
def direction(deg): return (cos(radians(deg)),sin(radians(deg)))
def point(a): return (round(a[0])+ORIGIN,round(a[1]))


def polygon(draw,color,points):
    draw.polygon([point(p) for p in points], fill=color)


def stroke(draw,color,points,width=1):
    draw.line([point(p) for p in points],fill=color,width=width)


def joint(origin, wrist, lengths, sign):
    """Intersect the two limb circles, preserving the anatomical bend side."""
    v=minus(wrist,origin)
    distance=max(.01,hypot(*v)); e=unit(v)
    a,b=lengths
    reach=min(a+b-.05,max(abs(a-b)+.05,distance))
    along=(a*a-b*b+reach*reach)/(2*reach)
    off=sqrt(max(0,a*a-along*along))
    return plus(mix(origin,wrist,along/reach),scale(normal(e),sign*off))


def leg_points(hip,foot,near):
    side=direction(foot[2])
    cuff=plus(plus(foot[:2],scale(side,-8 if near else 7)),scale(normal(side),-24))
    return hip,joint(hip,cuff,(34,32),-1),cuff


def brush_segment(draw,a,b,profiles,palette):
    """Paint consecutive bands in limb coordinates. Profiles include the crease at each end."""
    v=minus(b,a); n=normal(unit(v))
    def at(t,w): return plus(plus(a,scale(v,t)),scale(n,w))
    for low,high,color in palette:
        right=[at(t,w*high) for t,w in profiles]
        left=[at(t,w*low) for t,w in reversed(profiles)]
        polygon(draw,color,right+left)
    return at


def cut(im,points):
    mask=Image.new("1",im.size)
    ImageDraw.Draw(mask).polygon(points,fill=1)
    out=Image.new("RGBA",im.size)
    out.paste(im,mask=mask)
    return out


class Plate:
    def __init__(self,im):
        bounds=im.getbbox()
        self.xy=bounds[:2]
        self.im=im.crop(bounds)

    def stamp(self,layer,anchor,dest,ax=(1,0),ay=(0,1)):
        """Inverse affine of a tightly bounded native drawing; resampling stays nearest."""
        dx=dest[0]+ORIGIN; dy=dest[1]
        ox=self.xy[0]-anchor[0]; oy=self.xy[1]-anchor[1]
        tx=dx+ox*ax[0]+oy*ay[0]; ty=dy+ox*ax[1]+oy*ay[1]
        w,h=self.im.size
        corners=[(tx+x*ax[0]+y*ay[0],ty+x*ax[1]+y*ay[1]) for x,y in ((0,0),(w,0),(w,h),(0,h))]
        left=floor(min(x for x,y in corners)); top=floor(min(y for x,y in corners))
        right=ceil(max(x for x,y in corners)); bottom=ceil(max(y for x,y in corners))
        det=ax[0]*ay[1]-ay[0]*ax[1]
        a,b,d,e=ay[1]/det,-ay[0]/det,-ax[1]/det,ax[0]/det
        warp=self.im.transform((right-left,bottom-top),Image.Transform.AFFINE,
                (a,b,a*(left-tx)+b*(top-ty),d,e,d*(left-tx)+e*(top-ty)),Image.Resampling.NEAREST)
        layer.alpha_composite(warp,(left,top))


class Painter:
    def __init__(self,work):
        def source(name): return Image.open(work/(name+".png")).convert("RGBA")
        self.head={s:Plate(source("head-"+s)) for s in ("open","half","blink","reopen")}
        self.sword=Plate(source("sword"))
        mid=source("costume"); high=source("body-high"); clean=source("body-mid")
        torso=Image.new("RGBA",mid.size)
        d=ImageDraw.Draw(torso)
        d.polygon([(148,218),(159,214),(171,218),(177,231),(170,249),(146,252),(143,237)],fill="#e5c3ae")
        d.polygon([(153,219),(162,217),(172,222),(167,242),(162,248),(151,247)],fill="#fae3cc")
        # Select the intact sides of the original drawings around their old, crossed arms.
        torso.alpha_composite(cut(high,[(143,216),(156,214),(163,219),(162,225),(153,238),(141,246),(137,245),(139,230)]))
        torso.alpha_composite(cut(clean,[(158,218),(167,214),(174,214),(181,221),(181,228),(186,238),(181,245),(171,241),(162,231),(155,225)]))
        torso.alpha_composite(cut(high,[(160,234),(167,229),(171,234),(169,251),(148,252),(149,245)]))
        # The belt, buckle, skirt edges and bag are a single painted piece.
        torso.alpha_composite(cut(mid,[(145,246),(168,246),(174,249),(182,256),(184,266),
                  (191,275),(190,279),(181,280),(174,282),(166,279),(153,280),(147,281),
                  (136,278),(132,276),(132,272),(138,264),(144,256)]))
        self.torso=Plate(torso)
        self.boots=[Plate(cut(mid,[(103,316),(129,316),(129,326),(122,347),(101,347)])),
                    Plate(cut(mid,[(187,313),(205,312),(207,325),(216,342),(215,345),(196,345),(190,328)]))]
        # Cross-sections of the original tail retain the painted cream tip and gold fur tufts.
        tail=source("tail")
        self.fur=[]
        l,t,r,b=tail.getbbox()
        for y in range(t,b):
            row=tail.crop((l,y,r,y+1)); bounds=row.getbbox()
            if not bounds: continue
            x0,x1=bounds[0],bounds[2]; center=(x0+x1-1)*.5
            # The original cel contains holes where the standing legs crossed the tail.
            # Fill only enclosed spans from the two bordering fur colors.
            last=None
            for x in range(x0,x1):
                ink=row.getpixel((x,0))
                if ink[3]:
                    if last is not None and x-last>1:
                        for xx in range(last+1,x):
                            row.putpixel((xx,0),row.getpixel((last,0)) if (xx-last)*2<x-last else ink)
                    last=x
            runs=[]; x=x0
            while x<x1:
                c=row.getpixel((x,0)); end=x+1
                while end<x1 and row.getpixel((end,0))==c: end+=1
                if c[3]: runs.append(((x-center)*.66,(end-center)*.66,c))
                x=end
            self.fur.append(((y-t)/(b-t),(y-t+1)/(b-t),runs))

    def tail(self,d,pose,local):
        a=local(-6,16); b=plus(plus(pose.belt,pose.tail),(-13,3))
        c1=plus(mix(a,b,.33),(-2,-7)); c2=plus(mix(a,b,.70),(3,-5))
        def cross(t):
            p=mix(mix(mix(a,c1,t),mix(c1,c2,t),t),mix(mix(c1,c2,t),mix(c2,b,t),t),t)
            tang=mix(mix(minus(c1,a),minus(c2,c1),t),mix(minus(c2,c1),minus(b,c2),t),t)
            return p,scale(normal(unit(tang)),-1)
        for t,u,runs in self.fur:
            p,n=cross(t); q,m=cross(u)
            for lo,hi,c in runs:
                polygon(d,c,[plus(p,scale(n,lo)),plus(q,scale(m,lo)),plus(q,scale(m,hi)),plus(p,scale(n,hi))])

    def back_cape(self,d,local,lag):
        pts=[local(-10,-35),local(-18,-34),local(-21-lag*.51,-27-lag*.22),
             local(-26-lag*.75,-15-lag*.50),local(-19-lag*.33,-14-lag*.36),local(-8,-25)]
        polygon(d,"#b67b48",pts)
        polygon(d,"#efd394",[pts[1],pts[2],pts[3],pts[4],local(-12,-25)])
        polygon(d,"#ed9e47",[pts[0],pts[1],pts[2],mix(pts[3],pts[2],.16),
                               local(-21-lag*.5,-19-lag*.3),local(-12,-24)])
        polygon(d,"#ffbc5d",[pts[0],pts[1],mix(pts[2],pts[3],.56),local(-17,-26)])

    def leg(self,layer,hip,foot,near):
        d=ImageDraw.Draw(layer); sole=foot[:2]; axis=direction(foot[2]); up=normal(axis)
        anchor=(205,343) if near else (114,346)
        hip,knee,boot_in=leg_points(hip,foot,near)
        shin=brush_segment(d,knee,boot_in,[(-.12,6.4),(.11,6.9),(.57,5.7),(1.12,4.3)],
                        [(-1,1,"#6a4a43" if near else "#543b38"),(-.9,-.32,"#755049" if near else "#684940")])
        thigh=brush_segment(d,hip,knee,[(-.08,7.8),(.18,8.2),(.56,7.9),(.89,6.2),(1.08,6.1)],
                        [(-1,1,"#745046" if near else "#65463f"),(.54,1,"#68453e" if near else "#5c3d38")])
        stroke(d,"#7c554b" if near else "#6f4b41",[thigh(.64,-5),thigh(.84,-4),shin(.07,-3)],2)
        brush_segment(d,hip,mix(hip,knee,.26),[(-.3,7.4),(.23,8.0),(1.04,7.8)],
                        [(-1,1,"#e9bead" if near else "#d4a797"),(-1,-.35,"#f8d9c5" if near else "#e8c0ad")])
        self.boots[int(near)].stamp(layer,anchor,sole,axis,up)

    def arm(self,d,shoulder,wrist,near):
        perp=normal(unit(minus(wrist,shoulder)))
        pole=(-12,18) if near else (4,16)
        bend=max(-1,min(1,(perp[0]*pole[0]+perp[1]*pole[1])/8))
        elbow=joint(shoulder,wrist,(25.5,23.5),bend)
        shade="#c59c86" if near else "#ae897b"; mid="#e9cbb6" if near else "#cfac98"
        light="#fae4d0" if near else "#e6cbb8"
        upper=brush_segment(d,shoulder,elbow,[(-.18,5.3),(.26,6.8),(.72,5.9),(1.10,5.0)],
                            [(-1,1,shade),(-.85,.64,mid),(-.72,-.13,light)])
        fore=brush_segment(d,elbow,wrist,[(-.14,4.7),(.18,5.8),(.56,5.2),(.83,4.8),(1.03,3.8)],
                           [(-1,1,shade),(-1,.62,mid),(-.92,-.12,light)])
        stroke(d,shade,[upper(.77,3),upper(.93,.2),fore(.20,1)],1)
        polygon(d,"#f8ddc1" if near else "#d7b5a1",
                [fore(.68,-4.5),fore(.77,4.9),fore(.92,4.3),fore(.86,-4.4)])
        polygon(d,"#935f4a" if near else "#805548",
                [fore(.86,-4.3),fore(.92,4.3),fore(1.04,3.8),fore(.97,-4.0)])

    def grip(self,d,center,axis,near):
        n=normal(axis)
        def p(x,y): return plus(center,plus(scale(axis,x),scale(n,y)))
        def shape(color,pts): polygon(d,color,[p(*t) for t in pts])
        shape("#966c5c",[(-4,-3),(-2,-5),(3,-5),(5,-2),(4,3),(1,5),(-3,4),(-5,1)])
        shape("#efbfa2" if near else "#d5a58f",[(-4,-2),(-2,-4),(2,-4),(4,-2),(3,2),(0,4),(-3,3)])
        shape("#ffe0bf" if near else "#f3cbb0",[(-3,-2),(-1,-4),(2,-4),(3,-3),(0,-2),(-2,1),(-3,1)])
        stroke(d,"#b88470",[p(0,2),p(3,0)])
        stroke(d,"#f9dabd" if near else "#eac3a6",[p(-1,-1),p(2,-3)],2)

    def render(self,pose,expression="open"):
        layers=[Image.new("RGBA",SIZE) for _ in LAYERS]
        lean=direction(pose.lean); up=normal(lean)
        def local(x,y): return plus(pose.belt,plus(scale(lean,x*pose.turn),scale(up,y)))
        d=ImageDraw.Draw(layers[0]); self.tail(d,pose,local); self.back_cape(d,local,pose.cape)
        self.leg(layers[1],local(-9,20),pose.back,False)
        self.leg(layers[2],local(9,20),pose.front,True)
        self.torso.stamp(layers[3],(160,254),pose.belt,scale(lean,pose.turn),up)
        angle,length,width=pose.blade
        axis=direction(angle); across=normal(axis); base=direction(-37.25)
        def column(along,side): return plus(scale(axis,length*along),scale(across,width*side))
        self.sword.stamp(layers[5],(128,214),pose.guard,column(base[0],-base[1]),column(base[1],base[0]))
        # The hands overlap in projection as the hilt turns towards the camera.
        front=plus(pose.guard,scale(axis,-6.6*length))
        back=plus(pose.guard,scale(axis,-18.7*length))
        d=ImageDraw.Draw(layers[4])
        self.arm(d,local(6,-31),back,False)
        self.arm(d,local(-8,-30),front,True)
        neck=local(0,-35)
        self.head[expression].stamp(layers[6],(160,219),(round(neck[0]),round(neck[1]+pose.gaze*.35)))
        h=ImageDraw.Draw(layers[7]); self.grip(h,back,axis,False); self.grip(h,front,axis,True)
        return layers


def composite(layers,width):
    im=Image.new("RGBA",SIZE)
    for layer in layers: im.alpha_composite(layer)
    return im if width==512 else im.crop((ORIGIN,0,ORIGIN+width,384))
