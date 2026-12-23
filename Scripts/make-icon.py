"""Draws the VuneStrap icon, a V plaited from two straps, and writes the .ico files and README logo. Needs Pillow."""
import re
from math import cos, radians, sin
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
THEME = (ROOT / "Bloxstrap/UI/Style/Dark.xaml").read_text("utf-8-sig")
TILE, MARK = ("#" + re.search(rf'"{key}">#FF(\w{{6}})', THEME)[1] for key in ("AccentColor", "ContentBackground"))
COS, SIN = cos(radians(60)), sin(radians(60))


def strands(width, lengths):
    """Yields the arms of each strap as (polygon, in front). The V's point is at (0, 0), and y goes up."""
    for i, length in enumerate(lengths):
        low, high = i * width / COS, (i + 1) * width / COS  # where the strap's edges cross the middle
        outer = (-length * COS, low + length * SIN)
        end = [outer, (outer[0] + width * SIN, outer[1] + width * COS)]
        fold = (width / SIN / 2, (low + high) / 2)  # the front arm runs on to the outer edge of the back arm
        side = (-1) ** i  # left and right take turns in front
        yield [(side * x, y) for x, y in (*end, fold, (0, low))], True
        yield [(-side * x, y) for x, y in (*end, (0, high), (-fold[0], fold[1]))], False


def render(size):
    # fewer details in small sizes: first the back arms are no longer open, then the inner strap goes
    if size >= 48:
        width, lengths, gap, line, share = 14.4, (86, 54), 3.6, 3.6, 0.66
    elif size >= 20:
        width, lengths, gap, line, share = 16, (86, 50), 5.4, None, 0.76
    else:
        width, lengths, gap, line, share = 24, (86,), 7, None, 0.76

    s = size * max(4, 512 // size)
    icon = Image.new("RGBA", (s, s))
    ImageDraw.Draw(icon).rounded_rectangle((0, 0, s - 1, s - 1), s * 0.22, fill=TILE)

    arms = list(strands(width, lengths))
    unit = share * s / (2 * lengths[0] * COS)
    middle = s * 0.527 + max(y for arm, _ in arms for _, y in arm) / 2 * unit  # a V looks centred a little below the centre

    def fill(arm, inset, colour):
        points = [(s / 2 + x * unit, middle - y * unit) for x, y in arm]
        mask = Image.new("L", (s, s))
        draw = ImageDraw.Draw(mask)
        draw.polygon(points, fill=255)
        draw.line(points + points[:2], fill=0, width=round(2 * inset * unit))
        icon.paste(colour, mask=mask)

    for arm, in_front in arms:
        fill(arm, gap / 2, MARK)
        if line and not in_front:
            fill(arm, gap / 2 + line, TILE)

    return icon.resize((size, size), Image.BOX if size < 64 else Image.LANCZOS)


if __name__ == "__main__":
    sizes = [16, 20, 24, 30, 32, 36, 40, 48, 64, 128, 256]
    frames = [render(n) for n in sizes]
    for target in ("Bloxstrap/VuneStrap.ico", "Bloxstrap/Resources/IconBloxstrap.ico"):
        frames[-1].save(ROOT / target, sizes=[(n, n) for n in sizes], append_images=frames[:-1], bitmap_format="bmp")
    (ROOT / "Images").mkdir(exist_ok=True)
    render(512).save(ROOT / "Images/VuneStrap.png", optimize=True)
