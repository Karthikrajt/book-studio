# Makes the pictures of the first screen from the owner's three pictures (scene-wide.png, scene-tall.png, door.png).
# One round-topped door can't fill an arched doorway in two halves, so each half is built again from the wood, glass and
# handle of the door picture: a straight door cut along the doorway's arch, with a rail that follows the arch.
# args: folder of the three pictures, public folder of the page
import os, sys
import numpy as np
from PIL import Image
IN, OUT = sys.argv[1] + '/', sys.argv[2] + '/pictures/'
# The doorway in each scene, in pixels: left, right, top, where the arch begins, ground. The page has the same numbers (styles.css).
WAY = {'wide': (687, 1254, 111, 306, 756), 'tall': (209, 713, 717, 926, 1334)}
door = np.asarray(Image.open(IN + 'door.png').convert('RGB')).astype(np.float32)
L, R, W = 210, 810, 600   # the door in door.png
RAIL = 86                 # the arched rail with its shaded inner edge

def straight(high):
    """The door without its round top: the lower part, then rows of panes as high as needed."""
    parts, rest = [door[645:1487, L:R]], high - 842
    row = door[419:645, L:R].copy()
    other = row.copy(); other[:, 92:512] = row[:, 92:512][:, ::-1]
    while rest > 0:
        parts.insert(0, (row if len(parts) % 2 else other)[-min(rest, 226):]); rest -= 226
    return np.concatenate(parts)

def leaf(name, scale):
    left, right, top, spring, ground = WAY[name]
    half = (right - left) / 2
    k = W / half
    high, rise = round((ground - top) * k), (spring - top) * k
    d = straight(high)
    y, x = np.mgrid[0:high, 0:W].astype(np.float32)
    up = np.maximum(rise - y, 0)
    r = np.hypot(x, up); e = np.hypot(x / W, up / rise)
    inside = (1 - e) * r / np.maximum(e, 1e-3)      # how far a point lies inside the arch
    along = np.arctan2(up, x) * (W + rise) / 2
    clean = door[440:610]                            # plain wood without a joint, there and back again
    v = along % 340; v = np.where(v >= 170, 339 - v, v).astype(int).clip(0, 169)
    u = (R - 3 - inside).clip(R - RAIL - 4, R - 3).astype(int)
    rail = (up > 0) & (inside < RAIL)
    d = np.where(rail[..., None], clean[v, u], d)
    d = d * np.where((up > 0) & (inside >= RAIL), 1 - 0.35 * np.exp(-(inside - RAIL) / 9), 1)[..., None]   # the rail's shadow on the glass
    d *= (1 - 0.45 * np.exp(-x / 3.5))[..., None]    # the gap between the two doors
    d *= np.array([1.02, 0.87, 0.87])                # the blue of the doorway
    a = np.where(up > 0, (inside + 0.5).clip(0, 1), 1) * 255
    im = Image.fromarray(np.dstack([d, a]).clip(0, 255).astype(np.uint8), 'RGBA')
    return im.resize((round(half * scale), round((ground - top) * scale)), Image.LANCZOS)

def save(im, name, q):
    im.save(OUT + name + '.webp', quality=q, alpha_quality=90, method=6)
    print(name, im.size, os.path.getsize(OUT + name + '.webp') // 1000, 'KB')
save(leaf('wide', 1.4), 'door-wide', 80)
save(leaf('tall', 1.2), 'door-tall', 80)
for name, scene in (('scene-wide', Image.open(IN + 'scene-wide.png')), ('scene-tall', Image.open(IN + 'scene-tall.png').crop((0, 0, 941, 1560)))):
    scene = scene.convert('RGB')
    save(scene, name, 76)     # for older browsers
    scene.save(OUT + name + '.avif', quality=54, speed=4)
    print(name, os.path.getsize(OUT + name + '.avif') // 1000, 'KB as AVIF')
if len(sys.argv) > 3:   # a look at the closed doors
    for name in WAY:
        s = Image.open(IN + f'scene-{name}.png').convert('RGBA'); l, r, t, _, g = WAY[name]
        d = leaf(name, 1); s.alpha_composite(d, (r - d.width, t)); s.alpha_composite(d.transpose(Image.FLIP_LEFT_RIGHT), (l, t)); s.convert('RGB').save(f'{sys.argv[3]}/closed-{name}.png')
