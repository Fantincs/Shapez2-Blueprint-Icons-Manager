"""Generates the library multi-select checkboxes in src/BlueprintManager/Resources/:
- CheckboxOff.png: white rounded outline on a transparent background;
- CheckboxOn.png: orange rounded box (the game's heading orange) with a dark check mark.
Pure standard library (no Pillow) so any agent can regenerate them.

Usage: python tools/make_checkbox_icons.py
"""
import math
import struct
import zlib
from pathlib import Path

SIZE = 64             # output pixels
VIEW = 24.0           # design units
SUPERSAMPLE = 4
OUT = Path(__file__).resolve().parent.parent / "src" / "BlueprintManager" / "Resources"
ORANGE = (245, 163, 58)
DARK = (20, 24, 38)


def sd_round_box(px, py, cx, cy, hw, hh, r):
    qx = abs(px - cx) - (hw - r)
    qy = abs(py - cy) - (hh - r)
    return math.hypot(max(qx, 0.0), max(qy, 0.0)) + min(max(qx, qy), 0.0) - r


def sd_segment(px, py, ax, ay, bx, by):
    pax, pay, bax, bay = px - ax, py - ay, bx - ax, by - ay
    h = max(0.0, min(1.0, (pax * bax + pay * bay) / (bax * bax + bay * bay)))
    return math.hypot(pax - bax * h, pay - bay * h)


def off_pixel(x, y):
    """White outline only."""
    edge = abs(sd_round_box(x, y, 12, 12, 9.5, 9.5, 2.5)) - 1.1
    return (255, 255, 255) if edge <= 0 else None


def on_pixel(x, y):
    """Orange filled box with a dark check mark."""
    if sd_round_box(x, y, 12, 12, 10.6, 10.6, 3.0) > 0:
        return None
    check = min(sd_segment(x, y, 6.6, 12.4, 10.3, 16.0), sd_segment(x, y, 10.3, 16.0, 17.6, 8.0)) - 1.45
    return DARK if check <= 0 else ORANGE


def render(pixel):
    rows = []
    step = VIEW / SIZE
    for j in range(SIZE):
        row = bytearray([0])  # PNG filter type: none
        for i in range(SIZE):
            r = g = b = hits = 0
            for sj in range(SUPERSAMPLE):
                for si in range(SUPERSAMPLE):
                    color = pixel((i + (si + 0.5) / SUPERSAMPLE) * step, (j + (sj + 0.5) / SUPERSAMPLE) * step)
                    if color:
                        hits += 1
                        r, g, b = r + color[0], g + color[1], b + color[2]
            if hits:
                row += bytes((r // hits, g // hits, b // hits, round(255 * hits / SUPERSAMPLE ** 2)))
            else:
                row += bytes((0, 0, 0, 0))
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
    for name, pixel in (("CheckboxOff.png", off_pixel), ("CheckboxOn.png", on_pixel)):
        write_png(OUT / name, SIZE, SIZE, render(pixel))
        print(f"Wrote {OUT / name}")
