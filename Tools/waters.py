"""Build sea districts and navigational polylines from the campaign coastline.

Run from the repository root after atlas.py. The sea index is a great-circle
Voronoi diagram at half the political raster resolution. A* uses water cells;
only named locks and canals receive a few explicit connecting cells.
"""
from pathlib import Path
from functools import lru_cache
from heapq import heappop, heappush
import gzip
import math
import json
import numpy as np
from scipy.spatial import cKDTree
from scipy.ndimage import distance_transform_edt

W, H = 8192, 4608
step = 4
nx, ny = W // step, H // step
rows = [s.split('|') for s in Path('Data/Waters.psv').read_text().splitlines() if s and not s.startswith('#')]
asset = Path('Assets/Map')
land = np.frombuffer(gzip.decompress((asset/'Territory.bin').read_bytes()), dtype='<u2').reshape(H, W)
wet = (land == 0).reshape(ny, step, nx, step).mean(axis=(1, 3)) >= .74


def coord(lon, lat):
    return round((lon+180)*nx/360), round((84-lat)*32/step)


def km(a, b):
    lon1, lat1 = 360*a[0]/nx, 84-a[1]*step/32
    lon2, lat2 = 360*b[0]/nx, 84-b[1]*step/32
    dlat, dlon = math.radians(lat2-lat1)/2, math.radians(lon2-lon1)/2
    h = math.sin(dlat)**2 + math.cos(math.radians(lat1))*math.cos(math.radians(lat2))*math.sin(dlon)**2
    return 12742*math.asin(min(1, math.sqrt(h)))


def samples(a, b):
    dx = (b[0]-a[0]+nx//2) % nx - nx//2
    dy = b[1]-a[1]
    n = max(abs(dx), abs(dy), 1)
    for i in range(n+1):
        yield (a[0]+round(dx*i/n)) % nx, a[1]+round(dy*i/n)


# Channels too narrow for a four-pixel cell. Each forced crossing is paired
# with a named political control point in Waters.psv.
gates = {
    '苏伊士': [(32.3,31.7),(32.32,31.28),(32.35,30.53),(32.55,29.9),(32.67,29.63)],
    '巴拿马城': [(-79.93,9.8),(-79.93,9.2),(-79.55,8.88),(-79.45,8.36)],
    '伊斯坦布尔': [(25.65,39.66),(26.1,40),(26.74,40.44),(28.88,40.85),(29.08,41.15),(29.28,41.52)],
    '新加坡': [(102.4,1.68),(103.71,1.1),(104.63,1.25),(105.1,2.05)],
    '直布罗陀': [(-6.28,35.85),(-5.5,35.98),(-4.51,35.94)],
    '刻赤': [(36.54,44.83),(36.55,45.14),(36.63,45.32),(36.56,45.52),(36.7,46.1)],
    '哥本哈根': [(11,57.54),(11.65,56.5),(12.68,56.04),(12.82,55.54),(13.22,55.05),(14.53,54.96)]
}
for channel in gates.values():
    points = [coord(*p) for p in channel]
    for a,b in zip(points,points[1:]):
        for x,y in samples(a,b):
            wet[y,x] = True
clearance = distance_transform_edt(wet)


def afloat(p):
    x,y = p
    if wet[y,x]:
        return p
    return min(((i,j) for j in range(y-4,y+5) for i in range(x-4,x+5) if wet[j,i]),
               key=lambda t:(t[0]-x)**2+(t[1]-y)**2)


@lru_cache(None)
def stride(y):
    ew = 111.2*(360/nx)*math.cos(math.radians(84-y*step/32))
    ns = 111.2*step/32
    return [(dx,dy,math.hypot(dx*ew,dy*ns)) for dx in (-1,0,1) for dy in (-1,0,1) if dx or dy]


def astar(source, target):
    source, target = afloat(source), afloat(target)
    closed = set()
    queue = [(0,0,source)]
    costs, prior = {source:0}, {}
    while queue:
        _, distance, node = heappop(queue)
        if node in closed:
            continue
        closed.add(node)
        if node == target:
            out = [target]
            while out[-1] != source:
                out.append(prior[out[-1]])
            return out[::-1]
        x,y = node
        for dx,dy,cost in stride(y):
            u,v = nxt = ((x+dx) % nx,y+dy)
            if nxt in closed or v < 0 or v >= ny or not wet[v,u]:
                continue
            price = distance + cost*(1+.87/(1+clearance[v,u]**1.4))
            if price >= costs.get(nxt,math.inf):
                continue
            costs[nxt],prior[nxt] = price,node
            heappush(queue,(price+1.03*km(nxt,target),price,nxt))
    raise ValueError('No shipping route: '+str((source,target)))


def simplify(chain, mask=wet):
    # Greedily remove turns only where every point of the straightened
    # segment remains over water. Keep date-line crossings separate.
    points = [chain[0]]
    i = 0
    while i+1 < len(chain):
        j = min(i+30,len(chain)-1)
        while j>i+1 and (abs(chain[j][0]-chain[i][0]) > nx//2 or
                         any(not mask[y,x] for x,y in samples(chain[i],chain[j]))):
            j -= 1
        points.append(chain[j])
        i = j
    return points


def routes():
    center = {r[0]:coord(float(r[2]),float(r[3])) for r in rows}
    result = {}
    for code,_,_,_,neighbors in rows:
        for edge in neighbors.split():
            name,_,gate = edge.partition(':')
            via = [center[code]]
            if gate in gates:
                points = [coord(*p) for p in gates[gate]]
                if km(via[0],points[0])>km(via[0],points[-1]):
                    points.reverse()
                via.append(points[len(points)//2])
            via.append(center[name])
            path = [afloat(via[0])]
            for start,end in zip(via,via[1:]):
                path += astar(start,end)[1:]
            compressed = simplify(path)
            print(code,name,len(path),len(compressed))
            result[code+'-'+name] = [[x*step+step//2,y*step+step//2] for x,y in compressed]
    Path('Data/Shipping.json').write_text(json.dumps(result,separators=(',',':'),ensure_ascii=False)+'\n')
    print(len(result),'connections,',sum(map(len,result.values())),'points')


def unit(lon,lat):
    a,b = np.radians(lon),np.radians(lat)
    return np.stack([np.cos(b)*np.cos(a),np.sin(b),np.cos(b)*np.sin(a)],axis=-1)


def districts():
    centers = unit(np.array([float(r[2]) for r in rows]),np.array([float(r[3]) for r in rows]))
    tree = cKDTree(centers)
    data = np.empty((H//2,W//2,2),np.uint8)
    for y in range(0,H//2,96):
        j,i = np.mgrid[y:y+96,0:W//2]
        positions = unit((2*i+1)*360/W-180,84-(2*j+1)/32)
        distances,ids = tree.query(positions,k=2,workers=2)
        # Distance to the bisector plane gives anti-aliased boundaries at
        # any camera scale. The second channel saturates outside that band.
        gap = distances[...,1]**2 - distances[...,0]**2
        separation = np.linalg.norm(centers[ids[...,1]]-centers[ids[...,0]],axis=-1)
        data[y:y+96,:,0] = ids[...,0]
        data[y:y+96,:,1] = np.clip(gap*16800/separation,0,255).astype('uint8')
    target = asset/'Oceans.bin'
    target.write_bytes(gzip.compress(data.tobytes(),compresslevel=6,mtime=0))
    print(target,target.stat().st_size)


if __name__ == '__main__':
    routes()
    districts()
