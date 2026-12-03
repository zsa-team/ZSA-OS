"""Generate all ZSA OS Indeks Windows system & file-type icons (.ico).

Strict Indeks design system:
- Architectural 0px corners, crisp ink/rule outlines, flat editorial surfaces
- 4x supersampling per target resolution with Lanczos downsampling
- Multi-resolution .ico output: 16, 20, 24, 32, 40, 48, 64, 128, 256 px
"""
from __future__ import annotations

import math
from pathlib import Path
from typing import Callable, Iterable, Sequence

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
ICONS_DIR = ROOT / "assets/icons"

SIZES: tuple[int, ...] = (16, 20, 24, 32, 40, 48, 64, 128, 256)

# Strict Indeks Palette
PAPER = "#F5F2E8"
PAPER_DARK = "#E8E4D5"
SHEET = "#FCFAF3"
INK = "#222421"
INK_SOFT = "#31342F"
MUTED = "#595C55"
RULE = "#C8C8BC"
COBALT = "#2648C7"
TINT = "#E6EAF7"
CRIMSON = "#B83227"
CRIMSON_TINT = "#F6E4E2"
FOREST = "#1E6B45"
FOREST_TINT = "#E2F0E8"
AMBER = "#B5670A"
AMBER_TINT = "#F7ECDC"


class IndeksCanvas:
    """Normalized 0..256 architectural vector canvas at 4x supersampling."""

    def __init__(self, target_size: int) -> None:
        self.target_size = target_size
        self.ss = target_size * 4
        self.scale = self.ss / 256.0
        self.image = Image.new("RGBA", (self.ss, self.ss), (0, 0, 0, 0))
        self.draw = ImageDraw.Draw(self.image)

    @property
    def detail(self) -> bool:
        return self.target_size >= 24

    @property
    def fine(self) -> bool:
        return self.target_size >= 32

    def u(self, val: float) -> float:
        return val * self.scale

    def stroke_px(self, width_256: float = 8.0, min_target_px: float = 1.0) -> int:
        # On 4x supersampled canvas, 4 px == 1.0 target px
        return max(int(round(min_target_px * 4)), int(round(width_256 * self.scale)))

    def stroke_u(self, width_256: float = 8.0, min_target_px: float = 1.0) -> float:
        return self.stroke_px(width_256, min_target_px) / self.scale

    def pt(self, x: float, y: float) -> tuple[float, float]:
        return (self.u(x), self.u(y))

    def pts(self, coords: Sequence[tuple[float, float]]) -> list[tuple[float, float]]:
        return [self.pt(x, y) for x, y in coords]

    def rect(
        self,
        x0: float,
        y0: float,
        x1: float,
        y1: float,
        fill: str | None = None,
        outline: str | None = None,
        stroke: float = 8.0,
    ) -> None:
        box = [round(self.u(x0)), round(self.u(y0)), round(self.u(x1)), round(self.u(y1))]
        if outline is not None:
            w = self.stroke_px(stroke)
            self.draw.rectangle(box, fill=fill, outline=outline, width=w)
        else:
            self.draw.rectangle(box, fill=fill)

    def poly(
        self,
        coords: Sequence[tuple[float, float]],
        fill: str | None = None,
        outline: str | None = None,
        stroke: float = 8.0,
    ) -> None:
        p = self.pts(coords)
        if fill is not None:
            self.draw.polygon(p, fill=fill)
        if outline is not None:
            w = self.stroke_px(stroke)
            self.draw.polygon(p, outline=outline, width=w)

    def line(
        self,
        x0: float,
        y0: float,
        x1: float,
        y1: float,
        fill: str,
        stroke: float = 8.0,
    ) -> None:
        w = self.stroke_px(stroke)
        self.draw.line([self.pt(x0, y0), self.pt(x1, y1)], fill=fill, width=w)

    def finish(self) -> Image.Image:
        return self.image.resize((self.target_size, self.target_size), Image.Resampling.LANCZOS)


# ---------------------------------------------------------------------------
# Geometric Architectural Block Glyphs (font-free, razor-sharp 0px corners)
# ---------------------------------------------------------------------------

GLYPH_SHAPES: dict[str, list[tuple[float, float, float, float]]] = {
    # Normalized 0..10 x 0..14 cell rects (x0, y0, x1, y1)
    "P": [(0, 0, 2.8, 14), (2.8, 0, 9.4, 2.6), (6.8, 2.6, 9.4, 8.2), (2.8, 5.6, 9.4, 8.2)],
    "D": [(0, 0, 2.8, 14), (2.8, 0, 9.4, 2.6), (6.8, 2.6, 9.4, 11.4), (2.8, 11.4, 9.4, 14)],
    "F": [(0, 0, 2.8, 14), (2.8, 0, 9.6, 2.6), (2.8, 5.8, 8.0, 8.2)],
    "L": [(0, 0, 2.8, 14), (2.8, 11.2, 9.2, 14)],
    "T": [(0, 0, 10.0, 2.8), (3.6, 2.8, 6.4, 14)],
    "0": [(0.4, 0, 9.6, 2.8), (0.4, 11.2, 9.6, 14), (0.4, 2.8, 3.2, 11.2), (6.8, 2.8, 9.6, 11.2)],
    "1": [(3.6, 0, 6.6, 14), (1.0, 1.8, 3.6, 4.4), (1.0, 11.2, 9.2, 14)],
    "X": [],  # drawn as polygons
    "W": [],  # drawn as polygons
    "A": [],  # drawn as polygons
    "M": [],  # drawn as polygons
}


def draw_glyph(
    c: IndeksCanvas,
    ch: str,
    x: float,
    y: float,
    w: float,
    h: float,
    fill: str,
) -> None:
    if ch == "W":
        # Mathematically symmetric architectural geometric W
        s = w * 0.19
        c.poly([(x, y), (x + s, y), (x + w * 0.31, y + h), (x + w * 0.14, y + h)], fill=fill)
        c.poly(
            [(x + w * 0.19, y + h), (x + w * 0.42, y + h * 0.28), (x + w * 0.58, y + h * 0.28), (x + w * 0.34, y + h)],
            fill=fill,
        )
        c.poly(
            [(x + w * 0.42, y + h * 0.28), (x + w * 0.58, y + h * 0.28), (x + w * 0.81, y + h), (x + w * 0.66, y + h)],
            fill=fill,
        )
        c.poly([(x + w - s, y), (x + w, y), (x + w * 0.86, y + h), (x + w * 0.69, y + h)], fill=fill)
        return
    if ch == "D":
        # Crisp chamfered architectural D (0px polygonal outer/inner)
        sx, sy = w / 10.0, h / 14.0
        outer = [
            (x, y),
            (x + 7.4 * sx, y),
            (x + 9.6 * sx, y + 2.4 * sy),
            (x + 9.6 * sx, y + 11.6 * sy),
            (x + 7.4 * sx, y + 14.0 * sy),
            (x, y + 14.0 * sy),
        ]
        # Draw via crisp rects + chamfer corners (no background bleed needed)
        c.rect(x, y, x + 2.8 * sx, y + 14.0 * sy, fill=fill)
        c.poly([(x + 2.6 * sx, y), (x + 7.4 * sx, y), (x + 9.6 * sx, y + 2.4 * sy), (x + 6.8 * sx, y + 2.6 * sy), (x + 2.6 * sx, y + 2.6 * sy)], fill=fill)
        c.rect(x + 6.8 * sx, y + 2.2 * sy, x + 9.6 * sx, y + 11.8 * sy, fill=fill)
        c.poly([(x + 2.6 * sx, y + 11.4 * sy), (x + 6.8 * sx, y + 11.4 * sy), (x + 9.6 * sx, y + 11.6 * sy), (x + 7.4 * sx, y + 14.0 * sy), (x + 2.6 * sx, y + 14.0 * sy)], fill=fill)
        return
    if ch == "X":
        t = w * 0.26
        c.poly([(x, y), (x + t, y), (x + w, y + h), (x + w - t, y + h)], fill=fill)
        c.poly([(x + w - t, y), (x + w, y), (x + t, y + h), (x, y + h)], fill=fill)
        return
    if ch == "A":
        t = w * 0.24
        c.poly([(x + w * 0.38, y), (x + w * 0.62, y), (x + t, y + h), (x, y + h)], fill=fill)
        c.poly([(x + w * 0.38, y), (x + w * 0.62, y), (x + w, y + h), (x + w - t, y + h)], fill=fill)
        c.rect(x + w * 0.20, y + h * 0.60, x + w * 0.80, y + h * 0.78, fill=fill)
        return
    if ch == "M":
        t = w * 0.22
        c.rect(x, y, x + t, y + h, fill=fill)
        c.rect(x + w - t, y, x + w, y + h, fill=fill)
        c.poly([(x, y), (x + t, y), (x + w * 0.56, y + h * 0.62), (x + w * 0.44, y + h * 0.62)], fill=fill)
        c.poly([(x + w - t, y), (x + w, y), (x + w * 0.56, y + h * 0.62), (x + w * 0.44, y + h * 0.62)], fill=fill)
        return
    sx = w / 10.0
    sy = h / 14.0
    for rx0, ry0, rx1, ry1 in GLYPH_SHAPES[ch]:
        c.rect(x + rx0 * sx, y + ry0 * sy, x + rx1 * sx, y + ry1 * sy, fill=fill)


def draw_word(
    c: IndeksCanvas,
    text: str,
    x: float,
    y: float,
    letter_w: float,
    letter_h: float,
    gap: float,
    fill: str,
) -> None:
    cursor = x
    for ch in text:
        draw_glyph(c, ch, cursor, y, letter_w, letter_h, fill)
        cursor += letter_w + gap


# ---------------------------------------------------------------------------
# Shared Architectural Sheet Helper (Folded Top-Right Dog-Ear Corner)
# ---------------------------------------------------------------------------

