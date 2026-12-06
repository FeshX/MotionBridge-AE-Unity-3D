"""生成两个 fixture 的 RGBA PNG。

- sample-native：3 层原生动画，按钮图带安全边距与光效。
- sample-baked：480x270 / 30 帧烘焙序列 + 分层终态，序列只覆盖按钮层。

不依赖第三方库：直接写 PNG（IHDR + zlib 压缩的 IDAT）。
"""

import math
import os
import struct
import zlib

HERE = os.path.dirname(os.path.abspath(__file__))
FIXTURES = os.path.join(HERE, "..", "fixtures")


def clamp01(value):
    return 0.0 if value < 0.0 else (1.0 if value > 1.0 else value)


def write_png(path, width, height, rows):
    raw = bytearray()
    for row in rows:
        raw.append(0)
        raw.extend(row)

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    ihdr = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    body = (
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", ihdr)
        + chunk(b"IDAT", zlib.compress(bytes(raw), 9))
        + chunk(b"IEND", b"")
    )
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as handle:
        handle.write(body)
    print("wrote %s (%dx%d, %d bytes)" % (path, width, height, len(body)))


def rounded_rect_distance(x, y, width, height, radius):
    dx = abs(x - width / 2.0) - (width / 2.0 - radius)
    dy = abs(y - height / 2.0) - (height / 2.0 - radius)
    ox = max(dx, 0.0)
    oy = max(dy, 0.0)
    return math.hypot(ox, oy) + min(max(dx, dy), 0.0) - radius


def gradient_rows(width, height):
    rows = []
    for y in range(height):
        t = y / float(height - 1)
        r = int(10 + 12 * t)
        g = int(14 + 20 * t)
        b = int(32 + 44 * t)
        rows.append(bytes([r, g, b, 255]) * width)
    return rows


def blob_pixel(lx, ly, margin, visual_w, visual_h, radius, color, glow, alpha_scale):
    distance = rounded_rect_distance(lx - margin, ly - margin, visual_w, visual_h, radius)
    if distance <= 0.0:
        alpha = clamp01(0.5 - distance)
        rgb = color
    else:
        alpha = clamp01(0.45 * math.exp(-distance / 7.0))
        rgb = glow
    return rgb[0], rgb[1], rgb[2], int(round(alpha * alpha_scale * 255.0))


def make_button(width, height, visual_width, visual_height, margin, radius, color, glow):
    rows = []
    for y in range(height):
        row = bytearray()
        for x in range(width):
            r, g, b, a = blob_pixel(x, y, margin, visual_width, visual_height, radius, color, glow, 1.0)
            row.extend((r, g, b, a))
        rows.append(bytes(row))
    return rows


def make_frame(width, height, left, top, box_w, box_h, margin, visual_w, visual_h, radius, color, glow, alpha_scale):
    transparent = bytes(4 * width)
    rows = []
    for y in range(height):
        if y < top or y >= top + box_h:
            rows.append(transparent)
            continue

        row = bytearray(transparent)
        ly = y - top
        x_start = max(0, left)
        x_end = min(width, left + box_w)
        for x in range(x_start, x_end):
            lx = x - left
            r, g, b, a = blob_pixel(lx, ly, margin, visual_w, visual_h, radius, color, glow, alpha_scale)
            row[x * 4] = r
            row[x * 4 + 1] = g
            row[x * 4 + 2] = b
            row[x * 4 + 3] = a
        rows.append(bytes(row))
    return rows


def make_panel(width, height, radius, color, alpha=255):
    rows = []
    for y in range(height):
        row = bytearray()
        for x in range(width):
            distance = rounded_rect_distance(x, y, width, height, radius)
            a = clamp01(0.5 - distance)
            row.extend((color[0], color[1], color[2], int(round(a * alpha))))
        rows.append(bytes(row))
    return rows


def composite_button(rows, left, top, box_w, box_h, margin, visual_w, visual_h, radius, color, glow):
    """把按钮按 straight alpha 叠到已经铺好背景的行缓冲上。"""
    for y in range(top, top + box_h):
        row = rows[y]
        ly = y - top
        for x in range(left, left + box_w):
            lx = x - left
            r, g, b, a = blob_pixel(lx, ly, margin, visual_w, visual_h, radius, color, glow, 1.0)
            if a == 0:
                continue
            alpha = a / 255.0
            i = x * 4
            row[i] = int(round(r * alpha + row[i] * (1.0 - alpha)))
            row[i + 1] = int(round(g * alpha + row[i + 1] * (1.0 - alpha)))
            row[i + 2] = int(round(b * alpha + row[i + 2] * (1.0 - alpha)))


