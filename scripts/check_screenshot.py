#!/usr/bin/env python3
"""Check a screenshot is a non-blank PNG of the screen's layout: 1280x720, or a whole multiple on a Retina display."""
import struct
import sys
import zlib

WIDTH, HEIGHT = 1280, 720
CHANNELS = {2: 3, 6: 4}  # 8-bit RGB and RGBA, which Unity writes


def read_pixels(data):
    """Return (width, height, set of distinct pixel values) for an 8-bit, non-interlaced RGB(A) PNG."""
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("not a PNG")
    pos, idat, header = 8, b"", None
    while pos < len(data):
        length, kind = struct.unpack(">I4s", data[pos:pos + 8])
        body = data[pos + 8:pos + 8 + length]
        if kind == b"IHDR":
            header = struct.unpack(">IIBBBBB", body)
        elif kind == b"IDAT":
            idat += body
        pos += 12 + length
    width, height, depth, colour, _, _, interlace = header
    if depth != 8 or colour not in CHANNELS or interlace:
        raise ValueError("unsupported PNG format")
    bpp = CHANNELS[colour]
    stride = width * bpp
    raw = zlib.decompress(idat)
    previous = bytearray(stride)
    colours = set()
    for y in range(height):
        start = y * (stride + 1)
        method = raw[start]
        line = bytearray(raw[start + 1:start + 1 + stride])
        for i in range(stride):
            left = line[i - bpp] if i >= bpp else 0
            up = previous[i]
            corner = previous[i - bpp] if i >= bpp else 0
            if method == 1:
                line[i] = (line[i] + left) & 255
            elif method == 2:
                line[i] = (line[i] + up) & 255
            elif method == 3:
                line[i] = (line[i] + (left + up) // 2) & 255
            elif method == 4:
                guess = left + up - corner
                pa, pb, pc = abs(guess - left), abs(guess - up), abs(guess - corner)
                line[i] = (line[i] + (left if pa <= pb and pa <= pc else up if pb <= pc else corner)) & 255
        if len(colours) < 2:
            colours.update(bytes(line[i:i + 3]) for i in range(0, stride, bpp))
        previous = line
    return width, height, colours


def problem(data):
    """Why the screenshot is not acceptable, or None."""
    try:
        width, height, colours = read_pixels(data)
    except ValueError as error:
        return str(error)
    scale = width // WIDTH
    if scale < 1 or (width, height) != (WIDTH * scale, HEIGHT * scale):
        return f"size {width}x{height} is not {WIDTH}x{HEIGHT} or a whole multiple of it"
    if len(colours) < 2:
        return "blank: every pixel is the same colour"
    return None


def main(argv):
    with open(argv[1], "rb") as file:
        data = file.read()
    error = problem(data)
    print(f"{argv[1]}: {error or 'OK'}")
    return 1 if error else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
