# Cuts Grandpa and Grandma out of the owner's two pictures of them (src/BookStudio.Infrastructure/Characters/Pictures) and gives
# Grandpa and the little boy an arm of its own, so the page can let them wave. Nothing is drawn new. Also packs the drawings of new_year.py.
# args: folder with the drawings, public folder of the page. Needs: pip install "rembg[cpu]" pillow
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from rembg import new_session, remove
DRAWN, OUT = sys.argv[1], sys.argv[2] + '/pictures/'
OWN = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../src/BookStudio.Infrastructure/Characters/Pictures/')


def save(name, cut, size, quality=80):
    cut.thumbnail(size, Image.LANCZOS)
    cut.save(f'{OUT}{name}.webp', quality=quality, alpha_quality=90, method=6)
    print(name, cut.size, os.path.getsize(f'{OUT}{name}.webp') // 1000, 'KB')


def part(picture, outline, soft=0.8):
    """The picture inside the outline, with a soft edge."""
    shape = Image.new('L', picture.size)
    ImageDraw.Draw(shape).polygon(outline, fill=255)
    alpha = np.minimum(np.array(picture.getchannel('A')), np.array(shape.filter(ImageFilter.GaussianBlur(soft))))
    out = picture.copy()
    out.putalpha(Image.fromarray(alpha))
    return out


def without(picture, outline, soft=0.8):
    shape = Image.new('L', picture.size, 255)
    ImageDraw.Draw(shape).polygon(outline, fill=0)
    alpha = np.minimum(np.array(picture.getchannel('A')), np.array(shape.filter(ImageFilter.GaussianBlur(soft))))
    out = picture.copy()
    out.putalpha(Image.fromarray(alpha))
    return out


def off_white(name, session):
    """Cut out of a white page: the white that shines through the edge is taken out again."""
    picture = Image.open(f'{OWN}{name}-full-body.jpg').convert('RGB')
    a = np.array(remove(picture, session=session, only_mask=True)).astype('float32') / 255
    a = np.clip((a - 0.12) / 0.86, 0, 1)
    colour = np.array(picture).astype('float32')
    colour = np.clip((colour - 255 * (1 - a[..., None])) / np.maximum(a[..., None], 0.25), 0, 255)
    return Image.fromarray(np.dstack([colour, a * 255]).astype('uint8'), 'RGBA')


session = new_session('birefnet-general-lite')
BOX = (330, 40, 696, 984)  # the same box for the body and the arm, so they fit on top of each other
grandpa = off_white('grandpa', session)
save('ny-grandpa', without(grandpa, [(320, 190), (415, 190), (415, 236), (434, 243), (434, 256), (412, 300), (408, 346), (320, 346)]).crop(BOX), (900, 760))
save('ny-grandpa-arm', part(grandpa, [(320, 190), (415, 190), (415, 236), (434, 243), (434, 256), (412, 300), (404, 340), (398, 364), (384, 374), (366, 368), (320, 346)]).crop(BOX), (900, 760))
save('ny-grandma', off_white('grandma', session).crop((334, 40, 690, 984)), (900, 760))
little = Image.open(OUT + 'friend-little.webp').convert('RGBA')
save('ny-little', without(little, [(0, 120), (60, 120), (60, 155), (77, 163), (80, 172), (77, 205), (77, 283), (0, 283)]), (900, 520), 84)
save('ny-little-arm', part(little, [(0, 120), (60, 120), (60, 155), (77, 163), (80, 172), (76, 205), (82, 222), (87, 234), (91, 280), (72, 283), (0, 283)]), (900, 520), 84)
for name, box, size, quality in [('land', None, (1400, 1300), 78), ('cloud', None, (420, 300), 78), ('moon', None, (380, 380), 80)]:
    drawn = Image.open(f'{DRAWN}/{name}.png')
    save(f'ny-{name}', drawn.crop(drawn.getbbox()), size, quality)
