"""Project Yu's rigid, bevelled greatsword into a native sprite camera."""
import numpy as np
from PIL import Image


LENGTH = 130.0      # socket to point, in the same units as the orthographic sprite
CAMERA = 680.0      # perspective distance to the plane of the hands


def mesh():
    """One mesh for every frame. Local axes are blade length, width, thickness."""
    faces = []
    def shell(rings, materials):
        for start,end in zip(rings,rings[1:]):
            for i,material in enumerate(materials):
                j = (i+1)%len(start)
                faces.append((np.array([start[i],end[i],end[j],start[j]],float),material))
        faces.append((np.array(rings[0][::-1],float),materials[0]))
        faces.append((np.array(rings[-1],float),materials[0]))

    # An ivory bevel on each edge surrounds two slate facets and a raised ridge.
    section = [(-1,0),(-.73,.67),(0,1),(.80,.67),(1,0),(.80,-.67),(0,-1),(-.73,-.67)]
    rings = [[(u,v*w,z*h) for v,z in section] for u,w,h in
             [(1,8.1,2.1),(6,10.1,2.8),(46,10.0,2.8),(89,9.7,2.7),
              (110,9.0,2.5),(120,5.0,1.5),(LENGTH,.12,.12)]]
    shell(rings,["ivory","steel-light","steel-dark","edge","ivory","steel-light","steel-dark","edge"])

    # Three bevelled brass parts are attached to this same frame of reference.
    octagon = [(-.73,-1),(.73,-1),(1,-.62),(1,.62),(.73,1),(-.73,1),(-1,.62),(-1,-.62)]
    def furniture(stations,material):
        shell([[(u,v*w,z*d) for v,z in octagon] for u,w,d in stations],[material]*8)
    furniture([(-33,2.1,2.0),(-30,3.0,2.6),(-4,2.9,2.6),(0,3.0,2.8)],"leather")
    furniture([(-36.0,2.9,2.5),(-34,4.7,3.7),(-30.5,4.3,3.5),(-29,2.8,2.5)],"brass")
    furniture([(-3.5,13.7,2.7),(-2.1,16.5,3.5),(1.6,16.5,3.5),(3.0,14.1,2.8)],"brass")
    return faces


FACES = mesh()
COLORS = {"steel-light":[(100,107,132),(126,134,156),(146,151,172)],
          "steel-dark":[(76,82,105),(96,103,127),(117,124,147)],
          "edge":[(167,163,184),(201,196,208),(229,219,224)],
          "ivory":[(193,186,198),(228,214,209),(250,232,218)],
          "brass":[(161,103,52),(228,158,66),(255,201,107)],
          "leather":[(84,54,49),(110,68,57),(143,91,67)]}
LIGHT = np.array([-.41,-.71,.57])


def direction(angle,depth_angle):
    theta,psi = np.deg2rad([angle,depth_angle])
    return np.array([np.cos(theta)*np.cos(psi), np.sin(theta)*np.cos(psi), np.sin(psi)])


def project(v, anchor):
    return anchor+v[...,:2]/(1-v[...,2:3]/CAMERA)


def render(anchor,axis,roll):
    """Rasterise front/back faces with a z buffer. The actor occupies the grip plane."""
    anchor = np.array(anchor,float)
    horizontal = np.hypot(axis[0],axis[2])
    width = np.array([-axis[0]*axis[1]/horizontal, horizontal, -axis[2]*axis[1]/horizontal])
    phi = np.deg2rad(roll)
    width = width*np.cos(phi)+np.cross(axis,width)*np.sin(phi)
    rotation = np.stack([axis,width,np.cross(axis,width)])
    depth = np.full((384,512),-np.inf)
    raw = np.zeros((384,512,4),np.uint8)
    # Keep the wrapped grip behind the painted fingers even when it points toward camera.
    handle = np.zeros(depth.shape,bool)
    for local,material in FACES:
        v = local@rotation
        normal = np.cross(v[1]-v[0],v[2]-v[0])
        norm = np.linalg.norm(normal)
        if norm<1e-8: continue
        normal /= norm
        if normal[2]<0: normal = -normal
        intensity = normal@LIGHT
        color = (*COLORS[material][int(intensity>.10)+int(intensity>.70)],255)
        projected = project(v,anchor)
        for j in range(1,len(v)-1):
            tri = [0,j,j+1]
            a,b,c = projected[tri]
            lo = np.maximum(np.floor(np.min([a,b,c],axis=0)).astype(int),[0,0])
            hi = np.minimum(np.ceil(np.max([a,b,c],axis=0)).astype(int)+1,[512,384])
            if np.any(lo>=hi): continue
            x,y = np.meshgrid(np.arange(lo[0],hi[0]),np.arange(lo[1],hi[1]))
            ab,ac = b-a,c-a
            det = ab[0]*ac[1]-ab[1]*ac[0]
            if abs(det)<1e-8: continue
            u = ((x-a[0])*ac[1]-(y-a[1])*ac[0])/det
            w = (ab[0]*(y-a[1])-ab[1]*(x-a[0]))/det
            inv = 1/(CAMERA-v[tri,2])
            z = CAMERA-1/((1-u-w)*inv[0]+u*inv[1]+w*inv[2])
            area = np.s_[lo[1]:hi[1],lo[0]:hi[0]]
            paint = (u>=-1e-7)&(w>=-1e-7)&(u+w<=1.0000001)&(z>depth[area])
            depth[area][paint] = z[paint]
            raw[area][paint] = color
            handle[area][paint] = local[:,0].max() < -3.5
    front = (depth>=-2.8)&~handle
    back_pixels = raw.copy()
    back_pixels[front] = 0
    raw[~front] = 0
    tip = np.rint(project(axis*LENGTH,anchor)).astype(int).tolist()
    return Image.fromarray(back_pixels),Image.fromarray(raw),tip
