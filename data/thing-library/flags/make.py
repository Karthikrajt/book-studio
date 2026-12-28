#!/usr/bin/env python3
"""Draws the flag pages (<code>.png) from real flag designs, so that no AI has to guess a flag.

    python3 make.py <folder with 800 x 600 pictures> fr jp ke

The designs are the 4x3 pictures of the npm package flag-icons (MIT licence, Panayiotis Lipiridis), opened in a browser at
800 x 600 and saved as <code>.png. Every colour area gets a black outline; the pole, the clouds, the hills and the flowers
are our own. Pure black is only ever an outline: the black in a flag becomes dark grey, so that the app can tell them apart
when it makes the page to colour.

Needs pillow, numpy and scipy. Look at every new page before you add it to source/7-flags.psv: a small, detailed emblem
comes out wrong, and such a flag is left out."""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd

HERE = os.path.dirname(os.path.abspath(__file__))
WIDTH, HEIGHT = 1024, 1536
LEFT, TOP, FLAG_WIDTH, FLAG_HEIGHT = 150, 130, 800, 600
SKY, LINE = (214, 238, 250), 9


def areas(picture):
    """The flag's own colours, and which of them each dot has."""
    rounded = (picture // 16) * 16 + 8
    _, where, count = np.unique(rounded.reshape(-1, 3), axis=0, return_inverse=True, return_counts=True)
    dots, where, colours = picture.reshape(-1, 3), where.ravel(), []
    for k in np.argsort(-count):
        if count[k] < 288:
            break
        colour = np.median(dots[where == k], axis=0)
        flat = (np.abs(dots - colour).max(1) <= 2).sum() >= 400
        if flat and all(np.abs(colour - c).sum() > 75 for c in colours):
            colours.append(colour)
    colours = np.array(colours)
    label = np.stack([np.abs(picture - c).sum(2) for c in colours], -1).argmin(-1)
    for _ in range(3):  # the soft edge between two colours joins one of them
        label = np.stack([nd.uniform_filter((label == i).astype(np.float32), 7) for i in range(len(colours))], -1).argmax(-1)
    for i in range(len(colours)):  # a speck joins what is around it
        parts, n = nd.label(label == i)
        sizes = nd.sum_labels(np.ones_like(parts), parts, range(1, n + 1)) if n else []
        for j, size in enumerate(sizes, 1):
            if size < 130:
                speck = parts == j
                label[speck] = np.bincount(label[nd.binary_dilation(speck, iterations=3) & ~speck]).argmax()
    return colours, label


def scene():
    """The page around the flag, in colour, and its outlines."""
    page, ink = Image.new("RGB", (WIDTH, HEIGHT), SKY), Image.new("L", (WIDTH, HEIGHT), 0)
    for x, y, k in ((330, 905, 1.0), (720, 1000, .85)):
        mask = Image.new("L", page.size, 0)
        for cx, cy, r in ((0, 0, 48), (58, -26, 60), (124, -4, 50), (62, 18, 52)):
            ImageDraw.Draw(mask).ellipse([x + (cx - r) * k, y + (cy - r) * k, x + (cx + r) * k, y + (cy + r) * k], fill=255)
        page.paste((255, 255, 255), mask=mask)
        cloud = np.asarray(mask) > 0
        lines = np.asarray(ink).copy()
        lines[cloud & ~nd.binary_erosion(cloud, iterations=LINE)] = 255
        ink = Image.fromarray(lines)
    colour, line = ImageDraw.Draw(page), ImageDraw.Draw(ink)

    def shape(kind, box, fill):
        getattr(colour, kind)(box, fill=fill)
        getattr(line, kind)(box, fill=0, outline=255, width=LINE)

    shape("ellipse", [430, 1180, 1500, 2100], (134, 201, 120))
    shape("ellipse", [-500, 1240, 640, 2200], (168, 219, 142))
    for x, y, fill in ((250, 1390, (250, 190, 70)), (470, 1440, (240, 130, 160)), (700, 1330, (250, 220, 90)), (880, 1410, (170, 140, 220))):
        for k in range(5):
            px, py = x + 27 * math.cos(k * 2 * math.pi / 5 - 1.57), y + 27 * math.sin(k * 2 * math.pi / 5 - 1.57)
            shape("ellipse", [px - 22, py - 22, px + 22, py + 22], fill)
        shape("ellipse", [x - 15, y - 15, x + 15, y + 15], (255, 255, 255))
    shape("rectangle", [96, 96, 138, 1330], (196, 164, 120))
    shape("ellipse", [82, 40, 152, 110], (250, 205, 90))
    page = np.asarray(page).copy()
    page[np.asarray(ink) > 127] = 0
    return page


def draw(folder, code):
    picture = np.asarray(Image.open(os.path.join(folder, code + ".png")).convert("RGB")).astype(int)
    colours, label = areas(picture)
    flag = colours[label].astype(np.uint8)
    flag = np.where(flag.max(2, keepdims=True) < 48, np.uint8(52), flag)
    edge = np.zeros(label.shape, bool)
    edge[:-1] |= label[:-1] != label[1:]
    edge[:, :-1] |= label[:, :-1] != label[:, 1:]
    flag[nd.binary_dilation(edge, iterations=3)] = 0
    if code == "np":  # Nepal's flag is not a rectangle: the sky is behind it
        parts, _ = nd.label(label == label[0, -1])
        sky = nd.binary_erosion(parts == parts[0, -1], iterations=4, border_value=1)
        flag[sky] = SKY
        flag[:, :8] = 0
        flag[-8:][~sky[-8:]] = 0
    else:
        flag[:8] = flag[-8:] = 0
        flag[:, :8] = flag[:, -8:] = 0
    page = scene()
    page[TOP:TOP + FLAG_HEIGHT, LEFT:LEFT + FLAG_WIDTH] = flag
    Image.fromarray(page).quantize(48, dither=0).save(os.path.join(HERE, code + ".png"), optimize=True)


if __name__ == "__main__":
    for name in sys.argv[2:]:
        draw(sys.argv[1], name)
