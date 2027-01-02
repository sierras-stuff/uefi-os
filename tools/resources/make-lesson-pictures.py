#!/usr/bin/env python3
"""Draws the pictures of Yuefi for the lessons, learn/images/, and for the docs, doc/images/. She shows what a page explains.
Usage: make-lesson-pictures.py learn/images|doc/images [NAME...]

The name of the folder above decides which pictures are drawn. This needs Pillow and rsvg-convert. The results are in the
repository, so "make" does not need this. Her face, hair and clothes come from doc/images/yuefi.svg. Only her arms, eyes and mouth are drawn here, as these are different in each picture.
"""
import io
import math
import re
import subprocess
import sys
from html import escape
from pathlib import Path

from PIL import Image

DRAWING = Path(__file__).resolve().parents[2] / "doc/images/yuefi.svg"
W, H = 960, 440
INK, WHITE, PAPER = "#1c2742", "#ffffff", "#f6f5ef"
TEAL, AMBER, CORAL, BLUE, SKY, MINT = "#5fcdb6", "#f2b84b", "#ef8f88", "#3c6e9f", "#8fc6e8", "#c9efe4"
SKIN, COAT, GREY = "#fbdcc8", "#f0efe8", "#c3c9d4"
MONO = "DejaVu Sans Mono, Liberation Mono, monospace"
LINES = f'stroke="{INK}" stroke-linejoin="round" stroke-linecap="round"'


# ---- Shapes. Each function returns a piece of SVG.

def group(*parts, move=(0, 0), scale=1, turn=0):
    return f'<g transform="translate({move[0]} {move[1]}) rotate({turn}) scale({scale})">{"".join(parts)}</g>'


def path(d, fill="none", width=3, colour=INK, more=""):
    return f'<path d="{d}" fill="{fill}" stroke="{colour}" stroke-width="{width}" stroke-linejoin="round" stroke-linecap="round" {more}/>'


def box(x, y, w, h, fill=WHITE, r=8, width=3, colour=INK, more=""):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{r}" fill="{fill}" stroke="{colour}" stroke-width="{width}" {more}/>'


def circle(x, y, r, fill=WHITE, width=3, colour=INK):
    return f'<circle cx="{x}" cy="{y}" r="{r}" fill="{fill}" stroke="{colour}" stroke-width="{width}"/>'


def text(x, y, what, size=24, fill=INK, anchor="middle", weight="bold"):
    """Y is the middle of the letters."""
    return (f'<text x="{x}" y="{y + size * .34:.1f}" font-family="{MONO}" font-weight="{weight}" font-size="{size}" '
            f'fill="{fill}" text-anchor="{anchor}">{escape(what)}</text>')


def block(x, y, what, fill, w=96, h=40, size=24):
    return box(x - w / 2, y - h / 2, w, h, fill) + text(x, y, what, size)


def arrow(x1, y1, x2, y2, bend=0, colour=BLUE, width=5, dashed=False):
    """BEND: how far the middle is to the left of the direct way"""
    length = math.hypot(x2 - x1, y2 - y1)
    mx, my = (x1 + x2) / 2 + (y2 - y1) / length * bend * 2, (y1 + y2) / 2 - (x2 - x1) / length * bend * 2
    angle = math.atan2(y2 - my, x2 - mx)
    sides = [(x2 - 15 * math.cos(angle + a), y2 - 15 * math.sin(angle + a)) for a in (.55, -.55)]
    return (path(f"M{x1} {y1}Q{mx:.1f} {my:.1f} {x2} {y2}", width=width, colour=colour, more='stroke-dasharray="3 12"' if dashed else "")
            + path(f"M{sides[0][0]:.1f} {sides[0][1]:.1f}L{x2} {y2}L{sides[1][0]:.1f} {sides[1][1]:.1f}", width=width, colour=colour))


def sparkle(x, y, r, fill=AMBER):
    k = r * .22
    return path(f"M{x} {y - r}L{x + k} {y - k}L{x + r} {y}L{x + k} {y + k}L{x} {y + r}L{x - k} {y + k}L{x - r} {y}L{x - k} {y - k}Z",
                fill, 2)


def envelope(x, y, w, h, fill, flap=True):
    return box(x, y, w, h, fill, 6) + (path(f"M{x + 4} {y + 4}L{x + w / 2} {y + h * .55}L{x + w - 4} {y + 4}") if flap else "")


def apple(x, y, r=11):
    return (path(f"M{x} {y - r * .6}C{x + r * 1.3} {y - r * 1.5} {x + r * 1.5} {y + r} {x} {y + r}C{x - r * 1.5} {y + r} {x - r * 1.3} {y - r * 1.5} {x} {y - r * .6}Z",
                 "#e2605a", 2) + path(f"M{x} {y - r * .6}Q{x + 1} {y - r * 1.3} {x + 5} {y - r * 1.5}", width=2.5, colour="#4b7a3a"))


def program(x, y, w=92, h=78, title=BLUE, face="happy"):
    """A program is a small window with a face and feet. X and Y are where it stands."""
    top, mid = y - h - 14, y - h / 2 - 4
    eyes = {"happy": circle(x - 17, mid, 5, INK, 0) + circle(x + 17, mid, 5, INK, 0),
            "dizzy": "".join(path(f"M{x + s - 6} {mid - 6}l12 12m0 -12l-12 12", width=3.5) for s in (-18, 18)),
            "calm": "".join(path(f"M{x + s - 6} {mid}q6 6 12 0", width=3.5) for s in (-18, 18))}[face]
    mouth = path(f"M{x - 8} {mid + 14}q4 -6 8 0t8 0", width=3) if face == "dizzy" else path(f"M{x - 8} {mid + 11}q8 9 16 0", width=3)
    feet = path(f"M{x - 20} {y - 16}V{y - 3}h-7M{x + 20} {y - 16}V{y - 3}h7", width=5)
    return (feet + box(x - w / 2, top, w, h, WHITE, 8) + path(f"M{x - w / 2} {top + 20}V{top + 8}q0 -8 8 -8H{x + w / 2 - 8}q8 0 8 8V{top + 20}Z", title)
            + "".join(circle(x + w / 2 - 12 - 12 * i, top + 10, 3, WHITE, 0) for i in range(2)) + eyes + mouth)


# ---- Yuefi. The coordinates of her arms are those of her drawing, 800 x 1120: the shoulders are at about 294,582 and 506,582.

def parts_of_drawing():
    svg = DRAWING.read_text()
    svg = svg[svg.index("<defs>"):svg.rindex("</svg>")]
    defs, rest = svg.split("</defs>")
    pieces = re.split(r"<!-- (.*?) -->", rest)
    return defs + "</defs>", dict(zip(pieces[1::2], pieces[2::2]))


DEFS, PARTS = parts_of_drawing()


def part(name):
    """One of the parts that a comment in the drawing names. The group with the outline may begin in an earlier part, and end in a later one."""
    piece = next(p for n, p in PARTS.items() if n.startswith(name))
    opened, closed = len(re.findall(r"<g\b", piece)), piece.count("</g>")
    return f'<g {LINES} stroke-width="5">' + piece + "</g>" * (opened + 1 - closed)


