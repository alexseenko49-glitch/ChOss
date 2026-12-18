# -*- coding: utf-8 -*-
"""
Генератор текстур для игры ChOss.
Все текстуры рисуются процедурно (numpy + Pillow), поэтому они полностью оригинальные.
Запуск:  python3 make_textures.py <папка_вывода> <папка_со_шрифтами>
"""
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

OUT = sys.argv[1] if len(sys.argv) > 1 else "out"
FONTS = sys.argv[2] if len(sys.argv) > 2 else "."
os.makedirs(OUT, exist_ok=True)

SERIF_BOLD = os.path.join(FONTS, "RussoOne-Regular.ttf")   # заголовки
SANS_BOLD = os.path.join(FONTS, "Rubik-Bold.ttf")


def save(img, name):
    img.save(os.path.join(OUT, name), optimize=True)


def font(path, size):
    return ImageFont.truetype(path, size)


# ---------------------------------------------------------------- шум
def fft_noise(h, w, power=2.0, seed=0):
    """Бесшовный (периодический) шум 1/f^power, нормированный в 0..1."""
    rng = np.random.default_rng(seed)
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.fftfreq(w)[None, :]
    f = np.sqrt(fx * fx + fy * fy)
    f[0, 0] = 1.0
    amp = 1.0 / (f ** power)
    amp[0, 0] = 0.0
    phase = rng.uniform(0, 2 * np.pi, (h, w))
    spec = amp * np.exp(1j * phase)
    n = np.real(np.fft.ifft2(spec))
    n -= n.min()
    n /= max(n.max(), 1e-9)
    return n


def value_noise(h, w, cells, seed=0):
    rng = np.random.default_rng(seed)
    small = rng.random((cells, cells)).astype(np.float32)
    img = Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
    return np.asarray(img).astype(np.float32) / 255.0


def to_img(rgb, alpha=None):
    rgb = np.clip(rgb, 0, 255).astype(np.uint8)
    if alpha is None:
        return Image.fromarray(rgb, "RGB")
    a = np.clip(alpha * 255 if alpha.max() <= 1.0 else alpha, 0, 255).astype(np.uint8)
    return Image.fromarray(np.dstack([rgb, a]), "RGBA")


# ---------------------------------------------------------------- дерево доски
def wood_tile(size, base, dark, seed, angle):
    """Квадрат паркета: годичные кольца, волокна, лаковый блеск, фаска."""
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    rng = np.random.default_rng(seed)
    warp = value_noise(size, size, 5, seed) * 2 - 1
    warp2 = value_noise(size, size, 14, seed + 7) * 2 - 1
    a = math.radians(angle)
    u = x * math.cos(a) + y * math.sin(a)
    v = -x * math.sin(a) + y * math.cos(a)
    cx = rng.uniform(-300, 300)
    rings = np.sin((np.sqrt((v - cx) ** 2 * 0.02 + (u * 0.02) ** 2) * 0 + v + warp * 9 + warp2 * 2.5) * 0.33)
    rings = (rings + 1) / 2
    rings = rings ** 2.2
    fibers = value_noise(size, 1, 64, seed + 3)  # волокна вдоль направления
    fib = np.asarray(Image.fromarray((fibers * 255).astype(np.uint8)).resize((size * 3, size * 3), Image.BICUBIC)
                     .rotate(angle, resample=Image.BICUBIC).crop((size, size, size * 2, size * 2))).astype(np.float32) / 255
    fine = fft_noise(size, size, 1.2, seed + 11)
    t = 0.55 * rings + 0.25 * fib + 0.2 * fine
    base = np.array(base, np.float32)
    dark = np.array(dark, np.float32)
    col = base[None, None, :] * (1 - t[..., None]) + dark[None, None, :] * t[..., None]
    # лаковый блеск (мягкий диагональный блик)
    gloss = np.exp(-(((x - y) / size + 0.15) ** 2) / 0.08) * 18
    col += gloss[..., None]
    # фаска по краям квадрата
    e = np.minimum(np.minimum(x, y), np.minimum(size - 1 - x, size - 1 - y))
    bevel = np.clip(1 - e / 4.0, 0, 1)
    tl = ((x < y) * 1.0)  # нижний-левый треугольник
    edge_light = np.where((x < size - 1 - y), 1.0, -1.0)  # верх-лево светлее, низ-право темнее
    col += (bevel * edge_light * 22)[..., None]
    col *= (1 - bevel * 0.12)[..., None]
    # мелкая пористость
    pores = (rng.random((size, size)) > 0.985) * rng.uniform(10, 30, (size, size))
    col -= pores[..., None]
    return to_img(col)


def smooth_tile(size, base, seed):
    """Гладкая лакированная клетка: лёгкий шум, мягкий блик, фаска. Без волнистых линий."""
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    n = fft_noise(size, size, 2.6, seed) - 0.5
    col = np.array(base, np.float32)[None, None, :] * (1 + n[..., None] * 0.05)
    # мягкий диагональный блик лака
    gloss = np.exp(-(((x - y) / size + 0.25) ** 2) / 0.12) * 14
    col += gloss[..., None]
    # общий объём: верх-лево светлее
    col *= (1.03 - 0.06 * (x + y) / (2 * size))[..., None]
    e = np.minimum(np.minimum(x, y), np.minimum(size - 1 - x, size - 1 - y))
    bevel = np.clip(1 - e / 3.5, 0, 1)
    edge_light = np.where((x < size - 1 - y), 1.0, -1.0)
    col += (bevel * edge_light * 20)[..., None]
    return to_img(col)


def make_tiles():
    S = 128
    for i in range(4):
        save(smooth_tile(S, (244, 246, 250), 100 + i), f"tile_light_{i}.png")
        save(smooth_tile(S, (150, 200, 238), 200 + i), f"tile_dark_{i}.png")


def make_table():
    """Стол вокруг малой доски: гладкая матовая серо-голубая столешница (бесшовная)."""
    S = 256
    n = fft_noise(S, S, 2.8, 302)
    col = np.zeros((S, S, 3), np.float32) + np.array([92, 110, 138], np.float32)[None, None]
    col *= (0.94 + 0.12 * n)[..., None]
    save(to_img(col), "table.png")


