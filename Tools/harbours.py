"""Build ship approaches from actual water pixels to the nearest reachable sea lane.

Use the same grid, locks, north-south scale and antimeridian as waters.py.
The political gate crossings belong in Shipping.json only. An approach to
a local harbour must never connect two seas through a closed strait.
"""
from pathlib import Path
import json
import math

import numpy as np
from scipy.ndimage import distance_transform_edt
from scipy.sparse import csr_matrix
from scipy.sparse.csgraph import dijkstra

from waters import afloat, clearance, coord, gates, km, nx, ny, rows, simplify, step, wet


def routes():
    nav = wet.copy()
    for name, seq in gates.items():
        x, y = coord(*seq[len(seq)//2])
        # One local grid cell is about 12 to 18 kilometres.
        r = 3 if name == '哥本哈根' else 2
        nav[y-r:y+r+1, x-r:x+r+1] = False
    launch = {r[0]: afloat(coord(float(r[2]), float(r[3]))) for r in rows}
    for cell in launch.values():
        nav[cell[1], cell[0]] = True
    ids = np.where(nav, np.arange(nx*ny, dtype=np.int32).reshape(ny, nx), -1)
    edges, target, cost = [], [], []
    for dx, dy in ((1, 0), (0, 1), (1, 1), (-1, 1)):
        neighbor = np.roll(ids, (-dy, -dx), axis=(0, 1))
        if dy:
            neighbor[-1] = -1
        y, x = np.where((ids >= 0) & (neighbor >= 0))
        x2, y2 = (x+dx) % nx, y+dy
        scale = np.asarray([km((0,j), (dx,j+dy)) for j in range(ny)])
        weight = scale[y]*(1 + .87/(1 + np.minimum(clearance[y,x], clearance[y2,x2])**1.4))
        edges.append(ids[y,x])
        target.append(ids[y2,x2])
        cost.append(weight)
    graph = csr_matrix((np.concatenate(cost), (np.concatenate(edges), np.concatenate(target))),
                       shape=(nx*ny, nx*ny))
    codes = {y*nx+x: key for key, (x,y) in launch.items()}
    distance, prior, nearest = dijkstra(graph, directed=False, indices=list(codes), min_only=True,
                                        return_predecessors=True)
    # Lakes without an open lane are not seagoing approaches.
    usable = np.isfinite(distance).reshape(ny,nx)
    coastal = distance_transform_edt(~usable, return_distances=False, return_indices=True)
    atlas = json.loads(Path('Data/Atlas.json').read_text())
    # A river city can be closer to the wrong sea across dry land. Locate
    # the mouth of the estuary when the port is upriver of this coarse grid.
    mouths = {'汉堡': (8.55, 53.94), '基尔': (10.27, 54.51), '巴士拉': (48.72, 29.85),
              '天津': (117.88, 38.96), '上海': (121.86, 31.34), '加尔各答': (88.06, 21.51)}
    approaches, terminals = {}, {}
    for number, p in enumerate(atlas):
        if 'p' not in p['Flags']:
            continue
        origin = p['Y']//step, p['X']//step
        if p['Name'] in mouths:
            origin = coord(*mouths[p['Name']])[::-1]
        y, x = map(int, coastal[:,origin[0],origin[1]])
        line = []
        cell = y*nx+x
        sea = codes[nearest[cell]]
        terminals.setdefault(int(nearest[cell]), []).append((number, cell))
        while cell >= 0:
            line.append((int(cell%nx), int(cell//nx)))
            cell = prior[cell]
        track = [[i*step+step//2, j*step+step//2] for i,j in simplify(line)]
        approaches[number] = dict(zone=sea, track=track)
        gap = math.hypot(p['X']-track[0][0], p['Y']-track[0][1])
        if gap > 24:
            print(number, p['Name'], 'sea', sea, 'coast distance', round(gap))
        assert line[-1] == launch[sea]
    # Two ports reached through the same sea need not sail via its centre.
    # Use the water catchment of that sea, excluding all locks and gates.
    # Work on the compact induced graph so each search visits only one basin.
    local = []
    for basin, harbours in terminals.items():
        if len(harbours) < 2:
            continue
        safe = (nearest == basin)
        cells = np.flatnonzero(safe)
        section = graph[cells][:,cells]
        indices = np.searchsorted(cells, [cell for _,cell in harbours])
        for j, source in enumerate(indices[:-1]):
            _, previous = dijkstra(section, directed=False, indices=int(source), return_predecessors=True)
            for k, destination in enumerate(indices[j+1:], j+1):
                chain = []
                node = destination
                while node >= 0:
                    cell = int(cells[node])
                    chain.append((cell % nx, cell // nx))
                    if node == source:
                        break
                    node = previous[node]
                if node != source:
                    continue
                path = simplify(chain[::-1], safe.reshape(ny,nx))
                track = [[x*step+step//2,y*step+step//2] for x,y in path]
                left, right = harbours[j][0], harbours[k][0]
                assert track[0] == approaches[left]['track'][0]
                assert track[-1] == approaches[right]['track'][0]
                local.append(dict(start=left, end=right, track=track))
    Path('Data/Coasting.json').write_text(json.dumps(local, separators=(',', ':'))+'\n')
    print(len(local), 'inshore passages')
    Path('Data/Harbours.json').write_text(json.dumps(approaches, separators=(',', ':'))+'\n')
    print(len(approaches), 'ports', sum(len(v['track']) for v in approaches.values()), 'coastal vertices')


if __name__ == '__main__':
    routes()