def arm(side, hand):
    """An arm in a wide sleeve. Returns the sleeve, which is behind the hair, and the hand, which is in front of everything."""
    sx, sy = (294, 582) if side == "left" else (506, 582)
    hx, hy = hand
    reach = math.hypot(hx - sx, hy - sy)
    # The elbow is outside and below, and the more the closer the hand is.
    out, down = (-1 if side == "left" else 1) * max(0, 250 - reach) * .75, max(0, 260 - reach) * .55
    ex, ey = (sx + hx) / 2 + out, (sy + hy) / 2 + down + 14
    angle = math.atan2(hy - ey, hx - ex)
    wx, wy = hx - 24 * math.cos(angle), hy - 24 * math.sin(angle)        # the wrist
    sleeve = f"M{sx} {sy}Q{ex:.0f} {ey:.0f} {wx:.0f} {wy:.0f}"
    cx, cy = wx - 14 * math.cos(angle), wy - 14 * math.sin(angle)
    cuff = f"M{cx:.0f} {cy:.0f}L{wx:.0f} {wy:.0f}"
    thumb = angle + (-1.1 if side == "left" else 1.1) * (-1 if hy > sy else 1)
    # Without an outline at the shoulder, the sleeve and the pullover are one piece.
    shoulder = path(f"M{sx} {sy}L{sx + (22 if side == 'left' else -22)} {sy + 6}", width=56, colour=COAT)
    return (path(sleeve, width=66) + path(sleeve, width=56, colour=COAT) + shoulder
            + path(cuff, width=66, more='style="stroke-linecap:butt"')
            + path(cuff, width=56, colour=BLUE, more='style="stroke-linecap:butt"'),
            circle(round(hx + 15 * math.cos(thumb)), round(hy + 15 * math.sin(thumb)), 10, SKIN, 5) + circle(hx, hy, 22, SKIN, 5)
            + circle(round(hx + 11 * math.cos(thumb)), round(hy + 11 * math.sin(thumb)), 9, SKIN, 0))


def eyes_and_mouth(eyes, mouth, look):
    face = PARTS["eyes"]
    opening = re.findall(r'<path fill="#(?:a8433f|ff9a93)".*?/>', face, re.S)
    if mouth != "open":
        face = face.replace(opening[0], {
            "smile": path("M378 440Q400 460 422 440", width=5),
            "oh": f'<ellipse cx="400" cy="450" rx="11" ry="14" fill="#a8433f" stroke="{INK}" stroke-width="4"/>',
            "oops": path("M380 450Q388 438 396 448T414 448L422 444", width=5)}[mouth]).replace(opening[1], "")
    if eyes == "open":
        # Only what is inside of the eyes moves.
        for old in re.findall(r'<ellipse cx="(?:330|470|319|459)".*?/>|<circle cx="(?:341|481)".*?/>', face):
            face = face.replace(old, f'<g transform="translate({look[0]} {look[1]})">{old}</g>')
        return face
    brows_on = face.index('<path stroke-width="5" stroke="#29406a"')
    return ("".join(path(f"M{x - 34} 392Q{x} 346 {x + 34} 392", width=10) for x in (325, 475))
            + f'<g fill="none" {LINES}>' + face[brows_on:])


def yuefi(x, y, scale=.36, left=(330, 720), right=(470, 720), eyes="open", mouth="open", look=(0, 0), between="", held=""):
    """X is her middle, and Y the ground. BETWEEN is drawn in front of her body and behind her hands, and HELD in front of everything, both
    in the coordinates of her drawing."""
    (left_sleeve, left_hand), (right_sleeve, right_hand) = arm("left", left), arm("right", right)
    shadow = f'<ellipse cx="400" cy="1080" rx="190" ry="20" fill="{INK}" opacity=".14"/>'
    return group(shadow, part("the hair behind"), part("legs"), part("skirt"), part("neck"), left_sleeve, right_sleeve,
                 part("head"), eyes_and_mouth(eyes, mouth, look), part("the hair in front"), part("the clips"),
                 between, left_hand, right_hand, held, move=(round(x - 400 * scale, 1), round(y - 1082 * scale, 1)), scale=scale)


# ---- The pictures

GROUND = 416


def scene(*parts, sky="#e6f4f5", floor="#cfe7e4"):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {W} {H}">{DEFS}<rect width="{W}" height="{H}" fill="{sky}"/>'
            f'<rect y="{GROUND - 26}" width="{W}" height="{H}" fill="{floor}"/>{"".join(parts)}</svg>')


def welcome():
    """Yuefi waves, next to a pile of books."""
    books = [("numbers", CORAL), ("memory", AMBER), ("processor", TEAL), ("disks", SKY), ("windows", CORAL)]
    pile = "".join(box(590 + (i % 2) * 14, GROUND - 46 * (i + 1), 230, 44, c, 6) + box(806 + (i % 2) * 14, GROUND - 46 * (i + 1) + 6, 18, 32, PAPER, 2, 2)
                   + text(700 + (i % 2) * 14, GROUND - 46 * (i + 1) + 22, t, 24) for i, (t, c) in enumerate(books))
    talk = (path("M150 60H330Q350 60 350 80V150Q350 170 330 170H322L352 200L284 170H150Q130 170 130 150V80Q130 60 150 60Z", WHITE)
            + text(240, 98, "Hello!", 30) + text(240, 138, "1 2 + .", 26, BLUE))
    return scene(pile, sparkle(560, 90, 16), sparkle(870, 110, 20, TEAL), sparkle(90, 260, 14, CORAL), talk,
                 yuefi(470, GROUND, left=(330, 720), right=(640, 380), eyes="happy"))


def stack():
    """10 20 30 + *"""
    def pile(x, items):
        colours = {"10": CORAL, "20": AMBER, "30": TEAL, "50": SKY, "500": AMBER}
        return box(x - 66, 366, 132, 14, "#b98a5e", 4) + "".join(block(x, 344 - 44 * i, n, colours[n], 104, 42, 26) for i, n in enumerate(items))
    return scene(pile(390, ["10", "20", "30"]), pile(620, ["10", "50"]), pile(850, ["500"]),
                 arrow(462, 300, 548, 300), circle(505, 250, 28, WHITE), text(505, 250, "+", 34),
                 arrow(692, 300, 778, 300), circle(735, 250, 28, WHITE), text(735, 250, "*", 38),
                 text(390, 190, "top", 22, BLUE), arrow(390, 206, 390, 228, width=4),
                 yuefi(170, GROUND, left=(310, 740), right=(660, 560), look=(6, 2)))