def make_frame():
    """Рамка доски: тёмное дерево с латунной инкрустацией (тайл 128x32)."""
    W, H = 128, 32
    y = np.mgrid[0:H, 0:W][0].astype(np.float32)
    n = fft_noise(H, W, 1.4, 77)
    t = np.zeros((H, W, 3), np.float32) + np.array([46, 58, 78], np.float32)[None, None]
    t *= (0.9 + 0.2 * n)[..., None]
    t += (np.exp(-((y - 6) ** 2) / 8.0) * 40)[..., None]
    brass = np.array([140, 205, 255], np.float32)
    band = np.exp(-((y - 22) ** 2) / 2.0)
    t = t * (1 - band[..., None]) + brass[None, None, :] * (0.75 + 0.35 * np.exp(-((y - 21.3) ** 2) / 0.6))[..., None] * band[..., None]
    shade = 1.0 + (6 - y) / 40.0
    t *= np.clip(shade, 0.8, 1.15)[..., None]
    save(to_img(t), "board_frame.png")


# ---------------------------------------------------------------- фигуры (токарные)
LIGHT = np.array([-0.55, -0.65, 0.52])
LIGHT /= np.linalg.norm(LIGHT)

MATERIALS = {
    # base, shadow tint, spec strength, spec power, grain strength
    "white": dict(base=(236, 226, 202), deep=(150, 128, 98), spec=0.55, power=28, grain=0.05, rim=(255, 248, 230)),
    "black": dict(base=(52, 40, 40), deep=(10, 7, 8), spec=0.9, power=48, grain=0.10, rim=(120, 110, 140)),
}


def shade_surface(nx, ny, nz, mat, mask, extra_dark=None, seed=1):
    """Освещение по нормалям: ambient + diffuse + specular + контровой свет."""
    H, W = mask.shape
    m = MATERIALS[mat]
    base = np.array(m["base"], np.float32)
    deep = np.array(m["deep"], np.float32)
    d = np.clip(nx * LIGHT[0] + ny * LIGHT[1] + nz * LIGHT[2], 0, 1)
    # отражение для бликов: V = (0,0,1)
    rz = 2 * d * nz - LIGHT[2]
    spec = np.clip(rz, 0, 1) ** m["power"] * m["spec"]
    rim = np.clip(1 - nz, 0, 1) ** 3 * np.clip(-nx * 0.6 + 0.4, 0, 1)
    lam = 0.28 + 0.82 * d
    col = deep[None, None] * (1 - lam[..., None]) + base[None, None] * lam[..., None]
    grain = (fft_noise(H, W, 1.6, seed) - 0.5) * m["grain"]
    col *= (1 + grain)[..., None]
    if extra_dark is not None:
        col *= (1 - extra_dark)[..., None]
    col += spec[..., None] * 255
    col += rim[..., None] * np.array(m["rim"], np.float32)[None, None] * 0.25
    return col


def lathe(profile_fn, W, H, mat, seed=1, rings=True):
    """Рендер «выточенной» фигуры по профилю w(y). Возвращает RGBA и маску."""
    y = np.arange(H, dtype=np.float32)
    w = np.array([profile_fn(v) for v in y], np.float32)
    w = np.maximum(w, 0)
    # сглаживание профиля
    k = np.array([1, 2, 3, 2, 1], np.float32)
    k /= k.sum()
    w = np.convolve(w, k, mode="same")
    slope = np.gradient(w)
    xs = np.arange(W, dtype=np.float32) - W / 2 + 0.5
    X = xs[None, :].repeat(H, 0)
    Wm = w[:, None].repeat(W, 1)
    inside = np.abs(X) < Wm
    nx = np.where(inside, X / np.maximum(Wm, 1e-3), 0)
    nz = np.sqrt(np.clip(1 - nx * nx, 0, 1))
    # фигура расширяется вниз => поверхность смотрит вверх
    ny = -np.clip(slope, -3, 3)[:, None].repeat(W, 1) * 0.55 * nz
    n = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    nx, ny, nz = nx / n, ny / n, nz / n
    extra = None
    if rings:
        # тонкие токарные риски
        rr = (np.sin(y * 1.7) * 0.5 + 0.5) ** 8 * 0.05
        extra = rr[:, None].repeat(W, 1)
    col = shade_surface(nx, ny, nz, mat, inside, extra, seed)
    # сглаживание края
    edge = np.clip(Wm - np.abs(X), 0, 1)
    alpha = edge * inside
    return col, alpha.astype(np.float32)


def bump_shape(mask_img, mat, blur=6, height=1.0, seed=3, details=None):
    """Рельефная фигура по маске (для коня и креста): карта высот -> нормали."""
    m = np.asarray(mask_img).astype(np.float32) / 255.0
    h = np.asarray(mask_img.filter(ImageFilter.GaussianBlur(blur))).astype(np.float32) / 255.0
    h2 = np.asarray(mask_img.filter(ImageFilter.GaussianBlur(blur * 2.2))).astype(np.float32) / 255.0
    hh = (h * 0.6 + h2 * 0.4) * height * 40
    if details is not None:
        hh += details
    gy, gx = np.gradient(hh)
    nx, ny, nz = -gx, -gy, np.ones_like(hh)
    n = np.sqrt(nx * nx + ny * ny + nz * nz)
    nx, ny, nz = nx / n, ny / n, nz / n
    col = shade_surface(nx, ny, nz, mat, m > 0.5, None, seed)
    return col, m


def comp(*layers, W, H):
    """Наложение слоёв (col, alpha, offset_y) друг на друга."""
    out = np.zeros((H, W, 3), np.float32)
    oa = np.zeros((H, W), np.float32)
    for col, a in layers:
        out = out * (1 - a[..., None]) + col * a[..., None]
        oa = oa + a * (1 - oa)
    return out, oa


# --- примитивы профиля (масштаб 2x: холст 256 x 384)
def sphere(cy, r):
    return lambda y: math.sqrt(max(r * r - (y - cy) ** 2, 0)) if abs(y - cy) < r else 0


def cyl(y0, y1, r):
    return lambda y: r if y0 <= y <= y1 else 0


def cone(y0, y1, r0, r1, curve=1.0):
    def f(y):
        if y0 <= y <= y1:
            t = (y - y0) / max(y1 - y0, 1e-6)
            return r0 + (r1 - r0) * (t ** curve)
        return 0
    return f


def ring(cy, ry, r0, rx):
    def f(y):
        if abs(y - cy) < ry:
            return r0 + rx * math.sqrt(1 - ((y - cy) / ry) ** 2)
        return 0
    return f


def union(*fs):
    return lambda y: max(f(y) for f in fs)


SW, SH = 256, 384           # холст 2x
BOTTOM = 330                # низ основания (2x)


def base_parts():
    return [
        ring(BOTTOM - 14, 16, 58, 16),          # нижний валик
        cyl(BOTTOM - 26, BOTTOM - 2, 66),
        ring(BOTTOM - 34, 9, 48, 12),           # второй валик
        cone(BOTTOM - 44, BOTTOM - 30, 44, 52),
    ]


