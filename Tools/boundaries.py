"""Precompute the two closest *other* districts for each atlas texel.

The 3D shader resolves controllers at draw time. Frontier widths therefore
follow changes of occupation without resampling millions of texels per day.
Run after atlas.py with NumPy and SciPy. No art or remote inputs required.
"""
from pathlib import Path
import gzip
import numpy as np
from scipy.ndimage import distance_transform_edt, find_objects, gaussian_filter

ROOT = Path(__file__).resolve().parents[1] / "Assets" / "Map"
TILE, PAD = 256, 11
FAR = 31 << 16
territory = np.frombuffer(gzip.decompress((ROOT / 'Territory.bin').read_bytes()),
                          dtype='<u2').reshape(4608, 8192)
if territory.max() >= 32640:
    raise ValueError("Land palette exhausted")
height, width = territory.shape
out = np.full((height, width, 2), FAR, dtype='<u4')


def bounds(src, n, pad):
    return slice(max(0, src.start - pad), min(n, src.stop + pad))


def distances(grid):
    # Restrict transforms to the padded local extents of each nearby district.
    # Zero is ocean and is an ordinary neighbor for shoreline drawing.
    best = np.full((*grid.shape, 2), FAR, dtype='<u4')
    h, w = grid.shape
    regions = find_objects(grid + 1)
    if sum(box is not None for box in regions) < 2:
        return best
    for i, box in enumerate(regions):
        if box is None:
            continue
        tile = (bounds(box[0], h, PAD), bounds(box[1], w, PAD))
        mask = grid[tile] == i
        # A signed distance places the frontier between texel centers.
        # Mild smoothing removes grid steps while retaining narrow isthmuses.
        distance = distance_transform_edt(~mask) - distance_transform_edt(mask)
        distance += np.where(mask, .5, -.5)
        distance = gaussian_filter(distance, .72, mode='nearest', truncate=3)
        quantized = np.clip(np.rint(distance * 4), 0, 31).astype('<u4')
        candidate = (quantized << 16) | i
        candidate[mask | (quantized == 31)] = FAR
        first, second = best[tile].transpose(2, 0, 1)
        np.minimum(second, np.maximum(first, candidate), out=second)
        np.minimum(first, candidate, out=first)
    return best


for y in range(0, height, TILE):
    for x in range(0, width, TILE):
        ys = bounds(slice(y, y + TILE), height, PAD)
        xs = bounds(slice(x, x + TILE), width, PAD)
        grid = territory[ys, xs]
        if grid.min() == grid.max():
            continue
        dy, dx = y - ys.start, x - xs.start
        out[y:y + TILE, x:x + TILE] = distances(grid)[dy:dy + TILE, dx:dx + TILE]
    print(f"Rows {y + TILE} / {height}", flush=True)

for layer in out.transpose(2, 0, 1):
    assert not np.any(((layer & 65535) == territory) & (layer < FAR))
assert np.all(out[:, :, 0] <= out[:, :, 1])
# Store the IDs separately for better compression. They are sampled without
# interpolation. Distances are quarter-texel samples up to the outer radius.
for filename,values in [('Boundaries',out.astype('<u2')),('Insets',(out>>16).astype('u1'))]:
    dest = ROOT / (filename+'.bin')
    dest.write_bytes(gzip.compress(values.tobytes(), compresslevel=6, mtime=0))
    print(dest.name, dest.stat().st_size, "bytes")
