"""Draw the Snippet2Text tray, window, and Store logo assets."""

from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1] / "Snippet2Text" / "Assets"
TEAL = (15, 118, 110, 255)
WHITE = (255, 255, 255, 255)


def draw_icon(size: int) -> Image.Image:
    image = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    margin = max(1, round(size * 0.04))
    draw.rounded_rectangle(
        [margin, margin, size - margin - 1, size - margin - 1],
        radius=max(2, round(size * 0.22)),
        fill=TEAL,
    )

    inset = size * 0.26
    arm = size * 0.20
    thickness = max(2, round(size * 0.055)) if size >= 32 else 1
    corners = (
        (inset, inset, 1, 1),
        (size - inset, inset, -1, 1),
        (inset, size - inset, 1, -1),
        (size - inset, size - inset, -1, -1),
    )
    for x, y, sx, sy in corners:
        draw.line([(x, y), (x + sx * arm, y)], fill=WHITE, width=thickness)
        draw.line([(x, y), (x, y + sy * arm)], fill=WHITE, width=thickness)

    bar = max(1, round(size * 0.045))
    left = size * 0.38
    right = size * 0.62
    short = size * 0.54
    for y, end in ((0.43, right), (0.53, short), (0.63, right)):
        draw.line([(left, size * y), (end, size * y)], fill=WHITE, width=bar)
    return image


def banner(width: int, height: int) -> Image.Image:
    image = Image.new("RGBA", (width, height), TEAL)
    icon_size = int(height * 0.5)
    icon = draw_icon(icon_size)
    x = int(width * 0.06)
    y = (height - icon_size) // 2
    image.alpha_composite(icon, (x, y))

    font_path = Path(r"C:\Windows\Fonts\segoeuib.ttf")
    if not font_path.exists():
        font_path = Path(r"C:\Windows\Fonts\arialbd.ttf")

    gap = int(width * 0.04)
    text_x = x + icon_size + gap
    margin = int(width * 0.06)
    font_size = int(height * 0.28)
    font = ImageFont.truetype(str(font_path), font_size)
    while font_size > 12 and text_x + font.getlength("Snippet2Text") > width - margin:
        font_size -= 1
        font = ImageFont.truetype(str(font_path), font_size)

    draw = ImageDraw.Draw(image)
    draw.text((text_x, height / 2), "Snippet2Text", fill=WHITE, font=font, anchor="lm")
    return image


def save_ico(path: Path, image: Image.Image) -> None:
    sizes = [16, 20, 24, 32, 48, 64, 256]
    icon = image.resize((256, 256), Image.Resampling.LANCZOS)
    icon.save(path, format="ICO", sizes=[(size, size) for size in sizes])


def main() -> None:
    ROOT.mkdir(parents=True, exist_ok=True)
    master = draw_icon(256)
    master.save(ROOT / "Icon256.png")
    draw_icon(32).save(ROOT / "Icon32.png")
    save_ico(ROOT / "Snippet2Text.ico", master)

    master.resize((50, 50), Image.Resampling.LANCZOS).save(ROOT / "StoreLogo.png")
    master.resize((44, 44), Image.Resampling.LANCZOS).save(ROOT / "Square44x44Logo.png")
    master.resize((88, 88), Image.Resampling.LANCZOS).save(ROOT / "Square44x44Logo.scale-200.png")
    master.resize((24, 24), Image.Resampling.LANCZOS).save(
        ROOT / "Square44x44Logo.targetsize-24_altform-unplated.png"
    )
    master.resize((150, 150), Image.Resampling.LANCZOS).save(ROOT / "Square150x150Logo.png")
    master.resize((300, 300), Image.Resampling.LANCZOS).save(ROOT / "Square150x150Logo.scale-200.png")

    wide = banner(310, 150)
    wide.save(ROOT / "Wide310x150Logo.png")
    banner(620, 300).save(ROOT / "Wide310x150Logo.scale-200.png")
    banner(620, 300).save(ROOT / "SplashScreen.scale-200.png")
    wide.resize((620, 300), Image.Resampling.LANCZOS).save(ROOT / "SplashScreen.png")


if __name__ == "__main__":
    main()
