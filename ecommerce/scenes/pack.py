# Turns the numbered pictures of doors.py into WebP. args: folder, out, quality
import sys, os
from concurrent.futures import ThreadPoolExecutor
from glob import glob
from PIL import Image

folder, out, quality = sys.argv[1], sys.argv[2], int(sys.argv[3])
os.makedirs(out, exist_ok=True)
row = sorted(glob(folder + '/*.jpg'))
def one(n): Image.open(row[n]).convert('RGB').save(f'{out}/{n:03d}.webp', quality=quality, method=6)
with ThreadPoolExecutor(4) as pool: list(pool.map(one, range(len(row))))
print(len(row), 'pictures,', sum(os.path.getsize(f) for f in glob(out + '/[0-9]*.webp')) / 1e6, 'MB')
