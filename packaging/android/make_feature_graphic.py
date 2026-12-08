"""Feature graphic for Google Play (1024x500, 24-bit PNG, no alpha): a menu-village render with the logo.

    python packaging/android/make_feature_graphic.py <village-render.png> <out.png>
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
LOGO = os.path.join(HERE, "..", "..", "src", "Bertahan", "Assets", "UI", "logo.png")
W, H = 1024, 500


def main(src, out):
    shot = Image.open(src).convert("RGB")
    # cover-crop the 16:9 render to 1024x500
    s = max(W / shot.width, H / shot.height)
    shot = shot.resize((round(shot.width * s), round(shot.height * s)), Image.LANCZOS)
    x, y = (shot.width - W) // 2, (shot.height - H) // 2
    img = shot.crop((x, y, x + W, y + H)).convert("RGBA")
    # darken the top so the logo reads
    shade = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(shade)
    for row in range(H):
        a = int(150 * max(0.0, 1.0 - row / (H * 0.75)))
        d.line([(0, row), (W, row)], fill=(20, 12, 40, a))
    img.alpha_composite(shade)
    logo = Image.open(LOGO).convert("RGBA")
    k = (W * 0.62) / logo.width
    logo = logo.resize((round(logo.width * k), round(logo.height * k)), Image.LANCZOS)
    glow = Image.new("RGBA", img.size, (0, 0, 0, 0))
    glow.alpha_composite(logo, ((W - logo.width) // 2, 40))
    shadow = Image.new("RGBA", img.size, (0, 0, 0, 0))
    shadow.putalpha(glow.getchannel("A").filter(ImageFilter.GaussianBlur(10)).point(lambda v: v * 0.7))
    img.alpha_composite(shadow)
    img.alpha_composite(glow)
    img.convert("RGB").save(out)
    print("ok", out)


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
