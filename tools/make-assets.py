#!/usr/bin/env python3
"""
Erzeugt das Grafik-Set des Organizers aus SVG-Mastern:

  assets/
    svg/        Master-Dateien (icon, icon-small, side, banner, hero)
    icon/       Organizer.ico (16–256) + PNGs 16…1024
    header/     Banner 1200x300 und 2400x600
    hero/       Hero 1920x1080 und 3840x2160, Seitenbild 400x1000 / 600x1500
    setup/      InnoSetup-Bilder (BMP) für 100 %, 125 %, 150 %, 175 %, 200 %
    msix/       Kachel-/Taskleistenbilder für das MSIX-Paket (scale-*, targetsize-*)
    store/      Bilder für den Store-Eintrag (Logo 1:1, Poster 2:3, Hero 16:9)
  src/Organizer/Assets/
    Organizer.ico, about-side.png / about-side-en.png (600x1500 für den Info-Dialog, deutsch/englisch), logo-256.png

Benötigt: pip install cairosvg pillow
Aufruf:   python tools/make-assets.py
"""
import io
import os
import sys

import cairosvg
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
ASSETS = os.path.join(ROOT, "assets")
APP_ASSETS = os.path.join(ROOT, "src", "Organizer", "Assets")

# In den Mastern stehen die Windows-Schriften; beim Rendern ersetzbar (z. B. unter Linux)
SERIF_MASTER = "Georgia, 'Times New Roman', serif"
SANS_MASTER = "'Segoe UI', Arial, sans-serif"
SERIF_RENDER = os.environ.get("ASSET_SERIF", SERIF_MASTER)
SANS_RENDER = os.environ.get("ASSET_SANS", SANS_MASTER)

TAB_COLORS = ["#9CC3E6", "#F2D873", "#F2AA6B", "#A8D08D", "#E9A6B9", "#BDA8DC"]
CREAM = "#F3E9D2"
GOLD = "#E3C766"

DEFS = """
  <linearGradient id="leather" x1="0" y1="0" x2="0.35" y2="1">
    <stop offset="0" stop-color="#97552F"/><stop offset="0.55" stop-color="#6B3A22"/><stop offset="1" stop-color="#4A2714"/>
  </linearGradient>
  <linearGradient id="paper" x1="0" y1="0" x2="1" y2="0">
    <stop offset="0" stop-color="#E9DEC3"/><stop offset="0.12" stop-color="#FFFDF4"/><stop offset="1" stop-color="#FAF4E4"/>
  </linearGradient>
  <linearGradient id="paperR" x1="0" y1="0" x2="1" y2="0">
    <stop offset="0" stop-color="#E9DEC3"/><stop offset="0.10" stop-color="#FBF6E8"/><stop offset="1" stop-color="#FFFDF6"/>
  </linearGradient>
  <linearGradient id="paperL" x1="0" y1="0" x2="1" y2="0">
    <stop offset="0" stop-color="#FFFDF6"/><stop offset="0.9" stop-color="#FBF6E8"/><stop offset="1" stop-color="#E4D8BD"/>
  </linearGradient>
  <linearGradient id="ring" x1="0" y1="0" x2="0" y2="1">
    <stop offset="0" stop-color="#FFFFFF"/><stop offset="0.45" stop-color="#D0D0D0"/><stop offset="0.8" stop-color="#8E8E8E"/><stop offset="1" stop-color="#DADADA"/>
  </linearGradient>
  <linearGradient id="desk" x1="0" y1="0" x2="0.4" y2="1">
    <stop offset="0" stop-color="#34466A"/><stop offset="1" stop-color="#121A29"/>
  </linearGradient>
  <radialGradient id="glow" cx="0.5" cy="0.25" r="0.7">
    <stop offset="0" stop-color="#6D8BC0" stop-opacity="0.55"/><stop offset="1" stop-color="#6D8BC0" stop-opacity="0"/>
  </radialGradient>
  <radialGradient id="glowLeft" cx="0.18" cy="0.2" r="0.6">
    <stop offset="0" stop-color="#6D8BC0" stop-opacity="0.55"/><stop offset="1" stop-color="#6D8BC0" stop-opacity="0"/>
  </radialGradient>
  <filter id="shadow" x="-30%" y="-30%" width="160%" height="160%">
    <feDropShadow dx="0" dy="6" stdDeviation="8" flood-color="#000" flood-opacity="0.45"/>
  </filter>
  <filter id="softshadow" x="-30%" y="-30%" width="160%" height="160%">
    <feDropShadow dx="0" dy="3" stdDeviation="3" flood-color="#000" flood-opacity="0.35"/>
  </filter>
"""


