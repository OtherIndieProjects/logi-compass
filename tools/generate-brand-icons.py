#!/usr/bin/env python3
"""Render the shared logistics icon family (SVG, PNG, ICO) and copy into apps."""
from __future__ import annotations

import argparse
import shutil
import struct
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

NAVY = (15, 39, 68, 255)
NAVY_HI = (22, 58, 92, 255)
TEAL = (15, 118, 110, 255)
TEAL_LINE = (19, 78, 74, 160)
ARROW = (125, 211, 199, 255)
CREAM = (244, 247, 251, 255)

VARIANTS = [
    ("LC", "LogiCompass-LC"),
    ("GAP", "GestionAlmacenProductos-GAP"),
    ("GAV", "GestionAlmacenVehiculos-GAV"),
    ("GAO", "GestionAlmacenOperarios-GAO"),
    ("AIO", "Gestion-All-In-One-AIO"),
]

ICO_ALIAS = {
    "LC": [
        "LogiCompass-Client.ico",
        "LogiCompass-Server.ico",
        "LogiCompass-Portal.ico",
        "LogiCompass.ico",
    ],
    "GAP": ["GestionAlmacenProductos.ico"],
    "GAV": ["GestionAlmacenVehiculos.ico"],
    "GAO": ["GestionAlmacenOperarios.ico"],
    "AIO": ["Gestion-All-In-One-AIO.ico"],
}

SIZES = (16, 24, 32, 48, 64, 128, 256)


def repo_root() -> Path:
    return Path(__file__).resolve().parents[1]


def svg_for(initials: str) -> str:
    size = 118 if len(initials) <= 2 else 96
    y = 228 if len(initials) <= 2 else 220
    return f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512" role="img" aria-label="{initials}">
  <defs>
    <linearGradient id="navy" x1="64" y1="32" x2="448" y2="480" gradientUnits="userSpaceOnUse">
      <stop offset="0%" stop-color="#163A5C"/>
      <stop offset="100%" stop-color="#0F2744"/>
    </linearGradient>
  </defs>
  <rect width="512" height="512" rx="108" fill="url(#navy)"/>
  <g fill="#0F766E">
    <rect x="86" y="318" width="248" height="118" rx="14"/>
    <polygon points="334,318 430,278 430,396 334,436"/>
    <polygon points="86,318 182,278 430,278 334,318"/>
  </g>
  <g fill="none" stroke="#134E4A" stroke-width="8" opacity="0.55">
    <line x1="148" y1="318" x2="148" y2="436"/>
    <line x1="210" y1="318" x2="210" y2="436"/>
    <line x1="272" y1="318" x2="272" y2="436"/>
  </g>
  <path d="M72 214 C148 118, 250 118, 338 176" fill="none" stroke="#7DD3C7" stroke-width="18" stroke-linecap="round"/>
  <polygon fill="#7DD3C7" points="338,148 412,198 326,214"/>
  <text x="256" y="{y}" text-anchor="middle" font-family="Segoe UI, Inter, Arial, sans-serif" font-weight="700" font-size="{size}" fill="#F4F7FB">{initials}</text>
</svg>
'''


def maui_bg() -> str:
    return '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 128 128">
  <rect width="128" height="128" rx="24" fill="#0F2744"/>
</svg>
'''


def maui_fg(initials: str) -> str:
    size = 42 if len(initials) <= 2 else 32
    y = 58 if len(initials) <= 2 else 56
    return f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 128 128">
  <g fill="#0F766E">
    <rect x="18" y="78" width="62" height="30" rx="4"/>
    <polygon points="80,78 108,66 108,96 80,108"/>
    <polygon points="18,78 46,66 108,66 80,78"/>
  </g>
  <path d="M16 52 C36 28, 62 28, 84 42" fill="none" stroke="#7DD3C7" stroke-width="5" stroke-linecap="round"/>
  <polygon fill="#7DD3C7" points="84,34 106,48 80,52"/>
  <text x="64" y="{y}" text-anchor="middle" font-family="Segoe UI, Inter, Arial, sans-serif" font-weight="700" font-size="{size}" fill="#F4F7FB">{initials}</text>
