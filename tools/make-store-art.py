"""Genera l'immagine in evidenza del Play Store e l'anteprima social con lo stile dell'app.

    python tools/make-store-art.py
"""
import importlib.util
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
spec = importlib.util.spec_from_file_location("art", ROOT / "tools/make-installer-art.py")
art = importlib.util.module_from_spec(spec)
spec.loader.exec_module(art)


def banner(width, height):
    image, draw = art.canvas(width, height)
    s = art.SS
    k = height / 500 * s

    def p(*v):
        return tuple(n * k for n in v)

    ox = (width * s - 1024 * k) / 2

    def q(*v):
        return tuple(n * k + (ox if i % 2 == 0 else 0) for i, n in enumerate(v))

    line = round(8 * k)
    draw.rounded_rectangle(q(600, 90, 880, 270), radius=14 * k, fill=art.NAVY, outline=art.WHITE, width=line)
    draw.line(q(712, 270, 704, 318), fill=art.WHITE, width=line)
    draw.line(q(768, 270, 776, 318), fill=art.WHITE, width=line)
    draw.line(q(676, 320, 804, 320), fill=art.WHITE, width=line)
    draw.rounded_rectangle(q(812, 220, 976, 380), radius=20 * k, fill=art.NAVY, outline=art.WHITE, width=line)
    draw.line(q(640, 270, 640, 410, 894, 410, 894, 380), fill=art.AMBER, width=line, joint="curve")
    art.window(draw, q(752, 170, 920, 306), 2.6 * k)

    draw.text(q(64, 160), "MonitorExtender", font=art.font(58 * k, 700), fill=art.WHITE)
    draw.text(q(66, 248), "Lo schermo del PC, sul tablet", font=art.font(31 * k, 400), fill=art.DIM)
    draw.text(q(66, 300), "Cavo USB o Wi-Fi", font=art.font(27 * k, 600), fill=art.AMBER)
    return image.resize((width, height), Image.LANCZOS)


if __name__ == "__main__":
    banner(1024, 500).save(ROOT / "docs/store/feature-1024x500.png")
    banner(1280, 640).save(ROOT / "docs/store/social-preview-1280x640.png")
