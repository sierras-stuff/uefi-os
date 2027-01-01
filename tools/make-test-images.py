#!/usr/bin/env python3
"""Creates the images in tests/images, and prints the lines of tests/images.fs about them.

They are in the repository, so this is only needed after a change to this script. It uses Pillow, ImageMagick, and cjpeg and
djpeg of libjpeg-turbo. What these programs show for the images is what the tests expect, so the decoders of the OS are
compared with others.
"""
import io
import random
import struct
import subprocess
from pathlib import Path

from PIL import Image

FOLDER = Path(__file__).resolve().parent.parent / "tests/images"
WIDTH, HEIGHT = 37, 21


def checksum(data):
    result = 2166136261
    for byte in data:
        result = (result ^ byte) * 16777619 & 0xffffffff
    return result


def sample():
    """Colours that change slowly, with some noise"""
    chance = random.Random(1)
    image = Image.new("RGB", (WIDTH, HEIGHT))
    image.putdata([tuple(max(0, min(255, part + chance.randrange(-12, 13))) for part in (x * 7, y * 12, 255 - x * 3 - y * 6))
                   for y in range(HEIGHT) for x in range(WIDTH)])
    return image


def expect(name, image):
    """IMAGE in front of white, as the OS shows it"""
    image = image.convert("RGBA")
    shown = Image.alpha_composite(Image.new("RGBA", image.size, "white"), image)
    red, green, blue, _ = shown.split()
    pixels = Image.merge("RGBA", (blue, green, red, Image.new("L", image.size))).tobytes()
    print(f'T{{ s" {name}" decoded -> {image.width} {image.height} ${checksum(pixels):x} }}T')


def convert(source, name, *options):
    subprocess.run(["magick", source, "-strip", *options, FOLDER / name], check=True)


def saved(name, image, **options):
    image.save(FOLDER / name, **options)
    expect(name, Image.open(FOLDER / name))


def jpeg(name, image, *options):
    data = io.BytesIO()
    image.save(data, "PPM")
    packed = subprocess.run(["cjpeg", *options], input=data.getvalue(), capture_output=True, check=True).stdout
    (FOLDER / name).write_bytes(packed)
    # The OS repeats samples instead of mixing them.
    shown = subprocess.run(["djpeg", "-nosmooth", "-dct", "int", "-ppm"], input=packed, capture_output=True, check=True).stdout
    shown = Image.open(io.BytesIO(shown))
    expect(name, shown)
    return packed, shown


def main():
    FOLDER.mkdir(exist_ok=True)
    colours = sample()
    faded = colours.copy()
    faded.putalpha(Image.linear_gradient("L").resize(colours.size))
    few = colours.quantize(13)

    saved("colours.png", colours)
    saved("not-packed.png", colours, compress_level=0)
    saved("faded.png", faded)
    saved("grey.png", colours.convert("L"))
    saved("faded-grey.png", faded.convert("LA"))
    saved("two.png", colours.convert("1"))
    saved("table.png", few, transparency=bytes([0, 128, 255, 30]))
    plain = few.convert("RGB")
    saved("one-hidden.png", plain, transparency=plain.getpixel((3, 3)))
    for name, source in (("passes.png", "faded.png"), ("passes-two.png", "two.png")):
        convert(FOLDER / source, name, "-interlace", "PNG")
        expect(name, Image.open(FOLDER / name))
    convert(FOLDER / "faded.png", "deep.png", "-depth", "16", "-define", "png:bit-depth=16")
    expect("deep.png", faded)

    saved("colours.bmp", colours)
    saved("table.bmp", few)
    saved("two.bmp", colours.convert("1"))
    for name, source, options in (("packed.bmp", "table.png", ("-alpha", "off", "-type", "palette", "-compress", "RLE")),
                                  ("halves.bmp", "colours.png", ("-define", "bmp:subtype=RGB565")),
                                  ("faded.bmp", "faded.png", ())):
        convert(FOLDER / source, name, *options)
        expect(name, Image.open(FOLDER / name))
    faded.resize((32, 32)).save(FOLDER / "sizes.ico", sizes=[(16, 16), (32, 32)])
    expect("sizes.ico", faded.resize((32, 32)))
    faded.resize((16, 16)).save(FOLDER / "faded.ico", sizes=[(16, 16)], bitmap_format="bmp")
    expect("faded.ico", faded.resize((16, 16)))
    hole = plain.resize((16, 16)).convert("RGBA")
    hole.paste((0, 0, 0, 0), (2, 3, 9, 8))
    hole.save(FOLDER / "hole.png")
    convert(FOLDER / "hole.png", "hole.ico", "-colors", "16")
    (FOLDER / "hole.png").unlink()
    expect("hole.ico", Image.open(FOLDER / "hole.ico"))

    packed, shown = jpeg("colours.jpg", colours, "-quality", "85", "-sample", "1x1")
    jpeg("half.jpg", colours, "-quality", "75", "-sample", "2x2")
    jpeg("odd.jpg", colours, "-quality", "90", "-sample", "2x2,1x2,2x1")
    jpeg("pieces.jpg", colours, "-restart", "2B")
    jpeg("grey.jpg", colours.convert("L"), "-quality", "80")
    jpeg("red-green-blue.jpg", colours, "-rgb")
    jpeg("progressive.jpg", colours, "-progressive", "-sample", "2x1")
    jpeg("progressive-pieces.jpg", colours, "-progressive", "-restart", "1B")
    saved("inks.jpg", colours.convert("CMYK"), quality=95)
    exif = b"Exif\0\0MM" + struct.pack(">HIHHHIHHI", 42, 8, 1, 0x112, 3, 1, 6, 0, 0)
    (FOLDER / "turned.jpg").write_bytes(packed[:2] + b"\xff\xe1" + struct.pack(">H", len(exif) + 2) + exif + packed[2:])
    expect("turned.jpg", shown.transpose(Image.Transpose.ROTATE_270))


main()
