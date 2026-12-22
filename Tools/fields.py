"""Refine strategic catchments into locally playable districts.

Preserve the 1936 city positions, national boundaries and China province
boundaries. Use a staggered lattice with deterministic displacement, a
terrain-sensitive distance field and a connectivity pass to keep each land
cell compact. All coordinates use the same equal-longitude projection.
"""
from collections import defaultdict
import math

import numpy as np
from scipy.ndimage import find_objects, label, map_coordinates
from scipy.spatial import cKDTree


def spacing(x, y, width):
    lon=x*360/width-180
    lat=84-y/32
    pitch=np.full(len(x),37,np.int32)
    def box(a,b,c,d,scale):
        pitch[(lon>=a)&(lon<b)&(lat>=c)&(lat<d)]=scale
    # Finer fields in populated corridors and narrow land bridges.
    box(-180,180,60,85,56)
    box(30,180,48,80,48)
    box(-140,-58,25,52,24)
    box(-92,-59,28,49,18)
    box(-100,-50,8,25,20)
    box(-80,-32,-35,8,30)
    box(-22,56,-36,35,32)
    box(-18,37,10,29,48)
    box(-12,42,28,37,18)
    box(31,68,26,44,22)
    box(65,97,7,32,20)
    box(87,128,5,30,18)
    box(97,148,-11,9,20)
    box(138,182,-26,18,18)
    box(-15,48,34,69,16)
    box(-7,41,37,61,12)
    box(-2,28,44,54,10)
    box(24,45,43,59,11)
    box(13,35,58,66,15)
    box(39,54,41,61,15)
    box(70,113,26,49,24)
    box(94,139,23,52,18)
    box(103,134,20,45,13)
    box(110,124,26,42,10)
    box(114,121,36,41,8)
    box(117,123,30,33,8)
    box(127,147,31,44,11)
    return pitch


def scatter(grid,rng):
    h,w=grid.shape
    # These pitch values are discrete to keep the sampling reproducible.
    for step in (8,10,11,12,13,15,16,18,20,22,24,30,32,37,48,56):
        rows=np.arange(step*.43,h,step*.90)
        cols=np.arange(step*.25,w,step)
        y,x=np.meshgrid(rows,cols,indexing='ij')
        x[1::2]+=step*.5
        x=(x.ravel()+rng.uniform(-.31,.31,x.size)*step).astype('i').clip(0,w-1)
        y=(y.ravel()+rng.uniform(-.30,.30,y.size)*step).astype('i').clip(0,h-1)
        keep=(grid[y,x]>0)&(spacing(x,y,w)==step)
        yield x[keep],y[keep],step


def build(coarse,nodes,ids,china,names,cx,cy):
    h,w=coarse.shape
    rng=np.random.default_rng(9361618)
    units=np.array([ids.get(n['Tag'],0) for n in nodes],np.uint16)[coarse]
    district=np.zeros_like(coarse)
    district[cy:cy+len(china),cx:cx+china.shape[1]]=china
    district[units==0]=0
    # A zone may be shared by two governments, but a cell cannot be.
    parts=units*128+district
    locations=defaultdict(list)
    top=len(nodes)

    def register(p,index):
        x,y=p['X'],p['Y']
        locations[parts[y,x]].append((x,y,index))
        p['Hub']=index if index<top else int(coarse[y,x])
        if district[y,x]>0:p['Province']=names[district[y,x]]

    for i,p in enumerate(nodes[1:],1):
        register(p,i)
    hubs=cKDTree([(p['X'],p['Y']) for p in nodes[1:]])
    xall,yall=[],[]
    for x,y,step in scatter(coarse,rng):
        nearest=hubs.query(np.c_[x,y])[0]
        keep=nearest>step*.71
        xall.extend(x[keep])
        yall.extend(y[keep])
    for x,y in zip(xall,yall):
        hub=nodes[coarse[y,x]]
        p=dict(Tag=hub['Tag'],Name='',X=int(x),Y=int(y),Value=0,Flags='')
        register(p,len(nodes))
        nodes.append(p)
    # Tiny enclaves may have fallen between samples.
    for part in np.unique(parts):
        if not part or part in locations:continue
        yy,xx=np.where(parts==part)
        j=len(xx)//2
        x,y=xx[j],yy[j]
        p=dict(Tag=nodes[coarse[y,x]]['Tag'],Name='',X=int(x),Y=int(y),Value=0,Flags='')
        register(p,len(nodes));nodes.append(p)
    # Draw short organic perturbations. The field is continuous across cell
    # boundaries, so tile edges match and no triangle seams appear.
    def field():
        return [(d,a,rng.normal(size=(h//d+2,w//d+2)).astype(np.float32)) for d,a in [(14,.95),(5,.65),(2,.27)]]
    def offset(layers,y,x):
        return sum(map_coordinates(grid,[y/d,x/d],order=1)*a for d,a,grid in layers)
    fx,fy=field(),field()
    boxes=find_objects(parts)
    result=np.zeros_like(coarse)
    for k,centers in sorted(locations.items()):
        src=boxes[int(k)-1]
        yy,xx=np.where(parts[src]==k)
        xx+=src[1].start
        yy+=src[0].start
        center=np.asarray(centers)
        tree=cKDTree(center[:,:2])
        for pos in range(0,len(xx),300000):
            x,y=xx[pos:pos+300000],yy[pos:pos+300000]
            query=np.c_[x+offset(fx,y,x),y+offset(fy,y,x)]
            result[y,x]=center[tree.query(query)[1],2]
        result[center[:,1],center[:,0]]=center[:,2]
    if len(nodes)>=65000:raise ValueError('Cell index overflow')
    if not np.array_equal(result!=0,coarse!=0):raise ValueError('Land mask changed in subdivision')
    # Move thin isolated fragments back into the adjoining local field.
    # Detached islands without a shared edge remain attached to the closest
    # district of their owner. Never turn a stray pixel into a land bridge.
    for i,box in enumerate(find_objects(result),1):
        if box is None:continue
        if box[0].stop-box[0].start>800 or box[1].stop-box[1].start>800:continue
        mask=result[box]==i
        groups,n=label(mask)
        if n<=1:continue
        p=nodes[i]
        core=groups[p['Y']-box[0].start,p['X']-box[1].start]
        for g in range(1,n+1):
            if g==core:continue
            y,x=np.where(groups==g)
            y+=box[0].start;x+=box[1].start
            local=parts[y[0],x[0]]
            border=[]
            for dy,dx in ((1,0),(0,1),(-1,0),(0,-1)):
                a,b=(y+dy).clip(0,h-1),(x+dx).clip(0,w-1)
                there=result[a,b]
                border.extend(there[(there!=i)&(parts[a,b]==local)])
            if border:
                choices,counts=np.unique(border,return_counts=True)
                result[y,x]=choices[counts.argmax()]
    # Geographic names are stable within each catchment. Include direction
    # and a serial only where there are multiple cells on the same bearing.
    series=defaultdict(int)
    for i,p in enumerate(nodes[top:],top):
        hub=nodes[p['Hub']]
        theta=math.atan2(p['Y']-hub['Y'],p['X']-hub['X'])
        quadrant=round(theta*4/math.pi)%8
        label_name=hub['Name']+'·'+('东','东南','南','西南','西','西北','北','东北')[quadrant]
        series[(p['Hub'],quadrant)]+=1
        number=series[(p['Hub'],quadrant)]
        p['Name']=label_name+(str(number) if number>1 else '')
    return result