def draw_folded_sheet(
    c: IndeksCanvas,
    x0: float = 36.0,
    y0: float = 16.0,
    x1: float = 220.0,
    y1: float = 240.0,
    fold: float = 52.0,
    body_fill: str = SHEET,
    fold_fill: str = PAPER_DARK,
    accent_top: str | None = None,
    accent_h: float = 54.0,
) -> None:
    st = c.stroke_u(8.0, 1.0)
    # Outer sharp ink silhouette
    outer = [
        (x0, y0),
        (x1 - fold, y0),
        (x1, y0 + fold),
        (x1, y1),
        (x0, y1),
    ]
    c.poly(outer, fill=INK)

    # Inner clean body inset by stroke thickness
    ix0, iy0, ix1, iy1 = x0 + st, y0 + st, x1 - st, y1 - st
    # Diagonal line shifts inward by st * sqrt(2) horizontally/vertically
    df = st * 1.414
    inner = [
        (ix0, iy0),
        (x1 - fold - df + st, iy0),
        (ix1, y0 + fold + df - st),
        (ix1, iy1),
        (ix0, iy1),
    ]
    c.poly(inner, fill=body_fill)

    # Optional top color-coded index band clipped neatly left of the fold
    if accent_top is not None:
        band_y1 = y0 + accent_h
        c.rect(ix0, iy0, x1 - fold, band_y1, fill=accent_top)
        # Clean horizontal ink divider under the top index band
        c.rect(ix0, band_y1, ix1, band_y1 + st * 0.85, fill=INK)

    # Hard subtle right/bottom architectural edge inside sheet
    if c.detail:
        c.rect(ix0, iy1 - 6.0, ix1, iy1, fill=PAPER_DARK)

    # Folded dog-ear corner triangle (sharp 0px corners, zero stroke-join artifacts)
    fx = x1 - fold
    fy = y0 + fold
    c.poly([(fx, y0), (x1, fy), (fx, fy)], fill=INK)
    # Inset fold triangle fill
    c.poly(
        [
            (fx + st, y0 + st * 2.1),
            (x1 - st * 2.1, fy - st),
            (fx + st, fy - st),
        ],
        fill=fold_fill,
    )


# ---------------------------------------------------------------------------
# Icon Drawers (25 Architectural Indeks Icons)
# ---------------------------------------------------------------------------

def draw_folder_empty(c: IndeksCanvas) -> None:
    st = c.stroke_u(8.0, 1.0)
    # Seamless unified back silhouette (tab + back body with zero double seam)
    c.rect(14, 30, 114, 66, fill=COBALT, outline=INK, stroke=8.0)
    c.rect(14, 58, 242, 222, fill=PAPER_DARK, outline=INK, stroke=8.0)
    # Fill Cobalt cleanly down to the interior lip so tab looks crisp & tall
    c.rect(14 + st, 30 + st, 114 - st, 64, fill=COBALT)
    if c.detail:
        c.rect(30, 44, 86, 52, fill=SHEET)

    # Recessed empty interior slot
    c.rect(14 + st, 66, 242 - st, 86, fill=PAPER_DARK)
    c.rect(14 + st, 72, 242 - st, 78, fill=RULE)

    # Front pocket (warm archival paper, clearly recessed open top)
    c.rect(14, 84, 242, 222, fill=PAPER, outline=INK, stroke=8.0)

    # Subtle bottom crease + left archival spine rule
    if c.detail:
        c.rect(14 + st, 210, 242 - st, 222 - st, fill=PAPER_DARK)
        c.rect(34, 84 + st, 40, 222 - st, fill=RULE)
        # Small empty catalog mark on front-right
        c.rect(182, 188, 222, 196, fill=RULE)


def draw_folder_full(c: IndeksCanvas) -> None:
    st = c.stroke_u(8.0, 1.0)
    # Back tab (Cobalt index tab)
    c.rect(14, 34, 104, 70, fill=COBALT, outline=INK, stroke=8.0)
    if c.detail:
        c.rect(28, 45, 78, 52, fill=SHEET)

    # Back folder plate
    c.rect(14, 54, 242, 222, fill=PAPER_DARK, outline=INK, stroke=8.0)

    # Rear stacked paper sheet protruding high above front lip
    c.rect(48, 36, 224, 112, fill=TINT, outline=INK, stroke=7.5)

    # Front stacked paper sheet with ruled lines
    c.rect(30, 52, 206, 116, fill=SHEET, outline=INK, stroke=7.5)
    if c.detail:
        c.rect(48, 68, 138, 75, fill=MUTED)
        c.rect(48, 83, 122, 89, fill=RULE)

    # Signature Cobalt Zakladka bookmark ribbon rising out of the sheets
    c.rect(166, 26, 194, 106, fill=COBALT, outline=INK, stroke=7.0)
    if c.detail:
        c.rect(175, 42, 185, 50, fill=SHEET)

    # Front pocket sitting lower so protruding sheets pop even at 16px
    c.rect(14, 98, 242, 222, fill=PAPER, outline=INK, stroke=8.0)

    # Crease shadow along top of front lip + crisp catalog label plate
    if c.detail:
        c.rect(14 + st, 98 + st, 242 - st, 112, fill=PAPER_DARK)
        c.rect(14 + st, 210, 242 - st, 222 - st, fill=PAPER_DARK)
        c.rect(136, 168, 224, 200, fill=SHEET, outline=INK, stroke=5.5)
        c.rect(136, 168, 152, 200, fill=COBALT, outline=INK, stroke=5.5)
        if c.fine:
            c.rect(162, 180, 212, 186, fill=MUTED)
            c.rect(162, 190, 196, 194, fill=RULE)


def _draw_bin_body(c: IndeksCanvas, top_y: float, bot_y: float) -> None:
    st = c.stroke_u(8.0, 1.0)
    # Tapered straight-edged architectural trapezoid
    outer = [(48, top_y), (208, top_y), (190, bot_y), (66, bot_y)]
    c.poly(outer, fill=INK)
    inner = [
        (48 + st * 1.1, top_y + st),
        (208 - st * 1.1, top_y + st),
        (190 - st * 1.1, bot_y - st),
        (66 + st * 1.1, bot_y - st),
    ]
    c.poly(inner, fill=PAPER)
    # Bottom interior depth ledge
    if c.detail:
        c.poly(
            [
                (68 + st, bot_y - st - 10),
                (188 - st, bot_y - st - 10),
                (190 - st * 1.1, bot_y - st),
                (66 + st * 1.1, bot_y - st),
            ],
            fill=PAPER_DARK,
        )
    # 3 crisp vertical architectural ribs
    rib_top = top_y + 24
    rib_bot = bot_y - 24
    rib_w = max(4.5, c.stroke_u(8.0, 0.9))
    for rx in (94, 128, 162):
        c.rect(rx - rib_w / 2, rib_top, rx + rib_w / 2, rib_bot, fill=MUTED)
        if c.fine:
            c.rect(rx + rib_w / 2, rib_top, rx + rib_w / 2 + 4, rib_bot, fill=RULE)


def draw_recycle_empty(c: IndeksCanvas) -> None:
    # Rectangular handle
    c.rect(94, 24, 162, 52, fill=PAPER, outline=INK, stroke=8.0)
    # Open hollow cutout inside handle
    st = c.stroke_u(8.0, 1.0)
    c.rect(94 + st, 24 + st, 162 - st, 46, fill=(0, 0, 0, 0))
    # Clean flat architectural lid rim
    c.rect(34, 46, 222, 70, fill=PAPER_DARK, outline=INK, stroke=8.0)
    if c.detail:
        c.rect(112, 54, 144, 62, fill=COBALT)
    _draw_bin_body(c, top_y=68, bot_y=234)


def draw_recycle_full(c: IndeksCanvas) -> None:
    st = c.stroke_u(7.5, 1.0)
    # Angled sheet 1 (left, white sheet tilted -15 deg)
    s1 = [(48, 34), (126, 20), (144, 96), (62, 96)]
    c.poly(s1, fill=INK)
    c.poly([(57, 41), (120, 30), (134, 90), (70, 90)], fill=SHEET)
    if c.detail:
        c.line(70, 56, 114, 48, fill=MUTED, stroke=5.0)
        c.line(74, 71, 118, 63, fill=RULE, stroke=5.0)

    # Angled sheet 2 (right, cobalt index corner protruding cleanly!)
    s2 = [(126, 24), (206, 38), (192, 98), (112, 98)]
    c.poly(s2, fill=INK)
    c.poly([(132, 33), (196, 44), (184, 92), (120, 92)], fill=TINT)
    # Bold cobalt corner tab sticking out top-right
    c.poly([(164, 38), (197, 44), (191, 70), (158, 64)], fill=COBALT)

    # Center crisp front crumpled-flat paper corner poking out
    s3 = [(92, 48), (158, 36), (170, 94), (96, 94)]
    c.poly(s3, fill=INK)
    c.poly([(100, 55), (151, 46), (160, 88), (104, 88)], fill=SHEET)
    if c.detail:
        c.line(110, 68, 148, 61, fill=COBALT, stroke=6.0)

    # Rim bar cleanly in front of papers
    c.rect(34, 78, 222, 98, fill=PAPER_DARK, outline=INK, stroke=8.0)
    if c.detail:
        c.rect(112, 84, 144, 92, fill=COBALT)
    _draw_bin_body(c, top_y=96, bot_y=236)


def draw_dll(c: IndeksCanvas) -> None:
    st = c.stroke_u(8.0, 1.0)
    # Top-left dark modular library block
    c.rect(20, 20, 134, 134, fill=INK, outline=INK, stroke=8.0)
    c.rect(40, 40, 94, 94, fill=PAPER, outline=INK, stroke=5.5)
    c.rect(56, 56, 78, 78, fill=INK)

    # Top-right Cobalt accent interlocking plate
    c.rect(126, 34, 236, 144, fill=COBALT, outline=INK, stroke=8.0)
    # Interlocking square tenon bridging block 1 -> block 2
    c.rect(112, 66, 152, 106, fill=INK)
    c.rect(120, 74, 144, 98, fill=SHEET)
    if c.detail:
        c.rect(176, 56, 214, 94, fill=TINT, outline=INK, stroke=5.0)

    # Bottom wide architectural foundation block + DLL stripe
    c.rect(28, 126, 228, 236, fill=SHEET, outline=INK, stroke=8.0)
    # Interlocking vertical tenon tab from block 1 into bottom block
    c.rect(62, 114, 102, 148, fill=COBALT, outline=INK, stroke=6.5)

    # Bold architectural DLL index bar across bottom plate
    c.rect(28, 164, 228, 222, fill=INK)
    c.rect(28 + st, 164 + st * 0.5, 48, 222 - st * 0.5, fill=COBALT)
    if c.detail:
        draw_word(c, "DLL", 66, 176, 34, 34, 14, SHEET)
    else:
        c.rect(66, 184, 208, 202, fill=SHEET)


