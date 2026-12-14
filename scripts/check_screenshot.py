#!/usr/bin/env python3
"""Check a screenshot is a non-blank PNG of the screen's layout: 1280x720, or a whole multiple on a Retina display."""
import struct
import sys
import zlib

WIDTH, HEIGHT = 1280, 720
CHANNELS = {2: 3, 6: 4}  # 8-bit RGB and RGBA, which Unity writes


def read_pixels(data, points=()):
    """Return (width, height, set of distinct pixel values, pixels at the layout points) for an 8-bit, non-interlaced RGB(A) PNG."""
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
    scale = max(width // WIDTH, 1)
    sampled = {}
    rows = {}
    for point in points:
        rows.setdefault(point[1] * scale, []).append(point)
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
        for point in rows.get(y, ()):
            i = point[0] * scale * bpp
            sampled[point] = bytes(line[i:i + 3])
        previous = line
    return width, height, colours, sampled


def problem(data):
    """Why the screenshot is not acceptable, or None."""
    try:
        width, height, colours, _ = read_pixels(data)
    except ValueError as error:
        return str(error)
    scale = width // WIDTH
    if scale < 1 or (width, height) != (WIDTH * scale, HEIGHT * scale):
        return f"size {width}x{height} is not {WIDTH}x{HEIGHT} or a whole multiple of it"
    if len(colours) < 2:
        return "blank: every pixel is the same colour"
    return None


# Layout points that show the mockup's bars, side panel and palette (SCR-010, SCR-011, SCR-017).
BACKGROUND, FILL, FRAME, BUTTON = 0x121218, 0x1e1e28, 0x786a46, 0x4a3422
FRAME_POINTS = {
    (700, 0): FRAME, (700, 12): FILL, (700, 23): FRAME, (700, 25): BACKGROUND,  # top bar
    (1166, 5): BUTTON,  # End turn
    (961, 360): BACKGROUND, (964, 360): FRAME, (970, 680): FILL, (1279, 360): FRAME,  # side panel
    (700, 695): BACKGROUND, (700, 696): FRAME, (700, 708): FILL, (700, 719): FRAME,  # bottom bar
}


# The battle result form covers everything but the bottom bar (SCR-007).
RESULT_POINTS = {
    (700, 0): FRAME, (700, 12): FILL, (0, 360): FRAME, (1270, 360): FILL, (1279, 360): FRAME,  # the form
    (700, 695): FRAME, (700, 696): FRAME, (700, 708): FILL, (700, 719): FRAME,  # its foot and the bottom bar
}


def frame_problem(data, points=FRAME_POINTS):
    """Why the frames are not where the layout has them, in the mockup's colours, or None."""
    sampled = read_pixels(data, points)[3]
    for point, expected in points.items():
        seen = sampled[point]
        wanted = expected.to_bytes(3, "big")
        if any(abs(a - b) > 2 for a, b in zip(seen, wanted)):
            return f"at {point} expected #{wanted.hex()}, found #{seen.hex()}"
    return None


# The greybox battle scene's colours (SkirmishScreen.cs): the two sides' Units, then low and tall cover. The side edges
# are darker shades, so they don't count as Units.
BATTLE_COLOURS = {"own Units": 0x3c78d8, "enemy Units": 0xd0453a, "low cover": 0xc8b27c, "tall cover": 0x55453a}
# From behind the player's Officer (PCH-001): the Officer's marker, its side, the aim line and the ground, and the
# ready indicator's bar (CMD-029), green as the Officer has not yet fired.
OFFICER_COLOURS = {"Officer marker": 0xf4e070, "own Units": 0x3c78d8, "aim line": 0x40f0f0, "ground": 0x6b7a4a,
                   "ready indicator": 0x60e060}
# A shot just fired (CMD-028, SkirmishScreen.cs): its tracer, and the marker on what it struck. Both are small, so fewer
# pixels are asked for.
SHOT_COLOURS = {"shot tracer": 0xfff4b0, "hit marker": 0xff8a1c}
SHOT_PIXELS = 30
BATTLE_PIXELS = 100  # at 1280x720; each shows far more than this


def battle_problem(data, names=tuple(BATTLE_COLOURS)):
    """Why the battle picture does not show both sides and both kinds of cover, or None (FOW-011).
    A decided battle may have a side with nobody left, so there only the cover is asked for."""
    every = [(x, y) for y in range(HEIGHT) for x in range(WIDTH)]
    sampled = read_pixels(data, every)[3]
    for name in names:
        colour = {**BATTLE_COLOURS, **OFFICER_COLOURS}[name]
        wanted = colour.to_bytes(3, "big")
        seen = sum(all(abs(a - b) <= 12 for a, b in zip(pixel, wanted)) for pixel in sampled.values())
        if seen < BATTLE_PIXELS:
            return f"too little of the {name} colour #{wanted.hex()}: {seen} pixels"
    return None


def shots_problem(data):
    """Why the picture of a shot just fired shows no tracer or no hit marker, or None (CMD-028)."""
    every = [(x, y) for y in range(HEIGHT) for x in range(WIDTH)]
    sampled = read_pixels(data, every)[3]
    for name, colour in SHOT_COLOURS.items():
        wanted = colour.to_bytes(3, "big")
        seen = sum(all(abs(a - b) <= 12 for a, b in zip(pixel, wanted)) for pixel in sampled.values())
        if seen < SHOT_PIXELS:
            return f"too little of the {name} colour #{wanted.hex()}: {seen} pixels"
    return None


def main(argv):
    with open(argv[1], "rb") as file:
        data = file.read()
    if "--battle" in argv[2:]:
        error = problem(data) or battle_problem(data)
    elif "--officer" in argv[2:]:
        error = problem(data) or battle_problem(data, tuple(OFFICER_COLOURS))
    elif "--shots" in argv[2:]:
        error = problem(data) or battle_problem(data) or shots_problem(data)
    elif "--battle-over" in argv[2:]:
        error = problem(data) or battle_problem(data, ("low cover", "tall cover"))
    else:
        error = problem(data) or frame_problem(data, RESULT_POINTS if "--result" in argv[2:] else FRAME_POINTS)
    print(f"{argv[1]}: {error or 'OK'}")
    return 1 if error else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