</svg>
'''


def load_font(size: int) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    for path in (
        r"C:\Windows\Fonts\segoeuib.ttf",
        r"C:\Windows\Fonts\segoeui.ttf",
        r"C:\Windows\Fonts\arialbd.ttf",
        r"C:\Windows\Fonts\arial.ttf",
    ):
        candidate = Path(path)
        if candidate.exists():
            return ImageFont.truetype(str(candidate), size)
    return ImageFont.load_default()


def lerp(a: tuple[int, int, int, int], b: tuple[int, int, int, int], t: float) -> tuple[int, int, int, int]:
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(4))  # type: ignore[return-value]


def paint_icon(size: int, initials: str) -> Image.Image:
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)
    radius = max(2, int(size * 0.21))
    for y in range(size):
        t = y / max(size - 1, 1)
        color = lerp(NAVY_HI, NAVY, t)
        draw.line([(0, y), (size - 1, y)], fill=color)
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, size - 1, size - 1), radius=radius, fill=255)
    img.putalpha(mask)

    s = size / 512.0
    draw = ImageDraw.Draw(img)

    front = [86 * s, 318 * s, 334 * s, 436 * s]
    draw.rounded_rectangle(front, radius=max(1, int(14 * s)), fill=TEAL)
    draw.polygon(
        [(334 * s, 318 * s), (430 * s, 278 * s), (430 * s, 396 * s), (334 * s, 436 * s)],
        fill=TEAL,
    )
    draw.polygon(
        [(86 * s, 318 * s), (182 * s, 278 * s), (430 * s, 278 * s), (334 * s, 318 * s)],
        fill=TEAL,
    )
    if size >= 32:
        for x in (148, 210, 272):
            draw.line([(x * s, 318 * s), (x * s, 436 * s)], fill=TEAL_LINE, width=max(1, int(6 * s)))
        draw.arc(
            [40 * s, 90 * s, 360 * s, 250 * s],
            start=200,
            end=340,
            fill=ARROW,
            width=max(2, int(16 * s)),
        )
        draw.polygon(
            [(338 * s, 148 * s), (412 * s, 198 * s), (326 * s, 214 * s)],
            fill=ARROW,
        )

    font_size = int(size * (0.34 if len(initials) <= 2 else 0.24))
    font = load_font(max(8, font_size))
    bbox = draw.textbbox((0, 0), initials, font=font)
    tw, th = bbox[2] - bbox[0], bbox[3] - bbox[1]
    tx = (size - tw) / 2 - bbox[0]
    ty = size * (0.28 if len(initials) <= 2 else 0.26) - th / 2 - bbox[1]
    draw.text((tx, ty), initials, font=font, fill=CREAM)
    return img


def png_bytes(image: Image.Image) -> bytes:
    import io

    buf = io.BytesIO()
    image.save(buf, format="PNG")
    return buf.getvalue()


def write_ico(path: Path, images: list[Image.Image]) -> None:
    # Pillow ICO writer drops some sizes; write a classic ICO container.
    pngs = [png_bytes(im.convert("RGBA")) for im in images]
    count = len(images)
    header = struct.pack("<HHH", 0, 1, count)
    offset = 6 + 16 * count
    entries = b""
    payloads = b""
    for im, data in zip(images, pngs, strict=True):
        w = 0 if im.width == 256 else im.width
        h = 0 if im.height == 256 else im.height
        entries += struct.pack("<BBBBHHII", w, h, 0, 0, 1, 32, len(data), offset)
        payloads += data
        offset += len(data)
    path.write_bytes(header + entries + payloads)


def write_all(out: Path) -> None:
    out.mkdir(parents=True, exist_ok=True)
    maui = out / "maui"
    maui.mkdir(exist_ok=True)
    (maui / "appicon.svg").write_text(maui_bg(), encoding="utf-8")
    for initials, stem in VARIANTS:
        (out / f"{stem}.svg").write_text(svg_for(initials), encoding="utf-8")
        (maui / f"appiconfg-{initials}.svg").write_text(maui_fg(initials), encoding="utf-8")
        raster = {size: paint_icon(size, initials) for size in SIZES}
        hero = paint_icon(512, initials)
        hero.save(out / f"{stem}.png")
        raster[256].save(out / f"{stem}-256.png")
        write_ico(out / f"{stem}.ico", [raster[s] for s in SIZES])
        for alias in ICO_ALIAS[initials]:
            dest = out / alias
            src = out / f"{stem}.ico"
            if dest.resolve() != src.resolve():
                shutil.copyfile(src, dest)
    shutil.copyfile(out / "LogiCompass-LC.png", out / "icon.png")


def copy_into_apps(out: Path) -> None:
    desktop = Path.home() / "Desktop"
    logi = repo_root()
    shutil.copyfile(out / "icon.png", logi / "branding" / "icon.png")
    shutil.copyfile(out / "LogiCompass-LC.svg", logi / "branding" / "logo.svg")
    shutil.copyfile(out / "LogiCompass-LC.svg", logi / "branding" / "logo-dark.svg")

    def maui_copy(app_icon_dir: Path, splash: Path, initials: str) -> None:
        app_icon_dir.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(out / "maui" / "appicon.svg", app_icon_dir / "appicon.svg")
        shutil.copyfile(out / "maui" / f"appiconfg-{initials}.svg", app_icon_dir / "appiconfg.svg")
        splash.parent.mkdir(parents=True, exist_ok=True)
        splash.write_text(
            '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 128 128"><rect width="128" height="128" fill="#0F2744"/></svg>\n',
            encoding="utf-8",
        )

    maui_copy(
        logi / "src" / "AAALogistics.Mobile" / "Resources" / "AppIcon",
        logi / "src" / "AAALogistics.Mobile" / "Resources" / "Splash" / "splash.svg",
        "LC",
    )

    mapping = [
        (desktop / "GestionAlmacenProductos", "GAP", "GestionAlmacenProductos.ico"),
        (desktop / "GestionAlmacenVehiculos", "GAV", "GestionAlmacenVehiculos.ico"),
        (desktop / "GestionAlmacenOperarios", "GAO", "GestionAlmacenOperarios.ico"),
    ]
    for root, initials, ico in mapping:
        name = ico.replace(".ico", "")
        pc = root / "src" / f"{name}.PC" / "Assets"
        pc.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(out / ico, pc / ico)
        maui_copy(
            root / "src" / f"{name}.Mobile" / "Resources" / "AppIcon",
            root / "src" / f"{name}.Mobile" / "Resources" / "Splash" / "splash.svg",
            initials,
        )

    aio = desktop / "Gestion-All-In.One" / "branding"
    aio.mkdir(parents=True, exist_ok=True)
    shutil.copyfile(out / "Gestion-All-In-One-AIO.ico", aio / "Gestion-All-In-One-AIO.ico")
    shutil.copyfile(out / "Gestion-All-In-One-AIO.png", aio / "Gestion-All-In-One-AIO.png")
    for ico, dest in (
        ("LogiCompass-Client.ico", aio / "LogiCompass-Client.ico"),
        ("LogiCompass-Server.ico", aio / "LogiCompass-Server.ico"),
        ("GestionAlmacenProductos.ico", aio / "GestionAlmacenProductos.ico"),
        ("GestionAlmacenVehiculos.ico", aio / "GestionAlmacenVehiculos.ico"),
        ("GestionAlmacenOperarios.ico", aio / "GestionAlmacenOperarios.ico"),
    ):
        shutil.copyfile(out / ico, dest)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--copy-to-repos", action="store_true")
    args = parser.parse_args()
    out = repo_root() / "branding" / "icons"
    write_all(out)
    if args.copy_to_repos:
        copy_into_apps(out)
    print(f"Icons written to {out}")


if __name__ == "__main__":
    main()