def draw_exe(c: IndeksCanvas) -> None:
    st = c.stroke_u(8.0, 1.0)
    # Window frame
    c.rect(20, 26, 236, 230, fill=SHEET, outline=INK, stroke=8.0)
    # Bold Cobalt top title bar
    c.rect(20, 26, 236, 76, fill=COBALT, outline=INK, stroke=8.0)
    # Window controls (0px squares)
    c.rect(202, 42, 220, 60, fill=SHEET)
    if c.detail:
        c.rect(176, 42, 194, 60, fill=TINT)
        c.rect(38, 46, 118, 56, fill=SHEET)

    # Left subtle tinted rail
    if c.detail:
        c.rect(20 + st, 76, 62, 230 - st, fill=TINT)
        c.rect(60, 76, 66, 230 - st, fill=RULE)

    # Crisp geometric Play / Execute chevron centered in workspace
    cx_shift = 12 if c.detail else 0
    tri_outer = [(86 + cx_shift, 102), (184 + cx_shift, 152), (86 + cx_shift, 202)]
    c.poly(tri_outer, fill=INK)
    # Inner Cobalt accent core
    tri_inner = [(98 + cx_shift, 120), (160 + cx_shift, 152), (98 + cx_shift, 184)]
    c.poly(tri_inner, fill=COBALT)


def draw_drive(c: IndeksCanvas) -> None:
    st = c.stroke_u(8.0, 1.0)
    # Architectural chassis feet
    c.rect(38, 206, 74, 224, fill=INK)
    c.rect(182, 206, 218, 224, fill=INK)

    # Top deck
    c.rect(20, 42, 236, 140, fill=PAPER, outline=INK, stroke=8.0)
    # Recessed top technical plate
    c.rect(42, 62, 214, 120, fill=SHEET, outline=RULE, stroke=6.0)
    if c.detail:
        # Geometric storage platter square & index stripe
        c.rect(58, 76, 134, 88, fill=COBALT)
        c.rect(58, 96, 196, 104, fill=RULE)
        c.rect(180, 74, 196, 90, fill=INK)

    # Dark hardware front bezel
    c.rect(20, 134, 236, 212, fill=INK, outline=INK, stroke=8.0)
    # Storage capacity bar (Cobalt fill + Tint track)
    c.rect(40, 158, 178, 188, fill=TINT)
    c.rect(40, 158, 138, 188, fill=COBALT)
    # Forest active status LED square
    c.rect(194, 158, 218, 188, fill=FOREST)


def draw_user_folder(c: IndeksCanvas) -> None:
    st = c.stroke_u(8.0, 1.0)
    # Folder base (seamless tab + body)
    c.rect(14, 30, 110, 66, fill=COBALT, outline=INK, stroke=8.0)
    c.rect(14, 58, 242, 222, fill=PAPER_DARK, outline=INK, stroke=8.0)
    c.rect(14 + st, 30 + st, 110 - st, 64, fill=COBALT)
    if c.detail:
        c.rect(28, 44, 82, 52, fill=SHEET)
    c.rect(14, 78, 242, 222, fill=PAPER, outline=INK, stroke=8.0)

    # Architectural portrait badge frame
    c.rect(74, 96, 182, 206, fill=SHEET, outline=INK, stroke=7.0)
    # Geometric head (sharp square with slight top/bottom balance)
    c.rect(108, 110, 148, 148, fill=INK)
    # Geometric architectural shoulders trapezoid in Cobalt
    shoulders = [(86, 198), (96, 158), (160, 158), (170, 198)]
    c.poly(shoulders, fill=COBALT)
    if c.detail:
        # Crisp white collar v-notch
        c.poly([(116, 158), (140, 158), (128, 174)], fill=SHEET)


def draw_network(c: IndeksCanvas) -> None:
    # Thick architectural bus connectors
    c.rect(121, 96, 135, 160, fill=INK)
    c.rect(56, 144, 200, 158, fill=INK)
    c.rect(56, 144, 70, 180, fill=INK)
    c.rect(186, 144, 200, 180, fill=INK)

    # Center Cobalt junction node
    c.rect(112, 136, 144, 166, fill=COBALT, outline=INK, stroke=6.5)

    # Top central Cobalt hub node
    c.rect(78, 22, 178, 102, fill=COBALT, outline=INK, stroke=8.0)
    c.rect(96, 48, 144, 64, fill=SHEET)
    if c.detail:
        c.rect(152, 48, 164, 64, fill=TINT)
        c.rect(96, 74, 164, 82, fill=INK)

    # Bottom-left & bottom-right terminal nodes
    for nx0 in (20, 148):
        nx1 = nx0 + 88
        c.rect(nx0, 174, nx1, 236, fill=SHEET, outline=INK, stroke=8.0)
        c.rect(nx0, 174, nx1, 196, fill=INK)
        if c.detail:
            c.rect(nx0 + 14, 206, nx1 - 14, 222, fill=TINT)
            c.rect(nx0 + 14, 206, nx0 + 38, 222, fill=COBALT)


def draw_settings(c: IndeksCanvas) -> None:
    # Precision 8-tooth flat-cut architectural gear with mathematically uniform strokes
    cx, cy = 128.0, 128.0
    st = c.stroke_u(8.0, 1.0)
    r_outer = 108.0
    r_root = 82.0
    half_w = 19.0  # tangential half-width of each rectangular tooth

    def rot_rect(angle: float, r0: float, r1: float, hw: float) -> list[tuple[float, float]]:
        ca, sa = math.cos(angle), math.sin(angle)
        px, py = -sa, ca
        return [
            (cx + r0 * ca - hw * px, cy + r0 * sa - hw * py),
            (cx + r1 * ca - hw * px, cy + r1 * sa - hw * py),
            (cx + r1 * ca + hw * px, cy + r1 * sa + hw * py),
            (cx + r0 * ca + hw * px, cy + r0 * sa + hw * py),
        ]

    # Outer INK silhouette: 8 uniform radial teeth + central 16-gon rim
    for i in range(8):
        c.poly(rot_rect(i * math.pi / 4.0, 40.0, r_outer, half_w), fill=INK)
    rim_outer = [
        (cx + r_root * math.cos(math.radians(11.25 + 22.5 * i)), cy + r_root * math.sin(math.radians(11.25 + 22.5 * i)))
        for i in range(16)
    ]
    c.poly(rim_outer, fill=INK)

    # Uniformly inset PAPER interior: 8 teeth inset by exact st + inset 16-gon rim
    for i in range(8):
        c.poly(rot_rect(i * math.pi / 4.0, 40.0, r_outer - st, max(3.0, half_w - st)), fill=PAPER)
    rim_inner = [
        (
            cx + (r_root - st) * math.cos(math.radians(11.25 + 22.5 * i)),
            cy + (r_root - st) * math.sin(math.radians(11.25 + 22.5 * i)),
        )
        for i in range(16)
    ]
    c.poly(rim_inner, fill=PAPER)

    # Inner octagonal architectural dial ring
    oct_r = 56.0
    oct_pts = [
        (cx + oct_r * math.cos(math.radians(22.5 + 45 * i)), cy + oct_r * math.sin(math.radians(22.5 + 45 * i)))
        for i in range(8)
    ]
    c.poly(oct_pts, fill=INK)
    oct_r2 = oct_r - st
    oct_pts2 = [
        (cx + oct_r2 * math.cos(math.radians(22.5 + 45 * i)), cy + oct_r2 * math.sin(math.radians(22.5 + 45 * i)))
        for i in range(8)
    ]
    c.poly(oct_pts2, fill=COBALT)

    # Crisp square axle cutout in center
    c.rect(104, 104, 152, 152, fill=SHEET, outline=INK, stroke=7.0)


def draw_file(c: IndeksCanvas) -> None:
    draw_folded_sheet(c)
    # Clean archival index square top-left + minimal margin guide
    c.rect(56, 36, 94, 52, fill=COBALT)
    if c.detail:
        c.rect(56, 70, 146, 76, fill=RULE)
        c.rect(56, 212, 198, 218, fill=RULE)


def draw_document(c: IndeksCanvas) -> None:
    st = c.stroke_u(8.0, 1.0)
    draw_folded_sheet(c)
    # Vertical Cobalt archival margin bar
    c.rect(36 + st, 16 + st, 56, 240 - st, fill=COBALT)
    # Crisp typographic header + ruled lines
    c.rect(72, 48, 148, 64, fill=INK)
    c.rect(72, 88, 196, 100, fill=MUTED)
    c.rect(72, 118, 196, 130, fill=MUTED)
    c.rect(72, 148, 174, 160, fill=RULE if c.detail else MUTED)
    c.rect(72, 178, 196, 190, fill=MUTED)
    if c.detail:
        c.rect(72, 206, 136, 216, fill=COBALT)


def draw_pdf(c: IndeksCanvas) -> None:
    draw_folded_sheet(c, accent_top=CRIMSON, accent_h=52.0)
    # Full-width overhanging Crimson archival badge band
    c.rect(24, 92, 232, 164, fill=CRIMSON, outline=INK, stroke=8.0)
    if c.detail:
        draw_word(c, "PDF", 50, 106, 44, 44, 14, SHEET)
    else:
        c.rect(48, 118, 208, 138, fill=SHEET)
    # Crisp ruled lines below badge
    c.rect(60, 184, 196, 196, fill=MUTED)
    if c.detail:
        c.rect(60, 208, 152, 218, fill=RULE)


def draw_word_doc(c: IndeksCanvas) -> None:
    draw_folded_sheet(c, accent_top=COBALT, accent_h=52.0)
    # Bold Cobalt geometric W badge + side document lines
    c.rect(24, 88, 144, 172, fill=COBALT, outline=INK, stroke=8.0)
    draw_glyph(c, "W", 44, 106, 80, 48, SHEET)
    # Document column grid on right & bottom
    c.rect(158, 96, 200, 108, fill=INK)
    c.rect(158, 122, 200, 134, fill=MUTED)
    c.rect(158, 148, 192, 160, fill=RULE if c.detail else MUTED)
    c.rect(58, 190, 198, 202, fill=MUTED)
    if c.detail:
        c.rect(58, 212, 164, 222, fill=RULE)


def draw_excel(c: IndeksCanvas) -> None:
    draw_folded_sheet(c, accent_top=FOREST, accent_h=52.0)
    if c.detail:
        draw_glyph(c, "X", 56, 28, 30, 32, SHEET)

    # Crisp 3x3 spreadsheet grid
    gx0, gy0, gx1, gy1 = 54, 88, 202, 218
    c.rect(gx0, gy0, gx1, gy1, fill=SHEET, outline=INK, stroke=7.0)
    # Header row in Forest
    c.rect(gx0, gy0, gx1, gy0 + 34, fill=FOREST, outline=INK, stroke=6.5)
    # Alternating tinted row
    c.rect(gx0 + 5, gy0 + 66, gx1 - 5, gy0 + 96, fill=FOREST_TINT)
    # Active selected cell highlight
    c.rect(gx0 + 50, gy0 + 34, gx0 + 100, gy0 + 68, fill=FOREST)
    # Grid dividers
    for vx in (gx0 + 50, gx0 + 100):
        c.line(vx, gy0, vx, gy1, fill=INK, stroke=5.5)
    for hy in (gy0 + 66, gy0 + 98):
        c.line(gx0, hy, gx1, hy, fill=INK, stroke=5.5)


