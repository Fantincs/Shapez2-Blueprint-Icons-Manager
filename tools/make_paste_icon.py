"""Generates src/BlueprintManager/Resources/PasteIcons.png: a white line-art clipboard on a transparent background,
in the style of the game's toolbar icons. Pure standard library (no Pillow) so any agent can regenerate it.

Usage: python tools/make_paste_icon.py
"""
import math
import struct
import zlib
from pathlib import Path

SIZE = 128            # output pixels
VIEW = 24.0           # design units (same as the mockup SVG)
STROKE = 2.2          # design units
SUPERSAMPLE = 4
OUT = Path(__file__).resolve().parent.parent / "src" / "BlueprintManager" / "Resources" / "PasteIcons.png"


def sd_round_box(px, py, cx, cy, hw, hh, r):
    qx = abs(px - cx) - (hw - r)
    qy = abs(py - cy) - (hh - r)
    outside = math.hypot(max(qx, 0.0), max(qy, 0.0))
    inside = min(max(qx, qy), 0.0)
    return outside + inside - r


def sd_segment(px, py, ax, ay, bx, by):
    pax, pay, bax, bay = px - ax, py - ay, bx - ax, by - ay
    h = max(0.0, min(1.0, (pax * bax + pay * bay) / (bax * bax + bay * bay)))
    return math.hypot(pax - bax * h, pay - bay * h)


def coverage(x, y):
    """True if the design-space point is painted."""
    half = STROKE / 2
    # Clip at the top: filled rounded box, with a transparent gap around it cut into the board outline.
    clip = sd_round_box(x, y, 12, 4.4, 3.4, 2.0, 1.0)
    if clip <= 0:
        return True
    board = abs(sd_round_box(x, y, 12, 13, 7, 8.5, 2.0)) - half
    if board <= 0 and clip > 1.0:
        return True
    lines = min(sd_segment(x, y, 8.8, 12, 15.2, 12), sd_segment(x, y, 8.8, 16, 13.2, 16)) - half
    return lines <= 0


def render():
    rows = []
    step = VIEW / SIZE
    for j in range(SIZE):
        row = bytearray([0])  # PNG filter type: none
        for i in range(SIZE):
            hits = 0
            for sj in range(SUPERSAMPLE):
                for si in range(SUPERSAMPLE):
                    x = (i + (si + 0.5) / SUPERSAMPLE) * step
                    y = (j + (sj + 0.5) / SUPERSAMPLE) * step
                    hits += coverage(x, y)
            alpha = round(255 * hits / SUPERSAMPLE ** 2)
            row += bytes((255, 255, 255, alpha))
        rows.append(bytes(row))
    return b"".join(rows)


def write_png(path, width, height, rgba):
    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    header = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(rgba, 9)) + chunk(b"IEND", b"")
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(png)


if __name__ == "__main__":
    write_png(OUT, SIZE, SIZE, render())
    print(f"Wrote {OUT}")
