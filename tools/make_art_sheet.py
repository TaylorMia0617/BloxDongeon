"""Procedural asset proof sheet: blocks, turret heads, HUD icons.
Flat top-down style matching the game's code-drawn palette."""
import os
from PIL import Image, ImageDraw, ImageFont

OUT = r"D:\BloxDongeon\tools\art-preview"
os.makedirs(OUT, exist_ok=True)

INK = (10, 16, 12, 255)
BAYER = None

def mix(c, t, k):
    return tuple(int(c[i] + (t[i] - c[i]) * k) for i in range(3)) + (255,)

def light(c, k=.20): return mix(c, (255, 255, 255), k)
def dark(c, k=.30):  return mix(c, (0, 0, 0), k)

def with_alpha(c, a):
    return (c[0], c[1], c[2], a)

def canvas(n=128):
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    return img, ImageDraw.Draw(img)

def bolts(d, fill, pts, r=4):
    for (x, y) in pts:
        d.ellipse((x - r, y - r, x + r, y + r), fill=dark(fill, .45), outline=dark(fill, .75), width=1)

def plate_face(d, fill, box=(6, 6, 121, 121), radius=10):
    d.rounded_rectangle(box, radius, fill=fill, outline=dark(fill, .72), width=3)
    x0, y0, x1, y1 = box
    d.rounded_rectangle((x0 + 10, y0 + 10, x1 - 10, y1 - 10), max(2, radius - 5),
                        fill=light(fill, .05), outline=dark(fill, .38), width=2)
    d.line((x0 + 14, y0 + 9, x1 - 14, y0 + 9), fill=light(fill, .40), width=2)
    d.line((x0 + 9, y0 + 16, x0 + 9, y1 - 16), fill=light(fill, .25), width=2)

# ---------------- blocks ----------------
def block_core():
    fill = (181, 245, 139, 255)
    img, d = canvas()
    plate_face(d, fill)
    for r, a in ((52, 60), (44, 95), (36, 135)):
        box = (64 - r, 64 - r, 64 + r, 64 + r)
        d.rounded_rectangle(box, 6, outline=with_alpha(light(fill, .55), a), width=2)
    d.rounded_rectangle((48, 48, 79, 79), 5, fill=light(fill, .55), outline=dark(fill, .55), width=2)
    d.rounded_rectangle((56, 56, 71, 71), 3, fill=(240, 255, 224, 255))
    for (x, y) in [(30, 30), (97, 30), (30, 97), (97, 97)]:
        d.line((x - 5, y, x + 5, y), fill=light(fill, .7), width=2)
        d.line((x, y - 5, x, y + 5), fill=light(fill, .7), width=2)
    return img

def block_armor():
    fill = (142, 170, 160, 255)
    img, d = canvas()
    plate_face(d, fill)
    d.line((26, 102, 102, 26), fill=dark(fill, .45), width=3)
    d.line((26, 96, 96, 26), fill=light(fill, .25), width=2)
    d.line((26, 26, 102, 102), fill=dark(fill, .30), width=2)
    d.line((22, 64, 106, 64), fill=dark(fill, .38), width=2)
    bolts(d, fill, [(34, 34), (93, 34), (34, 93), (93, 93)])
    return img

def block_plate():
    fill = (177, 188, 176, 255)
    img, d = canvas()
    plate_face(d, fill, radius=8)
    for bx, by in [(12, 12), (68, 12), (12, 68), (68, 68)]:
        d.rounded_rectangle((bx, by, bx + 47, by + 47), 4, fill=light(fill, .04),
                            outline=dark(fill, .40), width=2)
        d.line((bx + 6, by + 45, bx + 41, by + 6), fill=dark(fill, .22), width=2)
        bolts(d, fill, [(bx + 10, by + 10), (bx + 37, by + 37)], r=3)
    return img

def block_engine():
    fill = (140, 191, 253, 255)
    img, d = canvas()
    plate_face(d, fill)
    for i, y in enumerate((74, 90, 106)):
        d.rounded_rectangle((26, y, 101, y + 10), 3, fill=dark(fill, .55), outline=dark(fill, .8), width=1)
        d.line((30, y + 5, 97, y + 5), fill=(255, 226, 178, 190), width=2)
    d.rounded_rectangle((26, 26, 101, 58), 6, fill=light(fill, .12), outline=dark(fill, .45), width=2)
    d.line((36, 42, 91, 42), fill=dark(fill, .35), width=2)
    bolts(d, fill, [(34, 34), (93, 34)])
    return img

def block_energy():
    fill = (200, 163, 236, 255)
    img, d = canvas()
    plate_face(d, fill)
    for x in (30, 52, 74):
        d.rounded_rectangle((x, 30, x + 16, 98), 4, fill=dark(fill, .28),
                            outline=dark(fill, .6), width=2)
        d.rounded_rectangle((x + 3, 36, x + 13, 58), 2, fill=(246, 232, 255, 235))
        d.rounded_rectangle((x + 3, 66, x + 13, 92), 2, fill=(246, 232, 255, 120))
    d.line((98, 40, 105, 56), fill=(255, 248, 200, 220), width=2)
    d.line((105, 56, 98, 60), fill=(255, 248, 200, 220), width=2)
    return img

# ---------------- turrets ----------------
def turret_base(fill):
    img, d = canvas()
    d.ellipse((14, 14, 113, 113), fill=dark(fill, .55), outline=dark(fill, .8), width=3)
    d.ellipse((26, 26, 101, 101), fill=light(dark(fill, .45), .06), outline=dark(fill, .55), width=2)
    for ang in range(0, 360, 45):
        import math
        x = 64 + math.cos(math.radians(ang)) * 38
        y = 64 + math.sin(math.radians(ang)) * 38
        d.ellipse((x - 3, y - 3, x + 3, y + 3), fill=dark(fill, .7))
    return img