def draw_presentation(c: IndeksCanvas) -> None:
    draw_folded_sheet(c, accent_top=AMBER, accent_h=52.0)
    # Framed slide screen inside sheet
    c.rect(52, 88, 204, 194, fill=AMBER_TINT, outline=INK, stroke=7.5)
    # Ascending architectural bar chart columns
    c.rect(72, 146, 98, 184, fill=AMBER)
    c.rect(114, 120, 140, 184, fill=INK)
    c.rect(156, 104, 182, 184, fill=COBALT)
    # Easel presentation stand base
    c.rect(122, 194, 134, 216, fill=INK)
    c.rect(92, 212, 164, 224, fill=INK)


def draw_archive(c: IndeksCanvas) -> None:
    # Main archive box body
    c.rect(28, 54, 228, 232, fill=PAPER, outline=INK, stroke=8.0)
    # Overhanging Amber archival box lid
    c.rect(18, 24, 238, 68, fill=AMBER, outline=INK, stroke=8.0)
    if c.detail:
        c.rect(40, 40, 96, 50, fill=SHEET)

    # Vertical center zipper track
    c.rect(112, 68, 144, 232, fill=PAPER_DARK)
    # Alternating interlocking zipper blocks (Ink + Amber)
    tooth_h = 16
    for idx, ty in enumerate(range(74, 222, 22)):
        if idx % 2 == 0:
            c.rect(98, ty, 130, ty + tooth_h, fill=INK)
        else:
            c.rect(126, ty, 158, ty + tooth_h, fill=AMBER)

    # Crisp architectural rectangular zipper pull-tab
    c.rect(96, 122, 160, 174, fill=SHEET, outline=INK, stroke=7.5)
    c.rect(114, 142, 142, 158, fill=INK)


def draw_image(c: IndeksCanvas) -> None:
    # Crisp gallery mat frame
    c.rect(18, 32, 238, 224, fill=SHEET, outline=INK, stroke=8.0)
    # Sky viewport
    c.rect(36, 50, 220, 206, fill=TINT, outline=INK, stroke=6.5)
    # Geometric Amber square sun
    c.rect(56, 68, 94, 106, fill=AMBER, outline=INK, stroke=6.0)
    # Rear dark geometric peak
    c.poly([(114, 202), (170, 96), (218, 176), (218, 202)], fill=INK)
    # Front dominant Cobalt peak
    c.poly([(38, 202), (108, 114), (178, 202)], fill=INK)
    c.poly([(48, 200), (108, 126), (166, 200)], fill=COBALT)
    # Re-stroke viewport border cleanly on top
    c.rect(36, 50, 220, 206, fill=None, outline=INK, stroke=6.5)


def draw_music(c: IndeksCanvas) -> None:
    # Crisp Indeks square architectural plate with Cobalt top accent band
    c.rect(22, 22, 234, 234, fill=SHEET, outline=INK, stroke=8.0)
    c.rect(22, 22, 234, 58, fill=COBALT, outline=INK, stroke=8.0)
    if c.detail:
        c.rect(40, 36, 112, 44, fill=SHEET)
        st = c.stroke_u(8.0, 1.0)
        c.rect(22 + st, 226 - st, 234 - st, 234 - st, fill=PAPER_DARK)

    # Razor-sharp geometric double eighth-note (♫) — unmistakable even at 16px
    # Stems (thick vertical architectural pillars)
    c.rect(92, 86, 108, 198, fill=INK)
    c.rect(176, 72, 192, 184, fill=INK)

    # Slanted Cobalt top beam uniting both stems
    c.poly([(92, 86), (192, 70), (192, 92), (92, 108)], fill=COBALT)
    # Secondary parallel beam in Ink for classic double-beamed musical feel
    if c.detail:
        c.poly([(92, 114), (192, 98), (192, 110), (92, 126)], fill=INK)

    # Bold geometric architectural noteheads (chamfered rectilinear blocks)
    def notehead(x0: float, y0: float, x1: float, y1: float) -> None:
        ch = 8.0
        c.poly(
            [
                (x0 + ch, y0),
                (x1, y0),
                (x1, y1 - ch),
                (x1 - ch, y1),
                (x0, y1),
                (x0, y0 + ch),
            ],
            fill=INK,
        )
        if c.detail:
            c.rect(x0 + 10, y0 + 10, x1 - 12, y0 + 18, fill=COBALT)

    notehead(54, 174, 108, 212)
    notehead(138, 160, 192, 198)


def draw_video(c: IndeksCanvas) -> None:
    # Outer dark cinema film chassis
    c.rect(16, 34, 240, 222, fill=INK, outline=INK, stroke=8.0)
    # Film sprocket holes (left & right strips)
    for sy in (52, 92, 132, 172):
        c.rect(28, sy, 48, sy + 24, fill=PAPER)
        c.rect(208, sy, 228, sy + 24, fill=PAPER)
    # Clean viewport frame
    c.rect(60, 50, 196, 206, fill=SHEET)
    if c.detail:
        c.rect(60, 50, 196, 70, fill=TINT)
        c.rect(60, 186, 196, 206, fill=TINT)
    # Bold Cobalt Play triangle
    c.poly([(96, 82), (174, 128), (96, 174)], fill=COBALT)


def draw_coding(c: IndeksCanvas) -> None:
    st = c.stroke_u(8.0, 1.0)
    # Dark Ink code card with subtle light hairline perimeter so it stays crisp on dark themes
    c.rect(18, 26, 238, 230, fill=INK, outline=RULE, stroke=5.0)
    c.rect(22, 30, 234, 226, fill=INK)
    # Top architectural bar
    c.rect(22, 30, 234, 66, fill=INK_SOFT)
    # Left Cobalt accent rail
    c.rect(22, 30, 40, 226, fill=COBALT)
    if c.detail:
        c.rect(166, 42, 180, 54, fill=CRIMSON)
        c.rect(188, 42, 202, 54, fill=AMBER)
        c.rect(210, 42, 224, 54, fill=FOREST)
        c.rect(54, 44, 118, 52, fill=MUTED)

    # Bold architectural </> brackets!
    # Left '<' in crisp Tint/Cobalt-accented sharp polygons
    c.poly([(58, 146), (104, 102), (104, 122), (78, 146), (104, 170), (104, 190)], fill=TINT)
    # Right '>' in crisp Tint
    c.poly([(218, 146), (172, 102), (172, 122), (198, 146), (172, 170), (172, 190)], fill=TINT)
    # Center Cobalt '/' slash backed by crisp Tint outline block or bold solid Cobalt plate
    c.rect(112, 92, 164, 200, fill=COBALT)
    c.poly([(144, 102), (156, 102), (132, 190), (120, 190)], fill=SHEET)


def draw_browser(c: IndeksCanvas) -> None:
    # Crisp architectural Cobalt wireframe globe (16-gon precision polygon)
    cx, cy = 128.0, 128.0
    r = 104.0
    n = 16
    outer_pts = [
        (cx + r * math.cos(math.radians(11.25 + 360 * i / n)), cy + r * math.sin(math.radians(11.25 + 360 * i / n)))
        for i in range(n)
    ]
    c.poly(outer_pts, fill=INK)
    st = c.stroke_u(9.0, 1.1)
    r2 = r - st
    inner_pts = [
        (cx + r2 * math.cos(math.radians(11.25 + 360 * i / n)), cy + r2 * math.sin(math.radians(11.25 + 360 * i / n)))
        for i in range(n)
    ]
    c.poly(inner_pts, fill=TINT)

    # Architectural Cobalt globe wireframe (outer ring + diamond/hex meridian + parallels)
    r_ring = r2 - st * 0.9
    ring_pts = [
        (cx + r_ring * math.cos(math.radians(11.25 + 360 * i / n)), cy + r_ring * math.sin(math.radians(11.25 + 360 * i / n)))
        for i in range(n)
    ]
    c.poly(inner_pts, fill=COBALT)
    c.poly(ring_pts, fill=TINT)

    # Vertical central meridian & horizontal equator
    bw = max(6.0, c.stroke_u(10.0, 1.0))
    c.rect(cx - bw / 2, cy - r2, cx + bw / 2, cy + r2, fill=COBALT)
    c.rect(cx - r2, cy - bw / 2, cx + r2, cy + bw / 2, fill=COBALT)

    # Upper & lower latitude bars clipped cleanly inside circle
    for dy in (-44.0, 44.0):
        half_x = math.sqrt(max(0.0, r2 * r2 - dy * dy)) - 2
        c.rect(cx - half_x, cy + dy - bw * 0.42, cx + half_x, cy + dy + bw * 0.42, fill=COBALT)

    # Architectural angular inner meridian hexagon (exact polygon band with razor-sharp miter vertices)
    mx = 50.0
    mw = max(7.0, c.stroke_u(9.5, 1.0))
    meridian_outer = [
        (cx, cy - r2 + 2),
        (cx + mx, cy - 44),
        (cx + mx, cy + 44),
        (cx, cy + r2 - 2),
        (cx - mx, cy + 44),
        (cx - mx, cy - 44),
    ]
    meridian_inner = [
        (cx, cy - r2 + 2 + mw * 1.45),
        (cx + mx - mw, cy - 44 + mw * 0.45),
        (cx + mx - mw, cy + 44 - mw * 0.45),
        (cx, cy + r2 - 2 - mw * 1.45),
        (cx - mx + mw, cy + 44 - mw * 0.45),
        (cx - mx + mw, cy - 44 + mw * 0.45),
    ]
    c.poly(meridian_outer, fill=COBALT)
    c.poly(meridian_inner, fill=TINT)

    # Re-draw central meridian, equator, and upper/lower latitude bars cleanly across inner fill
    c.rect(cx - bw / 2, cy - r2, cx + bw / 2, cy + r2, fill=COBALT)
    c.rect(cx - r2, cy - bw / 2, cx + r2, cy + bw / 2, fill=COBALT)
    for dy in (-44.0, 44.0):
        half_x = math.sqrt(max(0.0, r2 * r2 - dy * dy)) - 2
        c.rect(cx - half_x, cy + dy - bw * 0.42, cx + half_x, cy + dy + bw * 0.42, fill=COBALT)

    # Crisp center Ink intersection square
    c.rect(cx - 10, cy - 10, cx + 10, cy + 10, fill=INK)


