"""Draws the VuneStrap icon (a V shaped like a tail fin) and writes the .ico files and README logo. Needs Pillow."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
TOP, BOTTOM = (45, 178, 170), (10, 92, 94)


def curve(p0, c1, c2, p1, n=60):
    return [tuple((1-t)**3*a + 3*(1-t)**2*t*b + 3*(1-t)*t*t*c + t**3*d for a, b, c, d in zip(p0, c1, c2, p1))
            for t in (i / n for i in range(n + 1))]


def fin(small):
    # 100x100 box. The small version is wider and blunter so the V survives at 16px.
    tip, base, notch = ((14, 22), (50, 84), (50, 53)) if not small else ((10, 18), (50, 90), (50, 52))
    left = curve(tip, (17, 50), (32, 74), base) + curve(base, base, notch, notch, 2)
    inner = curve(notch, (43, 38), (31, 27), tip)
    half = left + inner
    return [half, [(100 - x, y) for x, y in half]]


def render(size):
    k = 8 if size <= 64 else 4
    s, small = size * k, size <= 32
    pad = 0 if small else round(s * 0.045)
    box, r = (pad, pad, s - pad - 1, s - pad - 1), (s - 2 * pad) * (0.20 if small else 0.235)
    grad = Image.linear_gradient("L").resize((s, s))
    body = Image.composite(Image.new("RGB", (s, s), BOTTOM), Image.new("RGB", (s, s), TOP), grad).convert("RGBA")
    mask = Image.new("L", (s, s)); ImageDraw.Draw(mask).rounded_rectangle(box, r, fill=255)
    out = Image.new("RGBA", (s, s)); out.paste(body, mask=mask)
    mark = Image.new("L", (s, s)); d = ImageDraw.Draw(mark); inset = 0.0 if small else 0.09
    for poly in fin(small):
        d.polygon([(s * (inset + (1 - 2 * inset) * x / 100), s * (inset + (1 - 2 * inset) * y / 100)) for x, y in poly], fill=255)
    if not small:
        shade = mark.filter(ImageFilter.GaussianBlur(s * 0.018))
        dark = Image.new("RGBA", (s, s), (0, 40, 42, 0)); dark.putalpha(shade.point(lambda v: v * 70 // 255))
        shifted = Image.new("RGBA", (s, s)); shifted.paste(dark, (0, round(s * 0.014)))
        out = Image.composite(Image.alpha_composite(out, shifted), out, mask)
    white = Image.composite(Image.new("RGB", (s, s), (205, 240, 237)), Image.new("RGB", (s, s), (255, 255, 255)), grad).convert("RGBA")
    out.paste(white, mask=mark)
    return out.resize((size, size), Image.LANCZOS)


if __name__ == "__main__":
    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    frames = [render(n) for n in sizes]
    for target in ("Bloxstrap/VuneStrap.ico", "Bloxstrap/Resources/IconBloxstrap.ico"):
        frames[-1].save(ROOT / target, sizes=[(n, n) for n in sizes], append_images=frames[:-1], bitmap_format="bmp")
    (ROOT / "Images").mkdir(exist_ok=True)
    render(512).save(ROOT / "Images/VuneStrap.png", optimize=True)
