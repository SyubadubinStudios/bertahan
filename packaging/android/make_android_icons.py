"""Builds the Android launcher icons and the Play Store icon from the same art as the desktop icon.

    python packaging/android/make_android_icons.py

Writes src/Bertahan.Android/Resources/mipmap-*/ (legacy + adaptive foreground) and
packaging/android/playstore/icon-512.png.
"""
import os
import sys

from PIL import Image, ImageChops, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "icons"))
import make_icons as mi  # noqa: E402

RES = os.path.join(HERE, "..", "..", "src", "Bertahan.Android", "Resources")
STORE = os.path.join(HERE, "playstore")
DENSITIES = {"mdpi": 1, "hdpi": 1.5, "xhdpi": 2, "xxhdpi": 3, "xxxhdpi": 4}


def sun_head(size, disc_frac):
    """The sun disc with the zombie's head, centred on a transparent square."""
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = size // 2
    r = int(size * disc_frac)
    d.ellipse((c - r, c - r, c + r, c + r), fill=mi.SUN, outline=mi.INK, width=max(2, size // 64))
    face = mi.head()
    s = (r * 2.1) / max(face.width, face.height)
    face = face.resize((int(face.width * s), int(face.height * s)), Image.LANCZOS)
    layer = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    layer.alpha_composite(face, ((size - face.width) // 2, c - r + int(r * 0.22)))
    mask = Image.new("L", (size, size), 0)
    rr = r - max(2, size // 64)
    ImageDraw.Draw(mask).ellipse((c - rr, c - rr, c + rr, c + rr), fill=255)
    layer.putalpha(ImageChops.darker(layer.getchannel("A"), mask))
    img.alpha_composite(layer)
    return img


def full_square(size):
    """Opaque square: night background with the sun head (Play Store and round/legacy fallbacks)."""
    img = Image.new("RGBA", (size, size), mi.NIGHT)
    img.alpha_composite(sun_head(size, 0.40))
    return img


def main():
    legacy = Image.open(os.path.join(HERE, "..", "icons", "bertahan.png")).convert("RGBA")
    # adaptive foreground: 108dp canvas, the safe zone is the inner 66dp circle
    fg = sun_head(1024, 0.28)
    for name, k in DENSITIES.items():
        folder = os.path.join(RES, "mipmap-" + name)
        os.makedirs(folder, exist_ok=True)
        legacy.resize((int(48 * k), int(48 * k)), Image.LANCZOS).save(os.path.join(folder, "ic_launcher.png"))
        rnd = full_square(int(48 * k) * 4).resize((int(48 * k), int(48 * k)), Image.LANCZOS)
        m = Image.new("L", rnd.size, 0)
        ImageDraw.Draw(m).ellipse((0, 0, rnd.width - 1, rnd.height - 1), fill=255)
        rnd.putalpha(m)
        rnd.save(os.path.join(folder, "ic_launcher_round.png"))
        fg.resize((int(108 * k), int(108 * k)), Image.LANCZOS).save(os.path.join(folder, "ic_launcher_foreground.png"))

    anydpi = os.path.join(RES, "mipmap-anydpi-v26")
    os.makedirs(anydpi, exist_ok=True)
    xml = """<?xml version="1.0" encoding="utf-8"?>
<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">
  <background android:drawable="@color/ic_launcher_background" />
  <foreground android:drawable="@mipmap/ic_launcher_foreground" />
</adaptive-icon>
"""
    for n in ("ic_launcher.xml", "ic_launcher_round.xml"):
        with open(os.path.join(anydpi, n), "w", encoding="utf-8", newline="\n") as f:
            f.write(xml)

    os.makedirs(STORE, exist_ok=True)
    full_square(512).save(os.path.join(STORE, "icon-512.png"))
    print("ok")


if __name__ == "__main__":
    main()
