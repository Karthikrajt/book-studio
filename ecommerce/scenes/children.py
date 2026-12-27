# Cuts Dishu, Ruva and their two friends out of the owner's picture, so they can stand on the page.
# args: folder of the owner's pictures (gift-shop), public folder of the page. Needs: pip install "rembg[cpu]" pillow
import os, sys
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage
from rembg import new_session, remove
picture = Image.open(sys.argv[1] + '/children-animation/children-3d-picture.png').convert('RGB')
OUT = sys.argv[2] + '/pictures/'
mask = remove(picture, session=new_session('birefnet-general-lite'), only_mask=True)
# Where one child ends and the next begins, in pixels of the picture.
MIDDLE = [(1250, 0), (1212, 190), (1166, 224), (1118, 430), (1105, 636), (1083, 652), (1083, 806), (900, 806), (900, 941)]
PARTS = {
    'brothers': ([(0, 0), (838, 0), (838, 941), (0, 941)], 760),
    'friend-girl': ([(824, 0), *MIDDLE[:-2], (824, 812)], 620),
    'friend-boy': ([*MIDDLE, (1672, 941), (1672, 0)], 560),
}
for name, (outline, height) in PARTS.items():
    part = Image.new('L', picture.size)
    ImageDraw.Draw(part).polygon(outline, fill=255)
    alpha = np.array(Image.composite(mask, Image.new('L', picture.size), part))
    pieces, _ = ndimage.label(alpha > 20)
    biggest = np.bincount(pieces.ravel())[1:].argmax() + 1  # drops the small bits of a neighbour
    cut = picture.copy()
    cut.putalpha(Image.fromarray(np.where(pieces == biggest, alpha, 0).astype('uint8')))
    cut = cut.crop(cut.getchannel('A').point(lambda v: 255 if v > 40 else 0).getbbox())
    cut.thumbnail((2000, height), Image.LANCZOS)
    cut.save(f'{OUT}{name}.webp', quality=80, alpha_quality=90, method=6)
    print(name, cut.size, os.path.getsize(f'{OUT}{name}.webp') // 1000, 'KB')
