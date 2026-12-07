#!/usr/bin/env python3
"""Generate assets/EcoBrowse.ico without external dependencies.

The artwork mirrors the native new-tab logo: a green rounded square with a white
leaf. It is rendered at 4x and box-filtered down so the small sizes stay clean.
Run from anywhere:  python3 tools/make-icon.py
"""

import math
import os
import struct
import zlib

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "assets", "EcoBrowse.ico")
SIZES = (16, 24, 32, 48, 64, 128, 256)
SS = 4

GREEN = (30, 142, 62)
WHITE = (255, 255, 255)
STEM_ALPHA = 200 / 255.0

# Same leaf outline as NewTabPage.DrawLogo (normalised 0..1).
LEAF = (
    (0.26, 0.74),
    (0.26, 0.74, 0.31, 0.34, 0.58, 0.16, 0.80, 0.20),
    (0.80, 0.20, 0.78, 0.57, 0.55, 0.80, 0.26, 0.74),
)
STEM_A = (0.30, 0.73)
STEM_B = (0.58, 0.45)


def bezier(p0, p1, p2, p3, steps=24):
    points = []
    for i in range(steps + 1):
        t = i / steps
        u = 1 - t
        x = u * u * u * p0[0] + 3 * u * u * t * p1[0] + 3 * u * t * t * p2[0] + t * t * t * p3[0]
        y = u * u * u * p0[1] + 3 * u * u * t * p1[1] + 3 * u * t * t * p2[1] + t * t * t * p3[1]
        points.append((x, y))
    return points


def leaf_polygon(scale):
    pts = []
    first = LEAF[0]
    for seg in LEAF[1:]:
        curve = bezier((first[0], first[1]), (seg[0], seg[1]), (seg[2], seg[3]), (seg[4], seg[5]))
        pts.extend(curve)
        first = (seg[4], seg[5])
    return [(x * scale, y * scale) for x, y in pts]


def inside_polygon(x, y, poly):
    inside = False
    j = len(poly) - 1
    for i in range(len(poly)):
        xi, yi = poly[i]
        xj, yj = poly[j]
        if (yi > y) != (yj > y):
            if x < (xj - xi) * (y - yi) / (yj - yi) + xi:
                inside = not inside
        j = i
    return inside


def inside_round_rect(x, y, n, radius):
    cx = min(max(x, radius), n - radius)
    cy = min(max(y, radius), n - radius)
    return (x - cx) ** 2 + (y - cy) ** 2 <= radius * radius


def distance_to_segment(x, y, ax, ay, bx, by):
    dx, dy = bx - ax, by - ay
    length2 = dx * dx + dy * dy
    if length2 == 0:
        return math.hypot(x - ax, y - ay)
    t = max(0.0, min(1.0, ((x - ax) * dx + (y - ay) * dy) / length2))
    return math.hypot(x - (ax + t * dx), y - (ay + t * dy))


def render(size):
    n = size * SS
    radius = 0.28 * n
    poly = leaf_polygon(n)
    stem_r = 0.045 * n * 0.5
    ax, ay = STEM_A[0] * n, STEM_A[1] * n
    bx, by = STEM_B[0] * n, STEM_B[1] * n

    # Premultiplied RGBA accumulation, then box-filter to the target size.
    out = bytearray(size * size * 4)
    for ty in range(size):
        for tx in range(size):
            sr = sg = sb = sa = 0.0
            for sy in range(SS):
                py = ty * SS + sy + 0.5
                for sx in range(SS):
                    px = tx * SS + sx + 0.5
                    if not inside_round_rect(px, py, n, radius):
                        continue
                    r, g, b, a = GREEN[0], GREEN[1], GREEN[2], 1.0
                    if inside_polygon(px, py, poly):
                        r, g, b = WHITE
                        if distance_to_segment(px, py, ax, ay, bx, by) <= stem_r:
                            r = GREEN[0] * STEM_ALPHA + r * (1 - STEM_ALPHA)
                            g = GREEN[1] * STEM_ALPHA + g * (1 - STEM_ALPHA)
                            b = GREEN[2] * STEM_ALPHA + b * (1 - STEM_ALPHA)
                    sr += r * a
                    sg += g * a
                    sb += b * a
                    sa += a
            if sa == 0:
                continue
            idx = (ty * size + tx) * 4
            out[idx] = round(sr / sa)
            out[idx + 1] = round(sg / sa)
            out[idx + 2] = round(sb / sa)
            out[idx + 3] = round(sa / (SS * SS) * 255)
    return bytes(out)


def png(size, rgba):
    raw = bytearray()
    stride = size * 4
    for y in range(size):
        raw.append(0)  # filter: none
        raw.extend(rgba[y * stride:(y + 1) * stride])

    def chunk(tag, data):
        return (
            struct.pack(">I", len(data))
            + tag
            + data
            + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)
        )

    header = struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0)
    return (
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", header)
        + chunk(b"IDAT", zlib.compress(bytes(raw), 9))
        + chunk(b"IEND", b"")
    )


def main():
    images = [(size, png(size, render(size))) for size in SIZES]
    header = struct.pack("<HHH", 0, 1, len(images))
    entries = bytearray()
    blobs = bytearray()
    offset = 6 + 16 * len(images)
    for size, data in images:
        entries.extend(
            struct.pack(
                "<BBBBHHII",
                size if size < 256 else 0,
                size if size < 256 else 0,
                0,
                0,
                1,
                32,
                len(data),
                offset,
            )
        )
        blobs.extend(data)
        offset += len(data)

    with open(OUT, "wb") as fh:
        fh.write(header + entries + blobs)
    print(f"wrote {OUT} ({os.path.getsize(OUT)} bytes, {len(images)} sizes)")


if __name__ == "__main__":
    main()
