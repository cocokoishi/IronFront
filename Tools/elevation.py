"""Resample NOAA ETOPO1 for the 3D war table. Python 3.12 and NumPy."""
from hashlib import sha256
from pathlib import Path
from urllib.request import urlretrieve
from zipfile import ZipFile
import argparse
import gzip
import numpy as np

opts=argparse.ArgumentParser()
opts.add_argument('--cache',type=Path,default=Path('.cache'))
root=opts.parse_args().cache
root.mkdir(exist_ok=True)
source=root/'etopo.zip'
url='https://www.ngdc.noaa.gov/mgg/global/relief/ETOPO1/data/ice_surface/grid_registered/binary/etopo1_ice_g_i2.zip'
if not source.exists():
    urlretrieve(url,source)
if sha256(source.read_bytes()).hexdigest()!='877cbe01350b009583fd3b9c5ea4231e269484fbdaeb513b17b3a1bfdccce1ce':
    raise ValueError('Unexpected ETOPO1 archive')
with ZipFile(source) as z:
    data=np.frombuffer(z.read('etopo1_ice_g_i2.bin'),dtype='<i2').reshape(10801,21601)
# Store a vertex for every two map texels. Average 5x5 minute cells to
# suppress aliasing and clamp below sea level. Quantization is 25 m per unit.
x=np.rint(np.linspace(0,21600,4097)).astype(int)
y=np.rint(np.linspace(6*60,150*60,2305)).astype(int)
z=np.zeros((len(y),len(x)),dtype=np.int32)
for dy in (-2,-1,0,1,2):
    for dx in (-2,-1,0,1,2):
        z+=data[np.ix_(y+dy,(x+dx)%21600)]
heights=np.clip(np.round(z/625),0,255).astype(np.uint8)
Path('Assets/Map/Height.bin').write_bytes(gzip.compress(heights.tobytes(),compresslevel=6,mtime=0))
for lon,lat in ((10,47),(88,28),(-30,0)):
    print(lon,lat,heights[round((84-lat)*16),round((180+lon)*4096/360)]*25,'metres')

