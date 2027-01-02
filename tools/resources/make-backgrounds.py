#!/usr/bin/env python3
"""Draws the pictures in resources/backgrounds/, which the desktop can show behind its windows.
Usage: make-backgrounds.py FOLDER [NAME...]

It needs NumPy, Pillow, pycairo and rsvg-convert. The results are in the repository, so "make" does not need this. Each picture always comes out
the same, because the random numbers begin with fixed seeds.
"""
import io
import math
import random
import subprocess
import sys
from pathlib import Path

import cairo
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

W, H = 2560, 1600
Y, X = np.mgrid[0:H, 0:W].astype(np.float32)


# ---- Tools. A picture is an array of H x W x 3 numbers from 0 to 1, and a mask has one number for each pixel.

def colour(text):
    return np.array([int(text[i:i + 2], 16) / 255 for i in (0, 2, 4)], np.float32)


def vertical(stops, top=0, bottom=H):
    """A gradient from top to bottom: [(0, "112233"), ..., (1, "445566")]"""
    at = np.clip((np.arange(H) - top) / (bottom - top), 0, 1)
    rows = np.stack([np.interp(at, [s for s, _ in stops], [colour(c)[i] for _, c in stops]) for i in range(3)], 1)
    return np.repeat(rows[:, None, :], W, 1).astype(np.float32)


def put(image, what, mask):
    """Lays a colour or another picture over this one."""
    what = colour(what) if isinstance(what, str) else what
    image += (what - image) * mask[..., None]


def light(image, what, mask):
    """Adds light, which makes things brighter without going over white."""
    image += (1 - image) * colour(what) * np.clip(mask, 0, 1)[..., None]


def glow(x, y, radius, power=2.0):
    return np.exp(-(((X - x) ** 2 + (Y - y) ** 2) / radius ** 2) ** (power / 2))


def resize(array, width, height):
    return np.asarray(Image.fromarray(array.astype(np.float32)).resize((width, height), Image.BICUBIC))


def noise(seed, across, down, octaves=5, fade=0.5):
    """Clouds of random brightness, from 0 to 1. ACROSS and DOWN say how many of the largest ones there are."""
    chance, total = np.random.default_rng(seed), np.zeros((H, W), np.float32)
    for n in range(octaves):
        wide, high = min(int(across * 2 ** n) + 3, W), min(int(down * 2 ** n) + 3, H)
        total += resize(chance.random((high, wide)), W, H) * fade ** n
    return np.clip((total - total.min()) / (total.max() - total.min()), 0, 1)


def line(seed, waves, octaves=8, fade=0.5):
    """A random line from -1 to 1, one number for each column"""
    chance, at, total = np.random.default_rng(seed), np.arange(W) / W, np.zeros(W)
    for n in range(octaves):
        points = chance.uniform(-1, 1, int(waves * 2 ** n) + 4)
        place = at * waves * 2 ** n
        left, part = place.astype(int), place % 1
        part = part * part * (3 - 2 * part)
        total += (points[left] * (1 - part) + points[left + 1] * part) * fade ** n
    return total / np.abs(total).max()


def below(heights):
    """The mask of everything under a line"""
    return np.clip(Y - heights[None, :].astype(np.float32) + 0.5, 0, 1)


def shape(draw):
    """The mask of what a function draws with cairo"""
    surface = cairo.ImageSurface(cairo.FORMAT_A8, W, H)
    context = cairo.Context(surface)
    draw(context)
    surface.flush()
    return np.frombuffer(surface.get_data(), np.uint8).reshape(H, surface.get_stride())[:, :W].astype(np.float32) / 255


def polygon(context, points):
    context.move_to(*points[0])
    for point in points[1:]:
        context.line_to(*point)
    context.close_path()
    context.fill()


def blur(mask, radius):
    """Good enough for light: smaller, and then larger again"""
    small = Image.fromarray(mask.astype(np.float32)).resize((max(2, int(W / radius)), max(2, int(H / radius))), Image.BOX)
    return np.asarray(small.resize((W, H), Image.BICUBIC))


def stars(image, seed, count, lowest, brightness=1.0):
    chance, sky = np.random.default_rng(seed), np.zeros((H, W), np.float32)
    for _ in range(count):
        x, y = int(chance.uniform(2, W - 3)), int(chance.uniform(2, lowest) * chance.uniform(0.3, 1))
        bright, size = chance.random() ** 4, chance.random()
        sky[y:y + 2, x:x + 2] = np.maximum(sky[y:y + 2, x:x + 2], 0.25 + 0.75 * bright)
        if size > 0.985:
            near = sky[y - 2:y + 4, x - 2:x + 4]
            near[2:4, :] = np.maximum(near[2:4, :], 0.5)
            near[:, 2:4] = np.maximum(near[:, 2:4], 0.5)
    light(image, "f0f4ff", sky * brightness)


def pines(seed, ground, count, small, large, lowest=0, where=lambda x: True):
    """Firs on a line. Those further down are larger. WHERE gets a place from 0 to 1, and says whether trees can be there."""
    chance = random.Random(seed)

    def draw(context):
        trees = sorted((chance.random() ** 0.7, chance.uniform(-40, W + 40)) for _ in range(count))
        for depth, x in trees:
            if not where(x / W):
                continue
            high = small + (large - small) * depth * chance.uniform(0.75, 1.2)
            y = ground[int(min(max(x, 0), W - 1))] + 12 + depth * lowest
            wide = high * chance.uniform(0.17, 0.23)
            layers = max(5, int(high / 16))
            points, other = [(x, y - high)], []
            for n in range(layers):
                part = (n + 1) / layers
                reach = wide * part ** 0.85 * chance.uniform(0.8, 1.12)
                level = y - high + high * 0.95 * part
                points += [(x + reach, level), (x + reach * 0.5, level - high * 0.02)]
                other += [(x - reach * chance.uniform(0.9, 1.1), level), (x - reach * 0.5, level - high * 0.02)]
            polygon(context, points + [(x + high * 0.015, y - high * 0.06), (x + high * 0.015, y + 4),
                                          (x - high * 0.015, y + 4), (x - high * 0.015, y - high * 0.06)] + other[::-1])
    return shape(draw)


