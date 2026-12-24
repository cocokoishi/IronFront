"""Build the land survey and its undirected crossing index.

Run at repository root. The GUI's watercourses.py consumes the exact same
polylines. Only the Python standard library is needed; network is build-only.
"""
import argparse
from array import array
from collections import defaultdict
import gzip
from hashlib import sha256
import json
from pathlib import Path
import sys
from typing import NamedTuple
from urllib.request import urlopen

from estuaries import Ocean

W, H, Q = 8192, 4608, 64  # atlas pixels, fixed-point steps per pixel
BASE = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/v5.1.2/geojson/"
SOURCES = {
    "lake_centerlines_scale_rank": "65dca1bd1729a347dda0837f41b5d152252e33abd2d7ff3370a0539c33bdf89b",
    "europe": "90712202ac46985812e90840df9acd5101599a9c649868d5bc55ee96c2fedd4c",
    "north_america": "dcd2348655a5f3d0ea7be35024073ab24f09115d2e4efb77e7bc0a33567db682",
    "australia": "2ea77b867b1ff0440e996f5fab369af6a74fc2da6ebf4006654a96430c171ea7",
}

# Natural Earth mixes both Chinese scripts. Keep the original proper name
# when a translation is unavailable, rather than naming a river after a town.
SIMPLIFY = str.maketrans({a:b for a,b in (
    "奧奥 蘇苏 頓顿 納纳 爾尔 龍龙 葉叶 亞亚 羅罗 貝贝 內内 魯鲁 烏乌 維维 聖圣 "
    "蘭兰 達达 畢毕 喬乔 瑪玛 綠绿 門门 盧卢 馬马 產产 倫伦 薩萨 庫库 費费 運运 "
    "紅红 漢汉 愛爱 無无 澤泽 濟济 風风 諾诺 蓋盖 撥拨 鎮镇 灣湾 準准 頭头 長长 東东 "
    "錫锡 義义 來来 裡里 淵渊 臺台 遠远 當当 國国 島岛 間间 陽阳 齊齐 賈贾 遼辽 傑杰 韋韦"
).split()})
TRUNKS = {"维斯瓦河", "易北河", "顿河", "密西西比河", "罗讷河", "松花江", "卢瓦尔河"}
SECONDARY = {"默兹河", "斯海尔德河", "第聂伯河", "莫斯科河", "海河", "鸭绿江", "永定河",
             "西布格河", "南布格河", "北顿涅茨河", "马恩河", "索姆河", "淮河", "汉水"}


class Course(NamedTuple):
    name: str
    rank: int
    scale: int
    weight: int
    points: list


def dataset(cache, name, digest):
    cache.mkdir(parents=True, exist_ok=True)
    path = cache / name
    if path.is_file():
        buf = path.read_bytes()
    else:
        with urlopen(BASE + name, timeout=90) as stream:
            buf = stream.read()
    if sha256(buf).hexdigest() != digest:
        raise ValueError("Unexpected Natural Earth input " + name)
    if not path.exists():
        path.write_bytes(buf)
    return json.loads(buf)["features"]


def features(cache):
    for region, digest in SOURCES.items():
        yield from dataset(cache, "ne_10m_rivers_" + region + ".geojson", digest)


def label(props):
    name = props.get("name_zh") or props.get("name_en") or props.get("name") or ""
    name = " ".join(name.translate(SIMPLIFY).split())
    if not name or "|" in name or "运河" in name or "canal" in name.casefold():
        return ""
    return {"罗纳河":"罗讷河", "马更些河":"麦肯齐河"}.get(name, name)