def binder(simple=False):
    """Ringbuch-Symbol im 256er-Raster."""
    parts = ['<g filter="url(#softshadow)">']
    parts.append('<rect x="22" y="16" width="196" height="226" rx="24" fill="url(#leather)"/>')
    if not simple:
        parts.append('<rect x="31" y="25" width="178" height="208" rx="17" fill="none" stroke="#DDAE7C" '
                     'stroke-opacity="0.55" stroke-width="2.2" stroke-dasharray="7 5"/>')
    # Register
    tabs = TAB_COLORS if not simple else TAB_COLORS[::2]
    tab_h, gap = (24, 6) if not simple else (40, 12)
    y = 44 if not simple else 46
    for c in tabs:
        parts.append(f'<rect x="190" y="{y}" width="{48 if not simple else 50}" height="{tab_h}" rx="7" '
                     f'fill="{c}" stroke="#000" stroke-opacity="0.25" stroke-width="1.5"/>')
        y += tab_h + gap
    # Seite
    parts.append('<rect x="56" y="32" width="152" height="194" rx="9" fill="url(#paper)" stroke="#BFAE86" stroke-width="2"/>')
    if simple:
        parts.append('<rect x="80" y="62" width="96" height="16" rx="8" fill="#3E76B0"/>')
        for ly in (110, 142, 174, 206):
            parts.append(f'<rect x="80" y="{ly - 3}" width="108" height="7" rx="3.5" fill="#BFD3E6"/>')
    else:
        parts.append('<rect x="78" y="52" width="82" height="11" rx="5.5" fill="#3E76B0"/>')
        parts.append('<rect x="78" y="69" width="54" height="7" rx="3.5" fill="#C9BFA8"/>')
        for i, ly in enumerate(range(96, 214, 17)):
            parts.append(f'<line x1="78" y1="{ly}" x2="194" y2="{ly}" stroke="#C8DAEA" stroke-width="2.4" stroke-linecap="round"/>')
        # ein paar "Einträge"
        parts.append('<rect x="78" y="105" width="5" height="12" rx="2" fill="#3E76B0"/>')
        parts.append('<rect x="88" y="107" width="70" height="7" rx="3.5" fill="#8C847A" fill-opacity="0.55"/>')
        parts.append('<rect x="78" y="139" width="5" height="12" rx="2" fill="#4E9A3A"/>')
        parts.append('<rect x="88" y="141" width="88" height="7" rx="3.5" fill="#8C847A" fill-opacity="0.55"/>')
        parts.append('<rect x="78" y="173" width="5" height="12" rx="2" fill="#C0392B"/>')
        parts.append('<rect x="88" y="175" width="56" height="7" rx="3.5" fill="#8C847A" fill-opacity="0.55"/>')
    # Ringe
    ring_ys = [52, 84, 116, 148, 180, 212] if not simple else [64, 128, 192]
    width = 6.5 if not simple else 11
    for ry in ring_ys:
        parts.append(f'<circle cx="68" cy="{ry + 6}" r="{4.5 if not simple else 7}" fill="#4A2E1A"/>')
        parts.append(f'<path d="M68,{ry + 8} C68,{ry - 12} 34,{ry - 12} 34,{ry + 8}" fill="none" stroke="#000" '
                     f'stroke-opacity="0.35" stroke-width="{width}" stroke-linecap="round"/>')
        parts.append(f'<path d="M68,{ry + 6} C68,{ry - 14} 34,{ry - 14} 34,{ry + 6}" fill="none" stroke="url(#ring)" '
                     f'stroke-width="{width}" stroke-linecap="round"/>')
    parts.append('</g>')
    return "\n".join(parts)


def svg(w, h, body, view=None):
    view = view or f"0 0 {w} {h}"
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="{view}">\n'
            f'<defs>{DEFS}</defs>\n{body}\n</svg>\n')


def icon_svg(simple=False):
    return svg(256, 256, binder(simple))