def mountain(image, heights, lit, dark, sun, snow=None, seed=1, haze=None):
    """A mountain with sides in the light and in the dark, and perhaps snow at the top"""
    rough = noise(seed, 14, 7, 6, 0.6)
    # Ridges that run down from the top and bend a little
    bend = (noise(seed + 1, 5, 4, 5, 0.55) - 0.5) * 520
    down = Y - heights[None, :]
    ridges, chance = np.zeros((H, W), np.float32), np.random.default_rng(seed)
    for n, size in enumerate((300, 120, 46)):
        at = (X + bend * (0.9 - 0.2 * n) + sun * down * 0.42 * (-1) ** n) / size
        high = chance.random(4000).astype(np.float32)
        place = np.floor(at).astype(int) + 2000
        ridges += np.clip((at % 1 - 0.3 - 0.4 * high[place]) * 7, -1, 1) * (0.5, 0.32, 0.18)[n]
    slope = 0.5 + 0.5 * sun * ridges
    across = np.gradient(np.convolve(np.pad(heights, 30, "edge"), np.ones(61) / 61, "valid"))
    side = np.clip(0.5 * slope + 0.5 * np.clip(0.5 - sun * across[None, :] * 0.9, 0, 1), 0, 1)
    picture = colour(dark) + (colour(lit) - colour(dark)) * side[..., None]
    if snow:
        depth = Y - heights[None, :]
        cover = np.clip((snow - depth + (rough - 0.5) * snow * 2.6 - (heights[None, :] - heights.min()) * 0.9) / 14, 0, 1)
        white = colour("8fa6cc") + (colour("fdf7f2") - colour("8fa6cc")) * side[..., None]
        picture += (white - picture) * cover[..., None]
    if haze:
        depth = np.clip((Y - heights[None, :]) / haze[1], 0, 1) * haze[2]
        picture += (colour(haze[0]) - picture) * depth[..., None]
    put(image, picture, below(heights))


def reflect(image, shore, strength, tint, seed, ripple=10):
    """Turns everything under SHORE into water."""
    down = np.arange(H - shore)
    wave = noise(seed, 5, 130, 4, 0.55)[shore:] - 0.5
    rows = np.clip(shore - 1 - down[:, None] * 1.0 + wave * (ripple + down[:, None] * 0.05) * 2, 0, shore - 1).astype(int)
    columns = np.clip(X[shore:] + wave * (4 + down[:, None] * 0.04), 0, W - 1).astype(int)
    mirror = image[rows, columns]
    image[shore:] = mirror * strength + colour(tint) * (1 - strength) * (0.9 + wave[..., None] * 0.35)


# ---- Nature

