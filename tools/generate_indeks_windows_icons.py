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
    "X": [],  # drawn as polygons
    "W": [],  # drawn as polygons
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
    # Square architectural audio card
    c.rect(22, 22, 234, 234, fill=PAPER, outline=INK, stroke=8.0)
    # Cobalt top index strip
    c.rect(22, 22, 234, 58, fill=COBALT, outline=INK, stroke=8.0)
    if c.detail:
        c.rect(40, 36, 108, 44, fill=SHEET)

    # 5 crisp architectural equalizer / beamed-note bars
    base_y = 208
    bars = [
        (46, 146, INK),
        (80, 92, COBALT),
        (114, 124, INK),
        (148, 78, COBALT),
        (182, 134, INK),
    ]
    bar_w = 26
    for bx, top_y, color in bars:
        c.rect(bx, top_y, bx + bar_w, base_y, fill=color)
    # Sharp horizontal musical note beam connecting the two Cobalt peak bars
    c.poly([(80, 92), (174, 78), (174, 96), (80, 110)], fill=COBALT)
    # Crisp Ink baseline
    c.rect(40, base_y, 216, base_y + 10, fill=INK)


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