def draw_terminal(c: IndeksCanvas) -> None:
    # Dark Ink console window with subtle RULE outer border & Cobalt top bar
    c.rect(18, 28, 238, 228, fill=INK, outline=RULE, stroke=5.0)
    c.rect(22, 32, 234, 72, fill=COBALT)
    # Crisp window controls on top bar
    c.rect(200, 44, 218, 60, fill=SHEET)
    if c.detail:
        c.rect(40, 48, 114, 56, fill=SHEET)
        c.rect(176, 44, 192, 60, fill=TINT)

    # High-contrast Cobalt + Sheet ">_" prompt
    # Bold Cobalt prompt badge column on left
    c.rect(38, 102, 52, 188, fill=COBALT)
    # Sharp '>' chevron
    c.poly([(66, 108), (124, 146), (66, 184), (66, 162), (96, 146), (66, 130)], fill=SHEET)
    # Crisp '_' underscore cursor block in Cobalt with Tint top cap for dark-theme contrast
    c.rect(134, 164, 206, 186, fill=COBALT)
    c.rect(134, 164, 206, 172, fill=TINT)


def draw_shortcut(c: IndeksCanvas) -> None:
    # Bottom-left architectural corner arrow badge (Windows Shell Icon 29 compatible!)
    c.rect(14, 118, 138, 242, fill=SHEET, outline=INK, stroke=9.0)
    if c.detail:
        st = c.stroke_u(9.0, 1.0)
        c.rect(14 + st, 118 + st, 138 - st, 242 - st, fill=TINT)
        c.rect(14 + st + 6, 118 + st + 6, 138 - st - 6, 242 - st - 6, fill=SHEET)
    # Razor-sharp architectural upward-right diagonal arrow in Cobalt (bold uniform stem!)
    arrow_poly = [
        (38, 214),
        (38, 194),
        (76, 156),
        (52, 156),
        (52, 138),
        (114, 138),
        (114, 200),
        (96, 200),
        (96, 176),
        (58, 214),
    ]
    c.poly(arrow_poly, fill=COBALT)


def draw_game(c: IndeksCanvas) -> None:
    # Top shoulder bumper bar in Cobalt
    c.rect(38, 42, 218, 66, fill=COBALT, outline=INK, stroke=7.5)
    # Main rectilinear architectural gamepad slab
    c.rect(18, 60, 238, 194, fill=PAPER, outline=INK, stroke=8.0)
    # Bottom grip extensions (sharp 0px blocks)
    c.rect(18, 180, 84, 216, fill=PAPER_DARK, outline=INK, stroke=8.0)
    c.rect(172, 180, 238, 216, fill=PAPER_DARK, outline=INK, stroke=8.0)
    # Re-fill main body over grip seam
    st = c.stroke_u(8.0, 1.0)
    c.rect(18 + st, 60 + st, 238 - st, 194 - st, fill=PAPER)

    # Left sharp geometric D-pad (Ink)
    c.rect(62, 86, 88, 168, fill=INK)
    c.rect(34, 114, 116, 140, fill=INK)
    if c.detail:
        c.rect(68, 120, 82, 134, fill=RULE)

    # Right 4 sharp geometric diamond action buttons (Indeks palette)
    def diamond(cx: float, cy: float, r: float, fill: str) -> None:
        c.poly([(cx, cy - r), (cx + r, cy), (cx, cy + r), (cx - r, cy)], fill=fill)

    dr = 17.0
    diamond(182, 98, dr, COBALT)
    diamond(210, 126, dr, CRIMSON)
    diamond(182, 154, dr, FOREST)
    diamond(154, 126, dr, INK)


# ---------------------------------------------------------------------------
# ZSA OS 9.3.0 System & 30 New File-Type Architectural Indeks Icons
# ---------------------------------------------------------------------------

def draw_computer(c: IndeksCanvas) -> None:
    st = c.stroke_u(8.0, 1.0)
    # Stand neck & architectural base plate (drawn behind monitor chassis)
    c.rect(104, 170, 152, 214, fill=PAPER_DARK, outline=INK, stroke=8.0)
    c.rect(60, 208, 196, 234, fill=INK)
    if c.detail:
        c.rect(68, 215, 188, 223, fill=PAPER)

    # Outer monitor architectural bezel
    c.rect(18, 22, 238, 180, fill=PAPER, outline=INK, stroke=8.0)
    # Sharp Cobalt screen frame
    c.rect(34, 38, 222, 150, fill=COBALT, outline=INK, stroke=7.0)
    # Inner screen viewport
    c.rect(48, 52, 208, 136, fill=TINT)
    # Crisp architectural desktop UI layout inside viewport
    c.rect(48, 52, 208, 70, fill=COBALT)
    if c.detail:
        c.rect(60, 82, 124, 124, fill=SHEET, outline=INK, stroke=5.0)
        c.rect(60, 82, 124, 96, fill=INK)
        c.rect(136, 82, 196, 124, fill=PAPER, outline=INK, stroke=5.0)
        c.rect(146, 94, 186, 102, fill=COBALT)
        c.rect(146, 108, 176, 114, fill=MUTED)
        # Monitor chin indicator bar + power LED
        c.rect(108, 160, 148, 168, fill=INK)
        c.rect(206, 160, 218, 168, fill=FOREST)
    else:
        c.rect(62, 82, 194, 122, fill=SHEET)


def draw_txt(c: IndeksCanvas) -> None:
    draw_folded_sheet(c)
    # Bold TXT Cobalt micro-bar at top-left
    c.rect(52, 34, 156, 74, fill=COBALT, outline=INK, stroke=6.0)
    if c.detail:
        draw_word(c, "TXT", 64, 42, 22, 24, 8, SHEET)
    else:
        c.rect(64, 48, 144, 60, fill=SHEET)
    # Clean Ink ruled lines
    c.rect(58, 96, 198, 108, fill=INK)
    c.rect(58, 124, 198, 136, fill=MUTED)
    c.rect(58, 152, 184, 164, fill=INK)
    c.rect(58, 180, 198, 192, fill=MUTED)
    if c.detail:
        c.rect(58, 206, 142, 216, fill=RULE)


def draw_rtf(c: IndeksCanvas) -> None:
    draw_folded_sheet(c, accent_top=COBALT, accent_h=46.0)
    # Styled bold architectural serif 'A' on left
    draw_glyph(c, "A", 56, 82, 74, 82, INK)
    # Crisp architectural horizontal serifs on feet & apex
    c.rect(50, 154, 84, 164, fill=INK)
    c.rect(102, 154, 136, 164, fill=INK)
    c.rect(78, 80, 108, 90, fill=COBALT)
    # Formatted text lines beside & below
    c.rect(144, 86, 200, 98, fill=COBALT)
    c.rect(144, 112, 200, 122, fill=MUTED)
    c.rect(144, 136, 190, 146, fill=MUTED)
    c.rect(56, 182, 200, 194, fill=INK)
    if c.detail:
        c.rect(56, 206, 162, 216, fill=RULE)


def draw_csv(c: IndeksCanvas) -> None:
    draw_folded_sheet(c)
    # Top Forest index badge
    c.rect(54, 34, 136, 56, fill=FOREST)
    # Crisp 3x3 spreadsheet table with bold Forest header band
    gx0, gy0, gx1, gy1 = 52, 76, 204, 218
    c.rect(gx0, gy0, gx1, gy1, fill=SHEET, outline=INK, stroke=7.0)
    c.rect(gx0, gy0, gx1, gy0 + 38, fill=FOREST, outline=INK, stroke=7.0)
    # Alternating tinted middle data row
    c.rect(gx0 + 5, gy0 + 74, gx1 - 5, gy0 + 108, fill=FOREST_TINT)
    # Vertical column dividers (3 columns)
    for vx in (gx0 + 50, gx0 + 102):
        c.line(vx, gy0, vx, gy1, fill=INK, stroke=5.5)
    # Horizontal row dividers (3 data rows)
    for hy in (gy0 + 74, gy0 + 108):
        c.line(gx0, hy, gx1, hy, fill=INK, stroke=5.5)
    # Header bar ticks in Sheet
    if c.detail:
        for bx in (gx0 + 12, gx0 + 62, gx0 + 114):
            c.rect(bx, gy0 + 14, bx + 26, gy0 + 24, fill=SHEET)


def draw_json(c: IndeksCanvas) -> None:
    # Dark Ink architectural folded sheet
    draw_folded_sheet(c, body_fill=INK, fold_fill=INK_SOFT)
    # Subtle outer RULE hairline for dark-theme contrast
    if c.detail:
        st = c.stroke_u(8.0, 1.0)
        c.rect(36 + st, 16 + st, 164, 32, fill=COBALT)

    # Bold geometric stepped Cobalt '{ }' braces
    # Left brace '{'
    c.rect(74, 84, 108, 100, fill=COBALT)
    c.rect(74, 84, 92, 138, fill=COBALT)
    c.rect(54, 134, 92, 156, fill=COBALT)
    c.rect(74, 152, 92, 206, fill=COBALT)
    c.rect(74, 190, 108, 206, fill=COBALT)

    # Right brace '}'
    c.rect(148, 84, 182, 100, fill=COBALT)
    c.rect(164, 84, 182, 138, fill=COBALT)
    c.rect(164, 134, 202, 156, fill=COBALT)
    c.rect(164, 152, 182, 206, fill=COBALT)
    c.rect(148, 190, 182, 206, fill=COBALT)

    # Crisp center key-value colon dots in Sheet
    c.rect(118, 118, 138, 138, fill=SHEET)
    c.rect(118, 154, 138, 174, fill=TINT)


def draw_xml(c: IndeksCanvas) -> None:
    draw_folded_sheet(c, accent_top=AMBER, accent_h=48.0)
    # Tinted plate behind markup glyph
    if c.detail:
        c.rect(48, 88, 208, 204, fill=AMBER_TINT)
    # Sharp Amber '<' angle bracket
    c.poly([(52, 146), (96, 102), (96, 122), (72, 146), (96, 170), (96, 190)], fill=AMBER)
    # Sharp Ink '/' slash
    c.poly([(136, 98), (152, 98), (120, 194), (104, 194)], fill=INK)
    # Sharp Amber '>' angle bracket
    c.poly([(204, 146), (160, 102), (160, 122), (184, 146), (160, 170), (160, 190)], fill=AMBER)