def bits():
    """Eight lamps, three of which are on"""
    parts = [box(290, 84, 640, 226, "#31506f", 18)]
    for i in range(8):
        x, on = 336 + 78 * i, 42 >> (7 - i) & 1
        if on:
            parts.append(f'<circle cx="{x}" cy="176" r="46" fill="#ffe08a" opacity=".45"/>')
        parts += [text(x, 114, str(128 >> i), 24, "#ffffff"), circle(x, 176, 27, "#ffd75e" if on else "#7d8ca3"),
                  box(x - 12, 201, 24, 14, GREY, 3), text(x, 256, str(on), 34, "#ffd75e" if on else "#b9c4d4")]
        if on:
            parts.append(path(f"M{x - 9} 180l5 -12l4 9l4 -9l5 12", width=2.5))
    return scene(*parts, text(610, 352, "32 + 8 + 2 = 42", 34), yuefi(160, GROUND, left=(310, 740), right=(690, 480), look=(6, -2)))


def boxes():
    """A row of numbered boxes with the bytes of one number"""
    parts = [text(620, 74, "$1122334455667788 apples !", 26, BLUE), box(300, 176, 640, 138, "#b98a5e", 8)]
    for i, byte in enumerate("88 77 66 55 44 33 22 11".split()):
        x = 308 + 78 * i
        parts += [box(x, 186, 74, 84, "#7c5738", 4), block(x + 37, 240, byte, [CORAL, AMBER, TEAL, SKY][i % 4], 58, 46, 26),
                  box(x + 4, 278, 66, 28, PAPER, 4, 2), text(x + 37, 292, "+" + str(i) if i else "apples", 17 if not i else 20)]
    return scene(*parts, arrow(345, 130, 345, 172), text(345, 112, "lowest address", 20),
                 yuefi(160, GROUND, left=(310, 740), right=(700, 640), mouth="smile", look=(7, 2)))


def steps():
    """Fetch, decode, carry out, and again"""
    def card(x, y, n, name, inside):
        return box(x - 120, y - 62, 240, 124, WHITE, 14) + circle(x - 92, y - 36, 17, AMBER, 2.5) + text(x - 92, y - 36, n, 22) + text(x + 14, y - 36, name, 24) + inside
    fetch = card(165, 150, "1", "fetch", box(100, 142, 130, 48, PAPER, 4, 2.5) + text(165, 166, "add", 26, BLUE))
    decode = card(795, 150, "2", "decode", text(770, 168, "add", 26, BLUE) + circle(770, 168, 32, "none", 4) + path("M794 190l18 16", width=8))
    carry = card(795, 330, "3", "carry out", text(795, 344, "2 + 3 = 5", 26, BLUE))
    return scene(fetch, decode, carry, arrow(300, 84, 660, 84, 56), arrow(795, 218, 795, 262), path("M660 372H215Q165 372 165 322V300", width=5, colour=BLUE), arrow(165, 300, 165, 224),
                 text(284, 342, "and again ...", 24),
                 yuefi(480, GROUND, .34, left=(140, 560), right=(660, 560), look=(0, 0)))


def caches():
    """The further away, the slower"""
    def house(x, w, h, fill, name, time):
        y = 340
        drawers = "".join(box(x + 12 + c * 34, y - h + 14 + r * 34, 28, 26, PAPER, 3, 2)
                          for r in range(int((h - 16) / 34)) for c in range(int((w - 16) / 34)))
        return box(x, y - h, w, h, fill, 6) + drawers + text(x + w / 2, y + 24, name, 21) + text(x + w / 2, y + 50, time, 19, BLUE)
    return scene(house(300, 88, 84, CORAL, "cache 1", "at once"), house(450, 124, 120, AMBER, "cache 2", "soon"),
                 house(650, 260, 222, TEAL, "memory", "hundreds of cycles"),
                 path("M268 340H936", width=4), arrow(262, 300, 290, 300, width=4), text(780, 88, "zzz", 26, BLUE),
                 yuefi(145, GROUND, left=(335, 700), right=(465, 700), mouth="smile", look=(8, 0),
                       between=box(320, 640, 160, 84, AMBER, 10, 7) + text(400, 682, "42", 54)))


def interruption():
    """A bell rings while she reads. The bookmark shows where to go on."""
    book = (path("M300 260Q350 236 400 258Q450 236 500 260V352Q450 330 400 350Q350 330 300 352Z", PAPER) + path("M400 258V350")
            + "".join(path(f"M{318 + s} {280 + 16 * i}q32 -13 64 -2", width=2.5, colour=GREY) for s in (0, 98) for i in range(4))
            + path("M470 248V318l10 -10l10 12V252", CORAL, 2.5))
    desk = box(270, 352, 260, 16, "#b98a5e", 4) + path("M296 368V414M504 368V414", width=9, colour="#8a6240")
    bell = (path("M700 236Q704 150 760 146Q816 150 820 236L836 256H684Z", AMBER) + circle(760, 138, 10, AMBER) + circle(760, 268, 13, CORAL)
            + path("M662 160Q646 190 656 222M636 148Q614 190 630 236M858 160Q874 190 864 222M884 148Q906 190 890 236", width=5, colour=BLUE))
    return scene(desk, book, arrow(530, 166, 496, 236, 10, CORAL), text(530, 144, "go on here", 22, INK), bell,
                 box(716, 320, 88, 66, WHITE, 10), box(724, 324, 72, 50, PAPER, 8, 2), text(760, 348, "a", 32), text(760, 80, "a key!", 28, BLUE),
                 yuefi(160, GROUND, left=(310, 740), right=(600, 520), mouth="oh", look=(9, -1)))


def doors():
    """The same address leads to two different places."""
    def door(x, colour, owner, number):
        return (text(x, 42, owner, 24) + box(x - 80, 68, 160, 308, "#ffffff", 6) + box(x - 68, 80, 136, 296, colour, 4)
                + box(x - 54, 96, 108, 40, PAPER, 6) + text(x, 116, "secret", 24)
                + box(x - 48, 160, 96, 92, "#2b3a55", 8) + block(x, 212, number, AMBER, 56, 50, 32) + path(f"M{x - 48} 240h96", width=4)
                + circle(x + 52, 300, 8, AMBER, 2.5))
    return scene(door(190, TEAL, "the kernel", "5"), door(770, CORAL, "a process", "7"),
                 text(480, 30, "one address", 24, BLUE), arrow(392, 50, 292, 84, 8), arrow(568, 50, 668, 84, -8),
                 yuefi(480, GROUND, .33, left=(150, 620), right=(650, 620), mouth="smile"))


def beads():
    """A definition is a list of addresses."""
    thread = "M236 196Q420 400 590 250T930 150"
    def bead(x, y, name, fill):
        return f'<ellipse cx="{x}" cy="{y}" rx="72" ry="36" fill="{fill}" stroke="{INK}" stroke-width="3"/>' + text(x, y, name, 25) + path(f"M{x - 44} {y - 18}q14 -9 30 -11", width=4, colour=WHITE)
    return scene(text(640, 62, ": fourth square square ;", 30, BLUE), path(thread, width=5, colour="#b0574f"),
                 bead(400, 302, "square", TEAL), bead(590, 250, "square", TEAL), bead(790, 176, "exit", AMBER),
                 arrow(330, 372, 820, 240, -36, dashed=True), text(690, 372, "one after the other", 22),
                 yuefi(150, GROUND, left=(310, 740), right=(640, 470), look=(6, 3)))


