# -*- coding: utf-8 -*-
"""
閲覧アプリのアイコン（app.ico）を生成する。

意匠: 濃紺の角丸背景に、白い仕様書（見出し帯＋本文行）と、
      右下に虫めがね（＝調査結果を「見る」アプリ）を重ねる。
小さいサイズでもつぶれないよう、各サイズを個別に描画する。
"""
import os

from PIL import Image, ImageDraw

BASE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(BASE, "viewer", "src", "PpSpecViewer.App", "Resources", "app.ico")

ACCENT = (0x1F, 0x4E, 0x79, 255)     # 濃紺（文書の見出し帯・背景）
ACCENT_2 = (0x2B, 0x6C, 0xB0, 255)   # 明るい青（本文行）
PAPER = (0xFF, 0xFF, 0xFF, 255)
GLASS = (0xF2, 0xC2, 0x4B, 255)      # 虫めがねの縁（視認性のため暖色）
SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]


def rounded(draw, box, radius, fill):
    draw.rounded_rectangle(box, radius=radius, fill=fill)


def render(size: int) -> Image.Image:
    # 4 倍で描いてから縮小すると、角丸と円が滑らかになる。
    scale = 4
    s = size * scale
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    def px(v: float) -> float:
        return v * s

    # 背景（角丸の濃紺）
    rounded(d, (px(0.02), px(0.02), px(0.98), px(0.98)), radius=px(0.18), fill=ACCENT)

    # 仕様書（白い紙）
    paper = (px(0.20), px(0.14), px(0.80), px(0.86))
    rounded(d, paper, radius=px(0.05), fill=PAPER)

    # 見出し帯
    d.rectangle((px(0.20), px(0.14), px(0.80), px(0.28)), fill=ACCENT)
    d.rectangle((px(0.20), px(0.14), px(0.80), px(0.175)), fill=ACCENT)

    # 本文行（小さいサイズでは本数を減らす）
    rows = [0.38, 0.50, 0.62] if size >= 24 else [0.40, 0.56]
    widths = [0.52, 0.44, 0.36] if size >= 24 else [0.50, 0.40]
    line_h = 0.075 if size >= 24 else 0.09
    for y, w in zip(rows, widths):
        d.rectangle(
            (px(0.27), px(y), px(0.27 + w), px(y + line_h)),
            fill=ACCENT_2)

    # 虫めがね（16px では省略して潰れを避ける）
    if size >= 20:
        cx, cy, r = 0.655, 0.665, 0.175
        ring = max(2.0, px(0.035))
        d.ellipse((px(cx - r), px(cy - r), px(cx + r), px(cy + r)),
                  outline=GLASS, width=int(ring))
        d.ellipse((px(cx - r + 0.03), px(cy - r + 0.03), px(cx + r - 0.03), px(cy + r - 0.03)),
                  fill=(0xFF, 0xFF, 0xFF, 70))
        d.line((px(cx + r * 0.72), px(cy + r * 0.72), px(0.90), px(0.90)),
               fill=GLASS, width=int(max(2.0, px(0.05))))

    return img.resize((size, size), Image.LANCZOS)


def main():
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    images = [render(s) for s in SIZES]
    images[-1].save(OUT, format="ICO", sizes=[(s, s) for s in SIZES])
    print("written:", OUT, os.path.getsize(OUT), "bytes")
    print("sizes  :", ", ".join(f"{s}x{s}" for s in SIZES))


if __name__ == "__main__":
    main()
