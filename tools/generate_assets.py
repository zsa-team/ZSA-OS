#!/usr/bin/env python3
"""
ZSA OS 6.0 Asset Generator
Generates ultra-clean minimalist 1920x1080 wallpapers, OEM logo BMP, Windows .cur cursors,
synthesized PCM WAV sounds, and copies the ZSA .ico icons into zsa-os/assets/.
"""

import math
import os
import shutil
import struct
import wave
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter, ImageFont

TOOLS_DIR = Path(__file__).resolve().parent
ZSA_OS_DIR = TOOLS_DIR.parent
ROOT_DIR = ZSA_OS_DIR.parent
ASSETS_DIR = ZSA_OS_DIR / "assets"

WALLPAPERS_DIR = ASSETS_DIR / "wallpapers"
BRANDING_DIR = ASSETS_DIR / "branding"
CURSORS_DIR = ASSETS_DIR / "cursors"
SOUNDS_DIR = ASSETS_DIR / "sounds"
ICONS_DIR = ASSETS_DIR / "icons"

# ZSA MANS Palette
NAVY_DARK = (7, 14, 37)
NAVY_MID = (13, 30, 79)
NAVY_BRIGHT = (19, 50, 154)
ORANGE = (250, 119, 29)
ORANGE_LIGHT = (255, 152, 56)
GOLD = (245, 197, 66)
GOLD_DARK = (184, 134, 11)
OBSIDIAN = (10, 11, 18)
WHITE = (255, 255, 255)


def load_font(size: int, bold: bool = True) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    candidates = (
        [
            "C:/Windows/Fonts/segoeuib.ttf",
            "C:/Windows/Fonts/arialbd.ttf",
            "C:/Windows/Fonts/calibrib.ttf",
        ]
        if bold
        else [
            "C:/Windows/Fonts/segoeui.ttf",
            "C:/Windows/Fonts/arial.ttf",
            "C:/Windows/Fonts/calibri.ttf",
        ]
    )
    for path in candidates:
        if os.path.exists(path):
            try:
                return ImageFont.truetype(path, size)
            except Exception:
                pass
    return ImageFont.load_default()


def ensure_dirs() -> None:
    for d in (WALLPAPERS_DIR, BRANDING_DIR, CURSORS_DIR, SOUNDS_DIR, ICONS_DIR):
        d.mkdir(parents=True, exist_ok=True)


def copy_icons() -> int:
    src_icons = ROOT_DIR / "icons"
    count = 0
    if src_icons.is_dir():
        for ico in src_icons.glob("*.ico"):
            shutil.copy2(ico, ICONS_DIR / ico.name)
            count += 1
    return count


def _build_radial_gradient(
    w: int,
    h: int,
    inner_rgb: tuple[int, int, int],
    mid_rgb: tuple[int, int, int],
    outer_rgb: tuple[int, int, int],
    center: tuple[float, float] = (0.5, 0.46),
) -> Image.Image:
    """Fast, banding-free radial gradient rendered at 1/4 scale and Lanczos-upscaled."""
    sw, sh = w // 4, h // 4
    grad = Image.new("RGB", (sw, sh))
    px = grad.load()
    cx, cy = sw * center[0], sh * center[1]
    max_dist = math.hypot(max(cx, sw - cx), max(cy, sh - cy))

    for y in range(sh):
        dy = y - cy
        dy2 = dy * dy
        for x in range(sw):
            dx = x - cx
            t = min(1.0, math.hypot(dx, dy) / max_dist)
            if t < 0.45:
                u = t / 0.45
                r = int(inner_rgb[0] + (mid_rgb[0] - inner_rgb[0]) * u)
                g = int(inner_rgb[1] + (mid_rgb[1] - inner_rgb[1]) * u)
                b = int(inner_rgb[2] + (mid_rgb[2] - inner_rgb[2]) * u)
            else:
                u = (t - 0.45) / 0.55
                r = int(mid_rgb[0] + (outer_rgb[0] - mid_rgb[0]) * u)
                g = int(mid_rgb[1] + (outer_rgb[1] - mid_rgb[1]) * u)
                b = int(mid_rgb[2] + (outer_rgb[2] - mid_rgb[2]) * u)
            px[x, y] = (r, g, b)

    return grad.resize((w, h), Image.Resampling.LANCZOS).convert("RGBA")


