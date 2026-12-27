# Cuts the drawn pictures to size and packs them as WebP for the page.
# args: folder of things.py, folder of shopfront.py, public folder of the page
import os, sys
from PIL import Image
THINGS, SHOP, OUT = sys.argv[1], sys.argv[2], sys.argv[3] + '/pictures/'
def save(im, name, q=78):
    im.save(OUT + name + '.webp', quality=q, alpha_quality=90, method=6)
    print(name, im.size, os.path.getsize(OUT + name + '.webp') // 1000, 'KB')
for n in 'potli potli-1 potli-2 potli-3 mini-potli book teddy rings train gift'.split():
    im = Image.open(f'{THINGS}/{n}.png').convert('RGBA')
    im = im.crop(im.getchannel('A').point(lambda v: 255 if v > 40 else 0).getbbox())
    im.thumbnail((240, 240) if n[-1].isdigit() else (560, 560), Image.LANCZOS)
    save(im, n)
for kind in ('books', 'toys', 'gifts'):
    save(Image.open(f'{SHOP}/room-{kind}.png'), 'room-' + kind)
    save(Image.open(f'{SHOP}/leaf-{kind}.png'), 'leaf-' + kind)
for n in ('awning', 'awning-phone'):
    im = Image.open(f'{SHOP}/{n}.png')
    save(im.crop(im.getchannel('A').getbbox()), n)
save(Image.open(f'{SHOP}/party.png').convert('RGB'), 'party', 80)