def side_svg(w=400, h=1000, lang="de"):
    """Hochformat-Grafik für Info-Dialog und Setup-Assistent (lang: "de" oder "en")."""
    cx = w / 2
    # Bei gedrungeneren Formaten (z. B. Store-Poster 2:3) alles etwas kleiner setzen
    scale = min(w / 400 * 1.12, h * 0.42 / 256)
    bx = cx - 128 * scale
    by = h * (0.11 if h / w >= 2.2 else 0.08)
    title_y = by + 256 * scale + h * 0.12
    body = [f'<rect width="{w}" height="{h}" fill="url(#desk)"/>',
            f'<rect width="{w}" height="{h}" fill="url(#glow)"/>']
    # dezentes Kalenderraster
    step = w / 7
    grid_top = title_y + h * 0.20
    for i in range(1, 7):
        body.append(f'<line x1="{i * step:.1f}" y1="{grid_top:.1f}" x2="{i * step:.1f}" y2="{h}" stroke="#FFFFFF" stroke-opacity="0.05" stroke-width="1.5"/>')
    yy = grid_top
    while yy < h:
        body.append(f'<line x1="0" y1="{yy:.1f}" x2="{w}" y2="{yy:.1f}" stroke="#FFFFFF" stroke-opacity="0.05" stroke-width="1.5"/>')
        yy += step
    body.append(f'<g transform="translate({bx:.1f},{by:.1f}) scale({scale:.3f})" filter="url(#shadow)">{binder()}</g>')
    fs = min(w * 0.17, h * 0.10)
    body.append(f'<text x="{cx}" y="{title_y:.1f}" text-anchor="middle" font-family="{SERIF_MASTER}" '
                f'font-style="italic" font-size="{fs:.1f}" fill="{CREAM}">Organizer</text>')
    body.append(f'<line x1="{cx - w * 0.2:.1f}" y1="{title_y + fs * 0.42:.1f}" x2="{cx + w * 0.2:.1f}" '
                f'y2="{title_y + fs * 0.42:.1f}" stroke="{GOLD}" stroke-width="{w * 0.006:.2f}" stroke-linecap="round"/>')
    tag = (["Calendar · To Do", "Addresses · Planner", "Notepad · Anniversaries"] if lang == "en"
           else ["Termine · Aufgaben", "Adressen · Planer", "Notizbuch · Jahrestage"])
    ts = min(w * 0.055, h * 0.033)
    for i, t in enumerate(tag):
        body.append(f'<text x="{cx}" y="{title_y + fs * 0.42 + ts * (2.0 + i * 1.45):.1f}" text-anchor="middle" '
                    f'font-family="{SANS_MASTER}" font-size="{ts:.1f}" fill="#C9BFA8">{t}</text>')
    # Registerfarben unten
    tw, th, gap = w * 0.09, w * 0.03, w * 0.025
    total = len(TAB_COLORS) * tw + (len(TAB_COLORS) - 1) * gap
    x = cx - total / 2
    for c in TAB_COLORS:
        body.append(f'<rect x="{x:.1f}" y="{h - h * 0.06:.1f}" width="{tw:.1f}" height="{th:.1f}" rx="{th / 2:.1f}" fill="{c}"/>')
        x += tw + gap
    return svg(w, h, "\n".join(body))


def banner_svg(w=1200, h=300):
    body = [f'<rect width="{w}" height="{h}" fill="url(#desk)"/>',
            f'<rect width="{w}" height="{h}" fill="url(#glowLeft)"/>']
    s = h / 256 * 0.86
    body.append(f'<g transform="translate({h * 0.22:.1f},{h * 0.06:.1f}) scale({s:.3f})" filter="url(#shadow)">{binder()}</g>')
    tx = h * 0.22 + 256 * s + h * 0.18
    body.append(f'<text x="{tx:.1f}" y="{h * 0.52:.1f}" font-family="{SERIF_MASTER}" font-style="italic" '
                f'font-size="{h * 0.32:.1f}" fill="{CREAM}">Organizer</text>')
    body.append(f'<text x="{tx + 4:.1f}" y="{h * 0.70:.1f}" font-family="{SANS_MASTER}" font-size="{h * 0.085:.1f}" '
                f'fill="#C9BFA8">Ihr Ringbuch für Termine, Aufgaben, Adressen und Notizen</text>')
    seg = w / len(TAB_COLORS)
    for i, c in enumerate(TAB_COLORS):
        body.append(f'<rect x="{i * seg:.1f}" y="{h - h * 0.035:.1f}" width="{seg + 1:.1f}" height="{h * 0.035:.1f}" fill="{c}"/>')
    return svg(w, h, "\n".join(body))