def draw_yaml(c: IndeksCanvas) -> None:
    draw_folded_sheet(c)
    # Vertical indentation hierarchy guides
    if c.detail:
        c.rect(62, 74, 68, 210, fill=RULE)
        c.rect(86, 116, 92, 182, fill=RULE)

    # Indented key-value ':' hierarchy bars in Cobalt & Ink
    rows = [
        (56, 78, 44, COBALT, 134, 198),
        (78, 114, 42, INK, 152, 198),
        (100, 150, 38, COBALT, 168, 198),
        (78, 186, 46, INK, 156, 198),
    ]
    for kx, y, kw, kcol, vx0, vx1 in rows:
        c.rect(kx, y, kx + kw, y + 18, fill=kcol)
        # Crisp ':' colon squares
        cx = kx + kw + 8
        c.rect(cx, y + 1, cx + 8, y + 7, fill=INK)
        c.rect(cx, y + 11, cx + 8, y + 17, fill=INK)
        # Value bar
        c.rect(vx0, y + 2, vx1, y + 16, fill=MUTED)


def draw_html(c: IndeksCanvas) -> None:
    draw_folded_sheet(c, accent_top=COBALT, accent_h=52.0)
    if c.detail:
        c.rect(54, 34, 70, 48, fill=SHEET)
        c.rect(78, 34, 94, 48, fill=TINT)
        c.rect(102, 34, 148, 48, fill=SHEET)

    # Framed web markup viewport
    c.rect(50, 88, 206, 208, fill=TINT, outline=INK, stroke=6.5)
    # Bold '</>' web markup glyph
    c.poly([(62, 148), (100, 110), (100, 128), (80, 148), (100, 168), (100, 186)], fill=INK)
    c.poly([(136, 106), (150, 106), (122, 190), (108, 190)], fill=COBALT)
    c.poly([(194, 148), (156, 110), (156, 128), (176, 148), (156, 168), (156, 186)], fill=INK)


def draw_css(c: IndeksCanvas) -> None:
    draw_folded_sheet(c, accent_top=COBALT, accent_h=46.0)
    # Bold Cobalt '#' architectural selector glyph
    c.rect(86, 78, 102, 154, fill=COBALT)
    c.rect(134, 78, 150, 154, fill=COBALT)
    c.rect(64, 96, 174, 112, fill=COBALT)
    c.rect(64, 124, 174, 140, fill=COBALT)

    # Layered style rules swatches + declaration bars below
    swatches = [(170, COBALT, 196), (194, AMBER, 178), (212, FOREST, 160)]
    for sy, scol, ex in swatches:
        if sy > 200 and not c.detail:
            continue
        h = 14 if sy < 205 else 10
        c.rect(58, sy, 82, sy + h, fill=scol)
        c.rect(92, sy + 2, ex, sy + h - 2, fill=INK if sy == 170 else MUTED)


def draw_markdown(c: IndeksCanvas) -> None:
    draw_folded_sheet(c)
    # Bold architectural framed badge with geometric 'M↓'
    c.rect(48, 86, 208, 198, fill=TINT, outline=INK, stroke=7.5)
    # Geometric 'M' in Ink
    draw_glyph(c, "M", 64, 106, 68, 72, INK)
    # Bold Cobalt downward arrow '↓'
    c.rect(160, 106, 178, 152, fill=COBALT)
    c.poly([(144, 146), (194, 146), (169, 180)], fill=COBALT)
    # Crisp bottom rule
    if c.detail:
        c.rect(58, 212, 198, 220, fill=RULE)


def draw_ini(c: IndeksCanvas) -> None:
    draw_folded_sheet(c)
    # Bold '[ ]' section header brackets in Cobalt
    # Left '['
    c.rect(56, 78, 80, 92, fill=COBALT)
    c.rect(56, 78, 70, 128, fill=COBALT)
    c.rect(56, 114, 80, 128, fill=COBALT)
    # Section name bar inside brackets
    c.rect(88, 96, 168, 112, fill=INK)
    # Right ']'
    c.rect(176, 78, 200, 92, fill=COBALT)
    c.rect(186, 78, 200, 128, fill=COBALT)
    c.rect(176, 114, 200, 128, fill=COBALT)

    # Key = value lines below
    for ry in (148, 176, 204):
        if ry == 204 and not c.detail:
            continue
        c.rect(58, ry, 106, ry + 14, fill=INK)
        c.rect(116, ry + 2, 134, ry + 6, fill=COBALT)
        c.rect(116, ry + 9, 134, ry + 13, fill=COBALT)
        c.rect(144, ry + 2, 196, ry + 12, fill=MUTED)


def draw_config(c: IndeksCanvas) -> None:
    draw_folded_sheet(c)
    # 3 precision geometric slider bars with staggered Cobalt/Ink thumbs
    sliders = [
        (94, 82, COBALT),
        (144, 148, INK),
        (194, 106, COBALT),
    ]
    for sy, tx, tcol in sliders:
        # Track rail
        c.rect(56, sy - 6, 200, sy + 6, fill=RULE)
        # Active left fill
        c.rect(56, sy - 6, tx, sy + 6, fill=INK)
        # Sharp rectangular slider thumb
        c.rect(tx - 16, sy - 18, tx + 16, sy + 18, fill=tcol, outline=INK, stroke=6.0)
        if c.detail:
            c.rect(tx - 4, sy - 8, tx + 4, sy + 8, fill=SHEET)


def draw_log(c: IndeksCanvas) -> None:
    st = c.stroke_u(8.0, 1.0)
    draw_folded_sheet(c)
    # Left timestamp gutter column
    c.rect(36 + st, 16 + st, 90, 240 - st, fill=PAPER_DARK)
    c.rect(86, 16 + st, 94, 240 - st, fill=INK)

    # Alternating log rows: timestamp tick + severity square + message bar
    entries = [
        (54, FOREST, 148),
        (88, COBALT, 198),
        (122, AMBER, 186),
        (156, CRIMSON, 198),
        (190, MUTED, 174),
    ]
    for ey, sev, ex in entries:
        c.rect(52, ey + 2, 78, ey + 14, fill=MUTED)
        c.rect(104, ey, 120, ey + 16, fill=sev)
        c.rect(130, ey + 2, ex, ey + 14, fill=INK if sev in (COBALT, CRIMSON) else MUTED)


def draw_dat(c: IndeksCanvas) -> None:
    draw_folded_sheet(c)
    # Structured 2x2 (4-block) architectural data matrix in Ink & Cobalt
    blocks = [
        (56, 80, 122, 144, COBALT, SHEET),
        (134, 80, 200, 144, INK, TINT),
        (56, 154, 122, 218, INK, TINT),
        (134, 154, 200, 218, COBALT, SHEET),
    ]
    for bx0, by0, bx1, by1, fill, inner in blocks:
        c.rect(bx0, by0, bx1, by1, fill=fill, outline=INK, stroke=6.0)
        if c.detail:
            c.rect(bx0 + 14, by0 + 14, bx0 + 34, by0 + 30, fill=inner)
            c.rect(bx0 + 14, by0 + 40, bx1 - 14, by0 + 48, fill=inner)


def draw_bin(c: IndeksCanvas) -> None:
    # Dark Ink binary card with subtle RULE outer border & Cobalt top rail
    c.rect(28, 18, 228, 238, fill=INK, outline=RULE, stroke=5.0)
    c.rect(32, 22, 224, 52, fill=COBALT)
    if c.detail:
        c.rect(48, 32, 108, 42, fill=SHEET)

    # Crisp 01 / 10 geometric bit grid
    draw_glyph(c, "0", 54, 72, 56, 64, SHEET)
    draw_glyph(c, "1", 142, 72, 56, 64, TINT)
    draw_glyph(c, "1", 54, 154, 56, 64, TINT)
    draw_glyph(c, "0", 142, 154, 56, 64, COBALT)


def draw_tmp(c: IndeksCanvas) -> None:
    # Dashed/perforated architectural sheet outline
    x0, y0, x1, y1 = 36.0, 18.0, 220.0, 238.0
    c.rect(x0 + 6, y0 + 6, x1 - 6, y1 - 6, fill=PAPER)
    # Bold dashed architectural border segments (top, bottom, left, right)
    dash = 24.0
    gap = 16.0
    t = max(8.0, c.stroke_u(9.0, 1.1))
    x = x0
    while x < x1 - 4:
        ex = min(x + dash, x1)
        c.rect(x, y0, ex, y0 + t, fill=INK)
        c.rect(x, y1 - t, ex, y1, fill=INK)
        x += dash + gap
    y = y0
    while y < y1 - 4:
        ey = min(y + dash, y1)
        c.rect(x0, y, x0 + t, ey, fill=INK)
        c.rect(x1 - t, y, x1, ey, fill=INK)
        y += dash + gap

    # Geometric architectural hourglass in center
    c.rect(74, 56, 182, 72, fill=COBALT, outline=INK, stroke=5.0)
    c.rect(74, 184, 182, 200, fill=COBALT, outline=INK, stroke=5.0)
    # Upper & lower glass triangles
    c.poly([(82, 72), (174, 72), (128, 128)], fill=INK)
    c.poly([(96, 80), (160, 80), (128, 118)], fill=SHEET)
    # Upper Amber sand
    c.poly([(106, 94), (150, 94), (128, 118)], fill=AMBER)

    c.poly([(82, 184), (174, 184), (128, 128)], fill=INK)
    c.poly([(96, 176), (160, 176), (128, 138)], fill=SHEET)
    # Lower Amber sand pile
    c.poly([(100, 176), (156, 176), (128, 152)], fill=AMBER)


def draw_backup(c: IndeksCanvas) -> None:
    draw_folded_sheet(c)
    # Crisp angular counter-clockwise restore loop in Forest/Cobalt
    # Outer square ring with open top-left quadrant for arrowhead
    c.rect(128, 86, 188, 106, fill=FOREST)  # top-right bar
    c.rect(168, 86, 188, 198, fill=FOREST)  # right vertical bar
    c.rect(68, 178, 188, 198, fill=COBALT)  # bottom bar
    c.rect(68, 138, 88, 198, fill=COBALT)   # lower-left vertical bar

    # Bold counter-clockwise arrow head pointing left/down-left at top-center
    c.poly([(136, 68), (136, 124), (92, 96)], fill=FOREST)
    # Center architectural checkpoint square
    c.rect(114, 130, 142, 158, fill=INK)
    if c.detail:
        c.rect(122, 138, 134, 150, fill=SHEET)


