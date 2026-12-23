"""Encode Natural Earth MultiLineStrings as geographic strokes for the 3D terrain.

Use the same cache as atlas.py. Does not change the administrative atlas or
the tactical cell geometry. All coordinates use the game map projection.
"""
import argparse
import gzip
from hashlib import sha256
import io
import json
from pathlib import Path
import struct
from urllib.request import urlretrieve

NAME = 'ne_50m_rivers_lake_centerlines.geojson'
HASH = 'f286e0ce978fde999ca2d7a78c764be08542e19b63cded52b05c12d5173ccc51'
URL = 'https://raw.githubusercontent.com/nvkelso/natural-earth-vector/v5.1.2/geojson/' + NAME

parser = argparse.ArgumentParser()
parser.add_argument('--cache', type=Path, default=Path('.cache'))
args = parser.parse_args()
args.cache.mkdir(exist_ok=True, parents=True)
file = args.cache / NAME
if not file.exists():
    urlretrieve(URL, file)
raw = file.read_bytes()
if sha256(raw).hexdigest() != HASH:
    raise ValueError('Unexpected Natural Earth river data')
data = io.BytesIO()
count = 0
for item in json.loads(raw)['features']:
    props = item['properties']
    if 'Lake' in props['featurecla']:
        continue
    for line in item['geometry']['coordinates']:
        if len(line) < 2:
            continue
        count += len(line)
        data.write(struct.pack('<BH', int(props['scalerank']), len(line)))
        for lon, lat, *_ in line:
            data.write(struct.pack('<ff', (lon + 180) * 8192/360, (84-lat)*32))
out = Path('Assets/Map/Rivers.bin')
out.write_bytes(gzip.compress(data.getvalue(), compresslevel=7, mtime=0))
print(f'{count} river vertices, {out.stat().st_size} bytes')