def thin(points, tolerance):
    """Douglas-Peucker with fixed endpoints. The survey error is <= 1/32 pixel."""
    if len(points) <= 2:
        return points
    keep = [False] * len(points)
    keep[0] = keep[-1] = True
    pairs = [(0, len(points)-1)]
    while pairs:
        left, right = pairs.pop()
        x, y = points[left]
        dx, dy = points[right][0]-x, points[right][1]-y
        size = dx*dx + dy*dy
        maximum = tolerance*tolerance
        split = 0
        for i in range(left+1, right):
            u, v = points[i][0]-x, points[i][1]-y
            dot = u*dx + v*dy
            if dot <= 0:
                err = u*u + v*v
            elif dot >= size:
                err = (u-dx)**2 + (v-dy)**2
            else:
                err = (u*dy-v*dx)**2 / size
            if err > maximum:
                maximum, split = err, i
        if split:
            keep[split] = True
            pairs.extend(((left,split), (split,right)))
    return [p for i,p in enumerate(points) if keep[i]]


def courses(cache):
    # Keep a named through-channel in an inland reservoir only where the map
    # still has dry land. True open water is clipped below, as are estuaries.
    for item in features(cache):
        p = item["properties"]
        if p.get("featurecla") not in {"River","Lake Centerline"}:
            continue
        name = label(p)
        if not name:
            continue
        scale = int(p.get("scalerank") or 10)
        rank = 1 if scale <= 4 or name in TRUNKS else 2 if scale <= 7 or name in SECONDARY else 3
        weight = round((p.get("strokeweig") or .20) * 100)
        geom = item["geometry"]
        if not geom or not geom.get("coordinates"):
            continue
        lines = geom["coordinates"] if geom["type"] == "MultiLineString" else [geom["coordinates"]]
        for line in lines:
            points = []
            for lon,lat,*_ in line:
                point = round((lon+180)*W*Q/360), round((84-lat)*32*Q)
                if not points or points[-1] != point:
                    points.append(point)
            if len(points) >= 2:
                yield Course(name, rank, scale, weight, thin(points, 2))


def territory():
    ids = array("H")
    with gzip.open("Assets/Map/Territory.bin", "rb") as f:
        ids.fromfile(f, W*H)
    if sys.byteorder != "little":
        ids.byteswap()
    return ids