def draw_unknown(c: IndeksCanvas) -> None:
    draw_folded_sheet(c, body_fill=PAPER, fold_fill=PAPER_DARK)
    # Bold architectural geometric '?' mark
    c.rect(86, 76, 170, 96, fill=INK)    # top horizontal
    c.rect(86, 76, 106, 110, fill=INK)   # left hook tip
    c.rect(150, 76, 170, 140, fill=INK)  # right stem
    c.rect(116, 122, 170, 142, fill=INK)  # mid horizontal return
    c.rect(116, 122, 138, 168, fill=INK)  # center drop stem
    # Square Cobalt dot at bottom
    c.rect(116, 184, 140, 208, fill=COBALT)


def draw_corrupted(c: IndeksCanvas) -> None:
    st = c.stroke_u(8.0, 1.0)
    # Top fractured half (shifted slightly left)
    top_outer = [
        (30, 16),
        (164, 16),
        (212, 64),
        (212, 114),
        (166, 130),
        (126, 104),
        (84, 132),
        (30, 112),
    ]
    c.poly(top_outer, fill=INK)
    top_inner = [
        (30 + st, 16 + st),
        (160, 16 + st),
        (212 - st, 68),
        (212 - st, 108),
        (166, 122),
        (126, 96),
        (84, 124),
        (30 + st, 106),
    ]
    c.poly(top_inner, fill=SHEET)
    # Top-right fold triangle
    c.poly([(164, 16), (212, 64), (164, 64)], fill=INK)
    c.poly([(164 + st, 16 + st * 2.1), (212 - st * 2.1, 64 - st), (164 + st, 64 - st)], fill=PAPER_DARK)

    # Crimson jagged fracture band across the break
    zig = [
        (30, 120),
        (84, 140),
        (126, 112),
        (166, 138),
        (224, 118),
        (224, 136),
        (166, 156),
        (126, 130),
        (84, 158),
        (30, 138),
    ]
    c.poly(zig, fill=CRIMSON)

    # Bottom fractured half (shifted slightly right)
    bot_outer = [
        (44, 146),
        (84, 164),
        (126, 138),
        (166, 164),
        (226, 144),
        (226, 240),
        (44, 240),
    ]
    c.poly(bot_outer, fill=INK)
    bot_inner = [
        (44 + st, 154),
        (84, 172),
        (126, 146),
        (166, 172),
        (226 - st, 152),
        (226 - st, 240 - st),
        (44 + st, 240 - st),
    ]
    c.poly(bot_inner, fill=CRIMSON_TINT)

    # Bold Crimson '!' exclamation mark overlaid cleanly
    c.rect(112, 44, 138, 96, fill=CRIMSON)
    c.rect(122, 184, 148, 214, fill=CRIMSON)


def draw_locked_file(c: IndeksCanvas) -> None:
    draw_folded_sheet(c)
    # Top subtle ruled lines
    if c.detail:
        c.rect(56, 44, 132, 54, fill=RULE)
    # Sharp rectangular architectural padlock shackle (Ink)
    c.rect(92, 78, 164, 134, fill=INK)
    c.rect(108, 94, 148, 134, fill=SHEET)
    # Solid Amber rectangular padlock body with Ink outline
    c.rect(68, 126, 188, 218, fill=AMBER, outline=INK, stroke=8.0)
    # Crisp architectural keyhole
    c.rect(116, 150, 140, 172, fill=INK)
    c.rect(121, 168, 135, 196, fill=INK)
    if c.detail:
        c.rect(122, 156, 134, 166, fill=SHEET)


def draw_encrypted(c: IndeksCanvas) -> None:
    # Dark Ink folded sheet
    draw_folded_sheet(c, body_fill=INK, fold_fill=INK_SOFT)
    # Bold Cobalt architectural pentagon shield
    shield_outer = [
        (72, 76),
        (184, 76),
        (184, 156),
        (128, 212),
        (72, 156),
    ]
    c.poly(shield_outer, fill=COBALT)
    if c.detail:
        shield_trim = [
            (84, 88),
            (172, 88),
            (172, 150),
            (128, 194),
            (84, 150),
        ]
        c.poly(shield_trim, fill=TINT)
        shield_core = [
            (92, 96),
            (164, 96),
            (164, 146),
            (128, 182),
            (92, 146),
        ]
        c.poly(shield_core, fill=COBALT)
    # Crisp keyhole + cipher bars inside shield
    c.rect(116, 108, 140, 130, fill=SHEET)
    c.rect(121, 128, 135, 158, fill=SHEET)
    if c.detail:
        c.rect(56, 40, 124, 50, fill=COBALT)


def draw_certificate(c: IndeksCanvas) -> None:
    draw_folded_sheet(c)
    # Formal certificate header rules
    c.rect(58, 44, 144, 56, fill=INK)
    c.rect(58, 68, 196, 78, fill=RULE)

    # Twin Cobalt notched ribbon tails behind seal
    c.poly([(96, 152), (124, 152), (124, 224), (110, 208), (96, 224)], fill=COBALT)
    c.poly([(132, 152), (160, 152), (160, 224), (146, 208), (132, 224)], fill=COBALT)

    # Geometric octagonal Amber (gold) seal medallion
    cx, cy, r = 128.0, 134.0, 48.0
    oct_outer = [
        (cx + r * math.cos(math.radians(22.5 + 45 * i)), cy + r * math.sin(math.radians(22.5 + 45 * i)))
        for i in range(8)
    ]
    c.poly(oct_outer, fill=INK)
    r2 = r - c.stroke_u(8.0, 1.0)
    oct_inner = [
        (cx + r2 * math.cos(math.radians(22.5 + 45 * i)), cy + r2 * math.sin(math.radians(22.5 + 45 * i)))
        for i in range(8)
    ]
    c.poly(oct_inner, fill=AMBER)

    # Crisp geometric checkmark inside seal
    c.poly(
        [
            (102, 134),
            (112, 124),
            (124, 138),
            (148, 112),
            (158, 122),
            (124, 158),
        ],
        fill=SHEET,
    )


def draw_font(c: IndeksCanvas) -> None:
    draw_folded_sheet(c)
    # Architectural typographic baseline & cap-height guide rules
    if c.detail:
        c.rect(48, 86, 208, 92, fill=RULE)
        c.rect(48, 188, 208, 194, fill=COBALT)
    # Bold uppercase geometric 'A' in Ink
    draw_glyph(c, "A", 54, 88, 76, 100, INK)
    # Geometric architectural lowercase 'a' in Cobalt
    ax, ay, aw, ah = 140.0, 118.0, 58.0, 70.0
    c.rect(ax + 6, ay, ax + aw, ay + 14, fill=COBALT)          # top bar
    c.rect(ax + aw - 16, ay, ax + aw, ay + ah, fill=COBALT)     # right stem
    c.rect(ax, ay + 28, ax + aw, ay + 42, fill=COBALT)          # bowl top
    c.rect(ax, ay + 28, ax + 16, ay + ah, fill=COBALT)          # bowl left
    c.rect(ax, ay + ah - 14, ax + aw, ay + ah, fill=COBALT)     # bowl bottom


def draw_torrent(c: IndeksCanvas) -> None:
    draw_folded_sheet(c)
    # Peer-swarm bus lines converging downward
    c.line(78, 92, 128, 140, fill=INK, stroke=7.0)
    c.line(178, 92, 128, 140, fill=INK, stroke=7.0)
    c.line(128, 74, 128, 140, fill=INK, stroke=7.0)

    # 3 Peer-swarm geometric nodes (Amber, Forest, Cobalt)
    c.rect(62, 76, 94, 108, fill=AMBER, outline=INK, stroke=6.0)
    c.rect(112, 56, 144, 88, fill=FOREST, outline=INK, stroke=6.0)
    c.rect(162, 76, 194, 108, fill=COBALT, outline=INK, stroke=6.0)

    # Bold Forest downward download arrow at bottom
    c.rect(114, 132, 142, 174, fill=FOREST)
    c.poly([(86, 168), (170, 168), (128, 214)], fill=FOREST)


def draw_database(c: IndeksCanvas) -> None:
    # 3-tier stacked architectural octagonal/chamfered disc plates (0px Indeks)
    def tier(y0: float, y1: float, fill: str, led: str) -> None:
        ch = 16.0
        outer = [
            (28 + ch, y0),
            (228 - ch, y0),
            (228, y0 + ch),
            (228, y1 - ch),
            (228 - ch, y1),
            (28 + ch, y1),
            (28, y1 - ch),
            (28, y0 + ch),
        ]
        st = c.stroke_u(8.0, 1.0)
        c.poly(outer, fill=INK)
        inner = [
            (28 + ch + st * 0.5, y0 + st),
            (228 - ch - st * 0.5, y0 + st),
            (228 - st, y0 + ch + st * 0.5),
            (228 - st, y1 - ch - st * 0.5),
            (228 - ch - st * 0.5, y1 - st),
            (28 + ch + st * 0.5, y1 - st),
            (28 + st, y1 - ch - st * 0.5),
            (28 + st, y0 + ch + st * 0.5),
        ]
        c.poly(inner, fill=fill)
        # Status indicator + horizontal technical track
        mid = (y0 + y1) / 2.0
        c.rect(56, mid - 8, 76, mid + 8, fill=led)
        if c.detail:
            c.rect(92, mid - 5, 196, mid + 5, fill=SHEET if fill == COBALT else MUTED)

    tier(24, 84, COBALT, SHEET)
    tier(98, 158, PAPER, COBALT)
    tier(172, 232, SHEET, FOREST)


def draw_registry(c: IndeksCanvas) -> None:
    # Interlocking geometric cube blocks in Cobalt, Ink & Paper (Windows REG motif)
    # Main locked bottom-left 2x2 cube cluster
    c.rect(24, 158, 92, 226, fill=INK, outline=INK, stroke=7.0)
    c.rect(36, 170, 80, 214, fill=PAPER)
    c.rect(92, 158, 160, 226, fill=COBALT, outline=INK, stroke=7.0)
    c.rect(24, 90, 92, 158, fill=COBALT, outline=INK, stroke=7.0)
    c.rect(92, 90, 160, 158, fill=SHEET, outline=INK, stroke=7.0)
    if c.detail:
        c.rect(108, 106, 144, 142, fill=INK)

    # Detached / floating top-right registry key cubes
    c.rect(112, 24, 174, 86, fill=TINT, outline=INK, stroke=7.0)
    c.rect(174, 84, 236, 146, fill=PAPER, outline=INK, stroke=7.0)
    c.rect(178, 20, 236, 78, fill=COBALT, outline=INK, stroke=7.0)
    if c.detail:
        c.rect(194, 36, 220, 62, fill=SHEET)


