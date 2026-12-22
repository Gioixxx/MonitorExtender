"""Monta il video promozionale a partire da una registrazione del tablet.

    python tools/make-promo-video.py registrazione.mp4 uscita.mp4

La registrazione e' un `adb shell screenrecord` a 1920x1080: schermata iniziale, collegamento via
cavo, trascinamento. I tempi in SCENES sono quelli della registrazione usata; servono ffmpeg e Pillow.
"""
import importlib.util
import subprocess
import sys
import tempfile
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent


def load(name):
    spec = importlib.util.spec_from_file_location(name.replace("-", "_"), ROOT / f"tools/{name}.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


art, store = load("make-installer-art"), load("make-store-art")
W, H = 1920, 1080
# (inizio, fine, didascalia, copre la barra di stato del tablet)
SCENES = [
    (0.4, 4.4, "Apri l'app: trova il PC da sola", True),
    (5.4, 12.0, "Lo schermo del PC, in diretta sul tablet", False),
    (12.0, 20.0, "Con il cavo USB trascini le finestre col dito", False),
    (20.0, 24.4, "Un tocco sul tablet è un clic sul PC", False),
]


def text(draw, y, content, size, weight=400, fill=art.WHITE):
    draw.text((W / 2, y), content, font=art.font(size, weight), fill=fill, anchor="mm")


def card(lines):
    image = Image.new("RGB", (W, H), art.BLUE)
    draw = ImageDraw.Draw(image)
    for line in lines:
        text(draw, *line)
    return image


def title():
    image = Image.new("RGB", (W, H), art.BLUE)
    image.paste(store.banner(W, 938), (0, 71))
    return image


def frame(caption):
    image = Image.new("RGB", (W, H), art.BLUE)
    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle((188, 24, 1732, 900), radius=36, fill=art.NAVY, outline=art.WHITE, width=5)
    text(draw, 988, caption, 52, 600)
    return image


def ffmpeg(*args):
    subprocess.run(["ffmpeg", "-v", "error", "-y", *map(str, args)], check=True)


def main(source, target):
    features = card([
        (240, "Cavo USB", 76, 700, art.AMBER),
        (340, "Video fino a 1080p e mouse comandato dal tablet", 46),
        (520, "Wi-Fi", 76, 700, art.AMBER),
        (620, "Solo visione, protetta da un PIN", 46),
        (840, "Gratis, senza pubblicità, codice aperto", 46, 400, art.DIM),
    ])
    end = card([
        (340, "MonitorExtender", 110, 700),
        (490, "Scaricalo da GitHub", 52, 400, art.DIM),
        (600, "github.com/Gioixxx/MonitorExtender", 52, 600, art.AMBER),
        (840, "Sviluppata da Gioele Mantello", 40, 400, art.DIM),
    ])
    out = ["-c:v", "libx264", "-preset", "slow", "-crf", "20", "-pix_fmt", "yuv420p", "-r", "30", "-an"]
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        parts = []

        def fades(length):
            return f"fade=t=in:d=0.3:color=0x1F3A93,fade=t=out:st={length - 0.3}:d=0.3:color=0x1F3A93"

        def still(image, length):
            png, mp4 = tmp / f"{len(parts)}.png", tmp / f"{len(parts)}.mp4"
            image.save(png)
            ffmpeg("-loop", 1, "-framerate", 30, "-t", length, "-i", png, "-vf", fades(length), *out, mp4)
            parts.append(mp4)

        still(title(), 3.2)
        for start, stop, caption, cover in SCENES:
            png, mp4 = tmp / f"{len(parts)}.png", tmp / f"{len(parts)}.mp4"
            frame(caption).save(png)
            length = stop - start
            # La barra di stato mostra le icone personali di chi registra: si copre col fondo dell'app.
            bar = "drawbox=x=0:y=0:w=iw:h=58:color=0x25398F:t=fill," if cover else ""
            graph = (f"[1:v]trim={start}:{stop},setpts=PTS-STARTPTS,fps=30,{bar}scale=1520:855[v];"
                     f"[0:v][v]overlay=200:35:shortest=1,{fades(length)}")
            ffmpeg("-loop", 1, "-framerate", 30, "-t", length, "-i", png, "-i", source,
                   "-filter_complex", graph, "-t", length, *out, mp4)
            parts.append(mp4)
        still(features, 4.5)
        still(end, 4.0)

        listing = tmp / "parts.txt"
        listing.write_text("".join(f"file '{p.as_posix()}'\n" for p in parts), encoding="utf-8")
        # Traccia muta: alcuni servizi di pubblicazione rifiutano un video senza audio.
        ffmpeg("-f", "concat", "-safe", 0, "-i", listing, "-f", "lavfi", "-i", "anullsrc=r=48000:cl=stereo",
               "-c:v", "copy", "-c:a", "aac", "-shortest", "-movflags", "+faststart", target)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
