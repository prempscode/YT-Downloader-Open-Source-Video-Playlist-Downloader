from pathlib import Path

from PIL import Image, ImageDraw


ROOT = Path(__file__).resolve().parents[1]
ICON_FILE = ROOT / "assets" / "yt-downloader.ico"
SIZES = [(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)]


def main():
    ICON_FILE.parent.mkdir(parents=True, exist_ok=True)
    image = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    draw = ImageDraw.Draw(image)
    draw.rounded_rectangle(
        (12, 12, 244, 244),
        radius=52,
        fill="#000000",
        outline="#0b60b0",
        width=9,
    )
    draw.line((128, 48, 128, 145), fill="#40a2d8", width=18)
    draw.line((82, 108, 128, 155, 174, 108), fill="#40a2d8", width=18, joint="curve")
    draw.line((73, 158, 73, 194, 183, 194, 183, 158), fill="#f0edcf", width=15, joint="curve")
    image.save(ICON_FILE, format="ICO", sizes=SIZES)
    print("Created", ICON_FILE)


if __name__ == "__main__":
    main()