def plates():
    """One after the other gets a push, and all keep turning."""
    def plate(x, y, name, fill, tilt):
        return (path(f"M{x} {y}V{GROUND - 6}", width=7, colour="#8a6240") + group(
            f'<ellipse rx="78" ry="17" fill="{fill}" stroke="{INK}" stroke-width="3"/><ellipse cy="-3" rx="46" ry="8" fill="{WHITE}" opacity=".6"/>', move=(x, y), turn=tilt)
            + path(f"M{x - 60} {y - 30}q60 -22 120 0", width=4, colour=BLUE) + text(x, y - 62, name, 24))
    clock = circle(880, 84, 44, WHITE) + path("M880 84V54M880 84L900 96", width=5) + text(880, 148, "1 ms each", 20)
    return scene(plate(130, 170, "prompt", TEAL, -4), plate(480 + 165, 186, "counter", AMBER, 5), plate(330, 130, "desktop", CORAL, 3), clock,
                 yuefi(480, GROUND, .35, left=(310, 740), right=(700, 480), mouth="open", look=(8, -4)))


def counter():
    """A program asks the kernel for something that it may not do itself."""
    keys = "".join(path(f"M{x} 110v14", width=3) + circle(x, 134, 9, "none", 4, "#c78a1f") + path(f"M{x} 143v24m0 -8h8", width=4, colour="#c78a1f") for x in (770, 810, 850))
    desk = box(430, 266, 490, 30, "#b98a5e", 6) + box(446, 296, 458, 138, "#d9b78f", 4) + text(675, 362, "services", 30)
    slip = group(box(-48, -34, 96, 68, WHITE, 4), text(0, -10, "type", 24, BLUE), path("M-32 14h64", width=3, colour=GREY), move=(372, 216), turn=-6)
    return scene(box(430, 40, 490, 230, "#d5e3ee", 6), box(744, 96, 132, 84, PAPER, 6, 2.5), keys, text(810, 66, "ports", 22),
                 yuefi(610, GROUND + 40, left=(150, 640), right=(520, 690), mouth="smile", look=(-8, 2)), desk,
                 circle(556, 264, 12, SKIN), circle(664, 264, 12, SKIN), slip,
                 program(250, GROUND, 130, 112), path("M316 334Q344 300 346 246", width=6), text(250, 250, "user mode", 22), text(675, 22, "kernel mode", 22))


