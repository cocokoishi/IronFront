"""Follow natural tidal channels between two different cartographic scales."""
from bisect import bisect_right
from collections import defaultdict
from functools import lru_cache
from heapq import heappop, heappush
from math import hypot


class Ocean:
    """Index the detailed ocean polygons, including holes and islands.

    A named river may end at an estuary included in the 1:10m ocean polygon
    but omitted from the coarser coastline of the campaign. Only a coincident
    vertex can seed a continuation. Never draw a direct link to the nearest sea.
    """

    def __init__(self, polygons, width, scale):
        self.scale = scale
        self.rows, self.cols = defaultdict(list), defaultdict(list)
        self.tips = set()
        for polygon in polygons:
            for ring in polygon:
                for i,(lon,lat,*_) in enumerate(ring):
                    x,y = (lon+180)*width*scale/360, (84-lat)*32*scale
                    self.tips.add((round(x),round(y)))
                    if i:
                        for p in range(int(min(b,y)//scale), int(max(b,y)//scale)+1):
                            self.rows[p].append((a,b,x,y))
                        for p in range(int(min(a,x)//scale), int(max(a,x)//scale)+1):
                            self.cols[p].append((b,a,y,x))
                    a,b = x,y

    @lru_cache(maxsize=2048)
    def slices(self, axis, y):
        edges = (self.rows if axis==0 else self.cols)[y//self.scale]
        return sorted(a+(x-a)*(y-b)/(c-b) for a,b,x,c in edges if (b>y)!=(c>y))

    def room(self, x, y):
        """Positive only inside the detailed water mask; favour open channels."""
        spans = self.slices(0,y)
        n = bisect_right(spans,x)
        if not n%2 or n==len(spans):
            return 0.
        across = min(x-spans[n-1],spans[n]-x)
        along = self.slices(1,x)
        k = bisect_right(along,y)
        return min(across,y-along[k-1],along[k]-y) if 0<k<len(along) else across

    def finish(self, origin, land):
        if origin not in self.tips or not land(*origin):
            return []
        step = self.scale//16
        sx,sy = (a//step*step+step//2 for a in origin)
        candidates = []
        for dx in range(-4,5):
            for dy in range(-4,5):
                x,y = sx+step*dx,sy+step*dy
                distance = hypot(x-origin[0],y-origin[1])
                if distance<step*4 and self.room(x,y)>0:
                    candidates.append((distance,x,y))
        if not candidates:
            return []

        # Eight-way Dijkstra with a bank penalty. Stop at the first water
        # cell on the campaign map. Bound the search in enclosed lagoons.
        _,x,y = min(candidates)
        cost = {(x,y):0.}
        parent = {(x,y):None}
        todo = [(0.,x,y)]
        checked = {}
        while todo and len(cost)<120000:
            effort,x,y = heappop(todo)
            if effort>cost[x,y]:
                continue
            if not land(x,y):
                p = x,y
                path = []
                while p:
                    path.append(p)
                    p = parent[p]
                path.reverse()
                result = [origin]
                for i in range(1,len(path)-1):
                    samples = path[max(0,i-4):i+5]
                    point = tuple(round(sum(t)/len(samples)) for t in zip(*samples))
                    if self.room(*point)<=0:
                        point = path[i]
                    if point!=result[-1]:
                        result.append(point)
                return result+[path[-1]]

            for dx,dy in ((0,-1),(-1,0),(0,1),(1,0),(1,1),(-1,-1),(-1,1),(1,-1)):
                q = x+step*dx,y+step*dy
                if q not in checked:
                    checked[q] = self.room(*q)
                if checked[q]<=0:
                    continue
                if dx and dy and checked[q[0],y]<=0 and checked[x,q[1]]<=0:
                    continue
                dist = effort+(1.4142 if dx and dy else 1.)*(1+3/(1+checked[q]/step))
                if dist<cost.get(q,1e12):
                    cost[q] = dist
                    parent[q] = x,y
                    heappush(todo,(dist,*q))
        return []