def hero_svg(w=1920, h=1080):
    """Aufgeschlagenes Ringbuch auf dem Schreibtisch."""
    body = [f'<rect width="{w}" height="{h}" fill="url(#desk)"/>', f'<rect width="{w}" height="{h}" fill="url(#glow)"/>']
    body.append(f'<text x="{w / 2}" y="150" text-anchor="middle" font-family="{SERIF_MASTER}" font-style="italic" '
                f'font-size="104" fill="{CREAM}">Organizer</text>')
    body.append(f'<line x1="{w / 2 - 170}" y1="186" x2="{w / 2 + 170}" y2="186" stroke="{GOLD}" stroke-width="4" stroke-linecap="round"/>')
    # Einband
    x0, y0, x1, y1 = 330, 250, 1590, 980
    body.append('<g filter="url(#shadow)">')
    body.append(f'<rect x="{x0}" y="{y0}" width="{x1 - x0}" height="{y1 - y0}" rx="34" fill="url(#leather)"/>')
    body.append(f'<rect x="{x0 + 12}" y="{y0 + 12}" width="{x1 - x0 - 24}" height="{y1 - y0 - 24}" rx="26" fill="none" '
                f'stroke="#DDAE7C" stroke-opacity="0.5" stroke-width="2.5" stroke-dasharray="9 7"/>')
    # Register rechts
    ty = y0 + 70
    for c in TAB_COLORS:
        body.append(f'<rect x="{x1 - 70}" y="{ty}" width="120" height="68" rx="14" fill="{c}" stroke="#000" stroke-opacity="0.25" stroke-width="2"/>')
        ty += 80
    # Seiten
    mid = (x0 + x1) / 2 - 20
    lx, rx = x0 + 40, mid + 34
    py0, py1 = y0 + 34, y1 - 34
    pw = mid - 34 - lx
    body.append(f'<rect x="{lx}" y="{py0}" width="{pw}" height="{py1 - py0}" rx="12" fill="url(#paperL)" stroke="#C5B793" stroke-width="2"/>')
    body.append(f'<rect x="{rx}" y="{py0}" width="{pw}" height="{py1 - py0}" rx="12" fill="url(#paperR)" stroke="#C5B793" stroke-width="2"/>')
    body.append(f'<rect x="{mid - 34}" y="{py0}" width="68" height="{py1 - py0}" fill="#3A2213"/>')
    # Inhalt: Wochenkalender
    days = [("Montag", 3), ("Dienstag", 2), ("Mittwoch", 2), ("Donnerstag", 1), ("Freitag", 3), ("Samstag", 1)]
    colors = ["#3E76B0", "#4E9A3A", "#C0392B", "#E08A2C", "#B0486A", "#8C8C8C"]
    def page(x, items, start_num):
        out = [f'<text x="{x + 36}" y="{py0 + 62}" font-family="{SERIF_MASTER}" font-style="italic" font-size="34" fill="#2C2A26">'
               f'{"Oktober 2026" if start_num == 26 else "KW 44"}</text>',
               f'<rect x="{x + 36}" y="{py0 + 78}" width="{pw - 72}" height="3" fill="#3E76B0"/>']
        rowh = (py1 - py0 - 120) / len(items)
        for i, (name, n) in enumerate(items):
            top = py0 + 100 + i * rowh
            out.append(f'<text x="{x + 36}" y="{top + 40}" font-family="{SERIF_MASTER}" font-size="38" fill="#2C2A26">{start_num + i}</text>')
            out.append(f'<text x="{x + 92}" y="{top + 38}" font-family="{SANS_MASTER}" font-size="20" font-weight="600" fill="#7A7263">{name}</text>')
            for k in range(n):
                ey = top + 58 + k * 30
                c = colors[(i * 2 + k) % len(colors)]
                out.append(f'<rect x="{x + 40}" y="{ey}" width="6" height="20" rx="3" fill="{c}"/>')
                out.append(f'<rect x="{x + 56}" y="{ey + 6}" width="{(pw - 160) * (0.45 + 0.15 * ((i + k) % 3)):.0f}" height="9" rx="4.5" fill="#8C847A" fill-opacity="0.5"/>')
            out.append(f'<line x1="{x + 36}" y1="{top + rowh - 6}" x2="{x + pw - 36}" y2="{top + rowh - 6}" stroke="#D9CFB8" stroke-width="2"/>')
        return out
    body += page(lx, days[:3], 26)
    body += page(rx, days[3:], 29)
    # Ringe
    for ry in range(py0 + 50, py1 - 20, 64):
        body.append(f'<circle cx="{mid - 46}" cy="{ry + 10}" r="7" fill="#4A2E1A"/>')
        body.append(f'<circle cx="{mid + 46}" cy="{ry + 10}" r="7" fill="#4A2E1A"/>')
        body.append(f'<path d="M{mid - 46},{ry + 13} C{mid - 46},{ry - 22} {mid + 46},{ry - 22} {mid + 46},{ry + 13}" fill="none" '
                    f'stroke="#000" stroke-opacity="0.35" stroke-width="10" stroke-linecap="round"/>')
        body.append(f'<path d="M{mid - 46},{ry + 10} C{mid - 46},{ry - 25} {mid + 46},{ry - 25} {mid + 46},{ry + 10}" fill="none" '
                    f'stroke="url(#ring)" stroke-width="10" stroke-linecap="round"/>')
    body.append('</g>')
    body.append(f'<text x="{w / 2}" y="{h - 40}" text-anchor="middle" font-family="{SANS_MASTER}" font-size="30" fill="#C9BFA8">'
                'Termine · Aufgaben · Adressen · Planer · Notizbuch · Jahrestage</text>')
    return svg(w, h, "\n".join(body))