def rooms():
    """What goes wrong in one room does not reach the other."""
    def room(x, name, *inside):
        return box(x, 62, 270, 330, "#ffffff", 10, 5, BLUE) + text(x + 135, 88, name, 22) + "".join(inside)
    zeros = [(40, 130, -12), (90, 112, 8), (150, 140, 20), (210, 122, -8), (236, 176, 14), (36, 190, 10), (80, 170, -20), (196, 210, -16), (244, 250, 9), (30, 262, -9), (70, 236, 16), (238, 320, -14), (30, 340, 12)]
    mess = "".join(group(text(0, 0, "0", 34, CORAL), move=(20 + x, y), turn=t) for x, y, t in zeros)
    shelf = box(690, 190, 210, 12, "#b98a5e", 3) + "".join(apple(695 + 25 * (i % 9), 176 - 25 * (i // 9)) for i in range(25)) + text(795, 232, "25 apples", 22)
    return scene(room(20, "a process", mess, program(155, 386, 104, 88, CORAL, "dizzy")), room(670, "another process", shelf, program(795, 386, 104, 88, TEAL, "calm")),
                 yuefi(480, GROUND, .345, left=(190, 760), right=(600, 560), mouth="smile", look=(-7, 0),
                       between=path("M196 560L180 1000", width=22) + path("M196 560L180 1000", width=12, colour="#c89a66")
                       + path("M150 990h62l26 84H118Z", AMBER, 5) + path("M158 1030l-10 40M182 1030v42M206 1030l10 40", width=4)))


def piles():
    """Four processors, each with its own count, and the sum at the end"""
    people = [(112, TEAL, "open", "happy"), (304, AMBER, "smile", "open"), (496, CORAL, "open", "open"), (688, SKY, "smile", "happy")]
    parts = []
    for i, (x, fill, mouth, eyes) in enumerate(people):
        parts += [yuefi(x, 318, .235, mouth=mouth, eyes=eyes, left=(330, 690), right=(470, 690),
                        between=box(310, 600, 180, 100, fill, 10, 8) + text(400, 650, str(i), 64)),
                  block(x, 356, "250", fill, 92, 42, 26)]
    return scene(*parts, path("M66 386V396H734V386M734 391H780", width=4, colour=BLUE), block(860, 370, "1000", WHITE, 124, 62, 34), text(860, 316, "sum", 26, BLUE),
                 text(860, 120, "each", 24), text(860, 150, "on its own", 24), floor="#e6f4f5")


def clusters():
    """The pieces of a file are connected by numbers."""
    parts, x0, y0 = [text(630, 40, "the clusters of a disk", 24)], 340, 70
    place = lambda n: (x0 + 48 + (n - 2) % 6 * 98, y0 + 42 + (n - 2) // 6 * 98)
    chain = [3, 4, 11, 13, 18]
    for n in range(2, 20):
        x, y = place(n)
        mine = n in chain
        parts.append(box(x - 44, y - 40, 88, 80, CORAL if mine else "#dfe6ee", 8) + text(x - 24, y - 24, str(n), 18, INK if mine else "#8693a8"))
        if mine:
            after = chain[chain.index(n) + 1] if n != chain[-1] else "end"
            parts.append(text(x + 4, y + 10, f"> {after}" if after != "end" else after, 25))
    return scene(*parts, text(630, 378, "3 > 4 > 11 > 13 > 18", 26, BLUE),
                 yuefi(165, GROUND, left=(310, 740), right=(640, 600), mouth="smile", look=(7, 0),
                       held=circle(690, 500, 62, "none", 26) + circle(690, 500, 62, "#ffffff55", 14, AMBER) + path("M664 556L644 606", width=26) + path("M664 556L644 606", width=14, colour="#8a6240")))


def envelopes():
    """Each layer puts the data into another envelope."""
    return scene(envelope(330, 50, 600, 330, SKY, False), text(350, 78, "Ethernet", 24, anchor="start"), text(910, 78, "card to card", 20, anchor="end"),
                 envelope(372, 108, 516, 246, AMBER, False), text(392, 136, "IP", 24, anchor="start"), text(868, 136, "computer to computer", 20, anchor="end"),
                 envelope(414, 166, 432, 164, TEAL, False), text(434, 194, "UDP", 24, anchor="start"), text(826, 194, "program to program", 20, anchor="end"),
                 box(470, 224, 320, 84, WHITE, 6), text(630, 266, "Dear Ann ...", 30, BLUE),
                 yuefi(165, GROUND, left=(310, 740), right=(640, 590), eyes="happy"))


def pixels():
    """A picture is a table of numbers."""
    rows = ["777777777777", "777733337777", "777333333777", "773333333377", "555333333555", "555555555555", "222222222222", "222662222222", "222222266222", "222222222222"]
    colours = {"7": "#8fc6e8", "3": "#ffd75e", "5": "#f4a582", "2": "#3c6e9f", "6": "#5f93c4"}
    easel = path("M560 360L520 414M800 360L840 414M680 360V414", width=9, colour="#8a6240")
    parts = [easel, box(460, 36, 440, 330, WHITE, 8, 4)]
    for y, row in enumerate(rows):
        for x, c in enumerate(row):
            if (x, y) not in ((11, 9), (10, 9), (9, 9), (11, 8)):
                parts.append(box(476 + 34 * x, 48 + 30.5 * y, 34, 30.5, colours[c], 0, 1.5, "#ffffff"))
    return scene(*parts, yuefi(250, GROUND, left=(310, 740), right=(690, 600), mouth="smile", look=(8, 0),
                               between=path("M640 640L800 520", width=24) + path("M640 640L800 520", width=12, colour="#c89a66")
                               + path("M786 512L846 462Q860 500 812 542Z", "#ffd75e", 5)))


def journey():
    """From the key to the screen in 14 steps"""
    points = [(250 + 42 * i, 330 - 90 * math.sin(i / 13 * math.pi) - 60 * i / 13) for i in range(14)]
    way = "".join(circle(round(x), round(y), 12, [CORAL, AMBER, TEAL, SKY][i % 4], 2.5) for i, (x, y) in enumerate(points) if not 400 < x < 570)
    key = box(66, 300, 118, 96, WHITE, 14) + box(80, 306, 90, 70, PAPER, 12, 2.5) + text(125, 340, "a", 46)
    screen = box(820, 176, 124, 100, "#31506f", 10) + box(830, 186, 104, 80, WHITE, 4, 2) + text(882, 224, "a", 46, BLUE) + path("M882 276v30M848 308h68", width=6)
    chips = [(300, 90, CORAL), (370, 50, TEAL), (600, 56, AMBER), (676, 100, SKY), (330, 190, AMBER), (640, 180, CORAL)]
    confetti = "".join(group(box(-7, -4, 14, 8, c, 2, 0), move=(x, y), turn=37 * i) for i, (x, y, c) in enumerate(chips))
    return scene(way, key, screen, confetti, sparkle(260, 130, 16), sparkle(720, 60, 18, TEAL),
                 yuefi(486, GROUND, left=(170, 420), right=(630, 420), eyes="happy"))


def stairs():
    """From the firmware to the desktop, one step after the other"""
    names = [("firmware", GREY), ("loader", CORAL), ("kernel", AMBER), ("Forth", TEAL), ("desktop", SKY)]
    steps_up = "".join(box(250 + 138 * i, GROUND - 60 - 46 * i, 138, 60 + 46 * i, c, 4) + text(319 + 138 * i, GROUND - 32 - 46 * i, n, 24) for i, (n, c) in enumerate(names))
    sun = circle(855, 76, 34, AMBER) + "".join(group(path("M0 -48V-62", width=5, colour="#f2b84b"), move=(855, 76), turn=45 * i) for i in range(8))
    return scene(sun, steps_up, "".join(arrow(330 + 138 * i, 330 - 46 * i, 440 + 138 * i, 292 - 46 * i, 14) for i in range(4)),
                 yuefi(130, GROUND, left=(310, 740), right=(640, 400), eyes="happy"))


def notes():
    """The handler only takes a note, and the driver does the work later."""
    half = lambda x, name, when: box(x, 70, 270, 250, WHITE, 12) + text(x + 135, 98, name, 24) + text(x + 135, 296, when, 22, BLUE)
    bell = path("M390 212Q392 160 420 158Q448 160 450 212L458 222H382Z", AMBER) + circle(420, 230, 7, CORAL)
    count = box(492, 158, 76, 76, PAPER, 4) + text(530, 196, "+1", 30)
    return scene(half(340, "handler", "at once"), bell, count, arrow(620, 196, 664, 196), half(676, "driver", "a little later"),
                 box(706, 158, 72, 66, WHITE, 8) + text(742, 192, "$1e", 24), arrow(788, 192, 832, 192, width=4), block(880, 192, "a", TEAL, 72, 66, 32),
                 yuefi(165, GROUND, left=(310, 740), right=(660, 560), look=(8, 0)))


def sectors():
    """To change one byte, a whole sector goes to memory and back."""
    row = "".join(block(360 + 94 * i, 352, str(i), CORAL if i == 2 else GREY, 88, 54, 26) for i in range(6))
    cells = "".join(box(436 + 32 * i, 112, 32, 48, AMBER if i == 5 else PAPER, 2, 2) for i in range(8))
    return scene(text(564, 50, "a sector in memory", 24), box(424, 78, 280, 116, CORAL, 10), cells, text(790, 136, "1 byte", 22, BLUE),
                 arrow(744, 136, 634, 136, 0), row, text(446, 262, "read", 24), arrow(500, 314, 500, 206),
                 arrow(596, 206, 560, 314), text(660, 262, "write back", 24), text(880, 404, "disk", 22),
                 yuefi(150, GROUND, left=(310, 740), right=(650, 500), look=(8, 0)))


def chain():
    """A word is looked up from the newest to the oldest."""
    names = [("fourth", CORAL), ("square", AMBER), ("dup", TEAL)]
    cards = "".join(box(310 + 220 * i, 150, 160, 96, c, 10) + text(390 + 220 * i, 198, n, 28) for i, (n, c) in enumerate(names))
    return scene(text(610, 64, "Where is dup?", 30, BLUE), cards, arrow(474, 198, 524, 198), arrow(694, 198, 744, 198),
                 text(390, 280, "no", 26), text(610, 280, "no", 26), text(830, 280, "yes!", 28, BLUE), text(390, 124, "newest", 22), text(830, 124, "older", 22),
                 yuefi(160, GROUND, left=(310, 740), right=(600, 620), look=(8, 0),
                       held=circle(640, 520, 50, "#ffffffaa", 14, AMBER) + path("M612 566L596 612", width=20)))


def switch():
    """What happens with a word depends on the variable STATE."""
    card = lambda y, state, what, c: box(560, y, 340, 130, c, 12) + text(730, y + 38, state, 24) + text(730, y + 86, what, 28)
    return scene(block(400, 205, "dup", PAPER, 110, 60, 30), arrow(466, 186, 546, 130), arrow(466, 224, 546, 286),
                 card(54, "state is 0", "run the word", TEAL), card(230, "state is 1", "add its address", AMBER),
                 yuefi(170, GROUND, left=(310, 740), right=(660, 560), look=(8, 0)))


def messages():
    """A program sends a message to a server, which answers."""
    return scene(program(190, GROUND, 150, 130), text(190, 236, "program", 24), text(770, 46, "server", 24),
                 envelope_with(470, 130, "abc  and  0"), arrow(290, 190, 640, 190), arrow(640, 300, 290, 300), envelope_with(470, 350, "abc  and  294"),
                 text(470, 72, "message", 24, BLUE), text(470, 276, "answer", 24, BLUE),
                 yuefi(780, GROUND, .34, left=(140, 600), right=(490, 740), eyes="happy"))


def envelope_with(x, y, what):
    return box(x - 142, y - 28, 284, 56, WHITE, 6) + text(x, y, what, 22)


def sleep():
    """The processor sleeps until an interrupt wakes it."""
    moon = path("M800 60A52 52 0 1 0 850 130A42 42 0 0 1 800 60Z", AMBER)
    bell = path("M690 306Q692 246 730 244Q768 246 770 306L780 320H680Z", AMBER) + circle(730, 330, 9, CORAL)
    return scene(moon, sparkle(620, 80, 12), sparkle(900, 210, 10), sparkle(90, 90, 12), text(470, 190, "z", 30, BLUE), text(510, 146, "z", 40, BLUE), text(560, 96, "z", 52, BLUE),
                 box(630, 344, 200, 14, "#b98a5e", 4), path("M655 360V412M805 360V412", width=9, colour="#8a6240"), bell, text(540, 300, "hlt", 40),
                 yuefi(300, GROUND, left=(360, 720), right=(440, 720), eyes="happy", mouth="smile"), sky="#c9d8ec", floor="#b4c8dc")


def lock():
    """Only the one with the key may go in. The other waits."""
    door = box(405, 90, 150, 326, WHITE, 6) + box(418, 102, 124, 314, TEAL, 3) + block(480, 150, "total", PAPER, 100, 42, 26) + circle(480, 262, 20, AMBER) + path("M480 266V300", width=12)
    key = circle(660, 490, 30, "none", 14, AMBER) + path("M660 524V620M660 586h30M660 614h30", width=16, colour="#c78a1f")
    return scene(door, text(230, 30, "has the lock", 24), text(730, 30, "waits", 24),
                 yuefi(230, GROUND, .34, left=(310, 740), right=(650, 560), eyes="happy", held=key), yuefi(730, GROUND, .34, left=(360, 720), right=(440, 720), mouth="smile", look=(-8, 0)))


def lost():
    """A packet without an answer is sent again."""
    def row(y, what, arrives):
        return (block(380, y, what, SKY if arrives else CORAL, 90, 52, 26) + (arrow(440, y, 770, y) if arrives else arrow(440, y, 590, y, dashed=True)
                + path(f"M618 {y - 14}l28 28m0 -28l-28 28", width=6, colour=CORAL)))
    return scene(row(90, "1", True), row(170, "2", False), row(250, "2", True), row(330, "3", True), text(605, 222, "once more", 22, BLUE),
                 box(790, 56, 130, 306, WHITE, 10), "".join(block(855, y, n, SKY, 84, 52, 26) for y, n in ((90, "1"), (250, "2"), (330, "3"))),
                 yuefi(160, GROUND, left=(310, 740), right=(640, 620), mouth="oops", look=(8, 0)))


# ---- The pictures for the docs

def cloud(x, y, r, fill=WHITE):
    return path(f"M{x - r} {y}a{r * .5} {r * .5} 0 0 1 {r * .5} -{r * .5}a{r * .6} {r * .6} 0 0 1 {r * 1.1} -{r * .1}a{r * .4} {r * .4} 0 0 1 {r * .4} {r * .6}Z", fill, 2.5)


def padlock(x, y, fill=AMBER, size=1):
    return group(path("M-20 -12V-34a20 20 0 0 1 40 0V-12", width=9, colour=INK), path("M-20 -12V-34a20 20 0 0 1 40 0V-12", width=4, colour=GREY),
                 box(-32, -14, 64, 50, fill, 8), circle(0, 6, 7, INK, 0), path("M0 8V22", width=6), move=(x, y), scale=size)


def documentation():
    """She reads in a big book about the OS."""
    shelf = "".join(box(610 + 46 * i, 92 - h, 40, h, c, 4) for i, (h, c) in enumerate(zip((70, 58, 74, 62, 70), (CORAL, TEAL, AMBER, SKY, MINT)))) + box(590, 92, 270, 14, "#b98a5e", 4)
    names = "boot  memory  cpu  forth  files  desktop".split("  ")
    cards = "".join(box(560 + 168 * (i % 2), 138 + 86 * (i // 2), 150, 66, WHITE, 10) + text(635 + 168 * (i % 2), 171 + 86 * (i // 2), n, 22, BLUE) for i, n in enumerate(names))
    book = path("M170 610Q285 560 400 612Q515 560 630 610V800Q515 752 400 800Q285 752 170 800Z", PAPER, 8) + path("M400 612V800", width=7) + "".join(
        path(f"M{205 + s} {650 + 34 * i}q75 -28 150 2", width=6, colour=GREY) for s in (0, 235) for i in range(4))
    return scene(shelf, cards, sparkle(120, 90, 16), sparkle(470, 70, 13, TEAL), sparkle(80, 270, 11, CORAL),
                 yuefi(300, GROUND, left=(176, 730), right=(624, 730), eyes="happy", between=book))


def power():
    """From the power switch to the desktop, one step after the other"""
    steps = [("firmware", GREY), ("loader", AMBER), ("kernel", TEAL), ("Forth", SKY), ("desktop", CORAL)]
    stairs = "".join(box(330 + 120 * i, 366 - 62 * i, 120, 50 + 62 * i, c, 4) + text(390 + 120 * i, 392 - 62 * i, n, 20) for i, (n, c) in enumerate(steps))
    sun = circle(890, 54, 26, "#ffd75e") + "".join(path(f"M{890 + 35 * math.cos(a):.0f} {54 + 35 * math.sin(a):.0f}L{890 + 46 * math.cos(a):.0f} {54 + 46 * math.sin(a):.0f}", width=5, colour=AMBER)
                                               for a in (i * math.pi / 5 for i in range(10)))
    switch = box(212, 168, 74, 96, WHITE, 12) + circle(249, 216, 24, MINT) + path("M241 208a13 13 0 1 0 16 0M249 200V214", width=5)
    return scene(sun, stairs, switch, arrow(400, 290, 790, 84, 30), yuefi(120, GROUND, .34, left=(310, 740), right=(700, 560), look=(8, 0)))


def shelves():
    """The pages of memory: most are taken, and a few are free."""
    parts = [box(330, 40, 580, 350, "#8a6240", 8)]
    used = {0: CORAL, 1: CORAL, 2: TEAL, 3: TEAL, 4: TEAL, 5: AMBER, 7: SKY, 8: SKY, 9: CORAL, 12: AMBER, 13: AMBER, 14: TEAL, 16: SKY, 17: CORAL}
    for i in range(20):
        x, y = 344 + 112 * (i % 5), 54 + 84 * (i // 5)
        parts.append(box(x, y, 104, 74, "#5f4029", 4))
        if i in used:
            parts.append(box(x + 10, y + 16, 84, 56, used[i], 6) + box(x + 26, y + 32, 52, 22, PAPER, 3, 2) + text(x + 52, y + 43, str(4096), 14))
        else:
            parts.append(text(x + 52, y + 38, "free", 20, MINT))
    return scene(*parts, yuefi(165, GROUND, left=(310, 740), right=(690, 520), mouth="smile", look=(8, -1),
                               held=box(640, 420, 130, 88, AMBER, 10, 7) + text(705, 464, "page", 40)))


def bell():
    """Devices call the processor."""
    devices = [("keyboard", CORAL, 80), ("mouse", AMBER, 180), ("disk", TEAL, 280), ("clock", SKY, 380)]
    left = "".join(box(50, y - 36, 170, 62, c, 10) + text(135, y - 5, n, 23) + arrow(230, y - 5, 372, 226 + (y - 226) * .25, width=4) for n, c, y in devices)
    ring = (path("M376 262Q380 190 428 188Q476 190 480 262L494 278H362Z", AMBER) + circle(428, 182, 8, AMBER) + circle(428, 290, 11, CORAL)
            + path("M348 200Q336 222 344 246M508 200Q520 222 512 246", width=4.5, colour=BLUE))
    return scene(left, ring, text(428, 340, "interrupt", 24, BLUE), box(770, 130, 150, 150, "#31506f", 12),
                 "".join(path(f"M{790 + 22 * i} 130v-16M{790 + 22 * i} 280v16M770 {150 + 22 * i}h-16M920 {150 + 22 * i}h16", width=6, colour=GREY) for i in range(6)),
                 text(845, 205, "CPU", 38, WHITE), yuefi(640, GROUND, left=(130, 470), right=(660, 560), mouth="oh", look=(-8, 0)))


def wordbook():
    """Words are made from words."""
    def entry(x, y, name, uses, c):
        return box(x, y, 330, 76, WHITE, 10) + box(x, y, 90, 76, c, 10) + text(x + 45, y + 38, name, 23) + text(x + 210, y + 38, uses, 23, BLUE)
    return scene(entry(560, 40, "line", "3 0 do box loop", CORAL), entry(560, 180, "box", "bar bar", AMBER), entry(560, 320, "bar", "machine code", TEAL),
                 arrow(725, 120, 725, 174), arrow(725, 260, 725, 314),
                 path("M40 66H250Q270 66 270 86V146Q270 166 250 166H230L240 198L196 166H40Q20 166 20 146V86Q20 66 40 66Z", WHITE), text(145, 102, ": box", 24), text(145, 136, "bar bar ;", 24, BLUE),
                 yuefi(410, GROUND, left=(310, 740), right=(660, 540), look=(8, 0)))


def garden():
    """Each process has a fence of its own."""
    def fence(x, c, face, name):
        posts = "".join(path(f"M{x - 84 + 28 * i} 408V366l9 -12l9 12V408Z", c, 2.5) for i in range(7))
        return program(x + 8, 366, 112, 100, c, face) + posts + path(f"M{x - 90} 374H{x + 108}M{x - 90} 396H{x + 108}", width=6) + text(x + 8, 230, name, 21)
    return scene(cloud(160, 90, 60), cloud(800, 76, 74), sparkle(470, 60, 12),
                 fence(120, CORAL, "happy", "editor"), fence(610, TEAL, "dizzy", "crashed"), fence(836, SKY, "calm", "waits"),
                 yuefi(365, GROUND, .345, left=(310, 740), right=(640, 620), mouth="smile", look=(7, 2)), sky="#dcf0ea", floor="#a9d8b8")


def baton():
    """One processor goes on with the server, and returns with the answer."""
    track = path("M60 396H900", width=4, colour=GREY)
    return scene(track, program(150, GROUND, 130, 112), text(150, 262, "asks", 24), program(800, GROUND, 130, 112, TEAL), text(800, 262, "answers", 24),
                 arrow(240, 146, 700, 146, 72), text(470, 42, "message", 24, BLUE),
                 yuefi(470, GROUND, .3, left=(130, 560), right=(670, 560), eyes="happy",
                       held=box(636, 520, 150, 74, WHITE, 8, 8) + path("M642 526L711 566L780 526", width=7)), arrow(700, 340, 590, 340, 0), arrow(350, 340, 240, 340, 0))


def post():
    """Letters on their way through the network"""
    def house(x, c, name):
        return path(f"M{x - 62} 250L{x} 190L{x + 62} 250Z", c) + box(x - 50, 250, 100, 96, WHITE, 2) + box(x - 16, 290, 32, 56, c, 3) + text(x, 372, name, 18)
    return scene(cloud(330, 70, 56), cloud(850, 64, 64), house(540, CORAL, "10.0.2.15"), house(850, TEAL, "93.184.215.14"), circle(694, 150, 36, AMBER), text(694, 150, "router", 15),
                 arrow(560, 184, 654, 146, 16, width=4), arrow(734, 146, 826, 184, 16, width=4), envelope(576, 104, 58, 38, WHITE), envelope(766, 104, 58, 38, WHITE),
                 yuefi(210, GROUND, left=(310, 740), right=(690, 520), look=(8, 0), held=envelope(620, 420, 190, 124, WHITE).replace('stroke-width="3"', 'stroke-width="8"')), sky="#dcebf7", floor="#b7dcc3")


def secret():
    """Both sides have the key, and everybody else sees only noise."""
    noise = "$7f 3a c1 09 e4 5b"
    return scene(box(70, 60, 200, 64, WHITE, 8), text(170, 92, "my secret", 25), arrow(170, 130, 170, 168, width=4), padlock(170, 232),
                 arrow(232, 236, 312, 236), box(640, 196, 270, 72, INK, 8), text(775, 232, noise, 21, "#8fe3cf"), padlock(880, 152, TEAL, .7),
                 text(775, 300, "what others see", 21, BLUE), sparkle(330, 70, 13), sparkle(600, 90, 14, CORAL),
                 yuefi(455, GROUND, left=(150, 520), right=(660, 540), eyes="happy",
                       held="".join(group(circle(0, 0, 28, "none", 14, AMBER), path("M0 34V124M0 92h26M0 116h26", width=15, colour="#c78a1f"), move=(x, 424)) for x in (150, 660))))


def drawers():
    """A card box: files are found by what is known about them."""
    cards = [("name=letter", CORAL), ("kind=text", AMBER), ("year=2026", TEAL), ('author="Ann Lee"', SKY)]
    tabs = "".join(box(580 + 20 * i, 70 + 62 * i, 290, 90, PAPER, 8) + box(580 + 20 * i, 70 + 62 * i, 290, 38, c, 8) + text(725 + 20 * i, 89 + 62 * i, t, 21) for i, (t, c) in enumerate(cards))
    return scene(tabs, box(570, 330, 380, 66, "#b98a5e", 8) + box(715, 346, 90, 30, PAPER, 4, 2.5) + text(760, 361, "data", 20),
                 path("M36 60H252Q270 60 270 78V122Q270 140 252 140H236L262 176L196 140H36Q18 140 18 122V78Q18 60 36 60Z", WHITE), text(144, 100, "find year=2026", 24, BLUE),
                 yuefi(400, GROUND, .345, left=(310, 740), right=(660, 560), look=(8, 0)))


def easel():
    """Windows are painted on a canvas, and only the finished picture is shown."""
    legs = path("M610 300L560 412M830 300L880 412M720 300V404", width=10, colour="#8a6240")
    canvas = box(540, 50, 360, 258, WHITE, 6) + box(556, 66, 328, 226, "#31506f", 2, 2)
    windows = (box(580, 92, 150, 104, WHITE, 5, 2.5) + box(580, 92, 150, 20, CORAL, 5, 2.5) + box(700, 150, 156, 116, WHITE, 5, 2.5) + box(700, 150, 156, 20, TEAL, 5, 2.5)
               + "".join(path(f"M{716} {188 + 18 * i}h{w}", width=5, colour=GREY) for i, w in enumerate((110, 84, 120, 60))) + path("M600 170l26 -30l20 20l24 -28l34 38Z", AMBER, 2.5))
    brush = path("M640 500L730 400", width=16, colour="#8a6240") + path("M722 412L752 372L744 424Z", CORAL, 6)
    palette = path("M120 690Q120 610 210 610Q310 612 306 690Q300 760 236 750Q216 744 222 726Q226 704 200 712Q120 740 120 690Z", "#d9b184", 7) + "".join(circle(x, y, 13, c, 4) for x, y, c in ((166, 660, CORAL), (206, 642, AMBER), (252, 650, TEAL), (272, 692, SKY)))
    return scene(legs, canvas, windows, sparkle(480, 80, 14), sparkle(110, 110, 13, CORAL), yuefi(300, GROUND, left=(240, 740), right=(640, 500), eyes="happy", mouth="smile", held=palette + brush))


def plugs():
    """Every device gets the driver that fits."""
    def plug(y, c, name, kind):
        return (path(f"M330 {y}H540", width=12) + path(f"M330 {y}H540", width=6, colour=c) + box(250, y - 26, 84, 52, c, 8) + path(f"M334 {y - 12}h20M334 {y + 12}h20", width=7)
                + box(560, y - 34, 340, 68, WHITE, 10) + text(730, y, name, 24) + box(540, y - 20, 24, 40, c, 4))
    return scene(plug(80, CORAL, "nvme.driver", 0), plug(180, AMBER, "usb.driver", 1), plug(280, TEAL, "virtio-net.driver", 2), 
                 text(730, 352, "drivers", 26, BLUE), yuefi(130, GROUND, .345, left=(310, 740), right=(655, 620), look=(8, -1)))


def checklist():
    """The tests"""
    rows = ["stack", "memory", "files", "servers", "restart"]
    board = box(560, 44, 330, 346, "#b98a5e", 12) + box(580, 72, 290, 300, WHITE, 4) + box(660, 30, 130, 34, GREY, 8)
    lines = "".join(box(604, 96 + 54 * i, 30, 30, MINT, 5) + path(f"M610 {112 + 54 * i}l8 9l16 -24", width=6, colour="#2c8a66") + text(654, 112 + 54 * i, r, 24, anchor="start") for i, r in enumerate(rows))
    glass = circle(720, 430, 62, "#dff3fb", 12) + path("M676 476L636 540", width=20, colour="#8a6240")
    return scene(board, lines, sparkle(500, 70, 14), sparkle(130, 100, 13, TEAL), yuefi(310, GROUND, left=(310, 740), right=(634, 540), look=(8, -2), held=glass))


def road():
    """What could come next"""
    way = path("M360 416Q420 330 560 340T760 250Q820 190 760 140T820 40", width=46, colour="#d9c9a3") + path("M360 416Q420 330 560 340T760 250Q820 190 760 140T820 40", width=4, colour=WHITE, more='stroke-dasharray="16 18"')
    def sign(x, y, t, c, w=150):
        return path(f"M{x} {y}v66", width=8, colour="#8a6240") + path(f"M{x - w / 2} {y - 20}H{x + w / 2 - 10}L{x + w / 2 + 12} {y}L{x + w / 2 - 10} {y + 20}H{x - w / 2}Z", c) + text(x - 2, y, t, 19)
    return scene(cloud(520, 80, 60), cloud(70, 90, 46), way, sign(470, 250, "network", CORAL), sign(860, 290, "computers", TEAL, 130), sign(640, 120, "processors", AMBER, 146), sign(880, 110, "drivers", SKY, 110),
                 yuefi(200, GROUND, left=(310, 740), right=(640, 380), eyes="happy"), sky="#dcebf7", floor="#b7dcc3")


def bricks():
    """Instructions become bytes."""
    rows = [("mov eax, 4", "b8 04 00 00 00", CORAL), ("add eax, ebx", "01 d8", AMBER), ("ret", "c3", TEAL)]
    parts = [box(400, 60 + 96 * i, 210, 64, PAPER, 8) + text(505, 92 + 96 * i, a, 23) + arrow(622, 92 + 96 * i, 672, 92 + 96 * i)
             + "".join(box(686 + 48 * j, 66 + 96 * i, 44, 52, c, 5) + text(708 + 48 * j, 92 + 96 * i, b, 21) for j, b in enumerate(m.split())) for i, (a, m, c) in enumerate(rows)]
    return scene(*parts, text(505, 352, "assembler", 24, BLUE), text(800, 352, "machine code", 24, BLUE), yuefi(190, GROUND, left=(310, 740), right=(660, 540), look=(8, -1)))


PICTURES = (welcome, stack, bits, boxes, steps, caches, interruption, doors, beads, plates, counter, rooms, piles, clusters, envelopes, pixels, journey, stairs, notes, sectors, chain, switch, messages, sleep, lock, lost)

DOC_PICTURES = (documentation, power, shelves, bell, wordbook, garden, baton, post, secret, drawers, easel, plugs, checklist, road, bricks)


def main():
    folder, wanted = Path(sys.argv[1]), sys.argv[2:]
    folder.mkdir(parents=True, exist_ok=True)
    for picture in DOC_PICTURES if folder.resolve().parent.name == "doc" else PICTURES:
        if wanted and picture.__name__ not in wanted:
            continue
        png = subprocess.run(["rsvg-convert", "-w", str(W), "-h", str(H)], input=picture().encode(), stdout=subprocess.PIPE, check=True).stdout
        # These drawings have few colours, and a table of them makes the files much smaller.
        Image.open(io.BytesIO(png)).convert("RGB").quantize(160, dither=Image.Dither.NONE).save(folder / f"{picture.__name__}.png", optimize=True)


if __name__ == "__main__":
    main()
