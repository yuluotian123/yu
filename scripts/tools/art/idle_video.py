"""Extract a sprite and its source offset from a green-screen RGB frame."""

import numpy as np
from scipy import ndimage


def chroma_figure(rgb):
    r,g,b = rgb.astype(np.int16).transpose(2,0,1)
    spill = g-np.maximum(r,b)
    labels,_ = ndimage.label(spill<80,structure=np.ones((3,3),bool))
    counts = np.bincount(labels.ravel())
    counts[0] = 0
    alpha = counts[labels]>=12
    ys,xs = np.nonzero(alpha)
    x,y = xs.min(),ys.min()
    area = np.s_[y:ys.max()+1,x:xs.max()+1]
    mask = alpha[area]
    colors = rgb[area].copy()
    # Change spill only where the foreground meets the moving chroma matte.
    edge = mask & ~ndimage.binary_erosion(mask,iterations=3)
    mixed = edge & (spill[area]>5)
    if np.any(mixed):
        clean = mask & (spill[area]<=5)
        nearest = ndimage.distance_transform_edt(~clean,return_distances=False,return_indices=True)
        colors[mixed] = colors[nearest[0][mixed],nearest[1][mixed]]
    rgba = np.dstack((colors,mask.astype(np.uint8)*255))
    rgba[~mask] = 0
    return rgba,(int(x),int(y))
