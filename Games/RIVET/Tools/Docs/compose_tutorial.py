"""Composes the power tutorial pop-up illustrations (build v0.9.3) from the Rivet pose renders
(Tools/Blender/render_tutorial_poses.py -> Art/Tutorial/p_*.png): a dark vault backdrop with a floor, Rivet, and the
power drawn round him in its colour (the arcs of a jump, the chain and field of Magnetism, a Slam's shockwave, ...).
Writes Assets/Resources/RivetTutorial/<power>.png at 720 x 405.
Usage: python compose_tutorial.py <project_root>"""
import math, os, random, sys
from PIL import Image, ImageDraw, ImageFilter, ImageChops

root = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
src = os.path.join(root, "Art", "Tutorial")
dst = os.path.join(root, "Assets", "Resources", "RivetTutorial")
os.makedirs(dst, exist_ok=True)

S = 2                       # drawn at twice the size, then downsampled for clean edges
W, H = 720 * S, 405 * S
FLOOR = 330 * S             # top of the floor
BODY_R = 52 * S             # Rivet's radius in the pictures
SPRITE_BODY = 0.18 / 0.72 * 480   # his radius in the pose renders (pixels)
SPRITE_CY = 240 + 0.03 / 0.72 * 480   # his centre's row in the pose renders

# the game's power colours (RivetGame.PowerColors) and HUD colours
JUMP = (115, 230, 255); DOUBLE = (255, 204, 77); MAGNET = (166, 128, 255); GLIDE = (140, 255, 191)
SLAM = (255, 122, 46); BURST = (150, 225, 255); AMBER = (255, 189, 97); CREAM = (235, 222, 194)


def pose(name, scale=1.0):
    im = Image.open(os.path.join(src, name + ".png")).convert("RGBA")
    k = BODY_R / SPRITE_BODY * scale
    return im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS), k


def place(canvas, name, cx, cy, scale=1.0, alpha=1.0):
    """Puts the pose so Rivet's body centre lands on (cx, cy)."""
    im, k = pose(name, scale)
    if alpha < 1:
        a = im.getchannel("A").point(lambda v: int(v * alpha)); im.putalpha(a)
    canvas.alpha_composite(im, (round(cx - im.width / 2), round(cy - SPRITE_CY * k)))