def turret_head(fill, barrel_w=14, barrel_len=62, muzzle=True, twin=False):
    img, d = canvas()
    cx, cy = 46, 64
    d.ellipse((cx - 30, cy - 30, cx + 30, cy + 30), fill=dark(fill, .5), outline=dark(fill, .8), width=3)
    d.ellipse((cx - 21, cy - 21, cx + 21, cy + 21), fill=fill, outline=dark(fill, .45), width=2)
    ys = (cy - 9, cy + 9) if twin else (cy,)
    for y in ys:
        d.rounded_rectangle((cx, y - barrel_w // 2, cx + barrel_len, y + barrel_w // 2), 4,
                            fill=light(fill, .08), outline=dark(fill, .7), width=2)
        d.line((cx + 6, y - barrel_w // 2 + 3, cx + barrel_len - 6, y - barrel_w // 2 + 3),
               fill=light(fill, .45), width=2)
        if muzzle:
            d.rounded_rectangle((cx + barrel_len - 12, y - barrel_w // 2 - 4,
                                 cx + barrel_len + 2, y + barrel_w // 2 + 4), 3,
                                fill=dark(fill, .55), outline=dark(fill, .8), width=2)
    d.ellipse((cx - 7, cy - 7, cx + 7, cy + 7), fill=light(fill, .5), outline=dark(fill, .6), width=2)
    return img

# ---------------- HUD icons ----------------
def icon_bullet(fill):
    img, d = canvas(64)
    d.rounded_rectangle((24, 18, 40, 50), 4, fill=fill, outline=dark(fill, .7), width=2)
    d.polygon([(24, 18), (32, 6), (40, 18)], fill=light(fill, .35), outline=dark(fill, .7))
    d.line((28, 30, 36, 30), fill=dark(fill, .45), width=2)
    return img

def icon_reload(fill):
    img, d = canvas(64)
    d.arc((12, 12, 52, 52), 300, 180, fill=fill, width=7)
    d.polygon([(46, 14), (56, 22), (44, 26)], fill=fill)
    d.ellipse((28, 28, 36, 36), fill=dark(fill, .3))
    return img

def icon_shield(fill):
    img, d = canvas(64)
    d.polygon([(32, 6), (54, 16), (54, 34), (32, 58), (10, 34), (10, 16)],
              fill=fill, outline=dark(fill, .7))
    d.line((32, 14, 32, 48), fill=light(fill, .5), width=3)
    return img

# ---------------- sheet ----------------
def main():
    W, H = 1040, 560
    sheet = Image.new("RGBA", (W, H), (14, 23, 17, 255))
    d = ImageDraw.Draw(sheet)
    for x in range(0, W, 26):
        d.line((x, 0, x, H), fill=(113, 135, 107, 16))
    for y in range(0, H, 26):
        d.line((0, y, W, y), fill=(113, 135, 107, 16))

    try:
        font = ImageFont.truetype(r"C:\Windows\Fonts\msyh.ttc", 15)
        font_small = ImageFont.truetype(r"C:\Windows\Fonts\msyh.ttc", 12)
    except Exception:
        font = font_small = ImageFont.load_default()

    def place(img, x, y, label=""):
        sheet.alpha_composite(img, (x, y))
        if label:
            d.text((x + 64, y + 132), label, font=font, fill=(190, 205, 180, 255), anchor="ma")

    d.text((40, 22), "方块堡垒 · 素材样张 (程序化生成)", font=font, fill=(215, 255, 192, 255))
    d.text((40, 44), "blocks / turret heads / HUD icons", font=font_small, fill=(130, 150, 125, 255))

    blocks = [block_core(), block_armor(), block_plate(), block_engine(), block_energy()]
    names = ["core", "armor", "plate 2x2", "engine", "energy"]
    for i, (a, n) in enumerate(zip(blocks, names)):
        place(a, 40 + i * 152, 80, n)

    heads = [
        turret_head((181, 245, 139, 255), barrel_w=12, barrel_len=58),
        turret_head((239, 202, 131, 255), barrel_w=18, barrel_len=44, muzzle=False),
        turret_head((237, 152, 124, 255), barrel_w=20, barrel_len=54),
        turret_head((169, 184, 255, 255), barrel_w=12, barrel_len=60, twin=True),
    ]
    hnames = ["gun", "shotgun", "cannon", "twin 2x2"]
    for i, (a, n) in enumerate(zip(heads, hnames)):
        place(a, 40 + i * 152, 246, n)
    base = turret_base((181, 245, 139, 255))
    sheet.alpha_composite(base, (40 + 4 * 152, 246))
    d.text((40 + 4 * 152 + 64, 378), "base", font=font, fill=(190, 205, 180, 255), anchor="ma")

    icons = [icon_bullet((237, 200, 138, 255)), icon_reload((181, 245, 139, 255)),
             icon_shield((140, 191, 253, 255))]
    inames = ["ammo", "reload", "armor"]
    for i, (a, n) in enumerate(zip(icons, inames)):
        sheet.alpha_composite(a, (40 + i * 110, 430))
        d.text((40 + i * 110 + 32, 500), n, font=font, fill=(190, 205, 180, 255), anchor="ma")

    sheet.convert("RGB").save(os.path.join(OUT, "sheet.png"))
    for a, n in zip(blocks + heads + [base] + icons, names + hnames + ["base"] + inames):
        a.save(os.path.join(OUT, n.replace(" ", "_") + ".png"))
    print("wrote", OUT)

if __name__ == "__main__":
    main()