def draw_installer(c: IndeksCanvas) -> None:
    # Architectural package box at bottom
    c.rect(32, 102, 224, 234, fill=PAPER, outline=INK, stroke=8.0)
    # Amber top packaging lid band
    c.rect(24, 88, 232, 124, fill=AMBER, outline=INK, stroke=8.0)
    # Center seam & shipping label plate
    if c.detail:
        c.rect(122, 124, 134, 234, fill=RULE)
        c.rect(52, 178, 108, 214, fill=SHEET, outline=INK, stroke=5.5)
        c.rect(62, 192, 98, 200, fill=MUTED)

    # Bold Cobalt downward install arrow descending into package
    c.rect(108, 20, 148, 104, fill=COBALT, outline=INK, stroke=7.0)
    c.poly([(76, 94), (180, 94), (128, 160)], fill=INK)
    c.poly([(92, 102), (164, 102), (128, 146)], fill=COBALT)


def draw_iso(c: IndeksCanvas) -> None:
    # Square architectural jewel case
    c.rect(20, 20, 236, 236, fill=PAPER, outline=INK, stroke=8.0)
    # Left Ink jewel-case spine
    c.rect(20, 20, 56, 236, fill=INK)
    if c.detail:
        c.rect(32, 42, 44, 96, fill=COBALT)
        c.rect(32, 112, 44, 214, fill=PAPER_DARK)

    # Sharp 16-gon optical disc inside jewel case
    cx, cy = 144.0, 128.0
    r = 76.0
    n = 16
    disc_outer = [
        (cx + r * math.cos(math.radians(11.25 + 360 * i / n)), cy + r * math.sin(math.radians(11.25 + 360 * i / n)))
        for i in range(n)
    ]
    c.poly(disc_outer, fill=INK)
    st = c.stroke_u(7.5, 1.0)
    r2 = r - st
    disc_inner = [
        (cx + r2 * math.cos(math.radians(11.25 + 360 * i / n)), cy + r2 * math.sin(math.radians(11.25 + 360 * i / n)))
        for i in range(n)
    ]
    c.poly(disc_inner, fill=TINT)

    # Crisp angular Cobalt data-sector reflection wedges
    c.poly([(cx, cy), (cx + 18, cy - r2 + 4), (cx + r2 - 8, cy - 28)], fill=COBALT)
    c.poly([(cx, cy), (cx - 18, cy + r2 - 4), (cx - r2 + 8, cy + 28)], fill=COBALT)

    # Geometric octagonal spindle hub + square center cutout
    rh = 24.0
    hub = [
        (cx + rh * math.cos(math.radians(22.5 + 45 * i)), cy + rh * math.sin(math.radians(22.5 + 45 * i)))
        for i in range(8)
    ]
    c.poly(hub, fill=INK)
    c.rect(cx - 11, cy - 11, cx + 11, cy + 11, fill=SHEET)


def draw_virtual_disk(c: IndeksCanvas) -> None:
    # Rear virtual drive shadow/layer offset up-left (Cobalt stack layer)
    c.rect(18, 26, 210, 144, fill=COBALT, outline=INK, stroke=8.0)
    if c.detail:
        c.rect(34, 42, 194, 56, fill=TINT)

    # Front architectural drive chassis offset down-right
    c.rect(42, 68, 238, 224, fill=PAPER, outline=INK, stroke=8.0)
    # Recessed top platter plate
    c.rect(62, 86, 218, 138, fill=SHEET, outline=RULE, stroke=5.5)
    if c.detail:
        c.rect(76, 100, 148, 112, fill=COBALT)
        c.rect(76, 120, 202, 128, fill=RULE)

    # Dark hardware front bezel with Cobalt stack indicator bars
    c.rect(42, 150, 238, 224, fill=INK, outline=INK, stroke=8.0)
    c.rect(60, 170, 114, 184, fill=COBALT)
    c.rect(60, 192, 152, 206, fill=TINT)
    c.rect(194, 172, 220, 204, fill=FOREST)


def draw_icon_file(c: IndeksCanvas) -> None:
    # Square architectural frame with checkered transparency grid
    x0, y0, x1, y1 = 22.0, 22.0, 234.0, 234.0
    c.rect(x0, y0, x1, y1, fill=SHEET, outline=INK, stroke=8.0)
    st = c.stroke_u(8.0, 1.0)
    gx0, gy0 = x0 + st, y0 + st
    cell = (x1 - x0 - 2 * st) / 4.0
    for row in range(4):
        for col in range(4):
            if (row + col) % 2 == 1:
                c.rect(
                    gx0 + col * cell,
                    gy0 + row * cell,
                    gx0 + (col + 1) * cell,
                    gy0 + (row + 1) * cell,
                    fill=PAPER_DARK,
                )

    # Bold framed geometric 4-point star / prism in Cobalt & Amber
    cx, cy = 128.0, 128.0
    star_outer = [
        (cx, 44),
        (cx + 26, cy - 26),
        (212, cy),
        (cx + 26, cy + 26),
        (cx, 212),
        (cx - 26, cy + 26),
        (44, cy),
        (cx - 26, cy - 26),
    ]
    c.poly(star_outer, fill=INK)
    star_inner = [
        (cx, 60),
        (cx + 20, cy - 20),
        (196, cy),
        (cx + 20, cy + 20),
        (cx, 196),
        (cx - 20, cy + 20),
        (60, cy),
        (cx - 20, cy - 20),
    ]
    c.poly(star_inner, fill=COBALT)
    # Amber prism core diamond
    c.poly([(cx, cy - 22), (cx + 22, cy), (cx, cy + 22), (cx - 22, cy)], fill=AMBER)


def draw_cursor(c: IndeksCanvas) -> None:
    # Blueprint grid architectural card
    c.rect(20, 20, 236, 236, fill=TINT, outline=INK, stroke=8.0)
    if c.detail:
        for pos in (74, 128, 182):
            c.line(pos, 26, pos, 230, fill=RULE, stroke=4.0)
            c.line(26, pos, 230, pos, fill=RULE, stroke=4.0)
        # Cobalt origin reticle at top-left
        c.rect(36, 36, 56, 44, fill=COBALT)
        c.rect(36, 36, 44, 56, fill=COBALT)

    # Razor-sharp geometric pointer arrow cursor (thick Ink border + Sheet fill + Cobalt tail)
    outer = [
        (64, 44),
        (206, 134),
        (144, 148),
        (182, 206),
        (150, 222),
        (114, 162),
        (64, 204),
    ]
    c.poly(outer, fill=INK)
    inner = [
        (76, 66),
        (180, 132),
        (128, 144),
        (166, 202),
        (154, 208),
        (116, 148),
        (76, 182),
    ]
    c.poly(inner, fill=SHEET)
    # Cobalt tail accent
    c.poly([(136, 152), (166, 202), (154, 208), (124, 158)], fill=COBALT)


# ---------------------------------------------------------------------------
# Icon Registry & Multi-Resolution ICO Export
# ---------------------------------------------------------------------------

ICON_DRAWERS: dict[str, Callable[[IndeksCanvas], None]] = {
    "folder_empty": draw_folder_empty,
    "folder_full": draw_folder_full,
    "recycle_empty": draw_recycle_empty,
    "recycle_full": draw_recycle_full,
    "dll": draw_dll,
    "exe": draw_exe,
    "drive": draw_drive,
    "user_folder": draw_user_folder,
    "network": draw_network,
    "settings": draw_settings,
    "computer": draw_computer,
    "file": draw_file,
    "document": draw_document,
    "pdf": draw_pdf,
    "word": draw_word_doc,
    "excel": draw_excel,
    "presentation": draw_presentation,
    "archive": draw_archive,
    "image": draw_image,
    "music": draw_music,
    "video": draw_video,
    "coding": draw_coding,
    "browser": draw_browser,
    "terminal": draw_terminal,
    "shortcut": draw_shortcut,
    "game": draw_game,
    # 30 New ZSA OS 9.3.0 File-Type Icons
    "txt": draw_txt,
    "rtf": draw_rtf,
    "csv": draw_csv,
    "json": draw_json,
    "xml": draw_xml,
    "yaml": draw_yaml,
    "html": draw_html,
    "css": draw_css,
    "markdown": draw_markdown,
    "ini": draw_ini,
    "config": draw_config,
    "log": draw_log,
    "dat": draw_dat,
    "bin": draw_bin,
    "tmp": draw_tmp,
    "backup": draw_backup,
    "unknown": draw_unknown,
    "corrupted": draw_corrupted,
    "locked_file": draw_locked_file,
    "encrypted": draw_encrypted,
    "certificate": draw_certificate,
    "font": draw_font,
    "torrent": draw_torrent,
    "database": draw_database,
    "registry": draw_registry,
    "installer": draw_installer,
    "iso": draw_iso,
    "virtual_disk": draw_virtual_disk,
    "icon": draw_icon_file,
    "cursor": draw_cursor,
}

# Compatibility aliases required by existing Windows Shell & Core references
ICON_ALIASES: dict[str, str] = {
    "folder": "folder_empty",
    "folder_open": "folder_full",
}


def render_ico(drawer: Callable[[IndeksCanvas], None], output_path: Path) -> None:
    images: list[Image.Image] = []
    for size in SIZES:
        canvas = IndeksCanvas(size)
        drawer(canvas)
        images.append(canvas.finish())
    images[-1].save(
        output_path,
        format="ICO",
        sizes=[(s, s) for s in SIZES],
        append_images=images[:-1],
    )


def generate_all() -> None:
    ICONS_DIR.mkdir(parents=True, exist_ok=True)
    generated: list[str] = []
    for name, drawer in ICON_DRAWERS.items():
        out = ICONS_DIR / f"{name}.ico"
        render_ico(drawer, out)
        generated.append(out.name)
    for alias, source_name in ICON_ALIASES.items():
        src = ICONS_DIR / f"{source_name}.ico"
        dst = ICONS_DIR / f"{alias}.ico"
        dst.write_bytes(src.read_bytes())
        generated.append(dst.name)
    print(f"[Indeks Icons] Generated {len(generated)} multi-resolution .ico files in {ICONS_DIR}")


if __name__ == "__main__":
    generate_all()