def backdrop():
    """The vault: a dark wall of large hexagon panels with thin seams, a cool light from the top left, a steel floor."""
    im = Image.new("RGBA", (W, H), (0, 0, 0, 255))
    px = im.load()
    g = Image.new("L", (W, H))
    gd = ImageDraw.Draw(g)
    for r in range(0, max(W, H) * 2, 8):
        gd.ellipse((W * 0.25 - r, -H * 0.35 - r, W * 0.25 + r, -H * 0.35 + r), outline=max(0, 255 - r // 7))
    g = g.filter(ImageFilter.GaussianBlur(30))
    base = Image.merge("RGBA", (g.point(lambda v: 14 + v * 18 // 255), g.point(lambda v: 16 + v * 20 // 255),
                                g.point(lambda v: 20 + v * 24 // 255), Image.new("L", (W, H), 255)))
    im = base
    d = ImageDraw.Draw(im)
    hr = 70 * S   # hexagon panel radius (flat top), seams a shade darker and a shade lighter beneath
    for row in range(-1, H // int(hr * 1.732) + 2):
        for col in range(-1, int(W / (hr * 1.5)) + 2):
            cx = col * hr * 1.5; cy = row * hr * 1.732 + (hr * 0.866 if col % 2 else 0)
            pts = [(cx + hr * math.cos(math.radians(60 * i)), cy + hr * math.sin(math.radians(60 * i))) for i in range(6)]
            d.line(pts + [pts[0]], fill=(8, 9, 11, 255), width=3 * S)
            d.line([(x, y + S * 2) for x, y in pts[:4]], fill=(34, 37, 42, 255), width=S)
    # floor: a steel slab with a lit top edge and a hazard band along its face
    d.rectangle((0, FLOOR, W, H), fill=(24, 26, 30, 255))
    d.rectangle((0, FLOOR, W, FLOOR + 3 * S), fill=(92, 98, 108, 255))
    band = FLOOR + 22 * S
    for x in range(-40 * S, W + 40 * S, 28 * S):
        d.polygon([(x, band), (x + 14 * S, band), (x + 4 * S, band + 10 * S), (x - 10 * S, band + 10 * S)], fill=(230, 160, 40, 255))
    d.rectangle((0, band + 10 * S, W, H), fill=(18, 19, 22, 255))
    # vignette
    v = Image.new("L", (W, H), 0); vd = ImageDraw.Draw(v)
    vd.rectangle((60 * S, 40 * S, W - 60 * S, H - 40 * S), fill=255)
    v = v.filter(ImageFilter.GaussianBlur(80 * S))
    dark = Image.new("RGBA", (W, H), (0, 0, 0, 255))
    return Image.composite(im, dark, v.point(lambda a: 90 + a * 165 // 255))


class Glow:
    """A layer of strokes that is blurred and added over the picture, with the crisp strokes on top."""

    def __init__(self):
        self.lines = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.lines)

    def apply(self, canvas, radius=10, strength=1.6):
        blur = self.lines.filter(ImageFilter.GaussianBlur(radius * S))
        rgb = Image.new("RGB", (W, H)); rgb.paste(blur.convert("RGB"), mask=blur.getchannel("A"))
        rgb = rgb.point(lambda v: min(255, int(v * strength)))
        out = ImageChops.add(canvas.convert("RGB"), rgb).convert("RGBA")
        out.alpha_composite(self.lines)
        canvas.paste(out)


def dotted_arc(g, pts, col, dot=5, gap=16):
    acc = 0
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        acc += math.hypot(x1 - x0, y1 - y0)
        if acc >= gap * S:
            acc = 0
            g.d.ellipse((x1 - dot * S / 2, y1 - dot * S / 2, x1 + dot * S / 2, y1 + dot * S / 2), fill=col + (255,))


def parabola(x0, y0, x1, y1, peak, n=80):
    """Points from (x0, y0) to (x1, y1) rising to y = peak."""
    pts = []
    for i in range(n + 1):
        t = i / n
        x = x0 + (x1 - x0) * t
        # quadratic through the ends with its top at peak
        a = (y0 + y1) / 2 - peak
        y = (1 - t) * y0 + t * y1 - 4 * a * t * (1 - t)
        pts.append((x, y))
    return pts


def arrow(d, x0, y0, x1, y1, col, width=7, head=22):
    d.line((x0, y0, x1, y1), fill=col + (255,), width=width * S)
    a = math.atan2(y1 - y0, x1 - x0)
    h = head * S
    d.polygon([(x1 + math.cos(a) * h * 0.6, y1 + math.sin(a) * h * 0.6),
               (x1 + math.cos(a + 2.4) * h, y1 + math.sin(a + 2.4) * h),
               (x1 + math.cos(a - 2.4) * h, y1 + math.sin(a - 2.4) * h)], fill=col + (255,))


def chevron(d, cx, cy, dirn, col, size=34, alpha=255):
    s = size * S
    pts = [(cx - dirn * s * 0.5, cy - s), (cx + dirn * s * 0.5, cy), (cx - dirn * s * 0.5, cy + s),
           (cx - dirn * s * 0.05, cy + s), (cx + dirn * s * 0.95 - dirn * s * 0.5 + dirn * s * 0.0, cy), (cx - dirn * s * 0.05, cy - s)]
    d.polygon(pts, fill=col + (alpha,))


def lightning(g, x0, y0, x1, y1, col, rough=0.35, depth=5, width=3, rng=random):
    pts = [(x0, y0), (x1, y1)]
    disp = math.hypot(x1 - x0, y1 - y0) * rough
    for _ in range(depth):
        new = [pts[0]]
        for (ax, ay), (bx, by) in zip(pts, pts[1:]):
            mx, my = (ax + bx) / 2, (ay + by) / 2
            nx, ny = -(by - ay), bx - ax; ln = math.hypot(nx, ny) or 1
            o = rng.uniform(-disp, disp) / 2
            new += [(mx + nx / ln * o, my + ny / ln * o), (bx, by)]
        pts = new; disp /= 2
    g.d.line(pts, fill=col + (255,), width=width * S, joint="curve")
    return pts


def save(canvas, name):
    canvas.convert("RGB").resize((W // S, H // S), Image.LANCZOS).save(os.path.join(dst, name + ".png"))
    print("wrote", name)


# ---------------- the pictures ----------------
def move():
    c = backdrop(); g = Glow()
    cx, cy = W / 2, FLOOR - BODY_R * 1.25
    # the arrows either side, bright nearest him and fading outwards
    for side in (-1, 1):
        for i, a in enumerate((255, 150, 70)):
            chevron(g.d, cx + side * (BODY_R * 1.25 + 60 * S + i * 46 * S), cy, side, AMBER, 30, a)
    # a soft contact shadow and a few speed ticks on the floor
    sh = Image.new("RGBA", (W, H), (0, 0, 0, 0)); ImageDraw.Draw(sh).ellipse((cx - BODY_R * 1.1, FLOOR - 8 * S, cx + BODY_R * 1.1, FLOOR + 8 * S), fill=(0, 0, 0, 170))
    c.alpha_composite(sh.filter(ImageFilter.GaussianBlur(6 * S)))
    g.apply(c, 9, 1.3)
    place(c, "p_idle", cx, cy, 1.25)
    save(c, "move")


def jump():
    c = backdrop(); g = Glow()
    x0, x1 = W * 0.3, W * 0.62
    top = 125 * S
    pts = parabola(x0, FLOOR - BODY_R, x1 + 120 * S, FLOOR - BODY_R, top)
    dotted_arc(g, pts[:52], JUMP)
    # speed streaks under him, an up arrow
    px, py = pts[44]
    for dx in (-22, 0, 22):
        g.d.line((px + dx * S, py + BODY_R + 14 * S, px + dx * S, py + BODY_R + (70 - abs(dx)) * S), fill=JUMP + (200,), width=3 * S)
    # the kick ring where he left the floor
    g.d.ellipse((x0 - 60 * S, FLOOR - 9 * S, x0 + 60 * S, FLOOR + 9 * S), outline=JUMP + (255,), width=3 * S)
    g.apply(c, 8, 1.5)
    place(c, "p_crouch", x0, FLOOR - BODY_R * 0.9, 1.0, 0.35)
    place(c, "p_jump", px, py, 1.0)
    save(c, "jump")


def double():
    c = backdrop(); g = Glow()
    x0 = W * 0.2
    y0 = FLOOR - BODY_R
    k1x, k1y = W * 0.42, 180 * S          # the second jump's kick, at the first arc's top
    p1 = parabola(x0, y0, k1x + 70 * S, 250 * S, k1y - 10 * S)[:46]
    k1x, k1y = p1[-1]
    p2 = parabola(k1x, k1y, k1x + 300 * S, 200 * S, 70 * S)[:38]
    dotted_arc(g, p1, JUMP); dotted_arc(g, p2, DOUBLE)
    # the double jump's burst: a ring under the kick and sparks
    g.d.ellipse((k1x - 52 * S, k1y + BODY_R - 6 * S, k1x + 52 * S, k1y + BODY_R + 14 * S), outline=DOUBLE + (255,), width=4 * S)
    rng = random.Random(4)
    for _ in range(9):
        a = rng.uniform(0.3, math.pi - 0.3); r0, r1 = BODY_R * 1.1, BODY_R * rng.uniform(1.45, 1.8)
        g.d.line((k1x + math.cos(a) * r0, k1y + math.sin(a) * r0, k1x + math.cos(a) * r1, k1y + math.sin(a) * r1), fill=DOUBLE + (255,), width=3 * S)
    px, py = p2[-1]
    for dx in (-20, 0, 20):
        g.d.line((px + dx * S, py + BODY_R + 12 * S, px + dx * S, py + BODY_R + (60 - abs(dx)) * S), fill=DOUBLE + (200,), width=3 * S)
    g.d.ellipse((x0 - 55 * S, FLOOR - 8 * S, x0 + 55 * S, FLOOR + 8 * S), outline=JUMP + (255,), width=3 * S)
    g.apply(c, 8, 1.5)
    place(c, "p_crouch", x0, FLOOR - BODY_R * 0.9, 1.0, 0.3)
    place(c, "p_jump", k1x, k1y, 1.0, 0.45)
    place(c, "p_double", px, py, 1.0)
    save(c, "double")


def magnet():
    c = backdrop(); g = Glow()
    d = ImageDraw.Draw(c)
    # a chain hangs from a ceiling bracket and swings out to the right; Rivet is latched to its end
    ax, ay = W * 0.42, -10 * S
    ang = math.radians(24)
    length = 200 * S
    ex, ey = ax + math.sin(ang) * length, ay + math.cos(ang) * length
    d.rectangle((ax - 40 * S, 0, ax + 40 * S, 14 * S), fill=(60, 64, 70, 255))
    n = 9
    seg = length / n
    for i in range(n):
        t = (i + 0.5) / n
        mx, my = ax + (ex - ax) * t, ay + (ey - ay) * t
        # each link: an oval along the chain, alternately face-on and edge-on, overlapping its neighbours
        face = i % 2 == 0
        hv = seg * 0.68; wv = seg * 0.3 if face else 4 * S
        link = Image.new("RGBA", (int(hv * 2 + 12 * S), int(hv * 2 + 12 * S)), (0, 0, 0, 0))
        ld = ImageDraw.Draw(link); lc = link.width / 2
        if face:
            ld.rounded_rectangle((lc - wv, lc - hv, lc + wv, lc + hv), radius=wv, outline=(120, 126, 136, 255), width=5 * S)
            ld.arc((lc - wv + 2 * S, lc - hv + 2 * S, lc + wv - 2 * S, lc + hv - 2 * S), 160, 250, fill=(220, 225, 232, 255), width=2 * S)
        else:
            ld.rounded_rectangle((lc - wv, lc - hv, lc + wv, lc + hv), radius=wv, fill=(150, 156, 166, 255))
            ld.line((lc - 1 * S, lc - hv + 4 * S, lc - 1 * S, lc + hv - 4 * S), fill=(225, 230, 236, 255), width=S)
        link = link.rotate(math.degrees(ang), resample=Image.BICUBIC)
        c.alpha_composite(link, (int(mx - link.width / 2), int(my - link.height / 2)))
    rx, ry = ex + math.sin(ang) * BODY_R * 0.95, ey + math.cos(ang) * BODY_R * 0.95
    # the swing he's riding: a dotted arc under the chain's end
    swing = [(ax + math.sin(math.radians(a)) * (length + BODY_R), ay + math.cos(math.radians(a)) * (length + BODY_R)) for a in range(-30, 20)]
    dotted_arc(g, swing, MAGNET, 4, 14)
    # the magnetic field: rings round him, brightest at the latch, broken arcs further out
    for i, r in enumerate((1.18, 1.42, 1.7)):
        rr = BODY_R * r
        g.d.ellipse((rx - rr, ry - rr, rx + rr, ry + rr), outline=MAGNET + (255 - i * 70,), width=(4 - i) * S)
    for k in range(10):
        a0 = k * 36 + 8
        rr = BODY_R * 2.0
        g.d.arc((rx - rr, ry - rr, rx + rr, ry + rr), a0, a0 + 18, fill=MAGNET + (150,), width=2 * S)
    g.apply(c, 10, 1.7)
    place(c, "p_magnet", rx, ry, 1.0)
    save(c, "magnet")


def slam():
    c = backdrop(); g = Glow()
    x0, xs = W * 0.18, W * 0.56
    hy = 95 * S
    up = parabola(x0, FLOOR - BODY_R, xs + 40 * S, FLOOR - BODY_R, hy)[:46]
    dotted_arc(g, up, JUMP)
    # the slam: straight down from the top of the jump, hot streaks behind
    tx = up[-1][0]
    for dx, l in ((-26, 0.7), (-9, 1.0), (9, 1.0), (26, 0.7)):
        g.d.line((tx + dx * S, hy + 20 * S, tx + dx * S, hy + 20 * S + 120 * S * l), fill=SLAM + (230,), width=4 * S)
    # the shockwave along the floor both ways, and chips flying
    for side in (-1, 1):
        for i, (r, a) in enumerate(((1.6, 255), (2.4, 180), (3.3, 110))):
            rr = BODY_R * r
            g.d.arc((tx - rr, FLOOR - rr * 0.5, tx + rr, FLOOR + rr * 0.5), 180 if side < 0 else 270, 270 if side < 0 else 360, fill=SLAM + (a,), width=(5 - i) * S)
    g.d.ellipse((tx - BODY_R * 1.5, FLOOR - 8 * S, tx + BODY_R * 1.5, FLOOR + 8 * S), fill=SLAM + (200,))
    rng = random.Random(7)
    for _ in range(14):
        a = rng.uniform(math.pi * 1.05, math.pi * 1.95); r = BODY_R * rng.uniform(1.3, 2.6)
        x, y = tx + math.cos(a) * r, FLOOR + math.sin(a) * r * 0.7
        s = rng.uniform(2, 5) * S
        g.d.rectangle((x - s, y - s, x + s, y + s), fill=(255, 200, 140, 255))
    g.apply(c, 9, 1.6)
    place(c, "p_crouch", x0, FLOOR - BODY_R * 0.9, 1.0, 0.3)
    place(c, "p_slam", tx, hy + 10 * S, 0.9, 0.4)
    place(c, "p_slamhit", tx, FLOOR - BODY_R * 0.84, 1.0)
    save(c, "slam")


def glide():
    c = backdrop(); g = Glow()
    x0 = W * 0.12
    up = parabola(x0, FLOOR - BODY_R, x0 + 240 * S, FLOOR - BODY_R, 90 * S)[:41]
    dotted_arc(g, up, JUMP)
    gx0, gy0 = up[-1]
    # the glide: a long shallow fall, much flatter than the jump's
    gpts = [(gx0 + t * 9 * S, gy0 + (t * 9 * S) * 0.2) for t in range(46)]
    dotted_arc(g, gpts, GLIDE)
    px, py = gpts[36]
    # the ring under him, and air rushing past
    g.d.ellipse((px - BODY_R * 1.25, py + BODY_R * 0.75, px + BODY_R * 1.25, py + BODY_R * 1.15), outline=GLIDE + (255,), width=4 * S)
    g.d.ellipse((px - BODY_R * 0.9, py + BODY_R * 1.2, px + BODY_R * 0.9, py + BODY_R * 1.45), outline=GLIDE + (140,), width=2 * S)
    for i, (dy, l) in enumerate(((-30, 90), (0, 130), (28, 80))):
        g.d.line((px - BODY_R * 1.4 - l * S, py + dy * S, px - BODY_R * 1.4, py + dy * S), fill=GLIDE + (150,), width=2 * S)
    # a pit he's crossing
    d = ImageDraw.Draw(c)
    d.rectangle((W * 0.45, FLOOR, W * 0.83, H), fill=(4, 4, 5, 255))
    g.apply(c, 9, 1.5)
    place(c, "p_glide", px, py, 1.0)
    save(c, "glide")


def burst():
    c = backdrop(); g = Glow()
    cx, cy = W / 2, FLOOR - BODY_R * 0.94
    rng = random.Random(11)
    # forked arcs striking out all round him (never into the floor), white-hot near him
    for k in range(9):
        a = math.radians(-180 + k * 22.5 + rng.uniform(-8, 8))
        r0, r1 = BODY_R * 1.0, BODY_R * rng.uniform(2.3, 3.1)
        x1, y1 = cx + math.cos(a) * r1, min(FLOOR - 6 * S, cy + math.sin(a) * r1)
        pts = lightning(g, cx + math.cos(a) * r0, cy + math.sin(a) * r0, x1, y1, BURST, 0.3, 5, 3, rng)
        fx, fy = pts[len(pts) // 2]
        fa = a + rng.choice((-1, 1)) * 0.6
        lightning(g, fx, fy, fx + math.cos(fa) * BODY_R * 0.9, min(FLOOR - 6 * S, fy + math.sin(fa) * BODY_R * 0.9), BURST, 0.35, 4, 2, rng)
        g.d.ellipse((x1 - 5 * S, y1 - 5 * S, x1 + 5 * S, y1 + 5 * S), fill=(255, 255, 255, 255))
    # the reach: a faint ring at three feet
    rr = BODY_R * 3.1
    g.d.arc((cx - rr, cy - rr, cx + rr, cy + rr), 180, 360, fill=BURST + (90,), width=2 * S)
    # halo
    halo = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(halo).ellipse((cx - BODY_R * 1.7, cy - BODY_R * 1.7, cx + BODY_R * 1.7, cy + BODY_R * 1.7), fill=BURST + (150,))
    g.lines.alpha_composite(halo.filter(ImageFilter.GaussianBlur(20 * S)))
    g.apply(c, 8, 1.8)
    place(c, "p_burst", cx, cy, 1.0)
    save(c, "burst")


for f in (move, jump, double, magnet, slam, glide, burst):
    f()
