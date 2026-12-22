"""Genera le immagini dell'installer (installer/art) con lo stesso disegno dell'app Android.

    python tools/make-installer-art.py

Richiede Pillow. Le immagini sono nel repository: serve solo se si cambia il disegno.
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parent.parent
FONT = ROOT / "android/app/src/main/res/font/bricolage.ttf"
OUT = ROOT / "installer/art"

BLUE, NAVY, WHITE, AMBER, DIM = "#1F3A93", "#14266B", "#FFFFFF", "#FFC857", "#CBD5FA"
SS = 4  # si disegna quattro volte piu' grande e si riduce: bordi netti senza scalettature


def font(size, weight):
    face = ImageFont.truetype(str(FONT), round(size))
    values = {b"Weight": weight, b"Width": 100, b"Optical size": min(max(size, 12), 96)}
    face.set_variation_by_axes([values.get(a["name"], a["default"]) for a in face.get_variation_axes()])
    return face


def canvas(width, height):
    image = Image.new("RGB", (width * SS, height * SS), BLUE)
    return image, ImageDraw.Draw(image)


def window(draw, box, k):
    """La finestra ambra: la stessa che nell'app sta a cavallo tra i due schermi."""
    x0, y0, x1, y1 = box
    draw.rounded_rectangle(box, radius=6 * k, fill=AMBER)
    for i in range(2):
        cx, cy = x0 + (11 + 9 * i) * k, y0 + 10 * k
        draw.ellipse((cx - 2.5 * k, cy - 2.5 * k, cx + 2.5 * k, cy + 2.5 * k), fill=NAVY)
    for y, length in ((24, 0.62), (35, 0.82), (46, 0.48)):
        draw.line((x0 + 10 * k, y0 + y * k, x0 + 10 * k + (x1 - x0) * length, y0 + y * k), fill=NAVY, width=round(4 * k))


def large(width, height):
    """Barra laterale delle pagine di benvenuto e di fine (riferimento 164x314)."""
    image, draw = canvas(width, height)
    k = width / 164 * SS
    top = (height * SS - 314 * k) / 2

    def p(*v):
        return tuple(n * k + (top if i % 2 else 0) for i, n in enumerate(v))

    line = round(3 * k)
    draw.rounded_rectangle(p(16, 26, 128, 102), radius=7 * k, fill=NAVY, outline=WHITE, width=line)
    draw.line(p(58, 102, 54, 118), fill=WHITE, width=line)
    draw.line(p(86, 102, 90, 118), fill=WHITE, width=line)
    draw.line(p(44, 119, 100, 119), fill=WHITE, width=line)
    draw.rounded_rectangle(p(62, 146, 150, 210), radius=10 * k, fill=NAVY, outline=WHITE, width=line)
    draw.line(p(34, 102, 34, 178, 62, 178), fill=AMBER, width=line, joint="curve")
    window(draw, p(70, 116, 140, 176), k)

    draw.text(p(14, 228), "Monitor", font=font(27 * k, 700), fill=WHITE)
    draw.text(p(14, 254), "Extender", font=font(27 * k, 700), fill=WHITE)
    draw.text(p(14, 287), "di Gioele Mantello", font=font(11.5 * k, 400), fill=DIM)
    return image.resize((width, height), Image.LANCZOS)


def small(size):
    """Riquadro in alto a destra nelle altre pagine."""
    image, draw = canvas(size, size)
    k = size / 55 * SS

    def p(*v):
        return tuple(n * k for n in v)

    draw.rounded_rectangle(p(5, 11, 38, 34), radius=3 * k, fill=NAVY, outline=WHITE, width=round(2 * k))
    draw.line(p(14, 43, 29, 43), fill=WHITE, width=round(2 * k))
    draw.line(p(21.5, 34, 21.5, 43), fill=WHITE, width=round(2 * k))
    draw.rounded_rectangle(p(27, 23, 50, 41), radius=3 * k, fill=AMBER)
    draw.line(p(32, 29, 44, 29), fill=NAVY, width=round(2 * k))
    draw.line(p(32, 35, 41, 35), fill=NAVY, width=round(2 * k))
    return image.resize((size, size), Image.LANCZOS)


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    for w, h in ((164, 314), (246, 459), (328, 604)):
        large(w, h).save(OUT / f"wizard-{w}.bmp")
    for s in (55, 83, 110, 138):
        small(s).save(OUT / f"small-{s}.bmp")
