#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Generator prezentacji wykonawczej PowerPoint (.pptx) dla ZSA OS 9.4.3.
Estetyka: ZSA OS Indeks (Swiss Editorial Minimalism) — 16:9 (13.333" x 7.5").

Uruchomienie:
    python tools/generate_presentation.py

Generuje:
    - zsa-os/docs/ZSA_OS_Prezentacja_9.4.3.pptx
    - ../ZSA_OS_Prezentacja_9.4.3.pptx (dokładna kopia w katalogu głównym)
"""

from __future__ import annotations

import io
import shutil
import sys
from pathlib import Path
from typing import Sequence

from PIL import Image, ImageDraw, ImageFont
from pptx import Presentation
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE
from pptx.enum.text import MSO_ANCHOR, PP_ALIGN
from pptx.util import Inches, Pt

# =============================================================================
# KONFIGURACJA PALETY I TYPOGRAFII (ZSA OS INDEKS — SWISS EDITORIAL)
# =============================================================================

SLIDE_W = 13.333
SLIDE_H = 7.5

# Kolory
C_PAPER = RGBColor(0xF5, 0xF2, 0xE8)         # #F5F2E8 Warm Editorial Paper
C_SHEET = RGBColor(0xFC, 0xFA, 0xF3)         # #FCFAF3 Crisp Sheet
C_SHEET_ALT = RGBColor(0xF8, 0xF5, 0xEC)     # #F8F5EC Subtle alternate table row
C_BORDER = RGBColor(0xC8, 0xC8, 0xBC)        # #C8C8BC Hairline Border
C_RULE_SOFT = RGBColor(0xDD, 0xDA, 0xCE)     # #DDDACE Soft internal divider
C_INK = RGBColor(0x22, 0x24, 0x21)           # #222421 Primary Ink
C_INK_DARK_BOX = RGBColor(0x2F, 0x32, 0x2E)  # #2F322E Elevated box inside dark card
C_MUTED = RGBColor(0x59, 0x5C, 0x55)         # #595C55 Muted Ink
C_COBALT = RGBColor(0x26, 0x48, 0xC7)        # #2648C7 Royal Cobalt
C_COBALT_TINT = RGBColor(0xE6, 0xEA, 0xF7)   # #E6EAF7 Soft Cobalt Tint
C_EMERALD = RGBColor(0x15, 0x80, 0x3D)       # #15803D Security Emerald
C_EMERALD_TINT = RGBColor(0xE6, 0xF5, 0xEE)  # #E6F5EE Soft Emerald Tint
C_CRIMSON = RGBColor(0xB9, 0x1C, 0x1C)       # #B91C1C Security Denied / Alert
C_CRIMSON_TINT = RGBColor(0xFD, 0xEC, 0xEC)  # #FDECEC Soft Crimson Tint
C_WHITE = RGBColor(0xFF, 0xFF, 0xFF)

FONT_SANS = "Segoe UI"
FONT_MONO = "Consolas"

# Marginesy siatki
M_LEFT = 0.65
M_RIGHT = 0.65
CONTENT_W = SLIDE_W - M_LEFT - M_RIGHT  # 12.033"

TOTAL_SLIDES = 15


# =============================================================================
# RENDEROWANIE LOGO ZSA OS (4x SUPERSAMPLING + LANCZOS -> 600x420 PNG)
# =============================================================================

LOGO_POLY_TOP = [(23, 12), (68, 12), (78, 1), (100, 1), (100, 18), (93, 25), (23, 39)]
LOGO_POLY_BOT = [(0, 59), (16, 59), (26, 48), (90, 32), (90, 51), (74, 69), (0, 69)]


def render_zsa_logo_png(
    fill_rgba: tuple[int, int, int, int] = (0x26, 0x48, 0xC7, 255),
    target_size: tuple[int, int] = (600, 420),
    supersample: int = 4,
) -> bytes:
    """Renderuje dwuczęściowe firmowe logo ZSA OS z antyaliasingiem 4x + LANCZOS."""
    w, h = target_size
    hi_w, hi_h = w * supersample, h * supersample
    sx = hi_w / 100.0
    sy = hi_h / 70.0

    img = Image.new("RGBA", (hi_w, hi_h), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    poly1 = [(x * sx, y * sy) for x, y in LOGO_POLY_TOP]
    poly2 = [(x * sx, y * sy) for x, y in LOGO_POLY_BOT]
    draw.polygon(poly1, fill=fill_rgba)
    draw.polygon(poly2, fill=fill_rgba)

    out = img.resize((w, h), Image.Resampling.LANCZOS)
    buf = io.BytesIO()
    out.save(buf, format="PNG", optimize=True)
    return buf.getvalue()


# =============================================================================
# HELPERY KSZTAŁTÓW, TEKSTU I SIATKI
# =============================================================================

def set_slide_bg(slide, color: RGBColor) -> None:
    bg = slide.background
    fill = bg.fill
    fill.solid()
    fill.fore_color.rgb = color


def disable_shadow(shape) -> None:
    shape.shadow.inherit = False


def add_rect(
    slide,
    x: float,
    y: float,
    w: float,
    h: float,
    fill: RGBColor | None = None,
    border: RGBColor | None = None,
    border_pt: float = 1.0,
):
    shape = slide.shapes.add_shape(
        MSO_SHAPE.RECTANGLE, Inches(x), Inches(y), Inches(w), Inches(h)
    )
    disable_shadow(shape)
    if fill is not None:
        shape.fill.solid()
        shape.fill.fore_color.rgb = fill
    else:
        shape.fill.background()

    if border is not None:
        shape.line.color.rgb = border
        shape.line.width = Pt(border_pt)
    else:
        shape.line.fill.background()
    return shape


def add_hline(slide, x: float, y: float, w: float, color: RGBColor = C_BORDER, pt: float = 1.0):
    h_in = max(pt / 72.0, 0.012)
    return add_rect(slide, x, y, w, h_in, fill=color, border=None)


def add_textbox(
    slide,
    x: float,
    y: float,
    w: float,
    h: float,
    text: str = "",
    font_name: str = FONT_SANS,
    font_size: float = 13.0,
    bold: bool = False,
    italic: bool = False,
    color: RGBColor = C_INK,
    align: PP_ALIGN = PP_ALIGN.LEFT,
    valign: MSO_ANCHOR = MSO_ANCHOR.TOP,
    margin_lr: float = 0.04,
    margin_tb: float = 0.02,
    line_spacing: float = 1.18,
):
    tb = slide.shapes.add_textbox(Inches(x), Inches(y), Inches(w), Inches(h))
    disable_shadow(tb)
    tf = tb.text_frame
    tf.word_wrap = True
    tf.vertical_anchor = valign
    tf.margin_left = Inches(margin_lr)
    tf.margin_right = Inches(margin_lr)
    tf.margin_top = Inches(margin_tb)
    tf.margin_bottom = Inches(margin_tb)

    if text:
        p = tf.paragraphs[0]
        p.alignment = align
        p.line_spacing = line_spacing
        run = p.add_run()
        run.text = text
        run.font.name = font_name
        run.font.size = Pt(font_size)
        run.font.bold = bold
        run.font.italic = italic
        run.font.color.rgb = color
    return tb


def add_rich_paragraph(
    tf,
    segments: Sequence[tuple[str, bool, RGBColor | None, str | None]],
    first: bool = False,
    font_size: float = 12.5,
    default_color: RGBColor = C_INK,
    default_font: str = FONT_SANS,
    align: PP_ALIGN = PP_ALIGN.LEFT,
    line_spacing: float = 1.2,
    space_after_pt: float = 6.0,
    space_before_pt: float = 0.0,
):
    """Dodaje akapit z wieloma formatowanymi fragmentami: (tekst, bold, kolor, font)."""
    p = tf.paragraphs[0] if first else tf.add_paragraph()
    p.alignment = align
    p.line_spacing = line_spacing
    p.space_after = Pt(space_after_pt)
    p.space_before = Pt(space_before_pt)
    for txt, is_bold, col, fname in segments:
        r = p.add_run()
        r.text = txt
        r.font.name = fname or default_font
        r.font.size = Pt(font_size)
        r.font.bold = is_bold
        r.font.color.rgb = col or default_color
    return p


def add_bullets(
    slide,
    x: float,
    y: float,
    w: float,
    h: float,
    items: Sequence[tuple[str, str]],
    bullet_char: str = "▪  ",
    bullet_color: RGBColor = C_COBALT,
    lead_color: RGBColor = C_INK,
    body_color: RGBColor = C_MUTED,
    font_size: float = 12.2,
    line_spacing: float = 1.18,
    space_after_pt: float = 7.0,
):
    """Renderuje listę wypunktowaną z pogrubionym wstępem i czystym opisem."""
    tb = slide.shapes.add_textbox(Inches(x), Inches(y), Inches(w), Inches(h))
    disable_shadow(tb)
    tf = tb.text_frame
    tf.word_wrap = True
    tf.margin_left = Inches(0.02)
    tf.margin_right = Inches(0.02)
    tf.margin_top = Inches(0.02)
    tf.margin_bottom = Inches(0.02)

    for idx, (lead, rest) in enumerate(items):
        segs: list[tuple[str, bool, RGBColor | None, str | None]] = [
            (bullet_char, True, bullet_color, FONT_SANS),
        ]
        if lead:
            segs.append((lead, True, lead_color, FONT_SANS))
        if rest:
            segs.append((rest, False, body_color, FONT_SANS))
        add_rich_paragraph(
            tf,
            segs,
            first=(idx == 0),
            font_size=font_size,
            default_color=body_color,
            line_spacing=line_spacing,
            space_after_pt=space_after_pt if idx < len(items) - 1 else 0.0,
        )
    return tb


def add_pill(
    slide,
    x: float,
    y: float,
    w: float,
    h: float,
    text: str,
    fill: RGBColor = C_COBALT_TINT,
    text_color: RGBColor = C_COBALT,
    border: RGBColor | None = None,
    font_size: float = 9.0,
    font_name: str = FONT_MONO,
    bold: bool = True,
    align: PP_ALIGN = PP_ALIGN.CENTER,
):
    rect = add_rect(slide, x, y, w, h, fill=fill, border=border, border_pt=0.75)
    tf = rect.text_frame
    tf.word_wrap = False
    tf.vertical_anchor = MSO_ANCHOR.MIDDLE
    tf.margin_left = Inches(0.06)
    tf.margin_right = Inches(0.06)
    tf.margin_top = Inches(0.01)
    tf.margin_bottom = Inches(0.01)
    p = tf.paragraphs[0]
    p.alignment = align
    r = p.add_run()
    r.text = text
    r.font.name = font_name
    r.font.size = Pt(font_size)
    r.font.bold = bold
    r.font.color.rgb = text_color
    return rect


def add_card(
    slide,
    x: float,
    y: float,
    w: float,
    h: float,
    fill: RGBColor = C_SHEET,
    border: RGBColor = C_BORDER,
    border_pt: float = 1.0,
    top_accent: RGBColor | None = None,
    top_accent_pt: float = 3.5,
    left_accent: RGBColor | None = None,
    left_accent_pt: float = 4.0,
):
    """Karta w estetyce Indeks: prostokąt 0px radius, 1pt obramowanie, opcjonalny pasek akcentu."""
    card = add_rect(slide, x, y, w, h, fill=fill, border=border, border_pt=border_pt)
    if top_accent is not None:
        bar_h = top_accent_pt / 72.0
        add_rect(slide, x, y, w, bar_h, fill=top_accent, border=None)
    if left_accent is not None:
        bar_w = left_accent_pt / 72.0
        add_rect(slide, x, y, bar_w, h, fill=left_accent, border=None)
    return card


def add_logo(slide, logo_bytes: bytes, x: float, y: float, w: float):
    """Wstawia logo ZSA OS z zachowaniem proporcji 100:70."""
    h = w * (70.0 / 100.0)
    pic = slide.shapes.add_picture(
        io.BytesIO(logo_bytes), Inches(x), Inches(y), width=Inches(w), height=Inches(h)
    )
    disable_shadow(pic)
    return pic


def add_arrow_shape(
    slide,
    x: float,
    y: float,
    w: float,
    h: float,
    direction: str = "down",
    fill: RGBColor = C_COBALT,
):
    if direction == "down":
        shape_type = MSO_SHAPE.DOWN_ARROW
    elif direction == "right":
        shape_type = MSO_SHAPE.RIGHT_ARROW
    else:
        shape_type = MSO_SHAPE.UP_DOWN_ARROW
    shp = slide.shapes.add_shape(shape_type, Inches(x), Inches(y), Inches(w), Inches(h))
    disable_shadow(shp)
    shp.fill.solid()
    shp.fill.fore_color.rgb = fill
    shp.line.fill.background()
    return shp


def add_slide_chrome(
    slide,
    slide_num: int,
    kicker: str,
    title: str,
    badge_text: str,
    logo_bytes: bytes,
    badge_fill: RGBColor = C_COBALT_TINT,
    badge_color: RGBColor = C_COBALT,
    left_margin: float = M_LEFT,
    top_strip: bool = True,
) -> None:
    """Spójny nagłówek i stopka dla slajdów merytorycznych."""
    set_slide_bg(slide, C_PAPER)

    if top_strip:
        add_rect(slide, 0.0, 0.0, SLIDE_W, 0.055, fill=C_COBALT, border=None)

    right_edge = SLIDE_W - M_RIGHT
    usable_w = right_edge - left_margin

    # Kicker mono
    add_textbox(
        slide,
        left_margin,
        0.34,
        usable_w - 2.35,
        0.24,
        text=kicker,
        font_name=FONT_MONO,
        font_size=9.5,
        bold=True,
        color=C_COBALT,
        margin_lr=0.0,
        margin_tb=0.0,
    )

    # Tytuł główny slajdu
    add_textbox(
        slide,
        left_margin,
        0.59,
        usable_w - 2.35,
        0.54,
        text=title,
        font_name=FONT_SANS,
        font_size=25.0,
        bold=True,
        color=C_INK,
        margin_lr=0.0,
        margin_tb=0.0,
    )

    # Prawy tag domenowy
    badge_w = 2.15
    add_pill(
        slide,
        right_edge - badge_w,
        0.54,
        badge_w,
        0.36,
        text=badge_text,
        fill=badge_fill,
        text_color=badge_color,
        border=badge_color,
        font_size=9.0,
    )

    # Linia oddzielająca nagłówek
    add_hline(slide, left_margin, 1.24, usable_w, color=C_BORDER, pt=1.0)

    # Stopka
    add_hline(slide, left_margin, 6.92, usable_w, color=C_BORDER, pt=0.8)
    add_logo(slide, logo_bytes, left_margin, 7.03, w=0.34)
    add_textbox(
        slide,
        left_margin + 0.44,
        7.01,
        8.60,
        0.28,
        text="ZSA OS 9.4.3  •  Dokumentacja dla placówki edukacyjnej",
        font_name=FONT_SANS,
        font_size=9.0,
        color=C_MUTED,
        valign=MSO_ANCHOR.MIDDLE,
        margin_lr=0.0,
        margin_tb=0.0,
    )
    add_textbox(
        slide,
        right_edge - 1.25,
        7.01,
        1.25,
        0.28,
        text=f"{slide_num:02d} / {TOTAL_SLIDES:02d}",
        font_name=FONT_MONO,
        font_size=9.5,
        bold=True,
        color=C_COBALT,
        align=PP_ALIGN.RIGHT,
        valign=MSO_ANCHOR.MIDDLE,
        margin_lr=0.0,
        margin_tb=0.0,
    )


# =============================================================================
# SLAJD 1 — TYTUŁOWY
# =============================================================================

def build_slide_01(prs: Presentation, logo_bytes: bytes) -> None:
    slide = prs.slides.add_slide(prs.slide_layouts[6])
    set_slide_bg(slide, C_PAPER)

    # Architektoniczny pionowy pas kobaltowy + subtelna linia siatki
    add_rect(slide, 0.0, 0.0, 0.28, SLIDE_H, fill=C_COBALT, border=None)
    add_rect(slide, 0.42, 0.0, 0.014, SLIDE_H, fill=C_BORDER, border=None)

    # Górny tag dokumentu
    add_pill(
        slide,
        0.85,
        0.72,
        4.35,
        0.34,
        text="DOKUMENTACJA SYSTEMU  •  WERSJA 9.4.3",
        fill=C_COBALT_TINT,
        text_color=C_COBALT,
        border=C_COBALT,
        font_size=9.2,
    )

    # Główny tytuł i podtytuł (lewa kolumna)
    add_textbox(
        slide,
        0.85,
        1.32,
        7.35,
        0.95,
        text="ZSA OS 9.4.3",
        font_name=FONT_SANS,
        font_size=50.0,
        bold=True,
        color=C_INK,
        margin_lr=0.0,
        margin_tb=0.0,
    )
    add_textbox(
        slide,
        0.85,
        2.32,
        7.35,
        0.92,
        text="Szkolna nakładka systemowa i bezpieczny ekosystem edukacyjny",
        font_name=FONT_SANS,
        font_size=21.5,
        bold=True,
        color=C_COBALT,
        line_spacing=1.18,
        margin_lr=0.0,
        margin_tb=0.0,
    )
    add_hline(slide, 0.85, 3.42, 2.20, color=C_COBALT, pt=2.2)
    add_textbox(
        slide,
        0.85,
        3.62,
        7.25,
        1.10,
        text=(
            "Nakładka na system Windows 10/11 w aktywnym rozwoju — "
            "zarządzanie pracownią komputerową, wielowarstwowe bezpieczeństwo "
            "stanowisk oraz zintegrowane narzędzia do nauki."
        ),
        font_name=FONT_SANS,
        font_size=14.0,
        color=C_MUTED,
        line_spacing=1.28,
        margin_lr=0.0,
        margin_tb=0.0,
    )

    # Prawa karta z dużym firmowym logo ZSA OS
    card_x, card_y, card_w, card_h = 8.48, 0.92, 4.20, 3.88
    add_card(slide, card_x, card_y, card_w, card_h, top_accent=C_COBALT, top_accent_pt=4.5)
    add_logo(slide, logo_bytes, card_x + 0.68, card_y + 0.58, w=2.84)
    add_hline(slide, card_x + 0.35, card_y + 2.92, card_w - 0.70, color=C_BORDER, pt=0.9)
    add_textbox(
        slide,
        card_x + 0.25,
        card_y + 3.04,
        card_w - 0.50,
        0.28,
        text="ZSA OS  //  SYSTEM INDEKS",
        font_name=FONT_MONO,
        font_size=10.0,
        bold=True,
        color=C_INK,
        align=PP_ALIGN.CENTER,
        margin_lr=0.0,
    )
    add_textbox(
        slide,
        card_x + 0.25,
        card_y + 3.36,
        card_w - 0.50,
        0.28,
        text="GOTOWY DO WDROŻENIA W SZKOLE",
        font_name=FONT_MONO,
        font_size=9.2,
        bold=True,
        color=C_EMERALD,
        align=PP_ALIGN.CENTER,
        margin_lr=0.0,
    )

    # 3 kluczowe parametry u dołu
    kpis = [
        ("KOMPATYBILNOŚĆ", "Windows 10 / 11", "Bez formatowania dysku — pełna zgodność", C_COBALT),
        ("BEZPIECZEŃSTWO", "AES-256-GCM + HMAC + DPAPI", "Szyfrowanie lokalne i chmurowe", C_EMERALD),
        ("WDROŻENIE", "100% Odwracalna instalacja", "Kopia zapasowa Windows i deinstalator", C_INK),
    ]
    strip_y = 5.18
    strip_h = 1.46
    gap = 0.26
    total_w = SLIDE_W - 0.85 - M_RIGHT  # 11.833"
    col_w = (total_w - 2 * gap) / 3.0

    for i, (kicker, main_val, sub_val, accent) in enumerate(kpis):
        cx = 0.85 + i * (col_w + gap)
        add_card(slide, cx, strip_y, col_w, strip_h, top_accent=accent, top_accent_pt=3.5)
        add_textbox(
            slide,
            cx + 0.22,
            strip_y + 0.18,
            col_w - 0.44,
            0.24,
            text=kicker,
            font_name=FONT_MONO,
            font_size=9.0,
            bold=True,
            color=accent,
            margin_lr=0.0,
        )
        add_textbox(
            slide,
            cx + 0.22,
            strip_y + 0.48,
            col_w - 0.44,
            0.40,
            text=main_val,
            font_name=FONT_SANS,
            font_size=14.5 if i != 1 else 13.0,
            bold=True,
            color=C_INK,
            margin_lr=0.0,
        )
        add_textbox(
            slide,
            cx + 0.22,
            strip_y + 0.94,
            col_w - 0.44,
            0.36,
            text=sub_val,
            font_name=FONT_SANS,
            font_size=11.0,
            color=C_MUTED,
            margin_lr=0.0,
        )

    # Stopka tytułowa
    add_hline(slide, 0.85, 6.92, total_w, color=C_BORDER, pt=0.8)
    add_textbox(
        slide,
        0.85,
        7.01,
        9.0,
        0.28,
        text="Prezentacja dla dyrekcji szkoły, kadry pedagogicznej oraz administratorów IT",
        font_name=FONT_SANS,
        font_size=9.5,
        color=C_MUTED,
        valign=MSO_ANCHOR.MIDDLE,
        margin_lr=0.0,
    )
    add_textbox(
        slide,
        SLIDE_W - M_RIGHT - 1.25,
        7.01,
        1.25,
        0.28,
        text=f"01 / {TOTAL_SLIDES:02d}",
        font_name=FONT_MONO,
        font_size=9.5,
        bold=True,
        color=C_COBALT,
        align=PP_ALIGN.RIGHT,
        valign=MSO_ANCHOR.MIDDLE,
        margin_lr=0.0,
    )


# =============================================================================
# SLAJD 2 — CZYM JEST ZSA OS? (NAKŁADKA NA WINDOWS)
# =============================================================================

def build_slide_02(prs: Presentation, logo_bytes: bytes) -> None:
    slide = prs.slides.add_slide(prs.slide_layouts[6])
    add_slide_chrome(
        slide,
        2,
        "02 // PRZEGLĄD SYSTEMU",
        "Czym jest ZSA OS? Nakładka na system Windows",
        "NAKŁADKA OS",
        logo_bytes,
    )

    # Górny baner kluczowej definicji
    add_card(
        slide,
        M_LEFT,
        1.44,
        CONTENT_W,
        0.88,
        fill=C_INK,
        border=C_INK,
        left_accent=C_COBALT,
        left_accent_pt=6.0,
    )
    tb = slide.shapes.add_textbox(
        Inches(M_LEFT + 0.30), Inches(1.52), Inches(CONTENT_W - 0.55), Inches(0.72)
    )
    disable_shadow(tb)
    tf = tb.text_frame
    tf.word_wrap = True
    tf.vertical_anchor = MSO_ANCHOR.MIDDLE
    add_rich_paragraph(
        tf,
        [
            ("ZSA OS nie zastępuje Windows i nie wymaga formatowania dysku — ", True, C_WHITE, FONT_SANS),
            (
                "instaluje się jako lekka warstwa na istniejącym Windows 10/11, zmieniając środowisko wizualne i funkcjonalne pracowni w spójny system edukacyjny.",
                False,
                C_COBALT_TINT,
                FONT_SANS,
            ),
        ],
        first=True,
        font_size=13.5,
        line_spacing=1.22,
        space_after_pt=0.0,
    )

    # 3 kolumny merytoryczne
    cols = [
        (
            "ŚRODOWISKO PRACY",
            "Nowoczesny interfejs Indeks",
            C_COBALT,
            [
                ("Autorski pasek zadań ZsaBar ", "oraz czytelne, szybkie Menu Start dla uczniów."),
                ("Spójna oprawa wizualna: ", "zestaw 63 dedykowanych ikon Indeks oraz szkolne tapety."),
                ("Własna obsługa skrótów: ", "płynne przełączniki okien i pulpitów Alt+Tab oraz Win+Tab."),
            ],
        ),
        (
            "BEZPIECZNE WDROŻENIE",
            "100% odwracalna instalacja",
            C_EMERALD,
            [
                ("Automatyczna kopia zapasowa ", "ustawień Windows tworzona przed wdrożeniem."),
                ("Brak ingerencji w dysk: ", "istniejące programy szkolne i pliki pozostają nienaruszone."),
                ("Bezpieczny deinstalator: ", "w dowolnej chwili przywraca komputer do pierwotnego stanu."),
            ],
        ),
        (
            "WYDAJNOŚĆ I ROZWÓJ",
            "Aktywny rozwój i optymalizacja",
            C_INK,
            [
                ("Stałe aktualizacje OTA ", "z kryptograficzną weryfikacją sumy kontrolnej SHA-256."),
                ("Optymalizator Słabych PC: ", "zaprojektowany z myślą o starszych komputerach w szkołach."),
                ("Mniejsze obciążenie: ", "wycisza zbędne usługi konsumenckie Windows w tle."),
            ],
        ),
    ]

    gap = 0.27
    card_w = (CONTENT_W - 2 * gap) / 3.0
    card_y = 2.52
    card_h = 3.32

    for i, (kicker, heading, accent, bullets) in enumerate(cols):
        cx = M_LEFT + i * (card_w + gap)
        add_card(slide, cx, card_y, card_w, card_h, top_accent=accent, top_accent_pt=3.5)
        add_textbox(
            slide,
            cx + 0.22,
            card_y + 0.20,
            card_w - 0.44,
            0.24,
            text=kicker,
            font_name=FONT_MONO,
            font_size=9.0,
            bold=True,
            color=accent,
            margin_lr=0.0,
        )
        add_textbox(
            slide,
            cx + 0.22,
            card_y + 0.46,
            card_w - 0.44,
            0.38,
            text=heading,
            font_name=FONT_SANS,
            font_size=15.5,
            bold=True,
            color=C_INK,
            margin_lr=0.0,
        )
        add_hline(slide, cx + 0.22, card_y + 0.90, card_w - 0.44, color=C_RULE_SOFT, pt=0.8)
        add_bullets(
            slide,
            cx + 0.22,
            card_y + 1.04,
            card_w - 0.44,
            card_h - 1.18,
            bullets,
            bullet_color=accent,
            font_size=12.0,
            space_after_pt=8.5,
        )

    # Dolny pasek korzyści dla szkoły
    add_card(
        slide,
        M_LEFT,
        6.02,
        CONTENT_W,
        0.68,
        fill=C_COBALT_TINT,
        border=C_COBALT,
        border_pt=1.0,
    )
    tb2 = slide.shapes.add_textbox(
        Inches(M_LEFT + 0.22), Inches(6.08), Inches(CONTENT_W - 0.44), Inches(0.56)
    )
    disable_shadow(tb2)
    tf2 = tb2.text_frame
    tf2.word_wrap = True
    tf2.vertical_anchor = MSO_ANCHOR.MIDDLE
    add_rich_paragraph(
        tf2,
        [
            ("KORZYŚĆ DLA PLACÓWKI: ", True, C_COBALT, FONT_MONO),
            (
                "Pełna kompatybilność z dotychczasowym oprogramowaniem szkolnym i błyskawiczne wdrożenie bez reinstalacji pracowni.",
                False,
                C_INK,
                FONT_SANS,
            ),
        ],
        first=True,
        font_size=12.0,
        space_after_pt=0.0,
    )


# =============================================================================
# SLAJD 3 — ARCHITEKTURA SYSTEMU (DIAGRAM 4-WARSTWOWY)
# =============================================================================

def build_slide_03(prs: Presentation, logo_bytes: bytes) -> None:
    slide = prs.slides.add_slide(prs.slide_layouts[6])
    add_slide_chrome(
        slide,
        3,
        "03 // ARCHITEKTURA SYSTEMU",
        "Czterowarstwowa architektura ZSA OS",
        "4 WARSTWY",
        logo_bytes,
    )

    diag_x = M_LEFT
    diag_w = 8.42

    layers = [
        (
            "WARSTWA 01",
            "Warstwa UI (Klient Desktop)",
            C_COBALT,
            C_SHEET,
            "ZsaOs.Shell (WPF + WebView2)  •  Spójny design system Indeks  •  ZsaBar, Menu Start, ZSA Hub, ZSA Net",
            "↓   Lokalna komunikacja IPC i wywołania modułów rdzenia",
            "down",
        ),
        (
            "WARSTWA 02",
            "Warstwa Rdzenia i Ochrony (ZsaOs.Core)",
            C_EMERALD,
            C_SHEET,
            "Szyfrowany sejf state.zsadb  •  ZSA Guardian  •  DownloadScanner  •  Incognito 2.0  •  SystemOptimizer",
            "↕   HTTPS + podpisy kryptograficzne HMAC-SHA256 (X-ZSA-Signature)",
            "updown",
        ),
        (
            "WARSTWA 03",
            "Warstwa Chmurowa Edge (Cloudflare Workers)",
            C_INK,
            C_SHEET,
            "Bramka API z walidacją HMAC-SHA256  •  Panele webowe /teacher i /admin  •  Webhooki Stripe",
            "↓   Wewnętrzny binding Edge — wyłącznie zapytania parametryzowane",
            "down",
        ),
        (
            "WARSTWA 04",
            "Warstwa Danych (Cloudflare D1 SQLite + KV)",
            C_COBALT,
            C_COBALT_TINT,
            "Szyfrowanie at-rest AES-256-GCM (klucze HKDF-SHA256)  •  Brak bezpośredniego dostępu z zewnątrz",
            None,
            None,
        ),
    ]

    layer_h = 1.04
    conn_h = 0.34
    curr_y = 1.44

    for tag, title, accent, bg_fill, desc, conn_label, conn_dir in layers:
        add_card(
            slide,
            diag_x,
            curr_y,
            diag_w,
            layer_h,
            fill=bg_fill,
            border=accent if bg_fill == C_COBALT_TINT else C_BORDER,
            left_accent=accent,
            left_accent_pt=5.5,
        )
        # Badge warstwy po lewej
        add_pill(
            slide,
            diag_x + 0.24,
            curr_y + 0.16,
            1.32,
            0.26,
            text=tag,
            fill=accent,
            text_color=C_WHITE,
            border=None,
            font_size=8.5,
        )
        # Tytuł warstwy
        add_textbox(
            slide,
            diag_x + 1.68,
            curr_y + 0.13,
            diag_w - 1.90,
            0.32,
            text=title,
            font_name=FONT_SANS,
            font_size=14.0,
            bold=True,
            color=C_INK,
            margin_lr=0.0,
        )
        # Opis komponentów
        add_textbox(
            slide,
            diag_x + 0.24,
            curr_y + 0.54,
            diag_w - 0.44,
            0.40,
            text=desc,
            font_name=FONT_SANS,
            font_size=11.2,
            color=C_MUTED if bg_fill != C_COBALT_TINT else C_INK,
            margin_lr=0.0,
        )

        curr_y += layer_h
        if conn_label is not None:
            # Strzałka łącząca
            add_arrow_shape(
                slide,
                diag_x + 0.68,
                curr_y + 0.04,
                0.24,
                conn_h - 0.08,
                direction=conn_dir or "down",
                fill=C_COBALT,
            )
            add_textbox(
                slide,
                diag_x + 1.06,
                curr_y + 0.03,
                diag_w - 1.25,
                conn_h - 0.06,
                text=conn_label,
                font_name=FONT_MONO,
                font_size=9.2,
                bold=True,
                color=C_COBALT,
                valign=MSO_ANCHOR.MIDDLE,
                margin_lr=0.0,
            )
            curr_y += conn_h

    # Prawa kolumna: Zasady architektoniczne
    side_x = diag_x + diag_w + 0.28
    side_w = CONTENT_W - diag_w - 0.28  # 3.333"
    side_y = 1.44
    side_h = 5.18

    add_card(slide, side_x, side_y, side_w, side_h, fill=C_SHEET, border=C_BORDER)
    # Ciemny nagłówek prawego panelu
    add_rect(slide, side_x, side_y, side_w, 0.56, fill=C_INK, border=None)
    add_textbox(
        slide,
        side_x + 0.20,
        side_y + 0.08,
        side_w - 0.40,
        0.40,
        text="KLUCZOWE ZASADY",
        font_name=FONT_MONO,
        font_size=10.5,
        bold=True,
        color=C_WHITE,
        valign=MSO_ANCHOR.MIDDLE,
        margin_lr=0.0,
    )

    principles = [
        ("Izolacja bazy danych: ", "komputer ucznia nigdy nie łączy się bezpośrednio z D1 SQLite."),
        ("Odporność offline: ", "moduły lokalne (Guardian, Incognito, ZAS) działają nawet bez sieci."),
        ("Brak serwerowni w szkole: ", "warstwa Edge na Cloudflare działa globalnie bez kosztów utrzymania serwera."),
        ("Weryfikacja na każdym kroku: ", "każde zapytanie do API jest podpisywane i sprawdzane kryptograficznie."),
    ]
    add_bullets(
        slide,
        side_x + 0.20,
        side_y + 0.74,
        side_w - 0.40,
        side_h - 0.90,
        principles,
        bullet_color=C_COBALT,
        font_size=11.8,
        space_after_pt=11.0,
    )


# =============================================================================
# SLAJD 4 — KLUCZOWE MOŻLIWOŚCI DLA SZKOŁY I NAUCZYCIELI
# =============================================================================

def build_slide_04(prs: Presentation, logo_bytes: bytes) -> None:
    slide = prs.slides.add_slide(prs.slide_layouts[6])
    add_slide_chrome(
        slide,
        4,
        "04 // MOŻLIWOŚCI DYDAKTYCZNE",
        "Kluczowe możliwości dla szkoły i nauczycieli",
        "DLA NAUCZYCIELI",
        logo_bytes,
    )

    # Lewa duża karta — Bramka Egzaminacyjna i Kreator Testów
    lx, ly, lw, lh = M_LEFT, 1.48, 5.86, 5.20
    add_card(slide, lx, ly, lw, lh, top_accent=C_COBALT, top_accent_pt=4.0)
    add_textbox(
        slide,
        lx + 0.26,
        ly + 0.20,
        lw - 0.52,
        0.24,
        text="EGZAMINY I SPRAWDZIANY",
        font_name=FONT_MONO,
        font_size=9.2,
        bold=True,
        color=C_COBALT,
        margin_lr=0.0,
    )
    add_textbox(
        slide,
        lx + 0.26,
        ly + 0.46,
        lw - 0.52,
        0.42,
        text="Bramka Egzaminacyjna i Kreator Testów",
        font_name=FONT_SANS,
        font_size=17.0,
        bold=True,
        color=C_INK,
        margin_lr=0.0,
    )

    # Pasek przedmiotów (pills)
    subjects = ["INF.03", "INF.04", "Matematyka", "J. Polski", "J. Angielski"]
    px = lx + 0.26
    py = ly + 0.98
    pill_widths = [0.88, 0.88, 1.24, 1.00, 1.18]
    for subj, pw in zip(subjects, pill_widths):
        add_pill(
            slide,
            px,
            py,
            pw,
            0.30,
            text=subj,
            fill=C_COBALT_TINT,
            text_color=C_COBALT,
            border=C_COBALT,
            font_size=8.8,
        )
        px += pw + 0.08

    add_hline(slide, lx + 0.26, ly + 1.44, lw - 0.52, color=C_RULE_SOFT, pt=0.8)

    exam_bullets = [
        ("Dystrybucja na salę: ", "nauczyciel wysyła test jednym kliknięciem na wybrane stanowiska lub całą pracownię."),
        ("Kontrola czasu i zasad: ", "wbudowany timer egzaminacyjny oraz ograniczenie niedozwolonych źródeł podczas testu."),
        ("Wyniki na żywo: ", "bieżące śledzenie postępu uczniów i automatyczne zestawienie uzyskanych punktów."),
        ("Kreator testów: ", "tworzenie własnych sprawdzianów i baz pytań dopasowanych do programu nauczania."),
    ]
    add_bullets(
        slide,
        lx + 0.26,
        ly + 1.60,
        lw - 0.52,
        lh - 1.78,
        exam_bullets,
        bullet_color=C_COBALT,
        font_size=12.4,
        space_after_pt=10.5,
    )

    # Prawa kolumna — 2 ułożone pionowo karty
    rx = lx + lw + 0.28
    rw = CONTENT_W - lw - 0.28  # 5.893"
    rh = 2.50

    # Prawa górna: Panel Nauczyciela (/teacher)
    add_card(slide, rx, ly, rw, rh, top_accent=C_EMERALD, top_accent_pt=4.0)
    add_textbox(
        slide,
        rx + 0.24,
        ly + 0.16,
        rw - 0.48,
        0.22,
        text="NADZÓR I KOMFORT PRACY",
        font_name=FONT_MONO,
        font_size=9.0,
        bold=True,
        color=C_EMERALD,
        margin_lr=0.0,
    )
    add_textbox(
        slide,
        rx + 0.24,
        ly + 0.40,
        rw - 0.48,
        0.36,
        text="Panel Nauczyciela (/teacher)",
        font_name=FONT_SANS,
        font_size=15.8,
        bold=True,
        color=C_INK,
        margin_lr=0.0,
    )
    add_bullets(
        slide,
        rx + 0.24,
        ly + 0.84,
        rw - 0.48,
        rh - 0.94,
        [
            ("Historia aktywności 24h: ", "czytelny wgląd w aktywność stanowisk w pracowni."),
            ("Pobrane pliki i kwarantanna: ", "szybki podgląd zatrzymanych pobrań uczniów."),
            ("Decyzja jednym kliknięciem: ", "zdalna akceptacja lub trwała blokada pliku."),
        ],
        bullet_color=C_EMERALD,
        font_size=11.4,
        space_after_pt=5.5,
    )

    # Prawa dolna: Przeglądarka ZSA Net & ZSA Hub
    ry2 = ly + rh + 0.20
    add_card(slide, rx, ry2, rw, rh, top_accent=C_INK, top_accent_pt=4.0)
    add_textbox(
        slide,
        rx + 0.24,
        ry2 + 0.16,
        rw - 0.48,
        0.22,
        text="CENTRUM UCZNIA",
        font_name=FONT_MONO,
        font_size=9.0,
        bold=True,
        color=C_INK,
        margin_lr=0.0,
    )
    add_textbox(
        slide,
        rx + 0.24,
        ry2 + 0.40,
        rw - 0.48,
        0.36,
        text="Przeglądarka ZSA Net i ZSA Hub",
        font_name=FONT_SANS,
        font_size=15.8,
        bold=True,
        color=C_INK,
        margin_lr=0.0,
    )
    add_bullets(
        slide,
        rx + 0.24,
        ry2 + 0.84,
        rw - 0.48,
        rh - 0.94,
        [
            ("Bezpieczna przeglądarka szkolna: ", "kontrola sieci i automatyczne skanowanie pobrań."),
            ("Integracja z Librus: ", "aktualny plan lekcji dostępny bezpośrednio w ZSA Hub."),
            ("Szybkie narzędzia i kwarantanna: ", "aplikacje edukacyjne i status ochrony w jednym miejscu."),
        ],
        bullet_color=C_INK,
        font_size=11.4,
        space_after_pt=5.5,
    )


# =============================================================================
# SLAJD 5 — UNIKALNE FUNKCJE ZSA OS
# =============================================================================

def build_slide_05(prs: Presentation, logo_bytes: bytes) -> None:
    slide = prs.slides.add_slide(prs.slide_layouts[6])
    add_slide_chrome(
        slide,
        5,
        "05 // UNIKALNE FUNKCJE",
        "Autorskie mechanizmy wyróżniające ZSA OS",
        "INNOWACJE",
        logo_bytes,
    )

    cards = [
        (
            "WIN+TAB",
            "Pulpit Incognito 2.0",
            C_COBALT,
            [
                ("Izolowana piaskownica: ", "oparta o Win32 Job Object i oddzielny katalog tymczasowy."),
                ("Brak śladów po sesji: ", "po zamknięciu pulpitu lub wyłączeniu PC procesy są zamykane, schowek czyszczony, a pliki nadpisywane zerami (2-pass wipe)."),
            ],
            "WIN32 JOB OBJECT  •  ODDZIELNY TEMP  •  2-PASS WIPE",
        ),
        (
            "ALT+TAB / WIN+TAB",
            "Autorskie przełączanie okien i pulpitów",
            C_INK,
            [
                ("Żywe podglądy okien: ", "płynne przełączanie aplikacji z podglądem na żywo (Win32 PrintWindow)."),
                ("Wirtualne pulpity: ", "szybkie organizowanie przestrzeni roboczej ucznia i nauczyciela w spójnym stylu Indeks."),
            ],
            "NATYWNE WPF  •  PRINTWINDOW  •  WIRTUALNE PULPITY",
        ),
        (
            "OCHRONA PLIKÓW",
            "Kwarantanna i System Apelacji",
            C_EMERALD,
            [
                ("Automatyczne skanowanie: ", "DownloadScanner wykrywa wirusy, gry oraz narzędzia do omijania blokad."),
                ("Przejrzysta ścieżka apelacji: ", "w razie blokady potrzebnego pliku uczeń zgłasza apelację bezpośrednio do administratora."),
            ],
            "DOWNLOADSCANNER  •  KWARANTANNA  •  APELACJE",
        ),
        (
            "INTERFEJS SYSTEMU",
            "Inteligentny pasek ZsaBar",
            C_COBALT,
            [
                ("Rezerwacja obszaru roboczego: ", "poprawne zarządzanie WorkArea — zmaksymalizowane okna nigdy nie chowają się pod paskiem."),
                ("Tryb pełnoekranowy: ", "automatyczne, animowane ukrywanie paska podczas filmów (np. YouTube) i prezentacji."),
            ],
            "WIN32 WORKAREA  •  AUTO-HIDE FULLSCREEN",
        ),
    ]

    gap_x = 0.27
    gap_y = 0.26
    cw = (CONTENT_W - gap_x) / 2.0  # 5.881"
    ch = 2.47
    start_y = 1.48

    for idx, (pill_txt, title, accent, bullets, footer_spec) in enumerate(cards):
        row = idx // 2
        col = idx % 2
        cx = M_LEFT + col * (cw + gap_x)
        cy = start_y + row * (ch + gap_y)

        add_card(slide, cx, cy, cw, ch, top_accent=accent, top_accent_pt=3.8)
        add_pill(
            slide,
            cx + 0.22,
            cy + 0.18,
            1.65,
            0.26,
            text=pill_txt,
            fill=C_COBALT_TINT if accent == C_COBALT else (C_EMERALD_TINT if accent == C_EMERALD else C_PAPER),
            text_color=accent,
            border=accent,
            font_size=8.4,
        )
        add_textbox(
            slide,
            cx + 0.22,
            cy + 0.50,
            cw - 0.44,
            0.36,
            text=title,
            font_name=FONT_SANS,
            font_size=15.5,
            bold=True,
            color=C_INK,
            margin_lr=0.0,
        )
        add_bullets(
            slide,
            cx + 0.22,
            cy + 0.92,
            cw - 0.44,
            1.12,
            bullets,
            bullet_color=accent,
            font_size=11.6,
            space_after_pt=6.0,
        )
        # Dolny pasek specyfikacji technicznej w karcie
        add_rect(slide, cx + 0.01, cy + ch - 0.34, cw - 0.02, 0.33, fill=C_PAPER, border=None)
        add_hline(slide, cx + 0.01, cy + ch - 0.34, cw - 0.02, color=C_RULE_SOFT, pt=0.7)
        add_textbox(
            slide,
            cx + 0.22,
            cy + ch - 0.32,
            cw - 0.44,
            0.29,
            text=footer_spec,
            font_name=FONT_MONO,
            font_size=8.5,
            bold=True,
            color=C_MUTED,
            valign=MSO_ANCHOR.MIDDLE,
            margin_lr=0.0,
        )


# =============================================================================
# SLAJD 6 — BEZPIECZEŃSTWO UŻYTKOWNIKA I STANOWISKA
# =============================================================================

def build_slide_06(prs: Presentation, logo_bytes: bytes) -> None:
    slide = prs.slides.add_slide(prs.slide_layouts[6])
    add_slide_chrome(
        slide,
        6,
        "06 // BEZPIECZEŃSTWO STANOWISKA",
        "Bezpieczeństwo użytkownika, lekcji i komputera",
        "OCHRONA 360°",
        logo_bytes,
        badge_fill=C_EMERALD_TINT,
        badge_color=C_EMERALD,
    )

    pillars = [
        (
            "01 // ZSA GUARDIAN",
            "Aktywna ochrona stanowiska",
            C_COBALT,
            [
                ("Blokada rozpraszaczy: ", "chroni pracownię przed niepożądanymi stronami, grami oraz klientami torrent."),
                ("Uczciwe lekcje i testy: ", "ogranicza nieautoryzowane użycie zewnętrznych narzędzi AI podczas sprawdzianów."),
                ("Lekka praca w tle: ", "działa lokalnie i ciągle, nie spowalniając starszych komputerów szkolnych."),
            ],
        ),
        (
            "02 // KONTROLA DOSTĘPU",
            "Ochrona powłoki i Panel 2FA",
            C_INK,
            [
                ("Odporność na wyłączenie: ", "blokuje zamykanie nakładki skrótem Alt+F4 oraz zwykłym Menedżerem Zadań."),
                ("Panel Admina 2FA: ", "wejście administracyjne wymaga sekwencji klawiszy oraz weryfikacji 2FA."),
                ("Spójna konfiguracja: ", "uczeń nie może wyłączyć zabezpieczeń ani zmienić ustawień pracowni."),
            ],
        ),
        (
            "03 // PRYWATNOŚĆ UCZNIA",
            "Ochrona danych i dyskrecja",
            C_EMERALD,
            [
                ("Bezpieczny Librus: ", "dane dziennika ucznia nie są przekazywane żadnym osobom trzecim."),
                ("Wstrzymane logowanie: ", "w Pulpicie Incognito monitorowanie aktywności zostaje automatycznie wstrzymane."),
                ("Czysty dysk po sesji: ", "po wyjściu z Incognito nie pozostaje żaden plik ani wpis w schowku."),
            ],
        ),
    ]

    gap = 0.27
    pw = (CONTENT_W - 2 * gap) / 3.0
    py = 1.48
    ph = 4.38

    for i, (hdr, subtitle, accent, bullets) in enumerate(pillars):
        px = M_LEFT + i * (pw + gap)
        add_card(slide, px, py, pw, ph, fill=C_SHEET, border=C_BORDER)
        # Wyraźny blok nagłówkowy kolumny
        add_rect(slide, px, py, pw, 0.56, fill=accent, border=None)
        add_textbox(
            slide,
            px + 0.22,
            py + 0.08,
            pw - 0.44,
            0.40,
            text=hdr,
            font_name=FONT_MONO,
            font_size=10.5,
            bold=True,
            color=C_WHITE,
            valign=MSO_ANCHOR.MIDDLE,
            margin_lr=0.0,
        )
        add_textbox(
            slide,
            px + 0.22,
            py + 0.72,
            pw - 0.44,
            0.48,
            text=subtitle,
            font_name=FONT_SANS,
            font_size=14.2,
            bold=True,
            color=C_INK,
            margin_lr=0.0,
        )
        add_hline(slide, px + 0.22, py + 1.24, pw - 0.44, color=C_RULE_SOFT, pt=0.8)
        add_bullets(
            slide,
            px + 0.22,
            py + 1.38,
            pw - 0.44,
            ph - 1.54,
            bullets,
            bullet_color=accent,
            font_size=12.0,
            space_after_pt=9.5,
        )

    # Dolny pasek podsumowujący
    add_card(
        slide,
        M_LEFT,
        6.04,
        CONTENT_W,
        0.66,
        fill=C_EMERALD_TINT,
        border=C_EMERALD,
        border_pt=1.0,
    )
    tb = slide.shapes.add_textbox(
        Inches(M_LEFT + 0.24), Inches(6.10), Inches(CONTENT_W - 0.48), Inches(0.54)
    )
    disable_shadow(tb)
    tf = tb.text_frame
    tf.word_wrap = True
    tf.vertical_anchor = MSO_ANCHOR.MIDDLE
    add_rich_paragraph(
        tf,
        [
            ("RÓWNOWAGA BEZPIECZEŃSTWA I PRYWATNOŚCI: ", True, C_EMERALD, FONT_MONO),
            (
                "ZSA OS skutecznie chroni sprzęt i przebieg zajęć, jednocześnie szanując dane osobowe uczniów oraz nauczycieli.",
                False,
                C_INK,
                FONT_SANS,
            ),
        ],
        first=True,
        font_size=12.0,
        space_after_pt=0.0,
    )


# =============================================================================
# SLAJD 7 — LOGOWANIE PRZEZ LIBRUS I WERYFIKACJA DANYCH (ZERO-KNOWLEDGE)
# =============================================================================

def build_slide_07(prs: Presentation, logo_bytes: bytes) -> None:
    slide = prs.slides.add_slide(prs.slide_layouts[6])
    add_slide_chrome(
        slide,
        7,
        "07 // LOGOWANIE LIBRUS I WERYFIKACJA",
        "Logowanie przez Librus i weryfikacja danych",
        "ZERO-KNOWLEDGE",
        logo_bytes,
        badge_fill=C_EMERALD_TINT,
        badge_color=C_EMERALD,
    )

    # Górny diagram 4-etapowego przepływu uwierzytelniania
    steps = [
        (
            "KROK 01",
            "Oficjalny portal Librus",
            C_COBALT,
            "Otwiera się portal.librus.pl w izolowanym Microsoft WebView2 (DevTools wyłączone, bezpośredni HTTPS z Librus).",
        ),
        (
            "KROK 02",
            "Zero dostępu do hasła",
            C_EMERALD,
            "Uczeń wpisuje login i hasło wyłącznie na stronie Librus — ZSA OS nigdy nie odczytuje ani nie zapisuje hasła czy ciasteczek sesji.",
        ),
        (
            "KROK 03",
            "Weryfikacja domeny",
            C_INK,
            "Odczyt read-only rusza dopiero na synergia.librus.pl (bez /loguj, /oauth, /wyloguj) i jednorazowym requestId (GUID).",
        ),
        (
            "KROK 04",
            "Pseudonimizacja i 2FA",
            C_EMERALD,
            "Lokalnie generowany jest jednostronny librusHash (SHA-256) dla chmury + opcjonalne 2FA TOTP (RFC 6238).",
        ),
    ]

    gap = 0.34
    step_w = (CONTENT_W - 3 * gap) / 4.0  # 2.753"
    step_y = 1.44
    step_h = 2.04

    for idx, (tag, heading, accent, desc) in enumerate(steps):
        sx = M_LEFT + idx * (step_w + gap)
        add_card(slide, sx, step_y, step_w, step_h, top_accent=accent, top_accent_pt=3.8)
        add_pill(
            slide,
            sx + 0.16,
            step_y + 0.14,
            0.96,
            0.24,
            text=tag,
            fill=accent,
            text_color=C_WHITE,
            border=None,
            font_size=8.4,
        )
        add_textbox(
            slide,
            sx + 0.16,
            step_y + 0.44,
            step_w - 0.32,
            0.30,
            text=heading,
            font_name=FONT_SANS,
            font_size=12.4,
            bold=True,
            color=C_INK,
            margin_lr=0.0,
        )
        add_hline(slide, sx + 0.16, step_y + 0.78, step_w - 0.32, color=C_RULE_SOFT, pt=0.7)
        add_textbox(
            slide,
            sx + 0.16,
            step_y + 0.86,
            step_w - 0.32,
            1.10,
            text=desc,
            font_name=FONT_SANS,
            font_size=9.9,
            color=C_MUTED,
            line_spacing=1.14,
            margin_lr=0.0,
        )
        if idx < len(steps) - 1:
            add_arrow_shape(
                slide,
                sx + step_w + 0.06,
                step_y + step_h / 2.0 - 0.11,
                0.22,
                0.22,
                direction="right",
                fill=C_COBALT,
            )

    # Dwie dolne karty szczegółowe
    card_gap = 0.28
    cw = (CONTENT_W - card_gap) / 2.0  # 5.876"
    cy = 3.68
    ch = 2.42

    # Lewa karta — Jak przebiega uwierzytelnianie?
    lx = M_LEFT
    add_card(slide, lx, cy, cw, ch, top_accent=C_COBALT, top_accent_pt=4.0)
    add_textbox(
        slide,
        lx + 0.22,
        cy + 0.15,
        cw - 0.44,
        0.22,
        text="ZERO-KNOWLEDGE AUTH",
        font_name=FONT_MONO,
        font_size=8.8,
        bold=True,
        color=C_COBALT,
        margin_lr=0.0,
    )
    add_textbox(
        slide,
        lx + 0.22,
        cy + 0.38,
        cw - 0.44,
        0.34,
        text="Jak przebiega uwierzytelnianie?",
        font_name=FONT_SANS,
        font_size=15.0,
        bold=True,
        color=C_INK,
        margin_lr=0.0,
    )
    add_hline(slide, lx + 0.22, cy + 0.76, cw - 0.44, color=C_RULE_SOFT, pt=0.8)
    add_bullets(
        slide,
        lx + 0.22,
        cy + 0.84,
        cw - 0.44,
        1.48,
        [
            ("Izolowany WebView2: ", "połączenie HTTPS idzie bezpośrednio do portal.librus.pl z trwale wyłączonymi DevTools."),
            ("Zero przechwytu poświadczeń: ", "login, hasło i ciasteczka sesji nigdy nie są odczytywane ani zapisywane przez ZSA OS."),
            ("Dodatkowe 2FA ucznia: ", "opcjonalny kod TOTP (RFC 6238) oraz 4 kody zapasowe przechowywane wyłącznie jako skróty SHA-256."),
        ],
        bullet_color=C_COBALT,
        font_size=10.8,
        line_spacing=1.15,
        space_after_pt=5.0,
    )

    # Prawa karta — Jak weryfikowane i chronione są dane?
    rx = lx + cw + card_gap
    add_card(slide, rx, cy, cw, ch, top_accent=C_EMERALD, top_accent_pt=4.0)
    add_textbox(
        slide,
        rx + 0.22,
        cy + 0.15,
        cw - 0.44,
        0.22,
        text="READ-ONLY & MINIMALIZACJA RODO",
        font_name=FONT_MONO,
        font_size=8.8,
        bold=True,
        color=C_EMERALD,
        margin_lr=0.0,
    )
    add_textbox(
        slide,
        rx + 0.22,
        cy + 0.38,
        cw - 0.44,
        0.34,
        text="Jak weryfikowane i chronione są dane?",
        font_name=FONT_SANS,
        font_size=15.0,
        bold=True,
        color=C_INK,
        margin_lr=0.0,
    )
    add_hline(slide, rx + 0.22, cy + 0.76, cw - 0.44, color=C_RULE_SOFT, pt=0.8)
    add_bullets(
        slide,
        rx + 0.22,
        cy + 0.84,
        cw - 0.44,
        1.48,
        [
            ("Ścisła weryfikacja adresu: ", "synchronizacja działa tylko na synergia.librus.pl (wykluczone /loguj, /oauth, /wyloguj) z jednorazowym GUID."),
            ("Zakres minimalny (RODO): ", "odczyt read-only pobiera wyłącznie klasę, plan lekcji i terminarz — bez ocen i nazwisk nauczycieli."),
            ("Pseudonimowy klucz chmury: ", "konto w chmurze reprezentuje jednostronny skrót librusHash (SHA-256), bez danych jawnych."),
        ],
        bullet_color=C_EMERALD,
        font_size=10.8,
        line_spacing=1.15,
        space_after_pt=5.0,
    )

    # Dolny pasek standardów prywatności
    add_card(slide, M_LEFT, 6.24, CONTENT_W, 0.50, fill=C_INK, border=C_INK)
    add_textbox(
        slide,
        M_LEFT + 0.20,
        6.29,
        CONTENT_W - 0.40,
        0.40,
        text="ZERO-KNOWLEDGE   •   READ-ONLY   •   WEBVIEW2 (NO DEVTOOLS)   •   GUID REQUEST-ID   •   SHA-256 LIBRUSHASH   •   TOTP RFC 6238   •   RODO",
        font_name=FONT_MONO,
        font_size=8.8,
        bold=True,
        color=C_EMERALD_TINT,
        align=PP_ALIGN.CENTER,
        valign=MSO_ANCHOR.MIDDLE,
        margin_lr=0.0,
    )


# =============================================================================
# SLAJD 8 — BEZPIECZEŃSTWO BAZY DANYCH (LOKALNEJ I CHMUROWEJ)
# =============================================================================

def build_slide_08(prs: Presentation, logo_bytes: bytes) -> None:
    slide = prs.slides.add_slide(prs.slide_layouts[6])
    add_slide_chrome(
        slide,
        8,
        "08 // OCHRONA BAZ DANYCH",
        "Bezpieczeństwo bazy danych: lokalnej i chmurowej",
        "AES-256-GCM",
        logo_bytes,
        badge_fill=C_EMERALD_TINT,
        badge_color=C_EMERALD,
    )

    col_w = 5.82
    gap = CONTENT_W - 2 * col_w  # 0.393"
    top_y = 1.48
    card_h = 4.34

    # Lewa kolumna — Baza lokalna state.zsadb
    lx = M_LEFT
    add_card(slide, lx, top_y, col_w, card_h, top_accent=C_COBALT, top_accent_pt=4.0)
    add_pill(
        slide,
        lx + 0.24,
        top_y + 0.20,
        2.65,
        0.28,
        text="BAZA LOKALNA NA STANOWISKU",
        fill=C_COBALT_TINT,
        text_color=C_COBALT,
        border=C_COBALT,
        font_size=8.6,
    )
    add_textbox(
        slide,
        lx + 0.24,
        top_y + 0.56,
        col_w - 0.48,
        0.38,
        text="Szyfrowany sejf state.zsadb",
        font_name=FONT_SANS,
        font_size=16.5,
        bold=True,
        color=C_INK,
        margin_lr=0.0,
    )

    local_items = [
        (
            "AES-256-GCM + Windows DPAPI",
            "Uwierzytelniane szyfrowanie z kluczem wiązanym z konkretną maszyną — skopiowanie pliku na inny komputer uniemożliwia odszyfrowanie.",
        ),
        (
            "Restrykcyjne uprawnienia NTFS ACL",
            "Zwykłe konto ucznia nie ma dostępu do pliku bazy — odczyt i zapis wyłącznie dla uprawnionego kontekstu lub Administratora.",
        ),
        (
            "Anti-Rollback i wykrywanie manipulacji",
            "Każda próba podmiany, cofnięcia wersji lub edycji pliku generuje natychmiastowy alert bezpieczeństwa w panelu /teacher.",
        ),
    ]
    sub_y = top_y + 1.06
    for title, desc in local_items:
        add_card(slide, lx + 0.24, sub_y, col_w - 0.48, 0.98, fill=C_PAPER, border=C_RULE_SOFT, left_accent=C_COBALT, left_accent_pt=3.0)
        add_textbox(
            slide,
            lx + 0.40,
            sub_y + 0.06,
            col_w - 0.72,
            0.25,
            text=title,
            font_name=FONT_SANS,
            font_size=12.0,
            bold=True,
            color=C_INK,
            margin_lr=0.0,
            margin_tb=0.01,
        )
        add_textbox(
            slide,
            lx + 0.40,
            sub_y + 0.32,
            col_w - 0.72,
            0.60,
            text=desc,
            font_name=FONT_SANS,
            font_size=10.4,
            color=C_MUTED,
            line_spacing=1.14,
            margin_lr=0.0,
            margin_tb=0.01,
        )
        sub_y += 1.07

    # Prawa kolumna — Baza chmurowa Cloudflare D1
    rx = M_LEFT + col_w + gap
    add_card(slide, rx, top_y, col_w, card_h, top_accent=C_EMERALD, top_accent_pt=4.0)
    add_pill(
        slide,
        rx + 0.24,
        top_y + 0.20,
        2.30,
        0.28,
        text="BAZA CHMUROWA EDGE",
        fill=C_EMERALD_TINT,
        text_color=C_EMERALD,
        border=C_EMERALD,
        font_size=8.6,
    )
    add_textbox(
        slide,
        rx + 0.24,
        top_y + 0.56,
        col_w - 0.48,
        0.38,
        text="Chmura Cloudflare D1 (SQLite)",
        font_name=FONT_SANS,
        font_size=16.5,
        bold=True,
        color=C_INK,
        margin_lr=0.0,
    )

    cloud_items = [
        (
            "Szyfrowanie at-rest (AES-256-GCM)",
            "Wrażliwe dane zapisywane w bazie chmurowej są szyfrowane uwierzytelnianym algorytmem AES-256-GCM jeszcze przed utrwaleniem.",
        ),
        (
            "Wyprowadzanie kluczy HKDF-SHA256",
            "Klucze kryptograficzne są wyprowadzane przez HKDF-SHA256 z bezpiecznego sekretu środowiskowego przechowywanego wyłącznie po stronie serwera.",
        ),
        (
            "Pełna separacja sieciowa",
            "Baza Cloudflare D1 nie ma publicznego portu ani bezpośredniego połączenia z komputerów uczniowskich — dostęp ma wyłącznie kod Workerów.",
        ),
    ]
    sub_y = top_y + 1.06
    for title, desc in cloud_items:
        add_card(slide, rx + 0.24, sub_y, col_w - 0.48, 0.98, fill=C_PAPER, border=C_RULE_SOFT, left_accent=C_EMERALD, left_accent_pt=3.0)
        add_textbox(
            slide,
            rx + 0.40,
            sub_y + 0.06,
            col_w - 0.72,
            0.25,
            text=title,
            font_name=FONT_SANS,
            font_size=12.0,
            bold=True,
            color=C_INK,
            margin_lr=0.0,
            margin_tb=0.01,
        )
        add_textbox(
            slide,
            rx + 0.40,
            sub_y + 0.32,
            col_w - 0.72,
            0.60,
            text=desc,
            font_name=FONT_SANS,
            font_size=10.4,
            color=C_MUTED,
            line_spacing=1.14,
            margin_lr=0.0,
            margin_tb=0.01,
        )
        sub_y += 1.07

    # Dolny ciemny pasek ze standardami kryptograficznymi
    add_card(slide, M_LEFT, 6.02, CONTENT_W, 0.68, fill=C_INK, border=C_INK)
    add_textbox(
        slide,
        M_LEFT + 0.20,
        6.14,
        CONTENT_W - 0.40,
        0.44,
        text="AES-256-GCM (AEAD)   •   WINDOWS DPAPI   •   NTFS ACL   •   HKDF-SHA256   •   ANTI-ROLLBACK   •   ZERO PUBLICZNYCH PORTÓW",
        font_name=FONT_MONO,
        font_size=9.5,
        bold=True,
        color=C_COBALT_TINT,
        align=PP_ALIGN.CENTER,
        valign=MSO_ANCHOR.MIDDLE,
        margin_lr=0.0,
    )


# =============================================================================
# SLAJD 9 — ARCHITEKTURA SERWERÓW (CO, GDZIE PRZECHOWUJEMY I JAK CHRONIMY)
# =============================================================================

def build_slide_09(prs: Presentation, logo_bytes: bytes) -> None:
    slide = prs.slides.add_slide(prs.slide_layouts[6])
    add_slide_chrome(
        slide,
        9,
        "09 // ARCHITEKTURA SERWERÓW",
        "Architektura serwerów: gdzie i jak chronimy dane",
        "CLOUDFLARE EDGE",
        logo_bytes,
    )

    services = [
        (
            "BRAMA API EDGE",
            1.58,
            "Cloudflare Workers (zsa-os-billing-v8)",
            C_COBALT,
            [
                ("Bezserwerowa brama HTTPS: ", "TLS 1.2/1.3, przypięty host PinnedCloudHost w kliencie, ścisły CORS i limit 64 KB dla ładunków JSON."),
                ("Zero sekretów w kodzie: ", "wyłącznie szyfrowane Wrangler Secrets — klucze prywatne ECDSA oraz sekrety TOTP i Stripe."),
            ],
            "TLS 1.2/1.3  •  PINNED HOST  •  CORS + 64 KB JSON  •  WRANGLER SECRETS",
        ),
        (
            "BAZA RELACYJNA D1",
            1.78,
            "Cloudflare D1 SQLite (ZSA_DB)",
            C_EMERALD,
            [
                ("Pseudonimizowany zakres: ", "profile account:<librusHash>, statusy stanowisk (fleet:*), aktywność 24h (TTL 86400s), testy, alerty, apelacje i audyt /admin."),
                ("Szyfrowanie at-rest: ", "wrażliwe rekordy chronione AES-256-GCM (ENC1:, losowe 12B IV + 128-bit tag, klucz HKDF-SHA256)."),
            ],
            "ENC1: AES-256-GCM  •  12B IV + 128-BIT TAG  •  HKDF-SHA256  •  TTL 86400S",
        ),
        (
            "PAMIĘĆ ULOTNA KV",
            1.68,
            "Cloudflare KV (ZSA_KV)",
            C_INK,
            [
                ("Tymczasowy bufor ZET: ", "większe pliki binarne (>500 KB do 24 MB) z automatycznym kasowaniem TTL (15 min Free / 24h PRO)."),
                ("Ochrona sesji i anty-abuse: ", "blokady brute-force (5 błędów = 15 min), anti-replay TOTP i lista unieważnionych tokenów (revoked_token:*)."),
            ],
            "ZET >500 KB–24 MB  •  AUTO-TTL 15M/24H  •  BRUTE-FORCE 5/15M  •  REVOCATION",
        ),
        (
            "OTA CDN + PŁATNOŚCI",
            1.92,
            "GitHub Releases CDN + Stripe PCI-DSS",
            C_COBALT,
            [
                ("Aktualizacje OTA (CDN-first): ", "dystrybucja bez limitu API w pracowni z kryptograficzną weryfikacją SHA-256 (version.json + asset.digest)."),
                ("Zewnętrzny operator płatności: ", "obsługa transakcji przez certyfikowany Stripe PCI-DSS — ZSA OS nigdy nie widzi danych kart."),
            ],
            "CDN-FIRST OTA  •  SHA-256 DIGEST  •  STRIPE PCI-DSS  •  ZERO DANYCH KART",
        ),
    ]

    gap_x = 0.27
    gap_y = 0.24
    cw = (CONTENT_W - gap_x) / 2.0  # 5.881"
    ch = 2.50
    start_y = 1.46

    for idx, (pill_txt, pill_w, title, accent, bullets, spec) in enumerate(services):
        r = idx // 2
        c = idx % 2
        cx = M_LEFT + c * (cw + gap_x)
        cy = start_y + r * (ch + gap_y)

        add_card(slide, cx, cy, cw, ch, top_accent=accent, top_accent_pt=3.8)
        add_pill(
            slide,
            cx + 0.22,
            cy + 0.16,
            pill_w,
            0.25,
            text=pill_txt,
            fill=C_COBALT_TINT if accent == C_COBALT else (C_EMERALD_TINT if accent == C_EMERALD else C_PAPER),
            text_color=accent,
            border=accent,
            font_size=8.3,
        )
        add_textbox(
            slide,
            cx + 0.22,
            cy + 0.46,
            cw - 0.44,
            0.34,
            text=title,
            font_name=FONT_SANS,
            font_size=14.6,
            bold=True,
            color=C_INK,
            margin_lr=0.0,
        )
        add_bullets(
            slide,
            cx + 0.22,
            cy + 0.84,
            cw - 0.44,
            1.26,
            bullets,
            bullet_color=accent,
            font_size=10.7,
            line_spacing=1.15,
            space_after_pt=5.0,
        )
        add_rect(slide, cx + 0.01, cy + ch - 0.34, cw - 0.02, 0.33, fill=C_PAPER, border=None)
        add_hline(slide, cx + 0.01, cy + ch - 0.34, cw - 0.02, color=C_RULE_SOFT, pt=0.7)
        add_textbox(
            slide,
            cx + 0.22,
            cy + ch - 0.32,
            cw - 0.44,
            0.29,
            text=spec,
            font_name=FONT_MONO,
            font_size=8.1,
            bold=True,
            color=C_MUTED,
            valign=MSO_ANCHOR.MIDDLE,
            margin_lr=0.0,
        )


# =============================================================================
# SLAJD 10 — CZY KAŻDY MOŻE WYSŁAĆ COŚ DO BAZY? (NIE — 4 BARIERY)
# =============================================================================

def build_slide_10(prs: Presentation, logo_bytes: bytes) -> None:
    slide = prs.slides.add_slide(prs.slide_layouts[6])
    add_slide_chrome(
        slide,
        10,
        "10 // INTEGRALNOŚĆ I ODPORNOŚĆ API",
        "Czy każdy użytkownik może wysłać coś do bazy?",
        "ZERO INJECTION",
        logo_bytes,
        badge_fill=C_CRIMSON_TINT,
        badge_color=C_CRIMSON,
    )

    # Lewy mocny blok odpowiedzi: NIE
    vx, vy, vw, vh = M_LEFT, 1.48, 3.72, 5.20
    add_card(slide, vx, vy, vw, vh, fill=C_INK, border=C_INK, top_accent=C_CRIMSON, top_accent_pt=5.0)

    add_pill(
        slide,
        vx + 0.26,
        vy + 0.28,
        2.30,
        0.28,
        text="ODPOWIEDŹ TECHNICZNA",
        fill=C_CRIMSON,
        text_color=C_WHITE,
        border=None,
        font_size=8.6,
    )
    add_textbox(
        slide,
        vx + 0.26,
        vy + 0.68,
        vw - 0.52,
        1.08,
        text="NIE.",
        font_name=FONT_SANS,
        font_size=52.0,
        bold=True,
        color=C_WHITE,
        line_spacing=1.0,
        margin_lr=0.0,
    )
    add_hline(slide, vx + 0.26, vy + 1.84, 1.60, color=C_CRIMSON, pt=2.0)
    add_textbox(
        slide,
        vx + 0.26,
        vy + 2.02,
        vw - 0.52,
        1.60,
        text=(
            "Żaden użytkownik nie ma bezpośredniego dostępu do bazy danych "
            "i nie może wstrzyknąć fałszywych wpisów ani zmienić cudzych wyników."
        ),
        font_name=FONT_SANS,
        font_size=13.2,
        color=C_COBALT_TINT,
        line_spacing=1.28,
        margin_lr=0.0,
    )

    # Mini ramka podsumowująca wewnątrz lewego panelu
    add_card(slide, vx + 0.26, vy + 3.86, vw - 0.52, 1.04, fill=C_INK_DARK_BOX, border=C_MUTED, border_pt=0.75)
    add_textbox(
        slide,
        vx + 0.40,
        vy + 3.98,
        vw - 0.80,
        0.80,
        text="Każde żądanie musi przejść 4 niezależne bariery weryfikacji kryptograficznej i logicznej.",
        font_name=FONT_MONO,
        font_size=9.5,
        color=C_WHITE,
        line_spacing=1.25,
        valign=MSO_ANCHOR.MIDDLE,
        margin_lr=0.0,
    )

    # Prawa kolumna — 4 numerowane bariery ochrony
    barriers = [
        (
            "01",
            "Kryptograficzny podpis żądań (HMAC-SHA256)",
            "Każde stanowisko podpisuje zapytanie nagłówkiem X-ZSA-Signature oraz znacznikiem czasu (timestamp), co blokuje podszywanie się i ataki powtórzeniowe (replay attack).",
            C_COBALT,
        ),
        (
            "02",
            "Bramka API (Cloudflare Worker)",
            "Ścisła walidacja schematów danych, limitowanie ruchu (rate limiting) oraz wyłącznie zapytania parametryzowane — 100% odporność na ataki SQL Injection.",
            C_EMERALD,
        ),
        (
            "03",
            "Rygorystyczny podział ról (RBAC)",
            "Uczeń nie może uruchamiać akcji nauczyciela ani administratora — panele /teacher i /admin wymagają oddzielnych, weryfikowanych tokenów Bearer oraz 2FA.",
            C_INK,
        ),
        (
            "04",
            "Integralność płatności i licencji",
            "Aktywacja planów następuje wyłącznie po kryptograficznej weryfikacji podpisu webhooka Stripe lub podpisu klucza licencyjnego ECDSA (P-256).",
            C_COBALT,
        ),
    ]

    bx = vx + vw + 0.28
    bw = CONTENT_W - vw - 0.28  # 8.033"
    bh = 1.17
    bgap = 0.173
    by = 1.48

    for num, title, desc, accent in barriers:
        add_card(slide, bx, by, bw, bh, fill=C_SHEET, border=C_BORDER, left_accent=accent, left_accent_pt=4.5)
        # Numer bariery
        num_box = add_rect(slide, bx + 0.22, by + 0.22, 0.56, 0.72, fill=accent, border=None)
        tf_n = num_box.text_frame
        tf_n.vertical_anchor = MSO_ANCHOR.MIDDLE
        p_n = tf_n.paragraphs[0]
        p_n.alignment = PP_ALIGN.CENTER
        r_n = p_n.add_run()
        r_n.text = num
        r_n.font.name = FONT_MONO
        r_n.font.size = Pt(15.0)
        r_n.font.bold = True
        r_n.font.color.rgb = C_WHITE

        add_textbox(
            slide,
            bx + 0.94,
            by + 0.14,
            bw - 1.14,
            0.30,
            text=title,
            font_name=FONT_SANS,
            font_size=14.0,
            bold=True,
            color=C_INK,
            margin_lr=0.0,
        )
        add_textbox(
            slide,
            bx + 0.94,
            by + 0.46,
            bw - 1.14,
            0.62,
            text=desc,
            font_name=FONT_SANS,
            font_size=11.3,
            color=C_MUTED,
            line_spacing=1.18,
            margin_lr=0.0,
        )
        by += bh + bgap


# =============================================================================
# SLAJD 11 — EKOSYSTEM APLIKACJI ZSA (SIATKA 2×2)
# =============================================================================

def build_slide_11(prs: Presentation, logo_bytes: bytes) -> None:
    slide = prs.slides.add_slide(prs.slide_layouts[6])
    add_slide_chrome(
        slide,
        11,
        "11 // EKOSYSTEM APLIKACJI",
        "Ekosystem aplikacji ZSA w jednej platformie",
        "4 APLIKACJE",
        logo_bytes,
    )

    apps = [
        (
            "ZET",
            "TRANSFER PLIKÓW",
            "ZET — Szybkie przesyłanie plików",
            C_COBALT,
            [
                ("Proste łączenie urządzeń: ", "przesyłanie plików PC ↔ PC oraz Telefon ↔ PC za pomocą 6-cyfrowego kodu lub kodu QR."),
                ("Bezpieczeństwo i szybkość: ", "szyfrowanie AES-256 oraz bezpośredni tryb LAN Turbo Direct w sieci szkolnej."),
            ],
            "PC ↔ PC  •  TELEFON ↔ PC  •  AES-256  •  LAN TURBO DIRECT",
        ),
        (
            "ZC",
            "KOMUNIKATOR SZKOLNY",
            "ZCord — Bezpieczna współpraca klasy",
            C_EMERALD,
            [
                ("Prywatność rozmów: ", "prywatne pokoje z szyfrowaniem E2EE (AES-256-GCM) oraz dedykowana Tablica Klasy."),
                ("Wsparcie nauki programowania: ", "kolorowanie składni kodu (SQL, PHP, C#, JS) i pokój wspólnej nauki Pomodoro."),
            ],
            "E2EE AES-256-GCM  •  TABLICA KLASY  •  SQL / PHP / C# / JS",
        ),
        (
            "AI",
            "ASYSTENT NAUKI",
            "ZAS AI — Wsparcie przedmiotów zawodowych",
            C_INK,
            [
                ("Skupiony na egzaminach: ", "asystent zaprojektowany specjalnie pod kierunki techniczne (INF.03 / INF.04)."),
                ("Niezależność od sieci: ", "działa również w trybie offline — dostępny także bez połączenia z internetem."),
            ],
            "INF.03 / INF.04  •  TRYB OFFLINE  •  NAUKA KROK PO KROKU",
        ),
        (
            "ST",
            "MODUŁY I TABLICA",
            "ZSA Store & ZTV — Sklep i komunikacja",
            C_COBALT,
            [
                ("Modularny sklep szkolny: ", "aplikacje pobierane są na żądanie z obowiązkową weryfikacją sumy SHA-256."),
                ("Szkolna informacja: ", "wbudowana tablica ogłoszeń i kanał informacyjny ZTV dla całej pracowni."),
            ],
            "ON-DEMAND  •  WERYFIKACJA SHA-256  •  KANAŁ ZTV",
        ),
    ]

    gap_x = 0.27
    gap_y = 0.26
    cw = (CONTENT_W - gap_x) / 2.0
    ch = 2.47
    start_y = 1.48

    for idx, (mono_icon, tag, title, accent, bullets, spec) in enumerate(apps):
        r = idx // 2
        c = idx % 2
        cx = M_LEFT + c * (cw + gap_x)
        cy = start_y + r * (ch + gap_y)

        add_card(slide, cx, cy, cw, ch, top_accent=accent, top_accent_pt=3.8)

        # Geometryczny monogram aplikacji
        icon_box = add_rect(slide, cx + 0.22, cy + 0.20, 0.56, 0.56, fill=accent, border=None)
        tf_i = icon_box.text_frame
        tf_i.vertical_anchor = MSO_ANCHOR.MIDDLE
        p_i = tf_i.paragraphs[0]
        p_i.alignment = PP_ALIGN.CENTER
        r_i = p_i.add_run()
        r_i.text = mono_icon
        r_i.font.name = FONT_MONO
        r_i.font.size = Pt(13.5)
        r_i.font.bold = True
        r_i.font.color.rgb = C_WHITE

        add_textbox(
            slide,
            cx + 0.90,
            cy + 0.18,
            cw - 1.12,
            0.22,
            text=tag,
            font_name=FONT_MONO,
            font_size=8.8,
            bold=True,
            color=accent,
            margin_lr=0.0,
        )
        add_textbox(
            slide,
            cx + 0.90,
            cy + 0.42,
            cw - 1.12,
            0.34,
            text=title,
            font_name=FONT_SANS,
            font_size=14.8,
            bold=True,
            color=C_INK,
            margin_lr=0.0,
        )
        add_bullets(
            slide,
            cx + 0.22,
            cy + 0.90,
            cw - 0.44,
            1.14,
            bullets,
            bullet_color=accent,
            font_size=11.6,
            space_after_pt=6.0,
        )
        add_rect(slide, cx + 0.01, cy + ch - 0.34, cw - 0.02, 0.33, fill=C_PAPER, border=None)
        add_hline(slide, cx + 0.01, cy + ch - 0.34, cw - 0.02, color=C_RULE_SOFT, pt=0.7)
        add_textbox(
            slide,
            cx + 0.22,
            cy + ch - 0.32,
            cw - 0.44,
            0.29,
            text=spec,
            font_name=FONT_MONO,
            font_size=8.4,
            bold=True,
            color=C_MUTED,
            valign=MSO_ANCHOR.MIDDLE,
            margin_lr=0.0,
        )


# =============================================================================
# SLAJD 12 — MODEL SUBSKRYPCJI I TRYB WDROŻENIA DLA SZKOŁY
# =============================================================================

def build_slide_12(prs: Presentation, logo_bytes: bytes) -> None:
    slide = prs.slides.add_slide(prs.slide_layouts[6])
    add_slide_chrome(
        slide,
        12,
        "12 // SUBSKRYPCJE I TRYB SZKOLNY",
        "Model subskrypcji oraz czysty tryb wdrożenia dla szkoły",
        "ELASTYCZNE PLANY",
        logo_bytes,
    )

    # Pasek 4 planów ekosystemu
    tiers = [
        ("FREE", "Plan podstawowy", "Rdzeń ZSA OS, interfejs Indeks oraz podstawowe narzędzia nauki.", C_MUTED, C_SHEET),
        ("ZSA PREMIUM", "Plan rozszerzony", "Dodatkowe możliwości narzędziowe, personalizacja i szerszy dostęp do aplikacji.", C_COBALT, C_SHEET),
        ("ZSA MAX", "Plan zaawansowany", "Rozszerzone limity, pełniejsze funkcje AI i zaawansowane moduły ekosystemu.", C_INK, C_SHEET),
        ("ZSA ULTRA", "All-in-One", "Pełny pakiet funkcji — obejmuje również ZET PRO oraz ZCord MAX.", C_EMERALD, C_EMERALD_TINT),
    ]

    t_gap = 0.22
    t_w = (CONTENT_W - 3 * t_gap) / 4.0  # 2.843"
    t_y = 1.46
    t_h = 1.56

    for i, (name, sub, desc, accent, bg_fill) in enumerate(tiers):
        tx = M_LEFT + i * (t_w + t_gap)
        add_card(
            slide,
            tx,
            t_y,
            t_w,
            t_h,
            fill=bg_fill,
            border=accent if bg_fill != C_SHEET else C_BORDER,
            top_accent=accent,
            top_accent_pt=3.8,
        )
        add_textbox(
            slide,
            tx + 0.18,
            t_y + 0.16,
            t_w - 0.36,
            0.28,
            text=name,
            font_name=FONT_MONO,
            font_size=11.0,
            bold=True,
            color=accent,
            margin_lr=0.0,
        )
        add_textbox(
            slide,
            tx + 0.18,
            t_y + 0.44,
            t_w - 0.36,
            0.32,
            text=sub,
            font_name=FONT_SANS,
            font_size=12.5,
            bold=True,
            color=C_INK,
            margin_lr=0.0,
        )
        add_textbox(
            slide,
            tx + 0.18,
            t_y + 0.78,
            t_w - 0.36,
            0.70,
            text=desc,
            font_name=FONT_SANS,
            font_size=10.5,
            color=C_MUTED if bg_fill == C_SHEET else C_INK,
            line_spacing=1.18,
            margin_lr=0.0,
        )

    # Wyróżniony baner: Tryb edukacyjny / Demo dla placówki
    add_card(
        slide,
        M_LEFT,
        3.20,
        CONTENT_W,
        0.74,
        fill=C_INK,
        border=C_INK,
        left_accent=C_EMERALD,
        left_accent_pt=6.0,
    )
    tb_m = slide.shapes.add_textbox(
        Inches(M_LEFT + 0.28), Inches(3.26), Inches(CONTENT_W - 0.50), Inches(0.62)
    )
    disable_shadow(tb_m)
    tf_m = tb_m.text_frame
    tf_m.word_wrap = True
    tf_m.vertical_anchor = MSO_ANCHOR.MIDDLE
    add_rich_paragraph(
        tf_m,
        [
            ("TRYB DLA SZKOŁY / DEMO:  ", True, C_EMERALD_TINT, FONT_MONO),
            (
                "Placówka otrzymuje czysty tryb edukacyjny — bez reklam i bez elementów rozrywkowych, w pełni dostosowany do wymagań lekcji.",
                False,
                C_WHITE,
                FONT_SANS,
            ),
        ],
        first=True,
        font_size=12.6,
        space_after_pt=0.0,
    )

    # Etykieta sekcji dolnej
    add_textbox(
        slide,
        M_LEFT,
        4.12,
        CONTENT_W,
        0.24,
        text="JAK ZREALIZOWANO TO TECHNICZNIE",
        font_name=FONT_MONO,
        font_size=9.5,
        bold=True,
        color=C_COBALT,
        margin_lr=0.0,
    )

    # 3 karty realizacji technicznej
    tech_cards = [
        (
            "PŁATNOŚCI STRIPE",
            "Bezpieczne płatności i webhooki",
            C_COBALT,
            [
                ("Popularne metody: ", "obsługa kart płatniczych oraz szybkich przelewów Przelewy24."),
                ("Pełna automatyzacja: ", "podpisany kryptograficznie webhook aktualizuje uprawnienia w chmurze."),
            ],
        ),
        (
            "KRYPTOGRAFIA LICENCJI",
            "Klucze ECDSA (P-256)",
            C_EMERALD,
            [
                ("Odporność na fałszerstwa: ", "klucze podpisywane krzywą eliptyczną ECDSA (P-256)."),
                ("Weryfikacja hybrydowa: ", "sprawdzane zarówno lokalnie (offline), jak i online w API."),
            ],
        ),
        (
            "MOTYWACJA UCZNIÓW",
            "Opcjonalne ZSA Coins",
            C_INK,
            [
                ("Szkolna ekonomia: ", "opcjonalny mechanizm grywalizacji pod pełną kontrolą placówki."),
                ("Nagrody za wiedzę: ", "uczniowie zdobywają punkty za dobre wyniki w testach."),
            ],
        ),
    ]

    b_gap = 0.27
    b_w = (CONTENT_W - 2 * b_gap) / 3.0
    b_y = 4.44
    b_h = 2.26

    for i, (kicker, title, accent, bullets) in enumerate(tech_cards):
        bx = M_LEFT + i * (b_w + b_gap)
        add_card(slide, bx, b_y, b_w, b_h, top_accent=accent, top_accent_pt=3.5)
        add_textbox(
            slide,
            bx + 0.20,
            b_y + 0.16,
            b_w - 0.40,
            0.22,
            text=kicker,
            font_name=FONT_MONO,
            font_size=8.8,
            bold=True,
            color=accent,
            margin_lr=0.0,
        )
        add_textbox(
            slide,
            bx + 0.20,
            b_y + 0.40,
            b_w - 0.40,
            0.34,
            text=title,
            font_name=FONT_SANS,
            font_size=14.2,
            bold=True,
            color=C_INK,
            margin_lr=0.0,
        )
        add_bullets(
            slide,
            bx + 0.20,
            b_y + 0.82,
            b_w - 0.40,
            b_h - 0.94,
            bullets,
            bullet_color=accent,
            font_size=11.3,
            space_after_pt=6.0,
        )


# =============================================================================
# SLAJD 13 — JĘZYKI PROGRAMOWANIA I STOS TECHNOLOGICZNY
# =============================================================================

def build_slide_13(prs: Presentation, logo_bytes: bytes) -> None:
    slide = prs.slides.add_slide(prs.slide_layouts[6])
    add_slide_chrome(
        slide,
        13,
        "13 // STOS TECHNOLOGICZNY",
        "Języki programowania i zastosowane technologie",
        "TECH STACK",
        logo_bytes,
    )

    # Nagłówek tabeli
    col1_w = 3.25
    col2_w = 2.78
    col3_w = CONTENT_W - col1_w - col2_w  # 6.003"
    hdr_y = 1.48
    hdr_h = 0.40

    add_rect(slide, M_LEFT, hdr_y, CONTENT_W, hdr_h, fill=C_INK, border=None)
    headers = [
        (M_LEFT + 0.22, col1_w - 0.26, "JĘZYK / PLATFORMA"),
        (M_LEFT + col1_w + 0.14, col2_w - 0.22, "MODUŁY SYSTEMU"),
        (M_LEFT + col1_w + col2_w + 0.14, col3_w - 0.26, "DO CZEGO ZOSTAŁ UŻYTY"),
    ]
    for hx, hw, htxt in headers:
        add_textbox(
            slide,
            hx,
            hdr_y + 0.04,
            hw,
            hdr_h - 0.08,
            text=htxt,
            font_name=FONT_MONO,
            font_size=9.2,
            bold=True,
            color=C_WHITE,
            valign=MSO_ANCHOR.MIDDLE,
            margin_lr=0.0,
        )

    rows = [
        (
            "C# (.NET 10)\n+ WPF / XAML",
            "ZsaOs.Core, ZsaOs.Shell,\nZsaBar, Instalator",
            (
                "Rdzeń systemu, natywna powłoka Windows (ZsaBar, Alt+Tab, Win+Tab, instalator), "
                "kryptografia (AES-256-GCM, DPAPI, ECDSA) oraz niskopoziomowe wywołania Win32 API "
                "(P/Invoke: Job Objects, PrintWindow, WorkArea)."
            ),
            C_COBALT,
        ),
        (
            "HTML5 + CSS3\n+ JavaScript (ES6+)",
            "Microsoft WebView2:\nZSA Hub, Testy, ZSA Net,\nZET, ZCord, ZAS",
            (
                "Lekkie, nowoczesne i responsywne interfejsy aplikacji edukacyjnych osadzane natywnie "
                "w oknach desktopowych za pomocą silnika Microsoft WebView2."
            ),
            C_EMERALD,
        ),
        (
            "JavaScript (Edge)\n+ SQL (SQLite)",
            "Cloudflare Workers,\nCloudflare D1, KV",
            (
                "Bezserwerowy backend chmurowy Edge, panele webowe /teacher i /admin, "
                "kryptografia serwerowa (HMAC-SHA256, HKDF-SHA256) oraz obsługa webhooków Stripe."
            ),
            C_INK,
        ),
        (
            "PowerShell\n+ SHA-256 Tooling",
            "Build, Pakowanie,\nAktualizacje OTA",
            (
                "Automatyzacja budowania wydań, generowanie kryptograficznych sum kontrolnych SHA-256 "
                "oraz obsługa bezpiecznych, weryfikowanych aktualizacji OTA."
            ),
            C_COBALT,
        ),
    ]

    row_y = hdr_y + hdr_h + 0.12
    row_h = 1.09
    row_gap = 0.11

    for idx, (lang, mods, usage, accent) in enumerate(rows):
        bg = C_SHEET if idx % 2 == 0 else C_SHEET_ALT
        add_card(slide, M_LEFT, row_y, CONTENT_W, row_h, fill=bg, border=C_BORDER, left_accent=accent, left_accent_pt=4.5)

        # Pionowe subtelne separatory kolumn
        add_rect(slide, M_LEFT + col1_w, row_y + 0.14, 0.012, row_h - 0.28, fill=C_RULE_SOFT, border=None)
        add_rect(slide, M_LEFT + col1_w + col2_w, row_y + 0.14, 0.012, row_h - 0.28, fill=C_RULE_SOFT, border=None)

        add_textbox(
            slide,
            M_LEFT + 0.22,
            row_y + 0.10,
            col1_w - 0.30,
            row_h - 0.20,
            text=lang,
            font_name=FONT_SANS,
            font_size=13.2,
            bold=True,
            color=accent,
            valign=MSO_ANCHOR.MIDDLE,
            line_spacing=1.2,
            margin_lr=0.0,
        )
        add_textbox(
            slide,
            M_LEFT + col1_w + 0.14,
            row_y + 0.10,
            col2_w - 0.24,
            row_h - 0.20,
            text=mods,
            font_name=FONT_MONO,
            font_size=10.0,
            bold=False,
            color=C_INK,
            valign=MSO_ANCHOR.MIDDLE,
            line_spacing=1.22,
            margin_lr=0.0,
        )
        add_textbox(
            slide,
            M_LEFT + col1_w + col2_w + 0.16,
            row_y + 0.08,
            col3_w - 0.30,
            row_h - 0.16,
            text=usage,
            font_name=FONT_SANS,
            font_size=11.4,
            color=C_MUTED,
            valign=MSO_ANCHOR.MIDDLE,
            line_spacing=1.2,
            margin_lr=0.0,
        )
        row_y += row_h + row_gap


# =============================================================================
# SLAJD 14 — SZCZEGÓŁY TECHNICZNE POD MASKĄ ZSA OS
# =============================================================================

def build_slide_14(prs: Presentation, logo_bytes: bytes) -> None:
    slide = prs.slides.add_slide(prs.slide_layouts[6])
    add_slide_chrome(
        slide,
        14,
        "14 // INŻYNIERIA SYSTEMU",
        "Szczegóły techniczne pod maską ZSA OS",
        "DEEP TECH",
        logo_bytes,
    )

    deep_cards = [
        (
            "01",
            "SEJF LOKALNY",
            "Sejf ZSA_VAULT_V2 (state.zsadb)",
            C_COBALT,
            [
                ("Efemeryczny klucz i AEAD: ", "unikalny losowy klucz 256-bit przy każdym zapisie + AES-256-GCM z AAD (plik + odcisk sprzętowy PC + epoka)."),
                ("Ochrona systemu i pamięci: ", "pieczęć Windows DPAPI, rejestr Anti-Rollback oraz natychmiastowe zerowanie pamięci (ZeroMemory)."),
            ],
            "ZSA_VAULT_V2  •  256-BIT PER-WRITE  •  DPAPI + AAD  •  ZEROMEMORY",
        ),
        (
            "02",
            "PROTOKÓŁ SIECIOWY",
            "SecureCloudHttpClient (HMAC + TLS)",
            C_EMERALD,
            [
                ("Kanoniczny podpis żądania: ", "HMAC-SHA256(METHOD + PATH + TIMESTAMP ±5m + NONCE 16B + SHA256(BODY)) dla każdego wywołania z PC."),
                ("Utwardzony transport: ", "wymuszony TLS 1.2/1.3 na przypiętym hoście oraz opcjonalna blokada systemowego proxy (ochrona przed MITM)."),
            ],
            "HMAC-SHA256  •  NONCE 16B  •  WINDOW ±5M  •  TLS 1.2/1.3  •  ANTI-MITM",
        ),
        (
            "03",
            "NATYWNE WIN32 API",
            "Integracja Win32 — zero zmian w Windows",
            C_INK,
            [
                ("Powłoka i podglądy okien: ", "SPI_SETWORKAREA rezerwuje przestrzeń ZsaBar, a PrintWindow dostarcza żywe podglądy w Alt+Tab i Win+Tab."),
                ("Piaskownica i kontrola skrótów: ", "Job Objects (KILL_ON_JOB_CLOSE dla Incognito 2.0) oraz hak WH_KEYBOARD_LL z awaryjnym wyjściem 2FA."),
            ],
            "SPI_SETWORKAREA  •  PRINTWINDOW  •  JOB OBJECTS  •  WH_KEYBOARD_LL",
        ),
        (
            "04",
            "JAKOŚĆ I NIEZAWODNOŚĆ",
            "Testy automatyczne i niezawodne OTA",
            C_COBALT,
            [
                ("Pokrycie testami: ", "269 testów automatycznych (xUnit) weryfikujących kryptografię, polityki bezpieczeństwa i logikę rdzenia."),
                ("Bezpieczne aktualizacje i setup: ", "atomowe OTA (detached self-updater z 5× retry), zamykanie starszej instancji i pełny backup Windows."),
            ],
            "269 TESTÓW XUNIT  •  DETACHED OTA 5× RETRY  •  AUTO-BACKUP WINDOWS",
        ),
    ]

    gap_x = 0.27
    gap_y = 0.24
    cw = (CONTENT_W - gap_x) / 2.0  # 5.881"
    ch = 2.50
    start_y = 1.46

    for idx, (code, tag, title, accent, bullets, spec) in enumerate(deep_cards):
        r = idx // 2
        c = idx % 2
        cx = M_LEFT + c * (cw + gap_x)
        cy = start_y + r * (ch + gap_y)

        add_card(slide, cx, cy, cw, ch, top_accent=accent, top_accent_pt=3.8)

        # Geometryczny numer modułu
        code_box = add_rect(slide, cx + 0.22, cy + 0.18, 0.52, 0.52, fill=accent, border=None)
        tf_c = code_box.text_frame
        tf_c.vertical_anchor = MSO_ANCHOR.MIDDLE
        p_c = tf_c.paragraphs[0]
        p_c.alignment = PP_ALIGN.CENTER
        r_c = p_c.add_run()
        r_c.text = code
        r_c.font.name = FONT_MONO
        r_c.font.size = Pt(13.0)
        r_c.font.bold = True
        r_c.font.color.rgb = C_WHITE

        add_textbox(
            slide,
            cx + 0.86,
            cy + 0.16,
            cw - 1.08,
            0.22,
            text=tag,
            font_name=FONT_MONO,
            font_size=8.6,
            bold=True,
            color=accent,
            margin_lr=0.0,
        )
        add_textbox(
            slide,
            cx + 0.86,
            cy + 0.39,
            cw - 1.08,
            0.34,
            text=title,
            font_name=FONT_SANS,
            font_size=14.4,
            bold=True,
            color=C_INK,
            margin_lr=0.0,
        )
        add_bullets(
            slide,
            cx + 0.22,
            cy + 0.84,
            cw - 0.44,
            1.26,
            bullets,
            bullet_color=accent,
            font_size=10.7,
            line_spacing=1.15,
            space_after_pt=5.0,
        )
        add_rect(slide, cx + 0.01, cy + ch - 0.34, cw - 0.02, 0.33, fill=C_PAPER, border=None)
        add_hline(slide, cx + 0.01, cy + ch - 0.34, cw - 0.02, color=C_RULE_SOFT, pt=0.7)
        add_textbox(
            slide,
            cx + 0.22,
            cy + ch - 0.32,
            cw - 0.44,
            0.29,
            text=spec,
            font_name=FONT_MONO,
            font_size=8.1,
            bold=True,
            color=C_MUTED,
            valign=MSO_ANCHOR.MIDDLE,
            margin_lr=0.0,
        )


# =============================================================================
# SLAJD 15 — LICENCJONOWANIE, WDROŻENIE I ROZWÓJ (PODSUMOWANIE)
# =============================================================================

def build_slide_15(prs: Presentation, logo_bytes: bytes) -> None:
    slide = prs.slides.add_slide(prs.slide_layouts[6])
    add_slide_chrome(
        slide,
        15,
        "15 // LICENCJONOWANIE I PODSUMOWANIE",
        "Licencjonowanie, wdrożenie i dalszy rozwój",
        "PODSUMOWANIE",
        logo_bytes,
        badge_fill=C_EMERALD_TINT,
        badge_color=C_EMERALD,
        left_margin=0.76,
        top_strip=False,
    )

    # Architektoniczny pionowy pas na lewej krawędzi (klamra z Slajdem 1)
    add_rect(slide, 0.0, 0.0, 0.28, SLIDE_H, fill=C_COBALT, border=None)
    add_rect(slide, 0.42, 0.0, 0.014, SLIDE_H, fill=C_BORDER, border=None)

    left_x = 0.76
    usable_w = SLIDE_W - left_x - M_RIGHT  # 11.923"
    top_y = 1.46
    card_h = 3.24
    gap = 0.28
    lw = 6.20
    rw = usable_w - lw - gap  # 5.443"

    # Lewa karta — Licencje: prosto i legalnie
    add_card(slide, left_x, top_y, lw, card_h, top_accent=C_EMERALD, top_accent_pt=4.0)
    add_pill(
        slide,
        left_x + 0.24,
        top_y + 0.20,
        2.55,
        0.28,
        text="LICENCJE — PROSTO I LEGALNIE",
        fill=C_EMERALD_TINT,
        text_color=C_EMERALD,
        border=C_EMERALD,
        font_size=8.6,
    )
    add_textbox(
        slide,
        left_x + 0.24,
        top_y + 0.56,
        lw - 0.48,
        0.38,
        text="Brak dodatkowych opłat zewnętrznych",
        font_name=FONT_SANS,
        font_size=16.5,
        bold=True,
        color=C_INK,
        margin_lr=0.0,
    )
    add_bullets(
        slide,
        left_x + 0.24,
        top_y + 1.04,
        lw - 0.48,
        2.06,
        [
            ("Bez płatnych licencji firm trzecich: ", "ZSA OS działa na istniejącej licencji Windows w szkolnej pracowni oraz bezpłatnych komponentach .NET i WebView2."),
            ("Jedynym wymogiem do wdrożenia ZSA OS w szkole jest zgoda autora systemu — ", "projekt autorski udostępniany na warunkach uzgodnionych bezpośrednio z placówką."),
        ],
        bullet_color=C_EMERALD,
        font_size=12.4,
        space_after_pt=12.0,
    )

    # Prawa karta — Dalszy rozwój i wsparcie
    rx = left_x + lw + gap
    add_card(slide, rx, top_y, rw, card_h, top_accent=C_COBALT, top_accent_pt=4.0)
    add_pill(
        slide,
        rx + 0.24,
        top_y + 0.20,
        2.35,
        0.28,
        text="WSPARCIE I AKTYWNY ROZWÓJ",
        fill=C_COBALT_TINT,
        text_color=C_COBALT,
        border=C_COBALT,
        font_size=8.6,
    )
    add_textbox(
        slide,
        rx + 0.24,
        top_y + 0.56,
        rw - 0.48,
        0.38,
        text="Stała opieka nad pracownią",
        font_name=FONT_SANS,
        font_size=16.5,
        bold=True,
        color=C_INK,
        margin_lr=0.0,
    )
    add_bullets(
        slide,
        rx + 0.24,
        top_y + 1.04,
        rw - 0.48,
        2.06,
        [
            ("Wsparcie techniczne autora: ", "pomoc przy pilotażu, wdrożeniu i bieżącej konfiguracji."),
            ("Dopasowanie do nauczycieli: ", "możliwość rozwijania funkcji i modułów testowych pod potrzeby szkoły."),
            ("Kolejne aktualizacje OTA: ", "ciągły rozwój bezpieczeństwa i wydajności w aktywnym cyklu wydawniczym."),
        ],
        bullet_color=C_COBALT,
        font_size=12.0,
        space_after_pt=8.5,
    )

    # Wyrazisty baner zamykający z firmowym logo ZSA OS
    close_y = 4.96
    close_h = 1.76
    add_card(
        slide,
        left_x,
        close_y,
        usable_w,
        close_h,
        fill=C_SHEET,
        border=C_COBALT,
        border_pt=1.25,
        left_accent=C_COBALT,
        left_accent_pt=8.0,
    )
    # Logo po lewej stronie banera
    add_logo(slide, logo_bytes, left_x + 0.48, close_y + 0.28, w=1.72)
    # Separator pionowy
    add_rect(slide, left_x + 2.52, close_y + 0.26, 0.014, close_h - 0.52, fill=C_BORDER, border=None)

    add_textbox(
        slide,
        left_x + 2.84,
        close_y + 0.26,
        usable_w - 3.12,
        0.54,
        text="Dziękuję za uwagę — ZSA OS 9.4.3",
        font_name=FONT_SANS,
        font_size=26.0,
        bold=True,
        color=C_INK,
        margin_lr=0.0,
    )
    add_textbox(
        slide,
        left_x + 2.84,
        close_y + 0.84,
        usable_w - 3.12,
        0.34,
        text="Bezpieczna nakładka edukacyjna na Windows 10/11 • Gotowa na pilotaż w pracowni komputerowej",
        font_name=FONT_SANS,
        font_size=12.8,
        color=C_MUTED,
        margin_lr=0.0,
    )
    add_textbox(
        slide,
        left_x + 2.84,
        close_y + 1.24,
        usable_w - 3.12,
        0.28,
        text="ZSA OS 9.4.3   •   WINDOWS 10/11   •   100% ODWRACALNA INSTALACJA   •   AES-256-GCM + HMAC + DPAPI",
        font_name=FONT_MONO,
        font_size=9.2,
        bold=True,
        color=C_COBALT,
        margin_lr=0.0,
    )


# =============================================================================
# GENEROWANIE I WERYFIKACJA
# =============================================================================

def build_presentation(output_path: Path) -> None:
    prs = Presentation()
    prs.slide_width = Inches(SLIDE_W)
    prs.slide_height = Inches(SLIDE_H)

    logo_cobalt = render_zsa_logo_png(fill_rgba=(0x26, 0x48, 0xC7, 255), target_size=(600, 420), supersample=4)

    builders = [
        build_slide_01,
        build_slide_02,
        build_slide_03,
        build_slide_04,
        build_slide_05,
        build_slide_06,
        build_slide_07,
        build_slide_08,
        build_slide_09,
        build_slide_10,
        build_slide_11,
        build_slide_12,
        build_slide_13,
        build_slide_14,
        build_slide_15,
    ]
    for fn in builders:
        fn(prs, logo_cobalt)

    output_path.parent.mkdir(parents=True, exist_ok=True)
    prs.save(str(output_path))


_TT_FONT_CACHE: dict[tuple[str, bool, bool, int], ImageFont.FreeTypeFont] = {}
_AUDIT_DPI = 288.0  # 4x 72pt for high-precision TrueType width measurement


def _load_tt_font(font_name: str, bold: bool, italic: bool, size_pt: float) -> ImageFont.FreeTypeFont:
    size_px = max(8, int(round(size_pt * (_AUDIT_DPI / 72.0))))
    key = (font_name.lower(), bold, italic, size_px)
    if key in _TT_FONT_CACHE:
        return _TT_FONT_CACHE[key]

    fonts_dir = Path("C:/Windows/Fonts")
    fname = font_name.lower()
    if "consolas" in fname:
        if bold and italic:
            candidates = ["consolaz.ttf", "consolab.ttf", "consola.ttf"]
        elif bold:
            candidates = ["consolab.ttf", "consola.ttf"]
        elif italic:
            candidates = ["consolai.ttf", "consola.ttf"]
        else:
            candidates = ["consola.ttf"]
    else:
        if bold and italic:
            candidates = ["segoeuiz.ttf", "segoeuib.ttf", "segoeui.ttf"]
        elif bold:
            candidates = ["segoeuib.ttf", "segoeui.ttf"]
        elif italic:
            candidates = ["segoeuii.ttf", "segoeui.ttf"]
        else:
            candidates = ["segoeui.ttf"]

    chosen: Path | None = None
    for cand in candidates:
        p = fonts_dir / cand
        if p.exists():
            chosen = p
            break
    assert chosen is not None, f"Nie znaleziono czcionki TrueType dla {font_name} w {fonts_dir}"
    fnt = ImageFont.truetype(str(chosen), size=size_px)
    _TT_FONT_CACHE[key] = fnt
    return fnt


def _measure_text_frame_tt(shape) -> tuple[bool, float, float, float, float]:
    """
    Mierzy dokładny układ tekstu z użyciem metryk TrueType (PIL ImageFont).
    Zwraca: (word_wrap, max_line_w_in, avail_w_in, total_h_in, avail_h_in).
    """
    tf = shape.text_frame
    w_in = shape.width / 914400.0
    h_in = shape.height / 914400.0
    ml = (tf.margin_left / 914400.0) if tf.margin_left is not None else 0.1
    mr = (tf.margin_right / 914400.0) if tf.margin_right is not None else 0.1
    mt = (tf.margin_top / 914400.0) if tf.margin_top is not None else 0.05
    mb = (tf.margin_bottom / 914400.0) if tf.margin_bottom is not None else 0.05

    avail_w = max(0.05, w_in - ml - mr)
    avail_h = max(0.05, h_in - mt - mb)
    wrap = tf.word_wrap is not False

    max_line_w = 0.0
    total_h_pt = 0.0

    for p_idx, p in enumerate(tf.paragraphs):
        runs = list(p.runs)
        if not runs:
            continue
        p_ls = p.line_spacing if isinstance(p.line_spacing, (int, float)) else 1.0
        p_sb = (p.space_before.pt if p.space_before is not None else 0.0) if p_idx > 0 else 0.0
        p_sa = (p.space_after.pt if p.space_after is not None else 0.0) if p_idx < len(tf.paragraphs) - 1 else 0.0

        # Budujemy strumień tokenów (fragment, width_in, size_pt, is_newline)
        tokens: list[tuple[str, float, float, bool]] = []
        p_max_pt = 0.0
        for r in runs:
            txt = r.text or ""
            if not txt:
                continue
            r_name = r.font.name or FONT_SANS
            r_pt = r.font.size.pt if r.font.size is not None else 12.0
            r_bold = bool(r.font.bold)
            r_italic = bool(r.font.italic)
            p_max_pt = max(p_max_pt, r_pt)
            fnt = _load_tt_font(r_name, r_bold, r_italic, r_pt)

            parts = txt.split("\n")
            for pi, part in enumerate(parts):
                if pi > 0:
                    tokens.append(("\n", 0.0, r_pt, True))
                if not wrap:
                    w_px = fnt.getlength(part)
                    tokens.append((part, w_px / _AUDIT_DPI, r_pt, False))
                else:
                    # Podział z zachowaniem spacji
                    buf = ""
                    for ch in part:
                        buf += ch
                        if ch in (" ", "\t"):
                            w_px = fnt.getlength(buf)
                            tokens.append((buf, w_px / _AUDIT_DPI, r_pt, False))
                            buf = ""
                    if buf:
                        w_px = fnt.getlength(buf)
                        tokens.append((buf, w_px / _AUDIT_DPI, r_pt, False))

        if not tokens:
            continue

        line_count = 1
        cur_w = 0.0
        for tok, tw, _tpt, is_nl in tokens:
            if is_nl:
                max_line_w = max(max_line_w, cur_w)
                line_count += 1
                cur_w = 0.0
                continue
            if not wrap:
                cur_w += tw
                continue
            if cur_w > 0.0 and cur_w + tw > avail_w + 0.005:
                max_line_w = max(max_line_w, cur_w)
                line_count += 1
                cur_w = tw if tok.strip() else 0.0
            else:
                cur_w += tw
        max_line_w = max(max_line_w, cur_w)

        # Naturalna wysokość linii PowerPoint/Segoe UI ~ 1.18 * em-size * line_spacing
        line_h_pt = p_max_pt * 1.18 * p_ls
        total_h_pt += p_sb + line_count * line_h_pt + p_sa

    total_h_in = total_h_pt / 72.0
    return wrap, max_line_w, avail_w, total_h_in, avail_h


def verify_presentation(pptx_path: Path) -> dict[str, object]:
    prs = Presentation(str(pptx_path))
    assert len(prs.slides) == TOTAL_SLIDES, f"Oczekiwano {TOTAL_SLIDES} slajdów, jest {len(prs.slides)}"

    w_in = prs.slide_width / 914400.0
    h_in = prs.slide_height / 914400.0
    assert abs(w_in - SLIDE_W) < 0.01, f"Nieprawidłowa szerokość: {w_in}"
    assert abs(h_in - SLIDE_H) < 0.01, f"Nieprawidłowa wysokość: {h_in}"

    forbidden_substrings = ["AT MANS", "Łomża Edition", "Ã", "Å", "Ä™", "Ä‡", "Ĺ‚", "â€"]
    slide_summaries: list[str] = []
    out_of_bounds: list[str] = []
    pill_clips: list[str] = []
    text_overflows: list[str] = []
    text_overlaps: list[str] = []
    total_shapes = 0

    for idx, slide in enumerate(prs.slides, start=1):
        texts: list[str] = []
        text_boxes: list[tuple[str, float, float, float, float, str]] = []
        for shape in slide.shapes:
            total_shapes += 1
            left = shape.left / 914400.0
            top = shape.top / 914400.0
            right = (shape.left + shape.width) / 914400.0
            bottom = (shape.top + shape.height) / 914400.0
            if left < -0.01 or top < -0.01 or right > SLIDE_W + 0.02 or bottom > SLIDE_H + 0.02:
                out_of_bounds.append(
                    f"Slajd {idx:02d} ({shape.name}): [{left:.2f}, {top:.2f}] -> [{right:.2f}, {bottom:.2f}]"
                )
            if shape.has_text_frame:
                txt = shape.text_frame.text.strip()
                if txt:
                    texts.append(txt)
                    snippet = txt.replace("\n", " ")[:48]
                    text_boxes.append((shape.name, left, top, right, bottom, snippet))
                    wrap, max_lw, avail_w, tot_h, avail_h = _measure_text_frame_tt(shape)
                    if not wrap and max_lw > avail_w + 0.02:
                        pill_clips.append(
                            f"Slajd {idx:02d} pill '{snippet}': szerokość {max_lw:.3f}\" > dostępna {avail_w:.3f}\""
                        )
                    if wrap and tot_h > avail_h + 0.05:
                        text_overflows.append(
                            f"Slajd {idx:02d} box '{snippet}': wysokość {tot_h:.3f}\" > dostępna {avail_h:.3f}\""
                        )

        # Weryfikacja nakładania się bloków tekstowych
        for i in range(len(text_boxes)):
            n1, l1, t1, r1, b1, s1 = text_boxes[i]
            for j in range(i + 1, len(text_boxes)):
                n2, l2, t2, r2, b2, s2 = text_boxes[j]
                ix = min(r1, r2) - max(l1, l2)
                iy = min(b1, b2) - max(t1, t2)
                if ix > 0.02 and iy > 0.02:
                    text_overlaps.append(
                        f"Slajd {idx:02d} nakładanie ({ix:.2f}\"x{iy:.2f}\"): '{s1}' <-> '{s2}'"
                    )

        joined = "\n".join(texts)
        assert len(texts) >= 4, f"Slajd {idx} ma zbyt mało treści ({len(texts)} bloków)."
        expected_footer = f"{idx:02d} / {TOTAL_SLIDES:02d}"
        assert expected_footer in joined, f"Slajd {idx} nie zawiera numeru stopki '{expected_footer}'"
        for bad in forbidden_substrings:
            assert bad.lower() not in joined.lower(), f"Wykryto niedozwolony ciąg '{bad}' na slajdzie {idx}"
        slide_summaries.append(f"Slajd {idx:02d}: {len(texts)} bloków tekstu, {len(slide.shapes)} kształtów")

    assert not out_of_bounds, "Elementy poza granicami slajdu:\n" + "\n".join(out_of_bounds)
    assert not pill_clips, "Przycięte etykiety (pill clips):\n" + "\n".join(pill_clips)
    assert not text_overflows, "Przepełnienie tekstu (text overflows):\n" + "\n".join(text_overflows)
    assert not text_overlaps, "Nakładające się pola tekstowe:\n" + "\n".join(text_overlaps)

    return {
        "slides": len(prs.slides),
        "dimensions": f'{w_in:.3f}" x {h_in:.3f}"',
        "total_shapes": total_shapes,
        "size_bytes": pptx_path.stat().st_size,
        "summaries": slide_summaries,
        "out_of_bounds": len(out_of_bounds),
        "pill_clips": len(pill_clips),
        "text_overflows": len(text_overflows),
        "text_overlaps": len(text_overlaps),
    }


def main() -> int:
    script_path = Path(__file__).resolve()
    repo_root = script_path.parent.parent        # .../zsa-os
    workspace_root = repo_root.parent            # .../Новая папка (4)

    docs_output = repo_root / "docs" / "ZSA_OS_Prezentacja_9.4.3.pptx"
    root_copy = workspace_root / "ZSA_OS_Prezentacja_9.4.3.pptx"

    build_presentation(docs_output)
    shutil.copy2(docs_output, root_copy)

    # Weryfikacja obu plików
    res_docs = verify_presentation(docs_output)
    res_root = verify_presentation(root_copy)
    assert docs_output.read_bytes() == root_copy.read_bytes(), "Pliki kopii nie są identyczne!"

    print(f"Wygenerowano: {docs_output} ({res_docs['size_bytes']} B)")
    print(f"Kopia główna: {root_copy} ({res_root['size_bytes']} B)")
    print(f"Wymiary: {res_docs['dimensions']} | Slajdy: {res_docs['slides']} | Kształty: {res_docs['total_shapes']}")
    print(
        f"Audyt TrueType: out_of_bounds={res_docs['out_of_bounds']} | "
        f"pill_clips={res_docs['pill_clips']} | "
        f"text_overflows={res_docs['text_overflows']} | "
        f"text_overlaps={res_docs['text_overlaps']}"
    )
    for line in res_docs["summaries"]:  # type: ignore[union-attr]
        print("  ", line)
    return 0


if __name__ == "__main__":
    sys.exit(main())
