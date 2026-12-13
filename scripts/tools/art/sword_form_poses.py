"""Screen-space keys for the fox swordswoman. Positions use the 320 x 384 guard canvas."""
from dataclasses import dataclass, replace, fields
from math import cos, pi, sin


@dataclass(frozen=True)
class Pose:
    belt: tuple
    lean: float
    turn: float
    guard: tuple
    blade: tuple          # screen degrees, projected length, visible blade face
    back: tuple           # sole centre x/y and toe rotation
    front: tuple
    tail: tuple           # tip relative to the belt
    cape: float = 0.0
    gaze: float = 0.0


REST = {
    "high": Pose((157, 254), -7, .94, (126, 192), (-137, .97, .92),
                 (122, 346, 0), (198, 346, 0), (-46, 49), -3),
    "mid": Pose((157, 262), 4, 1.02, (189, 231), (-10, .95, .78),
                (111, 346, 0), (194, 346, 0), (-47, 39)),
    "low": Pose((157, 277), 14, .91, (125, 259), (154, .94, .95),
                (115, 345, -6), (205, 346, 0), (-58, 13), 3),
}

# The game advances the high attack's root by 48 pixels during F12–13.
# The front leg reaches before landing and the trailing heel comes off the floor.
# Poses here are relative to that gameplay root.
def keys(stance, rows):
    rest = REST[stance]
    return [(0, rest), *[(n, replace(rest, **changes)) for n, changes in rows], (63, rest)]


ATTACKS = {
    "high": keys("high", [
        (6, dict(belt=(152,259),lean=-13,guard=(122,192),blade=(-152,.91,.83),
                 front=(195,344,-6),tail=(-36,54),cape=1)),
        (11, dict(belt=(154,259),lean=-14,guard=(133,180),blade=(-158,.92,.83),
                  front=(206,338,-12),tail=(-30,55),cape=4)),
        (12, dict(belt=(157,258),lean=-8,guard=(157,182),blade=(-131,.95,.91),
                  front=(208,334,-12),back=(120,345,-7),tail=(-34,55),cape=6)),
        (13, dict(belt=(161,262),lean=8,guard=(177,196),blade=(-76,1,.97),
                  front=(204,337,-6),back=(113,341,-18),tail=(-48,48),cape=9)),
        (14, dict(belt=(166,267),lean=18,guard=(194,224),blade=(-16,1,.91),
                  front=(205,346,0),back=(119,341,-14),tail=(-61,34),cape=12)),
        (15, dict(belt=(169,273),lean=22,guard=(198,259),blade=(47,1,.93),
                  front=(205,346,0),back=(121,344,-9),tail=(-63,24),cape=14,gaze=3)),
        (19, dict(belt=(171,277),lean=25,guard=(198,259),blade=(47,1,.93),
                  front=(205,346,0),back=(121,345,-5),tail=(-67,5),cape=17,gaze=4)),
        (24, dict(belt=(169,275),lean=19,guard=(198,259),blade=(47,1,.93),
                  front=(205,346,0),back=(121,346,0),tail=(-67,21),cape=9,gaze=2)),
        (32, dict(belt=(163,268),lean=13,guard=(181,251),blade=(39,1,.91),
                  front=(205,346,0),back=(121,346,0),tail=(-58,38),cape=4)),
        (43, dict(belt=(157,264),lean=0,guard=(168,223),blade=(-30,.89,.84),
                  front=(202,342,-7),tail=(-44,47),cape=-1)),
        (54, dict(belt=(155,255),lean=-8,guard=(130,194),blade=(-119,.97,.90),
                  tail=(-41,54),cape=-4)),
    ]),
    "mid": keys("mid", [
        (5, dict(belt=(153,264),lean=-3,turn=.89,guard=(170,235),blade=(-28,.77,.71),
                 tail=(-41,43),cape=-2)),
        (9, dict(belt=(150,267),lean=-10,turn=.77,guard=(140,234),blade=(-154,.61,.66),
                 front=(197,344,-4),tail=(-34,48),cape=-4)),
        (11, dict(belt=(151,267),lean=-9,turn=.76,guard=(138,234),blade=(-170,.80,.59),
                  front=(198,343,-5),tail=(-32,50),cape=-4)),
        (14, dict(belt=(158,267),lean=2,turn=.92,guard=(158,236),blade=(-176,.66,.54),
                  front=(200,345,-2),tail=(-41,48),cape=2)),
        (16, dict(belt=(164,266),lean=10,turn=1.02,guard=(181,239),blade=(-137,.34,.65),
                  front=(200,346,0),back=(112,345,-4),tail=(-51,40),cape=7)),
        (17, dict(belt=(166,266),lean=14,turn=1.02,guard=(190,242),blade=(-73,.29,.49),
                  front=(200,346,0),back=(112,345,-6),tail=(-54,38),cape=8)),
        (19, dict(belt=(169,267),lean=18,turn=.94,guard=(209,245),blade=(-2,.99,.34),
                  front=(200,346,0),back=(114,344,-10),tail=(-61,30),cape=12)),
        (24, dict(belt=(172,269),lean=21,turn=.81,guard=(211,249),blade=(14,1,.65),
                  front=(200,346,0),back=(114,344,-11),tail=(-65,10),cape=16,gaze=2)),
        (31, dict(belt=(168,270),lean=14,turn=.85,guard=(197,254),blade=(25,.91,.80),
                  front=(200,346,0),back=(112,345,-6),tail=(-65,26),cape=9)),
        (44, dict(belt=(158,267),lean=2,turn=.96,guard=(171,246),blade=(9,.79,.71),
                  front=(196,344,-4),tail=(-53,42),cape=-2)),
        (55, dict(belt=(156,262),lean=2,guard=(184,232),blade=(-13,.93,.75),
                  tail=(-44,43),cape=-2)),
    ]),
    "low": keys("low", [
        (8, dict(belt=(151,280),lean=9,turn=.83,guard=(122,267),blade=(163,.93,.90),
                 front=(204,344,-5),tail=(-48,24),cape=-2)),
        (16, dict(belt=(148,285),lean=13,turn=.79,guard=(123,274),blade=(170,.90,.89),
                  front=(209,341,-8),tail=(-40,28),cape=-4)),
        (19, dict(belt=(150,285),lean=16,turn=.82,guard=(133,279),blade=(153,.87,.88),
                  front=(212,343,-5),tail=(-47,24),cape=3)),
        (20, dict(belt=(155,283),lean=20,turn=.87,guard=(149,271),blade=(121,.65,.88),
                  front=(212,346,0),tail=(-54,19),cape=6)),
        (21, dict(belt=(159,278),lean=20,turn=.92,guard=(171,258),blade=(83,.71,.89),
                  front=(212,346,0),back=(115,344,-11),tail=(-60,13),cape=8)),
        (22, dict(belt=(165,270),lean=16,turn=.98,guard=(187,244),blade=(28,.91,.94),
                  front=(212,346,0),back=(116,341,-16),tail=(-65,14),cape=11)),
        (23, dict(belt=(168,261),lean=11,turn=1.00,guard=(195,223),blade=(-46,1,.98),
                  front=(212,346,0),back=(123,338,-19),tail=(-66,25),cape=13,gaze=-2)),
        (28, dict(belt=(168,255),lean=4,turn=.91,guard=(182,199),blade=(-71,.98,.95),
                  front=(208,346,0),back=(122,336,-19),tail=(-67,39),cape=9,gaze=-3)),
        (34, dict(belt=(166,260),lean=1,turn=.88,guard=(165,214),blade=(-98,.88,.88),
                  front=(208,346,0),back=(120,340,-15),tail=(-57,53),cape=-1)),
        (43, dict(belt=(160,270),lean=8,guard=(143,234),blade=(-167,.77,.76),
                  front=(206,344,-4),back=(116,345,-7),tail=(-45,46),cape=-3)),
        (54, dict(belt=(158,277),lean=16,guard=(125,261),blade=(-211,.92,.92),
                  tail=(-57,21),cape=4)),
    ]),
}