# ------------------------------------------------------------------ Rendern

def for_render(svg_text):
    return svg_text.replace(SERIF_MASTER, SERIF_RENDER).replace(SANS_MASTER, SANS_RENDER)


def render(svg_text, width, height):
    png = cairosvg.svg2png(bytestring=for_render(svg_text).encode("utf-8"), output_width=width, output_height=height)
    return Image.open(io.BytesIO(png)).convert("RGBA")


def save_png(img, *path):
    full = os.path.join(*path)
    os.makedirs(os.path.dirname(full), exist_ok=True)
    img.save(full, optimize=True)
    return full


def save_bmp(img, *path, background=(255, 255, 255)):
    full = os.path.join(*path)
    os.makedirs(os.path.dirname(full), exist_ok=True)
    flat = Image.new("RGB", img.size, background)
    flat.paste(img, mask=img.split()[3])
    flat.save(full, format="BMP")
    return full


# ------------------------------------------------------------------ MSIX / Microsoft Store

SCALES = (100, 125, 150, 200, 400)


def icon_on_canvas(masters, cw, ch, fraction):
    """Symbol mittig auf transparenter Fläche; fraction = Anteil der kürzeren Seite."""
    s = max(8, round(min(cw, ch) * fraction))
    canvas = Image.new("RGBA", (cw, ch), (0, 0, 0, 0))
    icon = render(masters["icon-small.svg"] if s <= 32 else masters["icon.svg"], s, s)
    canvas.paste(icon, ((cw - s) // 2, (ch - s) // 2), icon)
    return canvas


def make_msix_images(masters):
    """
    Bilder für das MSIX-Paket mit Skalierungs- und Zielgrößen-Varianten
    (werden über resources.pri aufgelöst, siehe Organizer.csproj → Target _PackMsix).
    """
    out = os.path.join(ASSETS, "msix")
    os.makedirs(out, exist_ok=True)
    for f in os.listdir(out):
        os.remove(os.path.join(out, f))

    def scaled(name, base_w, base_h, fraction):
        for sc in SCALES:
            w, h = round(base_w * sc / 100), round(base_h * sc / 100)
            save_png(icon_on_canvas(masters, w, h, fraction), out, f"{name}.scale-{sc}.png")

    scaled("StoreLogo", 50, 50, 1.0)
    scaled("Square44x44Logo", 44, 44, 1.0)
    scaled("Square150x150Logo", 150, 150, 0.62)
    scaled("Wide310x150Logo", 310, 150, 0.62)
    scaled("SmallTile", 71, 71, 0.70)
    scaled("LargeTile", 310, 310, 0.55)

    # Taskleiste, Startmenü, Explorer: Zielgrößen ohne Hintergrundplatte
    for size in (16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 256):
        img = icon_on_canvas(masters, size, size, 1.0)
        save_png(img, out, f"Square44x44Logo.targetsize-{size}.png")
        save_png(img, out, f"Square44x44Logo.targetsize-{size}_altform-unplated.png")
        save_png(img, out, f"Square44x44Logo.targetsize-{size}_altform-lightunplated.png")


def make_store_listing(masters):
    """Bilder für den Store-Eintrag in Partner Center (werden dort manuell hochgeladen)."""
    out = os.path.join(ASSETS, "store")
    save_png(render(masters["icon.svg"], 300, 300), out, "logo-1x1-300.png")
    save_png(render(masters["icon.svg"], 1080, 1080), out, "logo-1x1-1080.png")
    save_png(render(side_svg(400, 600), 720, 1080), out, "poster-2x3-720x1080.png")
    save_png(render(side_svg(400, 600), 1440, 2160), out, "poster-2x3-1440x2160.png")
    save_png(render(masters["hero.svg"], 1920, 1080), out, "hero-16x9-1920x1080.png")
    save_png(render(masters["hero.svg"], 3840, 2160), out, "hero-16x9-3840x2160.png")


def main():
    masters = {
        "icon.svg": icon_svg(),
        "icon-small.svg": icon_svg(simple=True),
        "side.svg": side_svg(),
        "side-en.svg": side_svg(lang="en"),
        "banner.svg": banner_svg(),
        "hero.svg": hero_svg(),
    }
    for name, text in masters.items():
        path = os.path.join(ASSETS, "svg", name)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "w", encoding="utf-8") as f:
            f.write(text)

    # Icons: bis 32 px die vereinfachte Variante (bessere Lesbarkeit)
    icons = {}
    for size in (16, 20, 24, 32, 40, 48, 64, 128, 256, 512, 1024):
        icons[size] = render(masters["icon-small.svg"] if size <= 32 else masters["icon.svg"], size, size)
        save_png(icons[size], ASSETS, "icon", f"organizer-{size}.png")
    ico_sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    ico_path = os.path.join(ASSETS, "icon", "Organizer.ico")
    icons[256].save(ico_path, format="ICO", sizes=[(s, s) for s in ico_sizes],
                    append_images=[icons[s] for s in ico_sizes if s != 256])

    # Header / Hero
    save_png(render(masters["banner.svg"], 1200, 300), ASSETS, "header", "banner-1200x300.png")
    save_png(render(masters["banner.svg"], 2400, 600), ASSETS, "header", "banner-2400x600.png")
    save_png(render(masters["hero.svg"], 1920, 1080), ASSETS, "hero", "hero-1920x1080.png")
    save_png(render(masters["hero.svg"], 3840, 2160), ASSETS, "hero", "hero-3840x2160.png")
    side2 = render(masters["side.svg"], 400, 1000)
    side3 = render(masters["side.svg"], 600, 1500)
    save_png(side2, ASSETS, "hero", "side-400x1000.png")
    save_png(side3, ASSETS, "hero", "side-600x1500.png")

    # InnoSetup: großes Assistentenbild (164x314 bei 100 %) und kleines Bild (55x55 bei 100 %)
    for pct, (w, h), (sw, sh) in [(100, (164, 314), (55, 55)), (125, (192, 386), (64, 68)),
                                  (150, (246, 459), (83, 80)), (175, (273, 556), (92, 97)),
                                  (200, (328, 604), (110, 106))]:
        wiz = render(side_svg(400, round(400 * h / w)), w, h)
        save_bmp(wiz, ASSETS, "setup", f"wizard-{pct}.bmp")
        small = Image.new("RGBA", (sw, sh), (255, 255, 255, 0))
        s = min(sw, sh)
        small.paste(render(masters["icon.svg"] if s > 40 else masters["icon-small.svg"], s, s),
                    ((sw - s) // 2, (sh - s) // 2))
        save_bmp(small, ASSETS, "setup", f"wizard-small-{pct}.bmp")

    # In die Anwendung
    os.makedirs(APP_ASSETS, exist_ok=True)
    icons[256].save(os.path.join(APP_ASSETS, "Organizer.ico"), format="ICO", sizes=[(s, s) for s in ico_sizes],
                    append_images=[icons[s] for s in ico_sizes if s != 256])
    save_png(side3, APP_ASSETS, "about-side.png")
    # englische Fassung für das Info-Fenster (Oberflächensprache Englisch)
    save_png(render(masters["side-en.svg"], 600, 1500), APP_ASSETS, "about-side-en.png")
    save_png(icons[256], APP_ASSETS, "logo-256.png")
    make_msix_images(masters)
    make_store_listing(masters)
    print("Assets erzeugt in", ASSETS, "und", APP_ASSETS)


if __name__ == "__main__":
    sys.exit(main())