def pixel(ids, x, y):
    i, j = int(x//Q), int(y//Q)
    return ids[i+W*j] if 0 <= i < W and 0 <= j < H else 0


def intervals(ids, p, q):
    """Cut at every raster boundary, never treating a mere corner as a reach."""
    x, y = p
    dx, dy = q[0]-x, q[1]-y
    cuts = [0., 1.]
    for a,b in zip(p,q):
        lo, hi = min(a,b), max(a,b)
        cuts.extend((t-a)/(b-a) for t in range((lo//Q+1)*Q, hi, Q))
    cuts.sort()
    for enter,leave in zip(cuts,cuts[1:]):
        if enter == leave:
            continue
        middle = (enter+leave)*.5
        yield pixel(ids, x+middle*dx, y+middle*dy), enter, leave


def dry_reaches(ids, points):
    """Clip one polyline to non-marine tiles without adding interior vertices."""
    run = []
    for p,q in zip(points,points[1:]):
        for tile,enter,_ in intervals(ids, p, q):
            if bool(tile) == bool(run):
                continue
            cut = tuple(round(a+(b-a)*enter) for a,b in zip(p,q))
            if tile:
                run.append(cut)
            else:
                if run[-1] != cut:
                    run.append(cut)
                if len(run) > 1:
                    yield run
                run = []
        if run and q != run[-1]:
            run.append(q)
    if len(run) > 1:
        yield run


def reaches(cache, ids):
    endpoints = {}
    for course in courses(cache):
        for point in (course.points[0],course.points[-1]):
            if pixel(ids,*point):
                previous = endpoints.get(point)
                if not previous or course.rank<previous.rank:
                    endpoints[point] = course._replace(points=[])
        for path in dry_reaches(ids, course.points):
            yield course._replace(points=path)

    coast = dataset(cache, "ne_10m_ocean.geojson",
                    "f9696a1337c746a0f6c8c13bc60d0f230d2ef8d105198d5657726c8f8e763fc2")
    ocean = Ocean(coast[0]["geometry"]["coordinates"], W, Q)
    del coast
    for point,course in sorted(endpoints.items(), key=lambda item:item[0][1]):
        outlet = ocean.finish(point, lambda x,y: pixel(ids,x,y))
        if len(outlet)>1:
            for path in dry_reaches(ids, thin(outlet, 3)):
                yield course._replace(points=path)
    ocean.slices.cache_clear()


def roads(atlas):
    """A route follows the line joining the projected map anchors."""
    adjacent = [[] for _ in atlas]
    for a,node in enumerate(atlas):
        if not a:
            continue
        x, y = node["X"]*Q, node["Y"]*Q
        for b in node["Adjacent"]:
            if b <= a:
                continue
            dx, dy = atlas[b]["X"]*Q-x, atlas[b]["Y"]*Q-y
            if abs(dx) > W*Q/2:
                continue
            edge = a,b,x,y,dx,dy
            adjacent[a].append(edge)
            adjacent[b].append(edge)
    return adjacent


def crossing(edge, previous, p, q):
    """Return road parameter and channel parameter for a transverse cut."""
    _,_,x,y,dx,dy = edge
    u,v = p[0]-x,p[1]-y
    sx,sy = q[0]-p[0],q[1]-p[1]
    denominator = dx*sy-dy*sx
    if not denominator:
        return None  # parallel or coincident
    t = (u*sy-v*sx) / denominator
    if not 0 < t < 1:
        return None  # touching the anchor itself is not a crossing
    k = (u*dy-v*dx) / denominator
    if not 0 <= k < 1:
        return None
    if k == 0:
        # A bend that merely touches a road has no change of bank.
        if not previous:
            return None
        side = dx*(previous[1]-y)-dy*(previous[0]-x)
        if side*denominator >= 0:
            return None
    return t,k


def survey(cache):
    ids = territory()
    atlas = json.loads(Path("Data/Atlas.json").read_text(encoding="utf-8"))
    adjacent = roads(atlas)
    cells, cuts = defaultdict(dict), {}
    for name,rank,scale,weight,points in reaches(cache, ids):
        previous = None
        for p,q in zip(points,points[1:]):
            for tile,enter,leave in intervals(ids, p, q):
                if tile == 0:
                    continue
                cells[tile][name] = min(rank, cells[tile].get(name, rank))
                for edge in adjacent[tile]:
                    hit = crossing(edge, previous, p, q)
                    if hit is None or not enter <= hit[1] < leave:
                        continue
                    a,b,x,y,dx,dy = edge
                    t = hit[0]
                    # A road across a river delta receives one record. Choose
                    # the largest branch, then prefer a central crossing.
                    score = (rank, scale, -weight, abs(t-.5), name)
                    if (a,b) not in cuts or score < cuts[a,b][0]:
                        cuts[a,b] = score, name, (x+t*dx)/Q, (y+t*dy)/Q
            previous = p

    labels = {(r,n) for cell in cells.values() for n,r in cell.items()}
    labels.update((score[0],n) for score,n,x,y in cuts.values())
    lookup = {label:i for i,label in enumerate(sorted(labels))}
    with Path("Data/RiverCrossings.psv").open("w", encoding="utf-8", newline="\n") as out:
        print("# Generated by Tools/river_index.py from Natural Earth. See Docs/Rivers.md.", file=out)
        print("# R|rank|name  T|tile|name IDs (zero-based)  E|A|B|name ID|x|y", file=out)
        for rank,name in lookup:
            print("R",rank,name,sep="|",file=out)
        for tile,cell in sorted(cells.items()):
            print("T",tile,*sorted(lookup[r,n] for n,r in cell.items()),sep="|",file=out)
        for (a,b),(score,name,x,y) in sorted(cuts.items()):
            print("E",a,b,lookup[score[0],name],f"{x:.4f}",f"{y:.4f}",sep="|",file=out)
    print(f"{len(lookup)} name/rank pairs, {len(cells)} cells, {len(cuts)} crossed routes")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache", type=Path, default=Path(".cache"))
    survey(parser.parse_args().cache)
