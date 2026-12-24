"""Pack the land-clipped river survey for the 3D terrain ribbons.

A point stores the coarsest terrain spacing at which it is still useful.
The highest detail and the road intersection tests use identical points.
"""
import argparse
import gzip
from io import BytesIO
from pathlib import Path
from struct import Struct
from river_index import reaches, territory, thin

# Fixed-point tolerances in 64ths of an atlas pixel. Keep adjoining
# endpoints at all scales and simplify only the inside of each reach.
DETAILS = ((4,4), (8,8), (16,14), (32,28), (64,56), (128,102))


def encode(cache):
    ids = territory()
    data = BytesIO()
    data.write(b"IRV2")
    header = Struct("<BBHii")
    step = Struct("<hhB")
    count = lines = 0
    for _,rank,scale,weight,points in reaches(cache, ids):
        detail = {p:2 for p in points}
        for stride,error in DETAILS:
            for p in thin(points, error):
                detail[p] = stride
        # Supplemental tributaries are displayed only at local map scales.
        family = 4 if rank == 3 and scale >= 10 else rank
        x,y = points[0]
        data.write(header.pack(family, weight, len(points), x, y))
        for i,j in points[1:]:
            data.write(step.pack(i-x, j-y, detail[i,j]))
            x,y = i,j
        count += len(points)
        lines += 1
    out = Path("Assets/Map/Rivers.bin")
    with out.open("wb") as f:
        with gzip.GzipFile(filename="", fileobj=f, mode="wb", compresslevel=9, mtime=0) as z:
            z.write(data.getvalue())
    print(f"{lines} reaches, {count} river vertices, {out.stat().st_size} bytes")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache", type=Path, default=Path(".cache"))
    encode(parser.parse_args().cache)
