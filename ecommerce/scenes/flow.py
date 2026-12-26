# Measures how things move from each picture of the walk to the next, so the page can draw the movement in between.
# Writes one small map per pair, all in one picture (flow.webp). args: folder. Needs opencv-python-headless and pillow.
import cv2, sys, numpy as np
from concurrent.futures import ThreadPoolExecutor
from glob import glob
from PIL import Image

folder = sys.argv[1]
COLUMNS, LONG, SHORT, RANGE = 16, 96, 54, .2      # the same numbers are in web/src/film.js
STILL = range(110, 114)                           # the glow melts into the shop here: a plain blend, no movement
files = sorted(f for f in glob(folder + '/*.webp') if 'flow' not in f)
grey = [cv2.imread(f, 0) for f in files]
h, w = grey[0].shape
tw, th = (LONG, SHORT) if w > h else (SHORT, LONG)
Y, X = np.mgrid[0:h, 0:w].astype('f4')

def between(n):
    if n in STILL: return np.zeros((th, tw, 2), 'f4')
    dis = cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_MEDIUM)
    a, b = dis.calc(grey[n], grey[n + 1], None), dis.calc(grey[n + 1], grey[n], None)
    m = a / 2 - b / 2
    for _ in range(4):   # settle on the movement as seen from half way between the two
        m = (cv2.remap(a, X - m[..., 0] / 2, Y - m[..., 1] / 2, 1, borderMode=1)
             - cv2.remap(b, X + m[..., 0] / 2, Y + m[..., 1] / 2, 1, borderMode=1)) / 2
    return cv2.resize(cv2.medianBlur(m, 5), (tw, th), interpolation=cv2.INTER_AREA) / (w, h)

cv2.setNumThreads(1)
with ThreadPoolExecutor(3) as pool: maps = list(pool.map(between, range(len(files) - 1)))
sheet = np.full((th * -(-len(maps) // COLUMNS), tw * COLUMNS, 3), 128, 'u1')
for n, m in enumerate(maps):
    y, x = n // COLUMNS * th, n % COLUMNS * tw
    sheet[y:y + th, x:x + tw, :2] = np.clip(np.round(m / RANGE * 127) + 128, 1, 255)
Image.fromarray(sheet).save(folder + '/flow.webp', lossless=True, method=6)
print(len(files), 'pictures, largest movement', max(abs(m).max() for m in maps), 'clipped', np.mean([(abs(m) > RANGE).mean() for m in maps]))