def generate_static_wallpaper() -> Path:
    """Crisp, ultra-clean 1920x1080 minimalist ZSA OS 5.0 static wallpaper (no news box)."""
    out_path = WALLPAPERS_DIR / "zsa_wallpaper_static.jpg"
    w, h = 1920, 1080

    # Deep refined graphite-navy radial gradient (#0D162C -> #080C16 -> #060911)
    base = _build_radial_gradient(
        w,
        h,
        inner_rgb=(13, 22, 44),    # #0D162C
        mid_rgb=(8, 12, 22),       # #080C16
        outer_rgb=(6, 9, 17),      # #060911
        center=(0.50, 0.45),
    )

    # Ultra-subtle fine architectural grid lines
    grid = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    gdraw = ImageDraw.Draw(grid)
    step = 64
    for x in range(0, w, step):
        alpha = 11 if (x // step) % 4 == 0 else 5
        gdraw.line([(x, 0), (x, h)], fill=(148, 179, 232, alpha), width=1)
    for y in range(0, h, step):
        alpha = 11 if (y // step) % 4 == 0 else 5
        gdraw.line([(0, y), (w, y)], fill=(148, 179, 232, alpha), width=1)
    base = Image.alpha_composite(base, grid)

    # Soft atmospheric orange/indigo ambient halo behind center emblem
    glow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    glow_draw = ImageDraw.Draw(glow)
    cx, cy = w // 2, h // 2 - 18
    glow_draw.ellipse([cx - 380, cy - 220, cx + 380, cy + 220], fill=(30, 64, 140, 26))
    glow_draw.ellipse([cx - 210, cy - 110, cx + 210, cy + 110], fill=(249, 115, 22, 18))
    glow = glow.filter(ImageFilter.GaussianBlur(radius=65))
    base = Image.alpha_composite(base, glow)

    # Clean centered translucent geometric ZSA MANS emblem with vibrant orange swoosh (#F97316)
    overlay = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    odraw = ImageDraw.Draw(overlay)
    accent_orange = (249, 115, 22)  # #F97316

    # Minimal geometric hexagon frame around emblem
    hex_r = 148
    hex_pts = []
    for i in range(6):
        ang = math.radians(60 * i - 30)
        hex_pts.append((cx + hex_r * math.cos(ang), cy - 34 + hex_r * math.sin(ang)))
    odraw.polygon(hex_pts, fill=(13, 22, 44, 105), outline=(148, 179, 232, 48))
    # Crisp outer hairline
    for i in range(6):
        odraw.line([hex_pts[i], hex_pts[(i + 1) % 6]], fill=(148, 179, 232, 58), width=2)

    # Inner subtle ring
    odraw.ellipse(
        [cx - 102, cy - 34 - 102, cx + 102, cy - 34 + 102],
        outline=(255, 255, 255, 24),
        width=1,
    )

    # Vibrant orange geometric swoosh arc (#F97316)
    swoosh_box = [cx - 196, cy - 122, cx + 196, cy + 68]
    odraw.arc(swoosh_box, start=198, end=346, fill=accent_orange + (235,), width=7)
    odraw.arc(
        [cx - 186, cy - 114, cx + 186, cy + 62],
        start=210,
        end=334,
        fill=(255, 168, 92, 110),
        width=2,
    )

    # Centered clean ZSA MANS typography
    f_logo = load_font(68, bold=True)
    f_sub = load_font(22, bold=False)
    f_caption = load_font(15, bold=False)

    def draw_centered_text(text: str, y_pos: int, font, fill):
        bbox = odraw.textbbox((0, 0), text, font=font)
        tw = bbox[2] - bbox[0]
        odraw.text(((w - tw) // 2, y_pos), text, font=font, fill=fill)

    draw_centered_text("ZSA", cy - 78, f_logo, (255, 255, 255, 228))
    draw_centered_text("M A N S", cy + 2, f_sub, accent_orange + (235,))

    # Subtle horizontal accent divider under emblem
    odraw.line([(cx - 56, cy + 44), (cx + 56, cy + 44)], fill=accent_orange + (180,), width=2)

    # Tiny refined bottom-right caption (above taskbar area)
    caption = "ZSA OS 6.0  •  AT MANS ŁOMŻA"
    cbbox = odraw.textbbox((0, 0), caption, font=f_caption)
    ctw = cbbox[2] - cbbox[0]
    odraw.text((w - ctw - 44, h - 78), caption, font=f_caption, fill=(185, 200, 224, 145))

    final_img = Image.alpha_composite(base, overlay).convert("RGB")
    final_img.save(out_path, "JPEG", quality=95, optimize=True)
    return out_path


def generate_vip_wallpaper() -> Path:
    """Sleek obsidian-charcoal + subtle warm gold hairline luxury wallpaper for VIP mode."""
    out_path = WALLPAPERS_DIR / "zsa_wallpaper_vip.jpg"
    w, h = 1920, 1080

    # Deep obsidian-charcoal radial gradient
    base = _build_radial_gradient(
        w,
        h,
        inner_rgb=(24, 22, 28),    # warm charcoal center
        mid_rgb=(13, 13, 18),      # obsidian mid
        outer_rgb=(7, 7, 10),      # deep black edge
        center=(0.50, 0.46),
    )

    # Subtle fine architectural hairline grid in warm gold
    grid = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    gdraw = ImageDraw.Draw(grid)
    step = 80
    for x in range(0, w, step):
        gdraw.line([(x, 0), (x, h)], fill=(235, 190, 82, 7), width=1)
    for y in range(0, h, step):
        gdraw.line([(0, y), (w, y)], fill=(235, 190, 82, 7), width=1)
    base = Image.alpha_composite(base, grid)

    # Soft warm gold ambient glow
    glow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    glow_draw = ImageDraw.Draw(glow)
    cx, cy = w // 2, h // 2 - 18
    glow_draw.ellipse([cx - 320, cy - 180, cx + 320, cy + 180], fill=(235, 190, 82, 20))
    glow = glow.filter(ImageFilter.GaussianBlur(radius=60))
    base = Image.alpha_composite(base, glow)

    # Minimalist luxury hairline frame & centered diamond emblem
    overlay = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    odraw = ImageDraw.Draw(overlay)
    warm_gold = (235, 190, 82)

    # Subtle outer hairline frame
    odraw.rectangle([36, 36, w - 36, h - 36], outline=warm_gold + (42,), width=1)

    # Centered geometric diamond emblem
    dia_r = 142
    diamond = [
        (cx, cy - 28 - dia_r),
        (cx + dia_r, cy - 28),
        (cx, cy - 28 + dia_r),
        (cx - dia_r, cy - 28),
    ]
    odraw.polygon(diamond, fill=(16, 15, 20, 115))
    for i in range(4):
        odraw.line([diamond[i], diamond[(i + 1) % 4]], fill=warm_gold + (155,), width=2)

    inner_r = 126
    inner_diamond = [
        (cx, cy - 28 - inner_r),
        (cx + inner_r, cy - 28),
        (cx, cy - 28 + inner_r),
        (cx - inner_r, cy - 28),
    ]
    for i in range(4):
        odraw.line([inner_diamond[i], inner_diamond[(i + 1) % 4]], fill=warm_gold + (55,), width=1)

    f_logo = load_font(64, bold=True)
    f_sub = load_font(20, bold=False)
    f_caption = load_font(15, bold=False)

    def draw_centered_text(text: str, y_pos: int, font, fill):
        bbox = odraw.textbbox((0, 0), text, font=font)
        tw = bbox[2] - bbox[0]
        odraw.text(((w - tw) // 2, y_pos), text, font=font, fill=fill)

    draw_centered_text("ZSA", cy - 72, f_logo, (250, 245, 232, 235))
    draw_centered_text("V I P   E D I T I O N", cy + 6, f_sub, warm_gold + (225,))

    # Tiny refined bottom-right caption
    caption = "ZSA OS 6.0  •  VIP EDITION"
    cbbox = odraw.textbbox((0, 0), caption, font=f_caption)
    ctw = cbbox[2] - cbbox[0]
    odraw.text((w - ctw - 44, h - 78), caption, font=f_caption, fill=warm_gold + (165,))

    final_img = Image.alpha_composite(base, overlay).convert("RGB")
    final_img.save(out_path, "JPEG", quality=95, optimize=True)
    return out_path


def generate_oem_logo() -> Path:
    out_path = BRANDING_DIR / "zsa_oem_logo.bmp"
    size = 120
    img = Image.new("RGB", (size, size), NAVY_DARK)
    draw = ImageDraw.Draw(img)

    # Background gradient
    for y in range(size):
        t = y / size
        r = int(NAVY_DARK[0] * (1 - t) + NAVY_MID[0] * t)
        g = int(NAVY_DARK[1] * (1 - t) + NAVY_MID[1] * t)
        b = int(NAVY_DARK[2] * (1 - t) + NAVY_MID[2] * t)
        draw.line([(0, y), (size, y)], fill=(r, g, b))

    # Border & accent
    draw.rounded_rectangle([4, 4, size - 5, size - 5], radius=18, outline=ORANGE, width=4)
    draw.rectangle([16, 84, size - 16, 88], fill=ORANGE)

    f_big = load_font(38, bold=True)
    f_small = load_font(15, bold=True)

    bbox = draw.textbbox((0, 0), "ZSA", font=f_big)
    tw = bbox[2] - bbox[0]
    draw.text(((size - tw) // 2, 26), "ZSA", font=f_big, fill=WHITE)

    sub = "OS 6.0"
    bbox2 = draw.textbbox((0, 0), sub, font=f_small)
    tw2 = bbox2[2] - bbox2[0]
    draw.text(((size - tw2) // 2, 92), sub, font=f_small, fill=ORANGE_LIGHT)

    img.save(out_path, "BMP")
    return out_path


def save_rgba_as_cur(img: Image.Image, out_path: Path, hotspot_x: int, hotspot_y: int) -> None:
    """Write a 32x32 32-bit BGRA DIB + 1bpp AND mask Windows .cur binary file."""
    img = img.convert("RGBA").resize((32, 32), Image.Resampling.LANCZOS)
    w, h = 32, 32
    pixels = img.load()

    # BITMAPINFOHEADER (40 bytes): height is 2*h for XOR + AND masks
    bih = struct.pack(
        "<IIIHHIIIIII",
        40,          # biSize
        w,           # biWidth
        h * 2,       # biHeight (XOR + AND)
        1,           # biPlanes
        32,          # biBitCount
        0,           # biCompression (BI_RGB)
        w * h * 4,   # biSizeImage
        0, 0, 0, 0,
    )

    # XOR mask: bottom-up BGRA
    xor_rows = bytearray()
    for y in range(h - 1, -1, -1):
        for x in range(w):
            r, g, b, a = pixels[x, y]
            xor_rows.extend((b, g, r, a))

    # AND mask: bottom-up 1bpp, 4-byte aligned per row (32px = 4 bytes)
    and_rows = bytearray()
    for y in range(h - 1, -1, -1):
        row_bits = 0
        for x in range(w):
            _, _, _, a = pixels[x, y]
            if a < 128:
                row_bits |= 1 << (31 - x)
        and_rows.extend(struct.pack(">I", row_bits))

    dib_data = bih + bytes(xor_rows) + bytes(and_rows)

    # ICONDIR (6 bytes): reserved=0, type=2 (CUR), count=1
    icondir = struct.pack("<HHH", 0, 2, 1)
    # ICONDIRENTRY (16 bytes)
    entry = struct.pack(
        "<BBBBHHII",
        w,                # bWidth
        h,                # bHeight
        0,                # bColorCount
        0,                # bReserved
        hotspot_x,        # wHotspotX
        hotspot_y,        # wHotspotY
        len(dib_data),    # dwBytesInRes
        6 + 16,           # dwImageOffset
    )

    out_path.write_bytes(icondir + entry + dib_data)


def draw_arrow_cursor(fill_color, outline_color, accent_color) -> Image.Image:
    # Draw at 128x128 for crisp anti-aliased downsample to 32x32
    s = 128
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    poly = [
        (10, 8),
        (10, 104),
        (36, 80),
        (54, 118),
        (70, 110),
        (52, 72),
        (86, 72),
    ]
    d.polygon(poly, fill=fill_color + (255,), outline=outline_color + (255,))
    # Thicker crisp border
    for i in range(len(poly)):
        p1 = poly[i]
        p2 = poly[(i + 1) % len(poly)]
        d.line([p1, p2], fill=outline_color + (255,), width=6)
    # Inner accent stripe
    d.line([(20, 28), (20, 82)], fill=accent_color + (255,), width=6)
    return img


def draw_hand_cursor() -> Image.Image:
    s = 128
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # Pointing index finger + palm
    d.rounded_rectangle([42, 10, 62, 72], radius=10, fill=NAVY_MID + (255,), outline=ORANGE + (255,), width=5)
    d.rounded_rectangle([62, 34, 80, 74], radius=8, fill=NAVY_MID + (255,), outline=ORANGE + (255,), width=4)
    d.rounded_rectangle([80, 40, 96, 76], radius=8, fill=NAVY_MID + (255,), outline=ORANGE + (255,), width=4)
    d.rounded_rectangle([96, 48, 110, 82], radius=7, fill=NAVY_MID + (255,), outline=ORANGE + (255,), width=4)
    # Thumb + palm
    d.rounded_rectangle([24, 54, 46, 86], radius=9, fill=NAVY_MID + (255,), outline=ORANGE + (255,), width=4)
    d.rounded_rectangle([34, 62, 108, 112], radius=22, fill=NAVY_BRIGHT + (255,), outline=ORANGE + (255,), width=5)
    # Orange dot on palm
    d.ellipse([60, 78, 80, 98], fill=ORANGE + (255,))
    return img


def draw_busy_cursor() -> Image.Image:
    s = 128
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # Navy ring + orange segments
    d.ellipse([16, 16, 112, 112], fill=NAVY_DARK + (235,), outline=ORANGE + (255,), width=10)
    d.arc([28, 28, 100, 100], start=0, end=120, fill=WHITE + (255,), width=8)
    d.arc([28, 28, 100, 100], start=180, end=300, fill=ORANGE_LIGHT + (255,), width=8)
    d.ellipse([54, 54, 74, 74], fill=ORANGE + (255,))
    return img


def draw_ibeam_cursor() -> Image.Image:
    s = 128
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # Outer glow/outline in navy, inner beam in orange
    d.line([(36, 16), (92, 16)], fill=NAVY_DARK + (255,), width=14)
    d.line([(36, 112), (92, 112)], fill=NAVY_DARK + (255,), width=14)
    d.line([(64, 16), (64, 112)], fill=NAVY_DARK + (255,), width=16)

    d.line([(40, 16), (88, 16)], fill=ORANGE + (255,), width=7)
    d.line([(40, 112), (88, 112)], fill=ORANGE + (255,), width=7)
    d.line([(64, 16), (64, 112)], fill=WHITE + (255,), width=7)
    return img


def generate_cursors() -> list[Path]:
    specs = [
        ("zsa_arrow.cur", draw_arrow_cursor(NAVY_MID, ORANGE, WHITE), 2, 2),
        ("zsa_hand.cur", draw_hand_cursor(), 13, 2),
        ("zsa_busy.cur", draw_busy_cursor(), 16, 16),
        ("zsa_ibeam.cur", draw_ibeam_cursor(), 16, 16),
        ("zsa_arrow_gold.cur", draw_arrow_cursor(OBSIDIAN, GOLD, GOLD), 2, 2),
    ]
    paths = []
    for name, img, hx, hy in specs:
        p = CURSORS_DIR / name
        save_rgba_as_cur(img, p, hx, hy)
        paths.append(p)
    return paths


def write_wav(path: Path, samples: list[float], sample_rate: int = 44100) -> None:
    peak = max((abs(s) for s in samples), default=1.0)
    scale = 0.88 / peak if peak > 0.88 else 1.0
    pcm = bytearray()
    for s in samples:
        v = max(-1.0, min(1.0, s * scale))
        pcm.extend(struct.pack("<h", int(v * 32767)))
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sample_rate)
        wf.writeframes(bytes(pcm))


def synth_tone(freq: float, dur: float, sr: int = 44100, wave_type: str = "sine", vol: float = 0.5, attack: float = 0.015, release: float = 0.06) -> list[float]:
    n = int(dur * sr)
    out = []
    for i in range(n):
        t = i / sr
        env = 1.0
        if attack > 0 and t < attack:
            env = t / attack
        elif release > 0 and t > dur - release:
            env = max(0.0, (dur - t) / release)

        phase = 2.0 * math.pi * freq * t
        if wave_type == "sine":
            val = math.sin(phase)
        elif wave_type == "warm":
            val = 0.65 * math.sin(phase) + 0.25 * math.sin(2 * phase) + 0.10 * math.sin(3 * phase)
        elif wave_type == "triangle":
            val = (2.0 / math.pi) * math.asin(math.sin(phase))
        elif wave_type == "square":
            val = 0.45 * (1.0 if math.sin(phase) >= 0 else -1.0) + 0.3 * math.sin(phase)
        elif wave_type == "bell":
            decay = math.exp(-3.8 * t)
            val = decay * (0.65 * math.sin(phase) + 0.25 * math.sin(2.0 * phase) + 0.15 * math.sin(3.01 * phase))
        else:
            val = math.sin(phase)
        out.append(val * env * vol)
    return out


def mix_tracks(total_dur: float, events: list[tuple[float, list[float]]], sr: int = 44100) -> list[float]:
    buf = [0.0] * int(total_dur * sr)
    for start_s, track in events:
        offset = int(start_s * sr)
        for i, v in enumerate(track):
            idx = offset + i
            if 0 <= idx < len(buf):
                buf[idx] += v
    return buf


def generate_sounds() -> list[Path]:
    sr = 44100
    paths = []

    # 1. startup.wav (1.6s warm uplifting ZSA OS boot chord arpeggio: C4-E4-G4-B4-D5-G5)
    startup_events = [
        (0.00, synth_tone(261.63, 1.50, sr, "warm", 0.30, 0.05, 0.50)),
        (0.14, synth_tone(329.63, 1.35, sr, "warm", 0.28, 0.04, 0.45)),
        (0.28, synth_tone(392.00, 1.25, sr, "warm", 0.28, 0.04, 0.45)),
        (0.42, synth_tone(493.88, 1.10, sr, "bell", 0.26, 0.02, 0.40)),
        (0.58, synth_tone(587.33, 1.00, sr, "bell", 0.26, 0.02, 0.45)),
        (0.74, synth_tone(783.99, 0.85, sr, "bell", 0.28, 0.02, 0.45)),
    ]
    p = SOUNDS_DIR / "startup.wav"
    write_wav(p, mix_tracks(1.65, startup_events, sr), sr)
    paths.append(p)

    # 2. news_bumper.wav (1.1s crisp TV news jingle)
    news_events = [
        (0.00, synth_tone(523.25, 0.16, sr, "triangle", 0.42, 0.01, 0.03)),
        (0.14, synth_tone(659.25, 0.16, sr, "triangle", 0.44, 0.01, 0.03)),
        (0.28, synth_tone(783.99, 0.20, sr, "triangle", 0.46, 0.01, 0.04)),
        (0.46, synth_tone(1046.50, 0.55, sr, "warm", 0.42, 0.01, 0.22)),
        (0.46, synth_tone(523.25, 0.55, sr, "warm", 0.28, 0.01, 0.22)),
    ]
    p = SOUNDS_DIR / "news_bumper.wav"
    write_wav(p, mix_tracks(1.10, news_events, sr), sr)
    paths.append(p)

    # 3. alarm.wav (0.95s urgent two-tone Guardian alert)
    alarm_events = [
        (0.00, synth_tone(880.0, 0.18, sr, "square", 0.34, 0.01, 0.02)),
        (0.20, synth_tone(660.0, 0.18, sr, "square", 0.34, 0.01, 0.02)),
        (0.42, synth_tone(880.0, 0.18, sr, "square", 0.34, 0.01, 0.02)),
        (0.62, synth_tone(660.0, 0.26, sr, "square", 0.34, 0.01, 0.06)),
    ]
    p = SOUNDS_DIR / "alarm.wav"
    write_wav(p, mix_tracks(0.95, alarm_events, sr), sr)
    paths.append(p)

    # 4. stamp.wav (0.42s heavy wax-seal thud + crisp metallic snap)
    n_stamp = int(0.42 * sr)
    stamp_buf = []
    for i in range(n_stamp):
        t = i / sr
        freq = 160.0 * math.exp(-11.0 * t) + 45.0
        thud = math.sin(2.0 * math.pi * freq * t) * math.exp(-10.0 * t) * 0.75
        snap = math.sin(2.0 * math.pi * 1150.0 * t) * math.exp(-42.0 * t) * 0.25
        stamp_buf.append(thud + snap)
    p = SOUNDS_DIR / "stamp.wav"
    write_wav(p, stamp_buf, sr)
    paths.append(p)

    # 5. coin.wav (0.40s bright retro coin ding B5 -> E6)
    coin_events = [
        (0.00, synth_tone(987.77, 0.10, sr, "bell", 0.50, 0.005, 0.02)),
        (0.09, synth_tone(1318.51, 0.28, sr, "bell", 0.55, 0.005, 0.12)),
    ]
    p = SOUNDS_DIR / "coin.wav"
    write_wav(p, mix_tracks(0.40, coin_events, sr), sr)
    paths.append(p)

    # 6. pass.wav (0.85s triumphant exam pass fanfare C5-E5-G5-C6)
    pass_events = [
        (0.00, synth_tone(523.25, 0.16, sr, "warm", 0.42, 0.01, 0.03)),
        (0.14, synth_tone(659.25, 0.16, sr, "warm", 0.44, 0.01, 0.03)),
        (0.28, synth_tone(783.99, 0.18, sr, "warm", 0.46, 0.01, 0.04)),
        (0.42, synth_tone(1046.50, 0.40, sr, "bell", 0.50, 0.01, 0.16)),
        (0.42, synth_tone(523.25, 0.40, sr, "warm", 0.25, 0.01, 0.16)),
    ]
    p = SOUNDS_DIR / "pass.wav"
    write_wav(p, mix_tracks(0.85, pass_events, sr), sr)
    paths.append(p)

    # 7. fail.wav (0.75s descending sad trombone-style minor triad)
    fail_events = [
        (0.00, synth_tone(349.23, 0.20, sr, "triangle", 0.45, 0.01, 0.04)),
        (0.20, synth_tone(329.63, 0.20, sr, "triangle", 0.44, 0.01, 0.04)),
        (0.40, synth_tone(293.66, 0.32, sr, "triangle", 0.44, 0.01, 0.12)),
    ]
    p = SOUNDS_DIR / "fail.wav"
    write_wav(p, mix_tracks(0.75, fail_events, sr), sr)
    paths.append(p)

    # 8. bell.wav (1.15s classic Polish school bell shimmer)
    n_bell = int(1.15 * sr)
    bell_buf = []
    for i in range(n_bell):
        t = i / sr
        mod = 0.5 + 0.5 * math.sin(2.0 * math.pi * 16.0 * t)
        env = math.exp(-1.9 * t) * (min(1.0, t / 0.02))
        tone = (
            0.55 * math.sin(2.0 * math.pi * 1180.0 * t)
            + 0.30 * math.sin(2.0 * math.pi * 2375.0 * t)
            + 0.15 * math.sin(2.0 * math.pi * 3510.0 * t)
        )
        bell_buf.append(tone * (0.45 + 0.55 * mod) * env * 0.55)
    p = SOUNDS_DIR / "bell.wav"
    write_wav(p, bell_buf, sr)
    paths.append(p)

    return paths


def main() -> None:
    ensure_dirs()
    copied = copy_icons()
    w1 = generate_static_wallpaper()
    w2 = generate_vip_wallpaper()
    from generate_indeks_assets import generate as generate_bookmark
    generate_bookmark()
    oem = BRANDING_DIR / "zsa_oem_logo.bmp"
    cursors = generate_cursors()
    sounds = generate_sounds()

    all_generated = [w1, w2, oem, *cursors, *sounds]
    print(f"[ZSA Assets] Copied {copied} .ico files into {ICONS_DIR}")
    for path in all_generated:
        size = path.stat().st_size
        assert size > 0, f"Empty asset: {path}"
        print(f"  OK {path.relative_to(ZSA_OS_DIR)} ({size:,} bytes)")
    print(f"[ZSA Assets] Successfully generated {len(all_generated)} assets.")


if __name__ == "__main__":
    main()