def make_native_reference():
    """按终态布局合成 AE 参考帧：背景 + 两个按钮在各自终态位置。"""
    comp_w, comp_h = 1920, 1080
    rows = [bytearray(r) for r in gradient_rows(comp_w, comp_h)]

    composite_button(rows, 540, 620, 440, 160, 20, 400, 120, 18, (74, 144, 255), (90, 170, 255))
    composite_button(rows, 940, 620, 440, 160, 20, 400, 120, 18, (255, 150, 60), (255, 190, 110))

    out = os.path.join(FIXTURES, "sample-native", "reference", "handoff.png")
    write_png(out, comp_w, comp_h, [bytes(r) for r in rows])


def make_native():
    out = os.path.join(FIXTURES, "sample-native", "assets")
    write_png(os.path.join(out, "background.png"), 1920, 1080, gradient_rows(1920, 1080))
    write_png(os.path.join(out, "play.png"), 440, 160,
              make_button(440, 160, 400, 120, 20, 18, (74, 144, 255), (90, 170, 255)))
    write_png(os.path.join(out, "settings.png"), 440, 160,
              make_button(440, 160, 400, 120, 20, 18, (255, 150, 60), (255, 190, 110)))


def make_baked():
    width, height = 480, 270
    frame_count = 30
    box_w, box_h = 80, 56
    margin = 8
    visual_w, visual_h = 64, 40
    radius = 12
    color = (74, 144, 255)
    glow = (90, 170, 255)

    out = os.path.join(FIXTURES, "sample-baked", "assets")
    write_png(os.path.join(out, "bg.png"), width, height, gradient_rows(width, height))
    write_png(os.path.join(out, "play.png"), box_w, box_h,
              make_button(box_w, box_h, visual_w, visual_h, margin, radius, color, glow))

    start_y, end_y = 220.0, 150.0
    for i in range(frame_count):
        t = i / float(frame_count - 1)
        eased = t * t * (3.0 - 2.0 * t)
        cy = start_y + (end_y - start_y) * eased
        alpha_scale = clamp01(t / 0.55)

        left = int(round(width / 2.0 - box_w / 2.0))
        top = int(round(cy - box_h / 2.0))
        rows = make_frame(width, height, left, top, box_w, box_h, margin,
                          visual_w, visual_h, radius, color, glow, alpha_scale)
        write_png(os.path.join(out, "transition", "frame_%06d.png" % i), width, height, rows)


def make_partial():
    """局部烘焙：序列只覆盖合成中间一块区域，其余层保持原生。"""
    comp_w, comp_h = 480, 270
    frame_w, frame_h = 400, 140
    frame_count = 30

    out = os.path.join(FIXTURES, "sample-partial", "assets")
    write_png(os.path.join(out, "backdrop.png"), comp_w, comp_h, gradient_rows(comp_w, comp_h))
    write_png(os.path.join(out, "card.png"), 100, 80, make_panel(100, 80, 10, (28, 36, 52)))
    write_png(os.path.join(out, "hud.png"), 60, 24, make_panel(60, 24, 8, (236, 240, 250)))
    write_png(os.path.join(out, "play.png"), 80, 56,
              make_button(80, 56, 64, 40, 8, 12, (74, 144, 255), (90, 170, 255)))

    for i in range(frame_count):
        t = i / float(frame_count - 1)
        eased = t * t * (3.0 - 2.0 * t)
        top = 100.0 + (20.0 - 100.0) * eased
        left = int(round(frame_w / 2.0 - 40))
        rows = make_frame(frame_w, frame_h, left, int(round(top)), 80, 56,
                          8, 64, 40, 12, (74, 144, 255), (90, 170, 255), clamp01(t / 0.55))
        write_png(os.path.join(out, "transition", "frame_%06d.png" % i), frame_w, frame_h, rows)


def main():
    make_native()
    make_native_reference()
    make_baked()
    make_partial()


if __name__ == "__main__":
    main()