def finish(col, a, name, scale=2):
    img = to_img(col, a)
    img = img.resize((SW // scale, SH // scale), Image.LANCZOS)
    save(img, name)
    return img


def piece_pawn(mat):
    f = union(*base_parts(),
              cone(BOTTOM - 150, BOTTOM - 40, 22, 46, 2.2),
              ring(BOTTOM - 152, 8, 26, 16),
              cyl(BOTTOM - 160, BOTTOM - 150, 24),
              sphere(BOTTOM - 196, 40))
    return lathe(f, SW, SH, mat, seed=11)


def piece_bishop(mat):
    f = union(*base_parts(),
              cone(BOTTOM - 168, BOTTOM - 40, 20, 44, 2.4),
              ring(BOTTOM - 172, 8, 28, 16),
              ring(BOTTOM - 186, 6, 22, 12),
              lambda y: (34 * math.sqrt(max(1 - ((y - (BOTTOM - 236)) / 52) ** 2, 0)) *
                         (1 - 0.35 * max(0, (BOTTOM - 236 - y) / 52))) if abs(y - (BOTTOM - 236)) < 52 else 0,
              sphere(BOTTOM - 296, 13))
    col, a = lathe(f, SW, SH, mat, seed=12)
    # прорезь митры
    img = Image.new("L", (SW, SH), 0)
    d = ImageDraw.Draw(img)
    d.line([(SW / 2 - 18, BOTTOM - 262), (SW / 2 + 14, BOTTOM - 226)], fill=255, width=7)
    slit = np.asarray(img.filter(ImageFilter.GaussianBlur(1.2))).astype(np.float32) / 255
    col *= (1 - slit * 0.75)[..., None]
    return col, a


def piece_rook(mat):
    f = union(*base_parts(),
              cone(BOTTOM - 186, BOTTOM - 40, 34, 46, 1.6),
              ring(BOTTOM - 186, 8, 38, 10),
              cone(BOTTOM - 196, BOTTOM - 188, 40, 46),
              cyl(BOTTOM - 250, BOTTOM - 196, 48))
    col, a = lathe(f, SW, SH, mat, seed=13)
    # зубцы: вырезы сверху
    cut = Image.new("L", (SW, SH), 0)
    d = ImageDraw.Draw(cut)
    for cx in (-26, 26):
        d.rectangle([SW / 2 + cx - 9, BOTTOM - 252, SW / 2 + cx + 9, BOTTOM - 228], fill=255)
    for cx in (-49, 49):
        d.rectangle([SW / 2 + cx - 7, BOTTOM - 252, SW / 2 + cx + 7, BOTTOM - 228], fill=255)
    c = np.asarray(cut.filter(ImageFilter.GaussianBlur(0.8))).astype(np.float32) / 255
    # внутренняя стенка, видимая сквозь вырез
    inner = np.zeros_like(c)
    inner[BOTTOM - 252:BOTTOM - 228, :] = 1
    col = col * (1 - (c * 0.55)[..., None])
    a = a * (1 - c * 0.35)
    # каменная кладка — тонкие швы
    lines = Image.new("L", (SW, SH), 0)
    d = ImageDraw.Draw(lines)
    for yy in range(BOTTOM - 180, BOTTOM - 60, 22):
        d.line([(0, yy), (SW, yy)], fill=110, width=2)
    lm = np.asarray(lines.filter(ImageFilter.GaussianBlur(0.7))).astype(np.float32) / 255
    col *= (1 - lm * 0.18)[..., None]
    return col, a


def piece_queen(mat):
    f = union(*base_parts(),
              cone(BOTTOM - 200, BOTTOM - 40, 22, 48, 2.3),
              ring(BOTTOM - 202, 8, 30, 14),
              ring(BOTTOM - 216, 6, 24, 12),
              cone(BOTTOM - 262, BOTTOM - 222, 46, 24, 0.8),
              sphere(BOTTOM - 268, 26),
              sphere(BOTTOM - 300, 13))
    col, a = lathe(f, SW, SH, mat, seed=14)
    # шипы короны
    spikes = Image.new("L", (SW, SH), 0)
    d = ImageDraw.Draw(spikes)
    for i, dx in enumerate((-44, -22, 0, 22, 44)):
        yy = BOTTOM - 268 - (10 - abs(dx) * 0.18)
        r = 9 if dx else 0
        if r:
            d.ellipse([SW / 2 + dx - r, yy - r, SW / 2 + dx + r, yy + r], fill=255)
    scol, sa = bump_shape(spikes.filter(ImageFilter.GaussianBlur(0.5)), mat, blur=3, height=0.5, seed=4)
    return comp((col, a), (scol, sa), W=SW, H=SH)


def piece_king(mat):
    f = union(*base_parts(),
              cone(BOTTOM - 206, BOTTOM - 40, 24, 50, 2.3),
              ring(BOTTOM - 208, 8, 32, 14),
              ring(BOTTOM - 222, 6, 26, 12),
              cone(BOTTOM - 268, BOTTOM - 228, 46, 30, 0.9),
              cyl(BOTTOM - 276, BOTTOM - 266, 30),
              sphere(BOTTOM - 280, 14))
    col, a = lathe(f, SW, SH, mat, seed=15)
    cross = Image.new("L", (SW, SH), 0)
    d = ImageDraw.Draw(cross)
    cx, cy = SW / 2, BOTTOM - 318
    d.rounded_rectangle([cx - 8, cy - 34, cx + 8, cy + 26], 4, fill=255)
    d.rounded_rectangle([cx - 26, cy - 16, cx + 26, cy - 1], 4, fill=255)
    ccol, ca = bump_shape(cross.filter(ImageFilter.GaussianBlur(0.6)), mat, blur=4, height=0.7, seed=5)
    return comp((col, a), (ccol, ca), W=SW, H=SH)


def piece_knight(mat):
    f = union(*base_parts(), cone(BOTTOM - 70, BOTTOM - 40, 40, 48), ring(BOTTOM - 72, 8, 40, 8))
    col, a = lathe(f, SW, SH, mat, seed=16)
    head = Image.new("L", (SW, SH), 0)
    d = ImageDraw.Draw(head)
    cx = SW / 2
    B = BOTTOM - 66
    # силуэт головы коня (смотрит влево)
    pts = [
        (cx + 48, B), (cx - 44, B), (cx - 30, B - 50), (cx - 6, B - 92),
        (cx - 30, B - 104), (cx - 70, B - 120), (cx - 84, B - 138), (cx - 78, B - 156),
        (cx - 54, B - 176), (cx - 26, B - 200), (cx - 10, B - 222), (cx + 2, B - 244),
        (cx + 14, B - 222), (cx + 36, B - 208), (cx + 56, B - 178), (cx + 66, B - 130),
        (cx + 64, B - 70), (cx + 56, B - 30),
    ]
    d.polygon(pts, fill=255)
    head = head.filter(ImageFilter.GaussianBlur(1.0))
    det = np.zeros((SH, SW), np.float32)
    # грива: гребни
    mane = Image.new("L", (SW, SH), 0)
    dm = ImageDraw.Draw(mane)
    for i in range(7):
        t = i / 6
        x0 = cx + 18 + 40 * t
        y0 = B - 214 + 150 * t
        dm.line([(x0, y0), (x0 + 16, y0 + 10)], fill=255, width=5)
    det += np.asarray(mane.filter(ImageFilter.GaussianBlur(2))).astype(np.float32) / 255 * 6
    # глаз и ноздря — углубления
    hol = Image.new("L", (SW, SH), 0)
    dh = ImageDraw.Draw(hol)
    dh.ellipse([cx - 34, B - 186, cx - 20, B - 174], fill=255)
    dh.ellipse([cx - 76, B - 146, cx - 66, B - 138], fill=255)
    dh.line([(cx - 64, B - 112), (cx - 38, B - 108)], fill=200, width=3)  # рот
    holes = np.asarray(hol.filter(ImageFilter.GaussianBlur(1.5))).astype(np.float32) / 255
    det -= holes * 8
    hcol, ha = bump_shape(head, mat, blur=7, height=1.0, seed=6, details=det)
    hcol *= (1 - holes * 0.6)[..., None]
    return comp((col, a), (hcol, ha), W=SW, H=SH)


def make_pieces():
    builders = {
        "pawn": piece_pawn, "knight": piece_knight, "bishop": piece_bishop,
        "rook": piece_rook, "queen": piece_queen, "king": piece_king,
    }
    for mat in ("white", "black"):
        for name, fn in builders.items():
            col, a = fn(mat)
            finish(col, a, f"piece_{mat}_{name}.png")


def make_feet():
    """Сапожки для ходьбы (левый и правый), кожа с бликом. 2x -> 1x."""
    for side in ("left", "right"):
        W, H = 64, 40
        m = Image.new("L", (W * 2, H * 2), 0)
        d = ImageDraw.Draw(m)
        # голенище + носок
        d.rounded_rectangle([34, 6, 86, 52], 14, fill=255)
        if side == "left":
            d.ellipse([10, 34, 86, 76], fill=255)
        else:
            d.ellipse([34, 34, 110, 76], fill=255)
        m = m.filter(ImageFilter.GaussianBlur(1))
        MATERIALS["leather"] = dict(base=(120, 52, 34), deep=(36, 14, 10), spec=0.6, power=22, grain=0.18,
                                    rim=(255, 200, 160))
        col, a = bump_shape(m, "leather", blur=6, height=0.9, seed=21)
        # шнурок/полоска
        stripe = np.zeros_like(a)
        stripe[28:34, :] = 1
        col = col * (1 - stripe[..., None] * 0.35) + np.array([200, 170, 90])[None, None] * stripe[..., None] * 0.35
        img = to_img(col, a).resize((W, H), Image.LANCZOS)
        save(img, f"foot_{side}.png")


def make_shadow():
    W, H = 128, 48
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    r = ((x - W / 2) / (W * 0.42)) ** 2 + ((y - H / 2) / (H * 0.36)) ** 2
    a = np.clip(1 - r, 0, 1) ** 1.6 * 0.62
    save(to_img(np.zeros((H, W, 3)), a), "shadow.png")


# ---------------------------------------------------------------- провалы, вода, пропасть
def make_pit():
    S = 128
    rng = np.random.default_rng(5)
    img = Image.new("RGBA", (S * 2, S * 2), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # рваные края провала
    pts = []
    for i in range(28):
        ang = i / 28 * 2 * math.pi
        r = rng.uniform(78, 108)
        pts.append((S + math.cos(ang) * r, S + math.sin(ang) * r * 0.92))
    # обломки вокруг
    for _ in range(40):
        ang = rng.uniform(0, 2 * math.pi)
        r = rng.uniform(96, 124)
        x, y = S + math.cos(ang) * r, S + math.sin(ang) * r
        s = rng.uniform(5, 13)
        c = int(rng.uniform(70, 120))
        d.polygon([(x + rng.uniform(-s, s), y + rng.uniform(-s, s)) for _ in range(5)], fill=(c, c - 12, c - 24, 255))
    d.polygon(pts, fill=(18, 12, 10, 255))
    # внутренняя глубина: концентрический градиент
    inner = Image.new("L", (S * 2, S * 2), 0)
    di = ImageDraw.Draw(inner)
    for k in range(12):
        sc = 1 - k * 0.06
        di.polygon([(S + (px - S) * sc, S + (py - S) * sc + k * 1.5) for px, py in pts], fill=40 + k * 18)
    inner = np.asarray(inner.filter(ImageFilter.GaussianBlur(6))).astype(np.float32) / 255
    arr = np.asarray(img).astype(np.float32)
    hole = np.asarray(Image.new("L", (S * 2, S * 2)).copy()).astype(np.float32)
    mask = np.zeros((S * 2, S * 2), np.uint8)
    mimg = Image.fromarray(mask)
    ImageDraw.Draw(mimg).polygon(pts, fill=255)
    hm = np.asarray(mimg).astype(np.float32) / 255
    depth = (1 - inner) * hm
    arr[..., :3] = arr[..., :3] * (1 - hm[..., None]) + (np.array([46, 30, 22]) * (1 - depth[..., None] * 0.95))[..., :] * hm[..., None]
    # трещины наружу
    out = Image.fromarray(arr.astype(np.uint8), "RGBA")
    d = ImageDraw.Draw(out)
    for _ in range(9):
        ang = rng.uniform(0, 2 * math.pi)
        x, y = S + math.cos(ang) * 96, S + math.sin(ang) * 90
        for _ in range(5):
            ang += rng.uniform(-0.6, 0.6)
            nx, ny = x + math.cos(ang) * rng.uniform(8, 16), y + math.sin(ang) * rng.uniform(8, 16)
            d.line([(x, y), (nx, ny)], fill=(20, 12, 8, 230), width=3)
            x, y = nx, ny
    out = out.resize((S, S), Image.LANCZOS)
    save(out, "pit.png")


def make_water():
    S = 128
    base = fft_noise(S, S, 2.2, 31)
    base2 = fft_noise(S, S, 1.6, 32)
    for f in range(8):
        ph = f / 8 * 2 * math.pi
        y, x = np.mgrid[0:S, 0:S].astype(np.float32)
        wave = np.sin(x / S * 2 * math.pi * 2 + base * 6 + ph) * np.sin(y / S * 2 * math.pi * 2 + base2 * 6 - ph)
        caust = np.clip(1 - np.abs(wave) * 3.0, 0, 1) ** 3
        col = np.zeros((S, S, 3), np.float32)
        col[..., 0] = 30 + 40 * base
        col[..., 1] = 92 + 50 * base
        col[..., 2] = 150 + 60 * base
        col += caust[..., None] * np.array([150, 200, 220])[None, None]
        a = 0.62 + caust * 0.25
        save(to_img(col, a), f"water_{f}.png")


def make_abyss():
    S = 512
    n1 = fft_noise(S, S, 2.4, 41)
    n2 = fft_noise(S, S, 1.8, 42)
    col = np.zeros((S, S, 3), np.float32)
    v = n1 * 0.7 + n2 * 0.3
    v = np.clip((v - 0.35) * 1.6, 0, 1) ** 1.5
    col[..., 0] = 8 + 40 * v
    col[..., 1] = 6 + 22 * v
    col[..., 2] = 14 + 60 * v
    rng = np.random.default_rng(43)
    stars = (rng.random((S, S)) > 0.9975).astype(np.float32) * rng.uniform(80, 200, (S, S))
    st = np.asarray(Image.fromarray(stars.astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6))).astype(np.float32) * 2.5
    col += st[..., None]
    save(to_img(col), "abyss.png")


def make_fog():
    S = 256
    n = fft_noise(S, S, 2.0, 51) * 0.7 + fft_noise(S, S, 1.4, 52) * 0.3
    col = np.zeros((S, S, 3), np.float32) + np.array([200, 208, 214])[None, None]
    save(to_img(col, np.clip(n * 1.2 - 0.1, 0, 1)), "fog.png")


# ---------------------------------------------------------------- надписи и интерфейс (по-русски)
def engraved_text(img, xy, text, fnt, fill, anchor="mm", depth=2):
    d = ImageDraw.Draw(img)
    x, y = xy
    d.text((x + depth * 0.6, y + depth), text, font=fnt, fill=(255, 255, 255, 70), anchor=anchor)
    d.text((x - depth * 0.4, y - depth * 0.6), text, font=fnt, fill=(0, 0, 0, 160), anchor=anchor)
    d.text((x, y), text, font=fnt, fill=fill, anchor=anchor)


def fit_font(path, text, max_w, size):
    d = ImageDraw.Draw(Image.new("L", (8, 8)))
    while size > 8 and d.textlength(text, font=font(path, size)) > max_w:
        size -= 1
    return font(path, size)


def stone_slab(W, H, seed, tint=(128, 124, 118)):
    n = fft_noise(H, W, 1.9, seed) * 0.7 + fft_noise(H, W, 1.1, seed + 1) * 0.3
    col = np.array(tint, np.float32)[None, None] * (0.7 + 0.5 * n)[..., None]
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    e = np.minimum(np.minimum(x, y), np.minimum(W - 1 - x, H - 1 - y))
    bevel = np.clip(1 - e / 10, 0, 1)
    light = np.where(x / W < 1 - y / H, 1.0, -1.0)
    col += (bevel * light * 35)[..., None]
    return to_img(col).convert("RGBA")


def make_signs():
    # табличка над пропастью
    W, H = 640, 150
    s = stone_slab(W, H, 61, (110, 104, 112))
    # сколы по углам
    m = Image.new("L", (W, H), 255)
    dm = ImageDraw.Draw(m)
    dm.polygon([(0, 0), (34, 0), (0, 26)], fill=0)
    dm.polygon([(W, H), (W - 40, H), (W, H - 22)], fill=0)
    s.putalpha(m)
    engraved_text(s, (W / 2, H / 2 - 8), "БЕЗДОННАЯ ПРОПАСТЬ", fit_font(SERIF_BOLD, "БЕЗДОННАЯ ПРОПАСТЬ", W - 70, 54), (226, 214, 190, 255))
    engraved_text(s, (W / 2, H - 26), "дальше доски нет… или есть?", font(SERIF_BOLD, 24), (190, 180, 160, 255), depth=1)
    save(s, "sign_abyss.png")

    # финишная лента
    W, H = 768, 160
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    for i in range(W // 32):
        for j in range(2):
            c = (20, 20, 20, 255) if (i + j) % 2 == 0 else (236, 232, 220, 255)
            d.rectangle([i * 32, j * 32, i * 32 + 31, j * 32 + 31], fill=c)
    d.rectangle([0, 64, W, 150], fill=(150, 24, 28, 255))
    engraved_text(img, (W / 2, 106), "ФИНИШ · КРАЙ ВЕЛИКОЙ ДОСКИ", fit_font(SERIF_BOLD, "ФИНИШ · КРАЙ ВЕЛИКОЙ ДОСКИ", W - 60, 50), (250, 226, 160, 255))
    save(img, "banner_finish.png")

    # логотип
    W, H = 900, 300
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    big = font(SERIF_BOLD, 170)
    d = ImageDraw.Draw(img)
    for r, a in ((10, 60), (6, 110), (3, 170)):
        glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        ImageDraw.Draw(glow).text((W / 2, 130), "ChOss", font=big, fill=(110, 190, 255, a), anchor="mm")
        img = Image.alpha_composite(img, glow.filter(ImageFilter.GaussianBlur(r)))
    tx = Image.new("L", (W, H), 0)
    ImageDraw.Draw(tx).text((W / 2, 130), "ChOss", font=big, fill=255, anchor="mm")
    y = np.mgrid[0:H, 0:W][0].astype(np.float32)
    grad = np.zeros((H, W, 3), np.float32)
    t = np.clip((y - 40) / 180, 0, 1)
    grad[..., 0] = 255 - 135 * t
    grad[..., 1] = 255 - 70 * t
    grad[..., 2] = 255 - 10 * t
    txt = to_img(grad, np.asarray(tx).astype(np.float32) / 255)
    img = Image.alpha_composite(img, txt)
    engraved_text(img, (W / 2, 252), "шахматы, в которых вы — пешка", font(SANS_BOLD, 38), (210, 230, 250, 255), depth=1)
    save(img, "logo.png")


def make_panel():
    """Панель интерфейса (тёмное дерево с латунной окантовкой) для 9-slice."""
    S = 96
    t = np.asarray(wood_tile(S, (70, 44, 30), (38, 22, 14), 91, 4)).astype(np.float32)
    y, x = np.mgrid[0:S, 0:S].astype(np.float32)
    e = np.minimum(np.minimum(x, y), np.minimum(S - 1 - x, S - 1 - y))
    brass = np.array([200, 162, 86], np.float32)
    rim = ((e >= 3) & (e <= 7)).astype(np.float32)
    shine = 0.75 + 0.35 * np.cos((e - 5) / 2.0)
    t = t * (1 - rim[..., None]) + (brass * shine[..., None]) * rim[..., None]
    t[e < 3] *= 0.55
    a = np.where(e < 1, 0.0, 0.93)
    save(to_img(t, a), "panel.png")


def make_slot():
    S = 96
    t = np.asarray(wood_tile(S, (64, 40, 26), (34, 20, 12), 95, 0)).astype(np.float32)
    y, x = np.mgrid[0:S, 0:S].astype(np.float32)
    e = np.minimum(np.minimum(x, y), np.minimum(S - 1 - x, S - 1 - y))
    inner = np.clip((e - 8) / 6, 0, 1)
    t *= (0.45 + 0.4 * (1 - inner))[..., None]
    rim = (e < 8).astype(np.float32)
    light = np.where(x < S - 1 - y, 1.25, 0.8)
    t = t * (1 - rim[..., None]) + (t * light[..., None]) * rim[..., None]
    img = to_img(t)
    d = ImageDraw.Draw(img)
    d.text((S / 2, S / 2), "пусто", font=font(SERIF_BOLD, 17), fill=(150, 120, 90), anchor="mm")
    save(img, "slot.png")


WHEEL_SEGMENTS = [
    ("НИЧЕГО", (64, 76, 100), (225, 235, 250)),
    ("ЗЕМЛЕТРЯСЕНИЕ", (214, 132, 52), (255, 245, 230)),
    ("ЗАТОПЛЕНИЕ", (46, 128, 222), (240, 250, 255)),
    ("НИЧЕГО", (64, 76, 100), (225, 235, 250)),
    ("ЗЕМЛЕТРЯСЕНИЕ", (214, 132, 52), (255, 245, 230)),
    ("ЗАТОПЛЕНИЕ", (46, 128, 222), (240, 250, 255)),
    ("НИЧЕГО", (64, 76, 100), (225, 235, 250)),
    ("КОНЕЦ СВЕТА", (186, 28, 52), (255, 230, 200)),
]


def make_wheel():
    S = 1024
    C = S / 2
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    n = len(WHEEL_SEGMENTS)
    R = 470
    # обод
    d.ellipse([C - 506, C - 506, C + 506, C + 506], fill=(16, 22, 36, 255))
    d.ellipse([C - 492, C - 492, C + 492, C + 492], fill=(120, 200, 255, 255))
    d.ellipse([C - 480, C - 480, C + 480, C + 480], fill=(20, 28, 44, 255))
    for i, (label, col, tcol) in enumerate(WHEEL_SEGMENTS):
        a0 = -90 - 180 / n + i * 360 / n   # сегмент 0 сверху
        d.pieslice([C - R, C - R, C + R, C + R], a0, a0 + 360 / n, fill=col + (255,))
    # объём сегментов
    arr = np.asarray(img).astype(np.float32)
    y, x = np.mgrid[0:S, 0:S].astype(np.float32)
    r = np.sqrt((x - C) ** 2 + (y - C) ** 2) / R
    shade = np.where(r < 1, 0.82 + 0.3 * np.clip(1 - r, 0, 1) ** 0.7 - 0.12 * (x - y) / S, 1)
    arr[..., :3] *= shade[..., None]
    grain = (fft_noise(S, S, 1.5, 71) - 0.5) * 0.12
    arr[..., :3] *= (1 + np.where(r < 1, grain, 0))[..., None]
    img = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")
    d = ImageDraw.Draw(img)
    for i in range(n):
        ang = math.radians(-90 - 180 / n + i * 360 / n)
        d.line([(C, C), (C + math.cos(ang) * R, C + math.sin(ang) * R)], fill=(18, 24, 38, 255), width=8)
    # надписи: поперёк радиуса, верх букв к ободу (у указателя читаются прямо)
    for i, (label, col, tcol) in enumerate(WHEEL_SEGMENTS):
        lines = {"ЗЕМЛЕТРЯСЕНИЕ": ["ЗЕМЛЕ-", "ТРЯСЕНИЕ"], "ЗАТОПЛЕНИЕ": ["ЗАТОП-", "ЛЕНИЕ"],
                 "КОНЕЦ СВЕТА": ["КОНЕЦ", "СВЕТА"]}.get(label, [label])
        size = 60
        while True:
            fnt = font(SERIF_BOLD, size)
            if max(d.textlength(t, font=fnt) for t in lines) <= 190 or size < 20:
                break
            size -= 2
        lh = int(size * 1.1)
        lw = int(max(d.textlength(t, font=fnt) for t in lines)) + 24
        layer = Image.new("RGBA", (lw, lh * len(lines) + 20), (0, 0, 0, 0))
        for k, t in enumerate(lines):
            engraved_text(layer, (lw / 2, 10 + lh * k + lh / 2), t, fnt, tcol + (255,), depth=2)
        angle = -90 + i * 360 / n   # центр сегмента (экранные градусы, по часовой)
        rot = layer.rotate(-(angle + 90), expand=True, resample=Image.BICUBIC)
        rr = 330 if len(lines) == 1 else 318
        px = C + math.cos(math.radians(angle)) * rr
        py = C + math.sin(math.radians(angle)) * rr
        img.alpha_composite(rot, (int(px - rot.width / 2), int(py - rot.height / 2)))
    d = ImageDraw.Draw(img)
    # ступица
    for rr, c in ((110, (16, 22, 36)), (98, (120, 200, 255)), (86, (24, 34, 54))):
        d.ellipse([C - rr, C - rr, C + rr, C + rr], fill=c + (255,))
    engraved_text(img, (C, C - 14), "КОЛЕСО", font(SERIF_BOLD, 30), (200, 232, 255, 255), depth=1)
    engraved_text(img, (C, C + 20), "КОНЦА", font(SERIF_BOLD, 30), (200, 232, 255, 255), depth=1)
    # заклёпки
    for i in range(n):
        ang = math.radians(-90 - 180 / n + i * 360 / n)
        px, py = C + math.cos(ang) * 486, C + math.sin(ang) * 486
        d.ellipse([px - 9, py - 9, px + 9, py + 9], fill=(220, 240, 255, 255), outline=(20, 40, 70, 255), width=2)
    img = img.resize((640, 640), Image.LANCZOS)
    save(img, "wheel.png")


def make_pointer():
    W, H = 64, 96
    m = Image.new("L", (W * 2, H * 2), 0)
    ImageDraw.Draw(m).polygon([(W, H * 2 - 8), (12, 24), (W, 4), (W * 2 - 12, 24)], fill=255)
    m = m.filter(ImageFilter.GaussianBlur(1))
    MATERIALS["brass"] = dict(base=(150, 210, 255), deep=(30, 60, 110), spec=0.9, power=30, grain=0.03, rim=(255, 255, 255))
    col, a = bump_shape(m, "brass", blur=6, height=0.8, seed=81)
    save(to_img(col, a).resize((W, H), Image.LANCZOS), "pointer.png")


def make_icons():
    """Иконки событий (используются в журнале и на большом колесе)."""
    S = 96
    # землетрясение
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.ellipse([4, 4, S - 4, S - 4], fill=(150, 92, 46, 255), outline=(240, 210, 130, 255), width=4)
    d.line([(26, 20), (46, 44), (34, 54), (56, 78)], fill=(40, 20, 10, 255), width=7, joint="curve")
    save(img, "icon_quake.png")
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.ellipse([4, 4, S - 4, S - 4], fill=(44, 96, 160, 255), outline=(240, 210, 130, 255), width=4)
    for k in range(3):
        yy = 34 + k * 14
        d.arc([16, yy - 8, 48, yy + 8], 200, 340, fill=(230, 244, 255, 255), width=5)
        d.arc([48, yy - 8, 80, yy + 8], 200, 340, fill=(230, 244, 255, 255), width=5)
    save(img, "icon_flood.png")
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    d.ellipse([4, 4, S - 4, S - 4], fill=(110, 14, 20, 255), outline=(240, 210, 130, 255), width=4)
    d.ellipse([26, 26, 70, 70], fill=(10, 4, 6, 255), outline=(255, 190, 90, 255), width=4)
    save(img, "icon_doom.png")


# ---------------------------------------------------------------- сундук и предметы
def make_chest():
    """Сундук на клетке (вид сверху-спереди), 128x128 с прозрачностью."""
    W = 256
    m = Image.new("L", (W, W), 0)
    d = ImageDraw.Draw(m)
    d.rounded_rectangle([40, 96, 216, 200], 14, fill=255)        # корпус
    lid = Image.new("L", (W, W), 0)
    ImageDraw.Draw(lid).rounded_rectangle([36, 60, 220, 118], 30, fill=255)  # крышка
    MATERIALS["chestwood"] = dict(base=(150, 96, 52), deep=(50, 26, 12), spec=0.3, power=16, grain=0.25, rim=(255, 220, 170))
    MATERIALS["steel"] = dict(base=(190, 215, 240), deep=(40, 60, 90), spec=0.9, power=40, grain=0.04, rim=(255, 255, 255))
    bc, ba = bump_shape(m, "chestwood", blur=6, height=0.6, seed=401)
    lc, la = bump_shape(lid, "chestwood", blur=10, height=1.0, seed=402)
    bands = Image.new("L", (W, W), 0)
    db = ImageDraw.Draw(bands)
    for x in (70, 172):
        db.rectangle([x, 60, x + 14, 200], fill=255)
    db.rounded_rectangle([112, 104, 144, 140], 6, fill=255)       # замок
    bands = Image.fromarray((np.asarray(bands) * ((np.asarray(m) > 0) | (np.asarray(lid) > 0))).astype(np.uint8))
    sc, sa = bump_shape(bands, "steel", blur=2, height=0.5, seed=403)
    col, a = comp((bc, ba), (lc, la), (sc, sa), W=W, H=W)
    # сияние вокруг (сундук заметен на доске)
    y, x = np.mgrid[0:W, 0:W].astype(np.float32)
    glow = np.exp(-(((x - 128) / 120) ** 2 + ((y - 130) / 95) ** 2) * 2.2) * 0.55
    gcol = np.array([140, 220, 255], np.float32)
    out = col * a[..., None] + gcol[None, None] * glow[..., None] * (1 - a[..., None])
    oa = np.clip(a + glow * (1 - a), 0, 1)
    out = np.where(oa[..., None] > 0, out / np.maximum(oa[..., None], 1e-3), 0)
    save(to_img(out, oa).resize((128, 128), Image.LANCZOS), "chest.png")


def item_icon(name, draw_fn, base, seed):
    S = 192
    bg = Image.new("L", (S, S), 0)
    ImageDraw.Draw(bg).ellipse([8, 8, S - 8, S - 8], fill=255)
    MATERIALS["glass_" + name] = dict(base=base, deep=tuple(int(c * 0.25) for c in base), spec=0.8, power=30, grain=0.03, rim=(255, 255, 255))
    gc, ga = bump_shape(bg, "glass_" + name, blur=14, height=0.9, seed=seed)
    fg = Image.new("L", (S, S), 0)
    draw_fn(ImageDraw.Draw(fg), S)
    MATERIALS["icon_" + name] = dict(base=(250, 250, 255), deep=(120, 140, 170), spec=0.6, power=20, grain=0.02, rim=(255, 255, 255))
    fc, fa = bump_shape(fg.filter(ImageFilter.GaussianBlur(0.8)), "icon_" + name, blur=4, height=0.7, seed=seed + 1)
    col, a = comp((gc, ga), (fc, fa), W=S, H=S)
    save(to_img(col, a).resize((96, 96), Image.LANCZOS), f"item_{name}.png")


def make_items():
    def shield(d, S):
        d.polygon([(S / 2, 42), (S - 52, 62), (S - 58, 112), (S / 2, 154), (58, 112), (52, 62)], fill=255)
    def jump(d, S):
        d.polygon([(S / 2, 36), (S - 46, 96), (S / 2 + 22, 96), (S / 2 + 22, 156), (S / 2 - 22, 156), (S / 2 - 22, 96), (46, 96)], fill=255)
    def hourglass(d, S):
        d.polygon([(56, 40), (S - 56, 40), (S / 2 + 8, S / 2), (S - 56, S - 40), (56, S - 40), (S / 2 - 8, S / 2)], fill=255)
    def pill(d, S):
        d.rounded_rectangle([44, 76, S - 44, 116], 20, fill=255)
        d.ellipse([60, 40, 92, 72], fill=255)
        d.ellipse([S - 92, S - 72, S - 60, S - 40], fill=255)
    item_icon("shield", shield, (60, 150, 240), 501)
    item_icon("jump", jump, (60, 190, 120), 511)
    item_icon("time", hourglass, (190, 120, 240), 521)
    item_icon("pill", pill, (240, 110, 150), 531)


# ---------------------------------------------------------------- органы пешки (схема)
def make_anatomy():
    """Прозрачная «стеклянная» пешка для схемы органов, 256x384."""
    W, H = 256, 384
    def prof(y):
        r = 0
        if abs(y - 95) < 70: r = max(r, math.sqrt(70 * 70 - (y - 95) ** 2))
        if 168 <= y <= 186: r = max(r, 62 if 172 <= y <= 182 else 54)
        if 184 <= y <= 334:
            t = (y - 184) / 150
            r = max(r, 48 + 52 * t ** 1.6)
        if 326 <= y <= 372: r = max(r, 116 if 336 <= y <= 362 else 104)
        return r
    ys = np.arange(H, dtype=np.float32)
    w = np.array([prof(v) for v in ys], np.float32)
    k = np.array([1, 2, 3, 2, 1], np.float32); k /= k.sum()
    w = np.convolve(w, k, mode="same")
    X = (np.arange(W, dtype=np.float32) - W / 2 + 0.5)[None, :].repeat(H, 0)
    Wm = w[:, None].repeat(W, 1)
    inside = np.clip(Wm - np.abs(X), 0, 1)
    nx = np.where(Wm > 0, np.abs(X) / np.maximum(Wm, 1e-3), 1)
    edge = np.clip(nx, 0, 1) ** 6
    col = np.zeros((H, W, 3), np.float32) + np.array([150, 210, 255], np.float32)[None, None]
    col += edge[..., None] * 90
    a = inside * (0.16 + 0.7 * edge)
    # блик слева
    hl = np.exp(-((X + Wm * 0.45) ** 2) / (2 * (Wm * 0.12 + 1) ** 2)) * 0.25 * inside
    col += hl[..., None] * 255
    a = np.clip(a + hl, 0, 1)
    save(to_img(col, a), "anatomy_pawn.png")

    MATERIALS["brain"] = dict(base=(246, 160, 180), deep=(120, 40, 70), spec=0.35, power=18, grain=0.08, rim=(255, 220, 230))
    MATERIALS["heart"] = dict(base=(226, 40, 60), deep=(70, 0, 10), spec=0.7, power=28, grain=0.05, rim=(255, 180, 180))
    MATERIALS["lung"] = dict(base=(240, 130, 140), deep=(110, 30, 50), spec=0.3, power=14, grain=0.15, rim=(255, 210, 220))
    MATERIALS["stomach"] = dict(base=(236, 170, 120), deep=(110, 50, 20), spec=0.4, power=16, grain=0.08, rim=(255, 230, 200))

    # мозг: две полушария с извилинами
    S = 256
    m = Image.new("L", (S, S // 2 + 40), 0)
    ImageDraw.Draw(m).ellipse([12, 16, S - 12, S // 2 + 28], fill=255)
    rng = np.random.default_rng(601)
    det = Image.new("L", m.size, 0)
    dd = ImageDraw.Draw(det)
    for _ in range(26):
        x, y = rng.uniform(30, S - 30), rng.uniform(30, S // 2 + 10)
        pts = [(x, y)]
        ang = rng.uniform(0, 6.28)
        for _ in range(6):
            ang += rng.uniform(-1.2, 1.2)
            x += math.cos(ang) * 12; y += math.sin(ang) * 9
            pts.append((x, y))
        dd.line(pts, fill=255, width=5, joint="curve")
    dd.line([(S / 2, 20), (S / 2, S // 2 + 26)], fill=255, width=6)
    detail = -np.asarray(det.filter(ImageFilter.GaussianBlur(2))).astype(np.float32) / 255 * 9
    c, a = bump_shape(m, "brain", blur=10, height=1.1, seed=602, details=detail)
    save(to_img(c, a).resize((128, 84), Image.LANCZOS), "organ_brain.png")

    # сердце
    m = Image.new("L", (S, S), 0)
    d = ImageDraw.Draw(m)
    d.ellipse([28, 40, 136, 148], fill=255); d.ellipse([120, 40, 228, 148], fill=255)
    d.polygon([(34, 112), (222, 112), (128, 232)], fill=255)
    c, a = bump_shape(m.filter(ImageFilter.GaussianBlur(2)), "heart", blur=14, height=1.2, seed=611)
    save(to_img(c, a).resize((96, 96), Image.LANCZOS), "organ_heart.png")

    # лёгкое (левое; правое — зеркально в игре)
    m = Image.new("L", (S // 2 + 30, S), 0)
    d = ImageDraw.Draw(m)
    d.ellipse([14, 30, 150, 246], fill=255)
    d.rectangle([110, 0, 160, 80], fill=0)
    det = Image.new("L", m.size, 0)
    dd = ImageDraw.Draw(det)
    for k2 in range(7):
        dd.line([(120, 60 + k2 * 6), (40 + k2 * 6, 120 + k2 * 16)], fill=255, width=3)
    detail = -np.asarray(det.filter(ImageFilter.GaussianBlur(2))).astype(np.float32) / 255 * 5
    c, a = bump_shape(m.filter(ImageFilter.GaussianBlur(2)), "lung", blur=12, height=1.0, seed=621, details=detail)
    save(to_img(c, a).resize((60, 96), Image.LANCZOS), "organ_lung.png")

    # желудок
    m = Image.new("L", (S, S // 2 + 30), 0)
    d = ImageDraw.Draw(m)
    d.ellipse([20, 20, S - 20, S // 2 + 10], fill=255)
    d.ellipse([S - 70, 4, S - 30, 50], fill=255)
    c, a = bump_shape(m.filter(ImageFilter.GaussianBlur(2)), "stomach", blur=12, height=1.0, seed=631)
    save(to_img(c, a).resize((128, 79), Image.LANCZOS), "organ_stomach.png")


if __name__ == "__main__":
    make_tiles()
    make_table()
    make_frame()
    make_pieces()
    make_shadow()
    make_pit()
    make_water()
    make_abyss()
    make_fog()
    make_signs()
    make_wheel()
    make_pointer()
    make_icons()
    make_chest()
    make_items()
    make_anatomy()
    print("готово:", len(os.listdir(OUT)), "файлов")