def mountains():
    """Mountains at sunset, drawn in units of 1/1600 of the width and then made smaller, for smooth edges"""
    unit = 3.2
    wide, high = int(1600 * unit), int(1000 * unit)
    mix = lambda a, b, t: tuple(int(p + (q - p) * t) for p, q in zip(a, b))
    place = lambda points: [(x * unit, y * unit) for x, y in points]
    picture = Image.new("RGB", (wide, high))
    pen = ImageDraw.Draw(picture)
    for y in range(high):
        pen.line((0, y, wide, y), fill=mix((38, 52, 110), (255, 176, 110), min(1, y / unit / 620) ** 1.3))
    halo = Image.new("L", (1600, 1000))
    ImageDraw.Draw(halo).ellipse((960, 360, 1240, 640), fill=255)
    halo = halo.filter(ImageFilter.GaussianBlur(60)).resize((wide, high), Image.BICUBIC)
    picture.paste((255, 225, 160), mask=halo)
    pen = ImageDraw.Draw(picture)
    pen.ellipse([n * unit for n in (1045, 445, 1155, 555)], fill=(255, 244, 214))
    for n, (base, size, tint) in enumerate(((560, 90, (138, 108, 140)), (650, 80, (96, 82, 122)), (740, 70, (60, 62, 98)), (830, 50, (34, 42, 66)))):
        chance = random.Random(n + 11)
        waves = [(chance.random() * 6.28, chance.uniform(0.6, 1.4)) for _ in range(9)]
        edge = [(x, base - sum(size / (k + 1) ** 0.9 * math.sin(x / 1600 * 6.28 * (k + 1) * f + p) for k, (p, f) in enumerate(waves)))
                for x in range(0, 1604, 2)]
        pen.polygon(place([(0, 1000)] + edge + [(1600, 1000)]), fill=tint)
    chance = random.Random(5)
    for _ in range(260):
        x, y, size = chance.randrange(1600), chance.randrange(880, 1010), chance.randrange(50, 130)
        pen.polygon(place([(x, y - size), (x - size // 4, y), (x + size // 4, y)]), fill=mix((12, 20, 30), (22, 34, 40), chance.random()))
    return np.asarray(picture.resize((W, H), Image.LANCZOS)).astype(np.float32) / 255


def mountain_lake():
    image = vertical([(0, "2a4d86"), (0.45, "7fa6cf"), (0.75, "f3cfae"), (1, "ffdcae")], 0, 900)
    light(image, "ffe2b0", glow(1830, 760, 620) * 0.75)
    clouds = np.clip((noise(3, 4, 11, 6, 0.55) - 0.52) * 3.2, 0, 1) * np.clip(1 - Y / 760, 0, 1) ** 0.6
    put(image, "ffeede", clouds * 0.75)
    far = 760 - 90 * line(21, 5) - 40
    mountain(image, far, "a9b4cf", "8795ba", -1, seed=31, haze=("f0d3bd", 260, 0.7))
    peaks = 700 - 250 * line(8, 3.1, 9, 0.52) - 180 * np.exp(-((np.arange(W) - 900) / 420) ** 2)
    mountain(image, peaks, "8b88a0", "3d4a70", 1, snow=300, seed=41, haze=("c8b6bd", 620, 0.55))
    near = 960 - 90 * line(15, 3, 7)
    mountain(image, near, "53705f", "233f45", 1, seed=51, haze=("a9a9a6", 300, 0.25))
    shore = 1080
    put(image, "16302f", pines(5, np.full(W, 1060.0) - 30 * line(6, 4), 420, 50, 120, 20))
    image[shore:] = 0
    reflect(image, shore, 0.72, "25486a", 7)
    light(image, "ffe9c8", np.clip(noise(77, 6, 260, 3, 0.6) - 0.7, 0, 1) * 2.0 * glow(1830, 1180, 520) * (Y > shore))
    bank = 1500 - 60 * line(19, 2.2) - 130 * (np.abs(np.arange(W) / W - 0.5) * 2) ** 2.4
    put(image, vertical([(0, "20352c"), (1, "0c1714")], 1300, H), below(bank))
    put(image, "0d1c1a", pines(9, bank, 70, 180, 430, 60, lambda x: abs(x - 0.5) > 0.27))
    return image


def misty_forest():
    image = vertical([(0, "cfe0dc"), (0.6, "e9ecdd"), (1, "b9cec4")])
    light(image, "fff3c9", glow(1750, 330, 700) * 0.9)
    colours = ["b4cbc4", "93b1aa", "6f938d", "4c726d", "2d504d", "153330", "081b1b"]
    for n, tint in enumerate(colours):
        ground = 560 + n * 165 - (90 - n * 4) * line(60 + n, 2.4, 6)
        mask = np.maximum(below(ground), pines(70 + n, ground, (200, 150, 100, 70, 46, 30, 20)[n], 60 + n * 38, 170 + n * 75, 20))
        put(image, tint, mask)
        mist = np.clip((Y - ground[None, :] + 50) / (190 + n * 10), 0, 1) * (0.75 + 0.6 * noise(90 + n, 3, 4, 4))
        put(image, "e2e9dc", np.clip(mist, 0, 1) * mask * (1.0 - n * 0.13))
    angle = np.arctan2(Y + 300, X - 1900)
    rays = np.clip(np.sin(angle * 46) * 0.5 + np.sin(angle * 101 + 1) * 0.35 - 0.1, 0, 1)
    light(image, "fff0bd", rays * np.clip(1 - Y / 1350, 0, 1) * glow(1700, 300, 1250) * 0.38)
    return image


def moonlit_sea():
    image = vertical([(0, "070d24"), (0.55, "1a2f5c"), (1, "4d6f9c")], 0, 980)
    stars(image, 4, 1500, 800, 0.9)
    clouds = np.clip((noise(12, 3.5, 13, 6, 0.56) - 0.5) * 2.6, 0, 1) * np.clip((Y - 200) / 500, 0, 1)
    moon = (1680, 400)
    light(image, "c9dcff", glow(*moon, 560, 1.1) * 0.55)
    disc = np.clip(112 - np.hypot(X - moon[0], Y - moon[1]), 0, 1)
    put(image, colour("f7f3e4") * (0.86 + 0.14 * noise(6, 26, 16, 4)[..., None]), disc)
    edge = np.clip(clouds * 1.2, 0, 1)
    put(image, (colour("31497a") + glow(*moon, 620)[..., None] * colour("7f93b8")), edge * 0.85)
    horizon = 980
    deep = vertical([(0, "3c5d8c"), (0.18, "1d3a66"), (1, "050d20")], horizon, H)
    put(image, deep, (Y >= horizon).astype(np.float32))
    down = np.clip((Y - horizon) / (H - horizon), 0, 1)
    near = np.zeros((H, W), np.float32)
    for n, (across, high) in enumerate(((60, 300), (28, 130), (11, 48))):      # small waves far away, and large ones near
        layer = noise(100 + n, across, high, 3, 0.55)
        near += layer * np.clip(1 - np.abs(down * 2 - n) * 1.1, 0, 1)
    light(image, "7fa3d8", np.clip(near - 0.52, 0, 1) * 1.1 * (Y >= horizon))
    path = np.exp(-((X - moon[0]) / (90 + down * 420)) ** 2)
    light(image, "fff6dc", np.clip((near - 0.43) * 6, 0, 1) * path * (1 - 0.35 * down) * (Y >= horizon))
    cliff = 940 + 700 * np.clip((np.arange(W) - 60) / 620, 0, 1) ** 1.7 - 26 * line(33, 9, 7)
    put(image, "04091a", below(cliff))

    def lighthouse(context):
        polygon(context, [(196, 960), (212, 690), (258, 690), (274, 960)])
        polygon(context, [(200, 692), (200, 678), (270, 678), (270, 692)])
        polygon(context, [(214, 642), (235, 610), (256, 642)])
        context.rectangle(219, 642, 32, 38)
        context.fill()
    put(image, "0b1530", shape(lighthouse))
    beam = shape(lambda context: polygon(context, [(235, 656), (1500, 500), (1500, 690)]))
    light(image, "fff0b8", beam * np.exp(-(X - 235) / 520) * 0.5 * (X > 235))
    light(image, "fff0b8", glow(235, 660, 60) * 0.9 + glow(235, 660, 17) * 0.9)
    return image


def flower_meadow():
    image = vertical([(0, "3f86cf"), (0.6, "9dcbee"), (1, "e6f3f4")], 0, 900)
    heap = noise(23, 4, 5, 7, 0.55) * np.clip(1.15 - np.abs(Y - 380) / 520, 0, 1)
    cover = np.clip((heap - 0.47) * 5, 0, 1)
    shade = np.clip((heap - np.roll(heap, 46, 0)) * 2.4 + 0.62, 0, 1)
    put(image, colour("b4cbe3") + (colour("ffffff") - colour("b4cbe3")) * shade[..., None], cover * 0.95)
    for n, (base, size, top, low) in enumerate(((820, 70, "8fb4b6", "a9c9bb"), (910, 80, "5f9a7c", "8dbb7d"),
                                                (1010, 90, "4f9050", "8fc35a"))):
        hill = base - size * line(40 + n, 2.3, 4, 0.4)
        put(image, vertical([(0, top), (1, low)], base - size, base + 220), below(hill))
        if n:
            put(image, ("3f7a63", "2f6b3c")[n - 1], pines(44 + n, hill, 60 * n, 26 + 10 * n, 60 + 22 * n, 24))
    ground = 1110 - 46 * line(48, 1.6, 3, 0.4)
    put(image, vertical([(0, "93c84f"), (0.35, "5ea53b"), (1, "245f27")], 1090, H), below(ground))
    light(image, "f4f7a8", np.clip(noise(49, 7, 30, 5, 0.6) - 0.5, 0, 1) * 0.8 * below(ground))
    chance = random.Random(7)
    surface = cairo.ImageSurface(cairo.FORMAT_ARGB32, W, H)
    context = cairo.Context(surface)
    petals = ("f05a5a", "ffffff", "ffd23f", "b57be0", "ff8fb8", "6b8cff")
    for depth in sorted(chance.random() ** 0.8 for _ in range(3000)):
        x, y = chance.uniform(-20, W + 20), 1120 + depth * 530
        size = 1.6 + depth ** 2 * 17
        green = colour(chance.choice(("2f7a2c", "4c9a35", "7dbb45", "1f5f26")))
        context.set_source_rgb(*map(float, green[::-1]))            # cairo has blue first
        for _ in range(4):
            lean = chance.uniform(-1, 1) * size * 1.6
            context.set_line_width(0.5 + depth * 3)
            context.move_to(x + chance.uniform(-size, size) * 2, y + size * 4)
            context.rel_curve_to(0, -size * 2, lean / 2, -size * 3, lean, -size * chance.uniform(3, 6.5))
            context.stroke()
        if chance.random() < 0.62:
            tint = colour(petals[min(int(abs(chance.gauss(0, 2))), 5)])
            context.set_source_rgb(*map(float, tint[::-1]))
            turn = chance.random()
            for n in range(5):
                angle = (n + turn) * math.tau / 5
                context.arc(x + math.cos(angle) * size * 0.62, y + math.sin(angle) * size * 0.45, size * 0.46, 0, math.tau)
                context.fill()
            context.set_source_rgb(0.25, 0.75, 1.0)
            context.arc(x, y, size * 0.3, 0, math.tau)
            context.fill()
    surface.flush()
    drawn = np.frombuffer(surface.get_data(), np.uint8).reshape(H, W, 4).astype(np.float32) / 255
    image = image * (1 - drawn[..., 3:]) + drawn[..., :3]
    return image


def northern_lights():
    image = vertical([(0, "050a1c"), (0.6, "0b2238"), (1, "1a4450")], 0, 1050)
    stars(image, 9, 2200, 1000)
    at = np.arange(W)
    for n, (base, size, tint, top) in enumerate(((820, 130, "2ee59a", "7a4fe0"), (640, 160, "39f0b0", "9a4fd0"), (930, 70, "28c890", "3a8fd0"))):
        foot = base - size * line(140 + n, 2.2, 3, 0.45)
        high = 420 + 190 * line(150 + n, 6, 4, 0.6)
        up = (foot[None, :] - Y) / high[None, :]
        folds = 0.45 + 0.55 * np.clip(0.5 + 0.5 * line(160 + n, 46, 4, 0.7), 0, 1)[None, :]
        curtain = np.where(up > 0, np.exp(-up * 2.1) * np.clip(up * 9, 0, 1), np.exp(up * 26) * 0)
        bright = curtain * folds * (0.55 + 0.45 * line(170 + n, 3, 2)[None, :]) * (0.95, 0.75, 0.5)[n]
        light(image, tint, bright)
        light(image, top, np.clip(np.where(up > 0, np.exp(-((up - 0.95) / 0.55) ** 2), 0), 0, 1) * folds * 0.34)
    peaks = 1010 - 170 * line(61, 4, 9, 0.52)
    mountain(image, peaks, "5f8c9c", "14283c", 1, snow=260, seed=62, haze=("1c4a55", 420, 0.6))
    hills = 1160 - 50 * line(63, 2, 5)
    put(image, vertical([(0, "7fb3b8"), (0.4, "41707f"), (1, "132a3c")], 1110, H), below(hills))
    light(image, "39e0a0", glow(1200, 1230, 900) * 0.18 * below(hills))
    put(image, "081420", pines(64, hills, 130, 50, 120, 30))
    front = 1430 - 70 * line(65, 2.6, 5) + 50 * np.cos((at / W - 0.5) * math.tau)
    put(image, vertical([(0, "3f6b7c"), (1, "0c1c2c")], 1380, H), below(front))
    put(image, "040b14", pines(66, front, 46, 170, 420, 60))
    hut = (1500, 1228)
    put(image, "0a1420", shape(lambda c: (polygon(c, [(hut[0] - 62, hut[1]), (hut[0] - 62, hut[1] - 44), (hut[0] + 62, hut[1] - 44), (hut[0] + 62, hut[1])]))))
    put(image, "b9d8da", shape(lambda c: polygon(c, [(hut[0] - 82, hut[1] - 38), (hut[0], hut[1] - 104), (hut[0] + 82, hut[1] - 38)])))
    window = shape(lambda c: (c.rectangle(hut[0] - 34, hut[1] - 32, 24, 20), c.rectangle(hut[0] + 12, hut[1] - 32, 24, 20), c.fill()))
    put(image, "ffd27a", window)
    light(image, "ffb040", glow(hut[0], hut[1] - 16, 110) * 0.5)
    return image


def desert_dunes():
    image = vertical([(0, "3c2a63"), (0.4, "a24a7c"), (0.75, "f58a5c"), (1, "ffd08a")], 0, 900)
    stars(image, 14, 500, 420, 0.6)
    sun = (900, 800)
    light(image, "ffd690", glow(*sun, 620, 1.3) * 0.7)
    put(image, "fff2cf", np.clip(105 - np.hypot(X - sun[0], Y - sun[1]), 0, 1))
    tints = (("e08a62", "a04f5c"), ("d87c50", "7d3a50"), ("c4673f", "592a45"), ("a84f33", "3a1d38"))
    for n, (lit, dark) in enumerate(tints):
        ridge = 880 + n * 165 - (60 + 32 * n) * line(200 + n, 1.5 + 0.2 * n, 3, 0.36)
        crest = 200 + 150 * n
        slope = np.gradient(ridge)
        edge = ridge[None, :] + crest * (0.25 + 0.75 * np.clip(0.5 + 0.5 * line(210 + n, 2, 3, 0.4), 0, 1))[None, :] * (0.5 + X / W * 0.4)
        side = 1 / (1 + np.exp((Y - edge) / (10 + 30 * n))) * np.clip(0.5 + slope[None, :] * 1.6, 0.05, 1)
        ripples = np.sin((Y + 30 * line(220 + n, 5, 4)[None, :] + X * 0.12) / (4 + 3 * n)) * 0.025 * (n + 1) / 2
        picture = colour(lit) + (colour(dark) - colour(lit)) * np.clip(side + ripples, 0, 1)[..., None]
        put(image, picture, below(ridge))
        light(image, "ffdca0", np.exp(-np.abs(Y - ridge[None, :] - 4) / 5) * 0.35 * below(ridge) * glow(*sun, 1300))

    def camels(context):
        ridge = 880 + 165 - (60 + 32) * line(201, 1.7, 3, 0.36)
        for n in range(5):
            x = 1560 + n * 92
            y = ridge[x] - 2
            context.save()
            context.translate(x, y)
            context.scale(0.62, 0.62)
            for leg in (-24, -15, 14, 23):
                context.rectangle(leg, -34, 4.5, 38)
            context.fill()
            context.move_to(-32, -32)
            context.curve_to(-36, -58, -18, -60, -14, -62)
            context.curve_to(-6, -86, 8, -86, 12, -62)
            context.curve_to(26, -62, 32, -54, 30, -32)
            context.close_path()
            context.fill()
            context.move_to(-28, -38)
            context.curve_to(-52, -30, -46, -64, -50, -78)
            context.line_to(-64, -74)
            context.line_to(-62, -84)
            context.line_to(-42, -88)
            context.curve_to(-38, -56, -36, -56, -22, -58)
            context.close_path()
            context.fill()
            context.restore()
    put(image, "2c1430", shape(camels))
    return image


# ---- Cities

def towers(seed, base, low, high, narrow, wide, gap=0.0):
    """Houses side by side: a list of (left, top, width, kind)"""
    chance, houses, x = random.Random(seed), [], -30
    while x < W + 30:
        width = chance.uniform(narrow, wide)
        middle = 1 - abs((x + width / 2) / W - 0.5) * 1.2
        top = base - chance.uniform(low, high) * (0.45 + 0.75 * max(middle, 0) ** 1.5)
        houses.append((x, top, width, chance.randrange(7)))
        x += width + (chance.uniform(0, 30) if chance.random() < gap else -2)
    return houses


def outline(houses, base):
    def draw(context):
        for x, top, width, kind in houses:
            context.rectangle(x, top, width, base - top)
            context.fill()
            middle = x + width / 2
            if kind == 1:
                polygon(context, [(x, top), (middle, top - width * 0.5), (x + width, top)])
            elif kind == 2:
                context.rectangle(x + width * 0.2, top - 26, width * 0.6, 28)
                context.rectangle(middle - 2, top - 110, 4, 90)
                context.fill()
            elif kind == 3:
                for n in range(3):
                    context.rectangle(x + width * (0.12 + n * 0.12), top - 22 * (n + 1), width * (0.76 - n * 0.24), 24)
                context.fill()
                context.rectangle(middle - 1.5, top - 130, 3, 70)
                context.fill()
            elif kind == 4:
                polygon(context, [(x, top + 1), (x + width, top - width * 0.35), (x + width, top + 1)])
            elif kind == 5:
                context.rectangle(x + width * 0.15, top - 16, width * 0.25, 18)
                context.rectangle(x + width * 0.55, top - 30, width * 0.2, 32)
                context.fill()
    return shape(draw)


def windows(image, houses, base, seed, size, lit, tints, strength=1.0):
    """Lights in the houses. Whole floors are often lit together, as in offices."""
    chance = random.Random(seed)
    layers = [[] for _ in tints]
    across, down = size
    for x, top, width, _ in houses:
        office, usual = chance.random() < 0.35, chance.randrange(len(tints))
        columns = int((width - across * 1.2) / (across * 1.9))
        if columns < 1:
            continue
        left = x + (width - columns * across * 1.9 + across * 0.9) / 2
        y = top + down * 1.6
        while y < base - down:
            floor = chance.random() < 0.3
            for n in range(columns):
                if chance.random() < (0.85 if office and floor else lit * (0.35 if office else 1)):
                    tint = usual if chance.random() < 0.8 else chance.randrange(len(tints))
                    layers[tint].append((left + n * across * 1.9, y, across, down, chance.uniform(0.35, 1)))
            y += down * 1.9
    for tint, panes in zip(tints, layers):
        def draw(context):
            for x, y, wide, high, bright in panes:
                context.set_source_rgba(0, 0, 0, bright)
                context.rectangle(x, y, wide, high)
                context.fill()
        mask = shape(draw)
        put(image, tint, mask * strength)
        light(image, tint, blur(mask, 16) * 0.35 * strength)


def city_night():
    image = vertical([(0, "0a0f2c"), (0.5, "252a5e"), (0.85, "6d3f7d"), (1, "c8607c")], 0, 1120)
    stars(image, 24, 900, 620, 0.8)
    light(image, "ff9a80", glow(1280, 1120, 1100) * 0.4)
    light(image, "dbe6ff", glow(620, 300, 300, 1.2) * 0.4)
    disc = np.clip(74 - np.hypot(X - 620, Y - 300), 0, 1) * np.clip(np.hypot(X - 652, Y - 282) - 66, 0, 1)
    put(image, "fdf6e0", disc)
    base = 1160
    far, middle, near = towers(31, base, 260, 520, 50, 110), towers(32, base, 330, 820, 80, 170), towers(33, base, 150, 420, 110, 230, 0.3)
    put(image, vertical([(0, "3d3668"), (1, "7d4a78")], 500, base), outline(far, base))
    windows(image, far, base, 34, (5, 7), 0.16, ("ffcf8a", "d8a8e0"), 0.7)
    put(image, vertical([(0, "1c2048"), (1, "40305e")], 300, base), outline(middle, base))
    windows(image, middle, base, 35, (8, 11), 0.3, ("ffd98c", "ffb866", "a8d8ff"))
    put(image, vertical([(0, "0c1029"), (1, "1b1a3a")], 700, base), outline(near, base))
    windows(image, near, base, 36, (11, 15), 0.28, ("ffe2a0", "ffc070", "9fe0f0", "f090b0"))
    masts = shape(lambda c: [(c.arc(x + w / 2, top - (110 if kind == 2 else 130), 4, 0, math.tau), c.fill())
                             for x, top, w, kind in middle if kind in (2, 3)])
    light(image, "ff5040", np.clip(masts + blur(masts, 20) * 6, 0, 1))
    image[base:] = 0
    reflect(image, base, 0.62, "101a40", 37, 16)
    image[base:] *= np.linspace(1, 0.55, H - base)[:, None, None]
    put(image, "0a0d22", ((Y > base - 9) & (Y < base + 7)).astype(np.float32))
    return image


def city_sunset():
    image = vertical([(0, "35508f"), (0.35, "9a78ae"), (0.65, "f79a78"), (0.9, "ffd58e"), (1, "ffe8b4")], 0, 1020)
    clouds = np.clip((noise(51, 3, 15, 6, 0.55) - 0.5) * 3.2, 0, 1) * np.clip(1 - np.abs(Y - 430) / 460, 0, 1)
    put(image, colour("ffb48c") + (colour("b0668c") - colour("ffb48c")) * noise(52, 3, 9, 5)[..., None], clouds * 0.8)
    sun = (1700, 840)
    light(image, "ffe0a0", glow(*sun, 560, 1.3) * 0.7)
    put(image, "fff7da", np.clip(96 - np.hypot(X - sun[0], Y - sun[1]), 0, 1))
    base = 1090
    for n, (low, high, narrow, wide, top, foot) in enumerate(((120, 330, 46, 100, "c98a92", "f4b892"), (160, 520, 60, 130, "93607f", "dd9686"),
                                                              (110, 300, 80, 190, "553a63", "8f5a72"))):
        houses = towers(61 + n, base, low, high, narrow, wide)
        put(image, vertical([(0, top), (1, foot)], 500 + n * 120, base), outline(houses, base))
        if n:
            windows(image, houses, base, 65 + n, (6 + 3 * n, 8 + 4 * n), 0.1, ("ffe9b0", "ffcf90"), 0.75)
    image[base:] = 0
    reflect(image, base, 0.78, "6a5a8a", 68, 14)
    deck = 1110

    def bridge(context):
        context.set_line_width(5)
        for x in (420, 1180, 1940):                 # the piers
            context.rectangle(x - 17, 560, 11, 720)
            context.rectangle(x + 17, 560, 11, 720)
            for y in (575, 700, 850, 1000):
                context.rectangle(x - 17, y, 44, 13)
            context.fill()
            context.rectangle(x - 46, 1240, 102, 70)
            context.fill()
        context.rectangle(-10, deck, W + 20, 19)
        context.fill()
        for left, right, sag in ((-335, 425, 1060), (425, 1185, 1060), (1185, 1945, 1060), (1945, 2705, 1060)):
            middle = (left + right) / 2
            points = [(x, sag - (sag - 565) * ((x - middle) / (right - middle)) ** 2) for x in range(left, right + 1, 6)]
            context.move_to(*points[0])
            for point in points:
                context.line_to(*point)
            context.stroke()
            context.set_line_width(1.6)
            for x, y in points[::6]:
                context.move_to(x, y)
                context.line_to(x, deck)
            context.stroke()
            context.set_line_width(5)
    dark = shape(bridge)
    down = np.arange(H)[:, None]
    mirrored = np.where(Y > 1310, dark[np.clip(2 * 1310 - Y, 0, H - 1).astype(int), X.astype(int)], 0) * (Y < H)
    put(image, "4a3562", blur(mirrored, 5) * np.clip(0.5 - (down - 1310) / 420, 0, 1))
    put(image, "2e2145", dark)
    chance = random.Random(3)

    def cars(context):
        for x in range(-10, W, 46):
            if chance.random() < 0.7:
                context.arc(x + chance.uniform(-14, 14), deck - 3, 3, 0, math.tau)
                context.fill()
    lamps = shape(cars)
    light(image, "fff0b0", np.clip(lamps + blur(lamps, 14) * 3, 0, 1))

    def birds(context):
        context.set_line_width(3)
        for _ in range(11):
            x, y, size = chance.uniform(700, 1200), chance.uniform(240, 420), chance.uniform(9, 20)
            context.move_to(x - size, y - size * 0.3)
            context.curve_to(x - size * 0.5, y - size * 0.7, x - 2, y - 3, x, y)
            context.curve_to(x + 2, y - 3, x + size * 0.5, y - size * 0.7, x + size, y - size * 0.3)
            context.stroke()
    put(image, "3a2a52", shape(birds))
    return image


# The neon signs of the street, from the top down, for the left and the right side and from the far end to the near one. Each
# letter is a few lines between points that are three columns and five rows apart.
SIGNS = ((("BIT", "RAM"), ("SWAP",), ("RADIO",), ("DUP", "ROT"), ("BOOKS",), ("FORTH", "CAFE"), ("TEA",)),
         (("CPU",), ("DROP",), ("HOTEL",), ("BOOT", "24H"), ("STACK",), ("RAMEN", "OPEN"), ("BAR",)))
DEPTHS = (0.16, 0.24, 0.34, 0.47, 0.64, 0.88, 1.2)        # of the houses
LETTERS = {
    "A": ("04 01 10 21 24", "02 22"), "B": ("00 04 14 23 12 02", "12 21 10 00"), "C": ("21 10 01 03 14 23",),
    "D": ("00 04 14 23 21 10 00",), "E": ("20 00 04 24", "02 12"), "F": ("20 00 04", "02 12"), "H": ("00 04", "20 24", "02 22"),
    "I": ("10 14",), "K": ("00 04", "20 02 24"), "L": ("00 04 24",), "M": ("04 00 12 20 24",), "N": ("04 00 24 20",),
    "O": ("10 01 03 14 23 21 10",), "P": ("04 00 10 21 12 02",), "R": ("04 00 10 21 12 02", "12 24"),
    "S": ("20 10 01 23 14 04",), "T": ("00 20", "10 14"), "U": ("00 03 14 23 20",), "W": ("00 04 12 24 20",),
    "2": ("01 10 21 04 24",), "4": ("14 10 02 22",)}


def rainy_street():
    image = vertical([(0, "0c1230"), (0.5, "2b2354"), (0.72, "6a2f6c"), (1, "1a1838")])
    light(image, "ff5fa0", glow(1280, 980, 560) * 0.55)
    light(image, "50d0ff", glow(1280, 860, 320) * 0.3)
    eye = (1280, 960)                                   # where all lines along the street meet
    chance = random.Random(8)
    signs, tints = [], ("ff3f8e", "35e0ff", "ffb52e", "8a6bff", "44f0a0")
    for depth in DEPTHS:
        for side in (-1, 1):
            inner, outer = eye[0] + side * 1180 * depth, eye[0] + side * 1180 * depth * 1.42
            top = eye[1] - chance.uniform(950, 1750) * depth
            tint = colour("43306e") * (1 - min(depth, 1)) + colour("0b0d22") * min(depth, 1)
            ground = eye[1] + 470 * depth
            front = [(inner, top), (inner, ground), (outer, ground * 1.42 - eye[1] * 0.42), (outer, top - (eye[1] - top) * 0.42)]
            put(image, tint, shape(lambda c: polygon(c, front)))
            rows = int((ground - top) / (62 * depth))
            panes = [[], [], []]
            for row in range(1, rows - 2):
                for column in range(5):
                    if chance.random() < 0.34:
                        a, b = (column + 0.2) / 5, (column + 0.75) / 5
                        near = lambda at, level: (inner + (outer - inner) * at, eye[1] + (level - eye[1]) * (1 + 0.42 * at))
                        high, low = top + row * 62 * depth, top + (row + 0.58) * 62 * depth
                        panes[chance.randrange(3)].append([near(a, high), near(b, high), near(b, low), near(a, low)])
            for tint, some in zip(("ffc978", "ff8fb0", "8fd8ff"), panes):
                mask = shape(lambda c: [polygon(c, pane) for pane in some])
                put(image, tint, mask * 0.75)
                light(image, tint, blur(mask, 18) * 0.3)
            wide, y = 84 * depth, eye[1] - chance.uniform(560, 640) * depth
            for word in SIGNS[side > 0][DEPTHS.index(depth)]:
                high = (len(word) * 0.95 + 0.25) * wide
                signs.append((inner - side * wide * 0.5 - wide / 2, y, wide, high, tints[len(signs) % len(tints)], word))
                y += high + wide * 0.4
    for x, y, wide, high, tint, word in signs:
        def frame(context):
            context.set_line_width(max(2, wide * 0.07))
            context.set_line_cap(cairo.LINE_CAP_ROUND)
            context.set_line_join(cairo.LINE_JOIN_ROUND)
            context.rectangle(x, y, wide, high)
            context.stroke()
            for n, letter in enumerate(word):
                left, top = x + wide * 0.27, y + (n * 0.95 + 0.25) * wide
                for line in LETTERS[letter]:
                    for point in line.split():
                        context.line_to(left + int(point[0]) * wide * 0.23, top + int(point[1]) * wide * 0.17)
                    context.stroke()
        put(image, "120c24", shape(lambda c: (c.rectangle(x, y, wide, high), c.fill())) * 0.85)
        mask = shape(frame)
        put(image, tint, mask)
        light(image, tint, blur(mask, 30) * 0.9 + blur(mask, 110) * 0.5)
    street = shape(lambda c: polygon(c, [(eye[0] - 60, eye[1] + 30), (eye[0] + 60, eye[1] + 30), (W + 900, H), (-900, H)]))
    wave = noise(81, 30, 16, 5, 0.6) - 0.5
    rows = np.clip(2 * (eye[1] + 34) - Y + (Y - eye[1]) * 0.1 + wave * 60, 0, H - 1).astype(int)
    columns = np.clip(X + wave * 46, 0, W - 1).astype(int)
    mirror = image[rows, columns]
    smear = np.stack([blur(mirror[..., n], 9) for n in range(3)], 2)
    wet = colour("0b0e24") + np.clip(smear * 1.15, 0, 1) * (0.45 + 0.5 * noise(82, 12, 9, 4)[..., None])
    put(image, np.clip(wet, 0, 1), street)

    def walker(context):
        x, y = 1130, 1420
        context.move_to(x - 120, y - 250)
        context.curve_to(x - 110, y - 345, x + 110, y - 345, x + 120, y - 250)
        for n in range(4):
            context.curve_to(x + 105 - n * 60, y - 268, x + 75 - n * 60, y - 268, x + 60 - n * 60, y - 250)
        context.close_path()
        context.fill()
        context.rectangle(x - 2, y - 330, 4, 190)
        context.fill()
        context.arc(x + 20, y - 196, 21, 0, math.tau)
        context.fill()
        polygon(context, [(x + 4, y - 176), (x + 36, y - 176), (x + 58, y - 52), (x - 16, y - 52)])
        polygon(context, [(x + 4, y - 60), (x + 18, y - 60), (x + 14, y + 4), (x + 2, y + 4)])
        polygon(context, [(x + 24, y - 60), (x + 40, y - 60), (x + 46, y + 2), (x + 32, y + 2)])
        polygon(context, [(x + 6, y - 168), (x - 6, y - 140), (x + 12, y - 128)])
    person = shape(walker)
    ghost = np.zeros_like(person)
    ghost[1424:1600] = person[1423:1247:-1]
    put(image, "0a0a1c", blur(ghost, 6) * 0.6)
    put(image, "07081a", person)
    light(image, "ff7fb5", np.clip(person - np.roll(np.roll(person, -4, 1), 3, 0), 0, 1) * 0.8)
    rain = np.zeros((H, W), np.float32)

    def drops(context):
        context.set_line_width(1.5)
        for _ in range(900):
            x, y, size = chance.uniform(0, W), chance.uniform(-50, H), chance.uniform(20, 75)
            context.move_to(x, y)
            context.line_to(x - size * 0.14, y + size)
        context.stroke()
    rain += shape(drops)
    light(image, "c0d4ff", rain * 0.2)
    return image


# ---- Other places

def ringed_planet():
    image = vertical([(0, "080617"), (0.5, "150d33"), (1, "0a1030")])
    cloud, other = noise(91, 3, 2.4, 7, 0.58), noise(92, 4, 3, 7, 0.58)
    band = np.exp(-((Y - 900 + (X - W / 2) * 0.45) / 470) ** 2)
    light(image, "7a3fc0", np.clip(cloud - 0.38, 0, 1) * band * 1.5)
    light(image, "2f86d0", np.clip(other - 0.45, 0, 1) * band * 1.5)
    light(image, "ff80a8", np.clip(cloud * other - 0.3, 0, 1) * band * 1.7)
    stars(image, 93, 4200, H * 2.2)
    x0, y0, size = 1720, 700, 360
    tilt = -0.32
    across = (X - x0) * math.cos(tilt) + (Y - y0) * math.sin(tilt)
    down = -(X - x0) * math.sin(tilt) + (Y - y0) * math.cos(tilt)
    distance = np.hypot(across, down / 0.27)
    ring = np.clip((distance - size * 1.3) / 6, 0, 1) * np.clip((size * 2.25 - distance) / 6, 0, 1)
    stripes = np.interp(distance, np.linspace(size * 1.3, size * 2.25, 90), np.random.default_rng(94).uniform(0.15, 0.95, 90))
    gap = np.clip(np.abs(distance - size * 1.86) / 9 - 0.6, 0, 1)
    ring = ring * stripes * gap
    sun = np.array((-0.72, -0.5, 0.48))
    east, south = (X - x0) / size, (Y - y0) / size
    inside = np.clip(1 - east ** 2 - south ** 2, 0, 1)
    shade = np.clip(east * sun[0] + south * sun[1] + np.sqrt(inside) * sun[2], 0, 1)
    belts = np.interp((down / size + 0.03 * (cloud - 0.5) * 6 + 1) / 2, np.linspace(0, 1, 24), np.random.default_rng(95).random(24))
    surface = colour("f2b27a") + (colour("a8577a") - colour("f2b27a")) * belts[..., None]
    disc = np.clip(size - np.hypot(X - x0, Y - y0), 0, 1)
    shadow = 1 - 0.55 * np.exp(-((down - size * 0.2 - across * 0.02) / 34) ** 2)
    light(image, "ffb890", glow(x0, y0, size * 1.35, 6) * 0.2)
    rings = colour("f5d9b5")
    put(image, rings, ring * (down < 0) * 0.9)
    put(image, surface * (0.05 + 0.95 * shade * shadow)[..., None], disc)
    dark = np.clip(1 - 0.85 * np.exp(-((down + 10) / (size * 0.9)) ** 4) * np.clip((across - size * 0.55) / 120, 0, 1) * (down < 0), 0, 1)
    put(image, rings * 0.95, ring * (down >= 0) * dark)
    mx, my, ms = 760, 420, 74
    mshade = np.clip((X - mx) / ms * sun[0] + (Y - my) / ms * sun[1] + np.sqrt(np.clip(1 - ((X - mx) / ms) ** 2 - ((Y - my) / ms) ** 2, 0, 1)) * sun[2], 0, 1)
    put(image, colour("b9c7e0") * (0.05 + 0.95 * mshade * (0.75 + 0.35 * noise(96, 50, 32, 4)))[..., None], np.clip(ms - np.hypot(X - mx, Y - my), 0, 1))
    ground = 1380 - 120 * line(97, 3, 8, 0.5)
    mountain(image, ground, "5a3f78", "140c2c", 1, seed=98)
    front = 1510 - 70 * line(99, 4, 8, 0.55)
    put(image, "080515", below(front))
    return image


def yuefi():
    """The mascot on a hill above the city, on the right, where windows cover less"""
    image = vertical([(0, "1b2a5e"), (0.4, "5a5fa8"), (0.7, "f0a0a8"), (1, "ffdcb0")], 0, 1180)
    stars(image, 111, 900, 620)
    clouds = np.clip((noise(112, 3, 9, 6, 0.55) - 0.5) * 2.6, 0, 1) * np.clip(1 - np.abs(Y - 560) / 520, 0, 1)
    put(image, colour("ffd0c8") + (colour("a890d0") - colour("ffd0c8")) * noise(113, 4, 8, 4)[..., None], clouds * 0.8)
    light(image, "ffe6b0", glow(900, 1130, 760) * 0.6)
    base = 1210
    for n, (low, high, narrow, wide, top, foot) in enumerate(((60, 230, 34, 80, "a58ab8", "f0b0a8"), (40, 170, 40, 100, "6a5f98", "b88aa8"))):
        houses = towers(114 + n, base, low, high, narrow, wide)
        put(image, vertical([(0, top), (1, foot)], 900, base), outline(houses, base))
        windows(image, houses, base, 116 + n, (4, 6), 0.22, ("fff0b8", "ffd890"), 0.85)
    hill = 1230 - 24 * line(118, 2, 3) - 130 * np.clip((np.arange(W) / W - 0.45) / 0.55, 0, 1) ** 1.3
    put(image, vertical([(0, "5f9f86"), (0.4, "39756c"), (1, "173a48")], 1090, H), below(hill))
    chance = random.Random(119)

    def grass(context):
        for _ in range(5200):
            x, depth = chance.uniform(0, W - 1), chance.random()
            y, size = hill[int(x)] + 4 + depth ** 1.4 * 420, 12 + depth * 34
            lean = chance.uniform(-0.5, 0.5) * size
            context.set_line_width(1 + depth * 2.4)
            context.move_to(x, y)
            context.curve_to(x, y - size * 0.5, x + lean * 0.5, y - size * 0.8, x + lean, y - size)
            context.stroke()
    put(image, "79bf98", shape(grass) * 0.4)

    def small_lights(context):
        for _ in range(70):
            context.arc(chance.uniform(0, W), chance.uniform(980, H - 30), chance.uniform(2, 4.5), 0, math.tau)
            context.fill()
    drawn = Path(__file__).resolve().parents[2] / "doc/images/yuefi.svg"
    picture = subprocess.run(["rsvg-convert", "-h", "1180", str(drawn)], check=True, capture_output=True).stdout
    figure = np.asarray(Image.open(io.BytesIO(picture)).convert("RGBA")).astype(np.float32) / 255
    high, wide = figure.shape[:2]
    left, top = 1620, 330
    shadow = np.exp(-(((X - left - wide / 2) / 230) ** 2 + ((Y - top - high + 46) / 26) ** 2))
    put(image, "0e2a38", np.clip(shadow, 0, 1) * 0.55)
    # A rim of light around her, as the sun is behind the city
    around = np.zeros((H, W), np.float32)
    around[top:top + high, left:left + wide] = figure[..., 3]
    light(image, "ffe9c0", np.clip(blur(around, 26) * 0.45, 0, 1) * (1 - around))
    part = image[top:top + high, left:left + wide]
    part += (figure[..., :3] * (0.97, 0.94, 0.95) - part) * figure[..., 3:]
    lights = shape(small_lights)
    light(image, "fff2a0", np.clip(lights + blur(lights, 14) * 2.5, 0, 1))
    return image


PICTURES = (mountains, mountain_lake, misty_forest, moonlit_sea, flower_meadow, northern_lights, desert_dunes, city_night, city_sunset, rainy_street,
            ringed_planet, yuefi)


def main(folder, *names):
    for draw in PICTURES:
        name = draw.__name__.replace("_", "-")
        if names and name not in names:
            continue
        image = draw()
        # A little noise hides the steps between the colours of smooth skies.
        image = image + np.random.default_rng(1).normal(0, 0.0035, (H, W, 1))
        picture = Image.fromarray((np.clip(image, 0, 1) * 255 + 0.5).astype(np.uint8))
        picture.save(folder / f"{name}.jpg", quality=86, optimize=True, subsampling=0)


if __name__ == "__main__":
    main(Path(sys.argv[1]), *sys.argv[2:])
