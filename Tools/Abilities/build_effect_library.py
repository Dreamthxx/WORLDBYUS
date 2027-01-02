"""Refresh the inline WebP sheets from a Unity -effectCheck -gallery run."""

import argparse
import base64
import io
import json
from pathlib import Path

from PIL import Image


def capture(folder, key):
    size = 720
    sheet = Image.new("RGB", (3 * size, 6 * size))
    for index in range(18):
        with Image.open(folder / f"{key}_{index}.png") as frame:
            if frame.size != (880, 880):
                raise ValueError(f"Unexpected tile layout for {key}: {frame.size}")
            image = frame.resize((size, size), Image.Resampling.LANCZOS)
            sheet.paste(image, (index % 3 * size, index // 3 * size))
    buf = io.BytesIO()
    sheet.save(buf, "WEBP", quality=90, method=2)
    return "data:image/webp;base64," + base64.b64encode(buf.getvalue()).decode("ascii")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path, help="Unity Logs/Gallery-* folder")
    folder = parser.parse_args().folder
    library = Path(__file__).resolve().parents[2] / "Preview" / "EffectLibrary.html"
    prefix, marker, body = library.read_text(encoding="utf-8").partition("const sheets=")
    _, delimiter, suffix = body.partition(";\nconst groups=")
    if not marker or not delimiter:
        raise ValueError("Check the sheet declaration in EffectLibrary.html")
    keys = [f"Layer{i}" for i in range(7)] + [f"Motes{i}" for i in range(20)]
    data = {key: capture(folder, key) for key in keys}
    html = prefix + marker + json.dumps(data) + delimiter + suffix
    library.write_bytes(html.encode("utf-8"))


if __name__ == "__main__":
    main()