def unpack(pose):
    return [v for field in fields(pose) for v in
            (getattr(pose,field.name) if isinstance(getattr(pose,field.name),tuple) else (getattr(pose,field.name),))]


def repack(seq):
    values=iter(seq)
    args=[tuple(next(values) for _ in val) if isinstance(val,tuple) else next(values)
          for val in REST["mid"].__dict__.values()]
    return Pose(*args)


def near_angle(angle, previous):
    return previous+(angle-previous+180)%360-180


def sample(track, frame):
    """Monotone cubic interpolation, with no overshoot at a planted foot or a held point."""
    rows=[unpack(p) for _,p in track]
    for i in range(1,len(rows)):
        rows[i][6]=near_angle(rows[i][6], rows[i-1][6])
    index=next((i for i in range(len(track)-1) if frame<=track[i+1][0]),len(track)-2)
    a,b=track[index][0],track[index+1][0]
    duration=b-a
    u=max(0,min(1,(frame-a)/duration))
    def tangent(i,j):
        if i==0 or i==len(track)-1: return 0
        d0=(rows[i][j]-rows[i-1][j])/(track[i][0]-track[i-1][0])
        d1=(rows[i+1][j]-rows[i][j])/(track[i+1][0]-track[i][0])
        return 0 if d0*d1<=0 else 2*d0*d1/(d0+d1)
    return repack([(2*u**3-3*u*u+1)*lo+(u**3-2*u*u+u)*duration*tangent(index,j)
                   +(-2*u**3+3*u*u)*hi+(u**3-u*u)*duration*tangent(index+1,j)
                   for j,(lo,hi) in enumerate(zip(rows[index],rows[index+1]))])


def idle(stance,frame):
    p=REST[stance]; t=2*pi*frame/72
    breath=(1-cos(t))*.5; flutter=sin(t)*.65+sin(2*t)*.35
    return replace(p,belt=(p.belt[0]+.8*sin(t),p.belt[1]-2.4*breath),
                   lean=p.lean+1.8*breath,guard=(p.guard[0]+1.6*sin(t),p.guard[1]-3.5*breath),
                   blade=(p.blade[0]+2.3*sin(t),*p.blade[1:]),
                   tail=(p.tail[0]+5.8*flutter,p.tail[1]+3.5*sin(t)),cape=p.cape+2.6*flutter)


def transition(start,end,n,breath=0):
    a=idle(start,breath); b=REST[end]
    # The grip passes in front of the rib cage while the steel travels clear of the silhouette.
    directions={("high","mid"):(157,201,-65),("mid","high"):(151,208,-69),
                ("mid","low"):(149,240,82),("low","mid"):(153,242,78),
                ("high","low"):(125,229,-181),("low","high"):(131,223,185)}
    gx,gy,ang=directions[start,end]
    middle=repack([(x+y)*.5 for x,y in zip(unpack(a),unpack(b))])
    length=.64 if {start,end}=={"mid","low"} else .79
    middle=replace(middle,guard=(gx,gy),blade=(ang,length,.85),
                   belt=(middle.belt[0],middle.belt[1]+4),cape=middle.cape+4)
    pose=sample([(0,a),(7,middle),(15,b)],n)
    if breath and n>0:
        standard=transition(start,end,n)
        residual=max(0,1-n/3)
        pose=repack([base+(value-base)*residual for base,value in zip(unpack(standard),unpack(pose))])
    return pose

