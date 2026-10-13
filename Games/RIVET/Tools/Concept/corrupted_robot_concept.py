"""Draws the Corrupted Robot concept sheet (2D, pre-model) as SVG and renders it to PNG with headless Edge.

Usage:  python Tools/Concept/corrupted_robot_concept.py <project_root> [<work_dir>]
Writes: Art/Concept/CorruptedRobot_Concept_v0.1.png   (the SVG/HTML go to work_dir, default Art/Concept/src)

Figures are drawn at a reference scale of 440 px per Unity unit (100 game px = 1 u), origin at the feet,
y up = negative. Rust, streaks and pitting are procedural (feTurbulence) so the sheet needs no texture files.
"""
import math
import os
import subprocess
import sys

ROOT = sys.argv[1] if len(sys.argv) > 1 else os.getcwd()
WORK = sys.argv[2] if len(sys.argv) > 2 else os.path.join(ROOT, "Art", "Concept", "src")
OUT = os.path.join(ROOT, "Art", "Concept", "CorruptedRobot_Concept_v0.1.png")
os.makedirs(WORK, exist_ok=True)
W, H = 2400, 1500
REF = 440.0  # px per unit at figure scale 1

# ---------------- palette (sRGB) ----------------
BG, GRID, ORANGE, WHITE, GREY, DIM = "#2A2E35", "#30353D", "#F5A623", "#E8EAED", "#9AA0A6", "#6F767E"
MAT = {
    "yellow": "#B98A2E",   # loader yellow: Rivet's hazard yellow F29E1A, sun-faded and grimed
    "grey": "#858A90",     # service grey: Rivet's shell 9EA3A8, weathered
    "gun": "#565B62",      # gunmetal: Rivet's face plate 5C6168
    "dark": "#2C2F33",     # frame / joints (Rivet seam/bezel family)
    "steel": "#767B81",
    "rubber": "#1B1B1D",
}
RUST, RUST_DEEP, RUST_BLOOM, GRIME = "#8A3A17", "#4A1C0B", "#B4582A", "#2A1D15"
COPPER, VERDI, INSUL, WIRE_RED = "#C76B38", "#6F9482", "#1C1C1E", "#8E3A2A"
HAZ_Y, HAZ_K = "#C9952F", "#1A1816"
GLOW_IDLE, GLOW_SENSE, GLOW_CORE = "#8E9E36", "#C9DA55", "#F0F6A8"
RIVET_BLUE = "#4CB8FF"

defs = []
uid = [0]


def nid(p):
    uid[0] += 1
    return f"{p}{uid[0]}"


def f(v):
    return f"{v:.1f}"


# ---------------- geometry helpers ----------------
def pathd(pts, closed=True):
    s = "M " + " L ".join(f"{f(x)} {f(y)}" for x, y in pts)
    return s + (" Z" if closed else "")


def rpoly(pts, r=10):
    n = len(pts)
    segs = []
    for i in range(n):
        p0, p1, p2 = pts[i - 1], pts[i], pts[(i + 1) % n]
        l1 = math.dist(p0, p1)
        l2 = math.dist(p2, p1)
        rr = min(r, l1 / 2.2, l2 / 2.2)
        a = (p1[0] + (p0[0] - p1[0]) / l1 * rr, p1[1] + (p0[1] - p1[1]) / l1 * rr)
        b = (p1[0] + (p2[0] - p1[0]) / l2 * rr, p1[1] + (p2[1] - p1[1]) / l2 * rr)
        segs.append((a, p1, b))
    d = f"M {f(segs[0][0][0])} {f(segs[0][0][1])}"
    for a, p, b in segs:
        d += f" L {f(a[0])} {f(a[1])} Q {f(p[0])} {f(p[1])} {f(b[0])} {f(b[1])}"
    return d + " Z"


def ell_pts(cx, cy, rx, ry, rot=0, n=44, a0=0, a1=360):
    out = []
    c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
    full = abs(a1 - a0) >= 360
    m = n if full else n + 1
    for i in range(m):
        t = math.radians(a0 + (a1 - a0) * i / n)
        x, y = rx * math.cos(t), ry * math.sin(t)
        out.append((cx + x * c - y * s, cy + x * s + y * c))
    return out


def ell(cx, cy, rx, ry, rot=0):
    return pathd(ell_pts(cx, cy, rx, ry, rot))


def cap_pts(p1, p2, w1, w2=None, n=10):
    w2 = w1 if w2 is None else w2
    a = math.atan2(p2[1] - p1[1], p2[0] - p1[0])
    pts = []
    for i in range(n + 1):
        t = a - math.pi / 2 + math.pi * i / n
        pts.append((p2[0] + w2 / 2 * math.cos(t), p2[1] + w2 / 2 * math.sin(t)))
    for i in range(n + 1):
        t = a + math.pi / 2 + math.pi * i / n
        pts.append((p1[0] + w1 / 2 * math.cos(t), p1[1] + w1 / 2 * math.sin(t)))
    return pts


def cap(p1, p2, w1, w2=None):
    return pathd(cap_pts(p1, p2, w1, w2))


def lerp(a, b, t):
    return (a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t)


# ---------------- detail snippets (local coords) ----------------
def bolt(x, y, r=5.5):
    return (f'<circle cx="{f(x)}" cy="{f(y)}" r="{f(r)}" fill="#26282C" stroke="#0E0F11" stroke-width="1.5"/>'
            f'<circle cx="{f(x - r * 0.3)}" cy="{f(y - r * 0.3)}" r="{f(r * 0.35)}" fill="#8A8F95" opacity=".6"/>')


def hole(x, y, r=4.5):   # a rivet that has fallen out: a rust-ringed hole
    return (f'<circle cx="{f(x)}" cy="{f(y)}" r="{f(r + 2.5)}" fill="{RUST}" opacity=".8"/>'
            f'<circle cx="{f(x)}" cy="{f(y)}" r="{f(r)}" fill="#0B0807"/>')


def seam(pts, w=2.4):
    return (f'<path d="{pathd(pts, False)}" fill="none" stroke="#141518" stroke-width="{w}" stroke-linecap="round" opacity=".85"/>'
            f'<path d="{pathd([(x + 1.6, y + 1.6) for x, y in pts], False)}" fill="none" stroke="#C8CCD0" stroke-width="1" opacity=".18"/>')


def crack(pts, w=2.2):
    return f'<path d="{pathd(pts, False)}" fill="none" stroke="#0A0807" stroke-width="{w}" stroke-linejoin="round" stroke-linecap="round"/>'


def drip(x, y, length, w=7):
    return (f'<path d="M {f(x - w / 2)} {f(y)} Q {f(x)} {f(y - 3)} {f(x + w / 2)} {f(y)} L {f(x + w * 0.2)} {f(y + length)} '
            f'Q {f(x)} {f(y + length + 4)} {f(x - w * 0.2)} {f(y + length)} Z" fill="url(#drip)"/>')


def stripes(x0, y0, x1, y1, sw=20, lean=16, faded=True):
    """Hazard chevron paint in the box x0..x1, y0..y1 (drawn inside a part's clip)."""
    out = [f'<rect x="{f(x0)}" y="{f(y0)}" width="{f(x1 - x0)}" height="{f(y1 - y0)}" fill="{HAZ_Y}"/>']
    x = x0 - (y1 - y0)
    i = 0
    while x < x1 + sw:
        if i % 2:
            out.append(f'<path d="{pathd([(x, y1), (x + sw, y1), (x + sw + lean, y0), (x + lean, y0)])}" fill="{HAZ_K}"/>')
        x += sw
        i += 1
    if faded:
        out.append(f'<rect x="{f(x0)}" y="{f(y0)}" width="{f(x1 - x0)}" height="{f(y1 - y0)}" fill="#3A2C1E" opacity=".28"/>')
    return "".join(out)


def vent(x, y, w, h, n):
    out = []
    for i in range(n):
        yy = y + i * h / n
        out.append(f'<rect x="{f(x)}" y="{f(yy)}" width="{f(w)}" height="{f(h / n * 0.5)}" rx="2" fill="#0D0D0E"/>')
    return "".join(out)


def cavity(pts, ribs=()):
    """A missing plate: dark interior, torn bright edge."""
    d = pathd(pts)
    s = f'<path d="{d}" fill="#120F0D"/>'
    for r in ribs:
        s += f'<path d="{pathd(r, False)}" fill="none" stroke="#3A3532" stroke-width="5" stroke-linecap="round"/>'
    s += f'<path d="{d}" fill="none" stroke="#B9AFA6" stroke-width="1.6" opacity=".55" stroke-linejoin="bevel"/>'
    return s


def wire(pts, col=INSUL, w=6, frayed=False):
    d = "M {} {}".format(f(pts[0][0]), f(pts[0][1]))
    if len(pts) == 3:
        d += " Q {} {} {} {}".format(*map(f, (*pts[1], *pts[2])))
    elif len(pts) == 4:
        d += " C {} {} {} {} {} {}".format(*map(f, (*pts[1], *pts[2], *pts[3])))
    else:
        d += "".join(f" L {f(x)} {f(y)}" for x, y in pts[1:])
    s = (f'<path d="{d}" fill="none" stroke="#08080A" stroke-width="{f(w + 3)}" stroke-linecap="round"/>'
         f'<path d="{d}" fill="none" stroke="{col}" stroke-width="{f(w)}" stroke-linecap="round"/>'
         f'<path d="{d}" fill="none" stroke="#FFFFFF" stroke-width="{f(max(1, w * 0.25))}" stroke-linecap="round" opacity=".18" transform="translate(-1,-1)"/>')
    if frayed:
        x, y = pts[-1]
        for dx, dy in ((-5, 9), (0, 11), (5, 8)):
            s += f'<path d="M {f(x)} {f(y)} L {f(x + dx)} {f(y + dy)}" stroke="{COPPER}" stroke-width="1.6" stroke-linecap="round"/>'
    return s


def spark(x, y, r=12):
    pts = []
    for i in range(16):
        rr = r if i % 2 == 0 else r * 0.3
        a = math.pi * 2 * i / 16 + 0.2
        pts.append((x + rr * math.cos(a), y + rr * math.sin(a)))
    return (f'<circle cx="{f(x)}" cy="{f(y)}" r="{f(r * 2.2)}" fill="url(#sparkHalo)" style="mix-blend-mode:screen"/>'
            f'<path d="{pathd(pts)}" fill="#FFF6C8"/>')


# ---------------- figure context ----------------
class Fig:
    """Collects one figure's parts in local coordinates; places it at (tx, ty) with scale k (flip mirrors it)."""

    def __init__(self, tx, ty, k, flip=False, sense=0.0, shadow=True):
        self.tx, self.ty, self.k, self.flip, self.sense = tx, ty, k, flip, sense
        self.out = []
        self.glows = []          # world-space (x, y, r) of each live sensor, for re-lighting in the vignette
        if shadow:
            self.out.append('<ellipse cx="0" cy="2" rx="250" ry="24" fill="#000" opacity=".45" filter="url(#blur8)"/>')

    def part(self, d, mat, rust="M", paint="", detail="", outline=True, sw=3.0):
        o = self.out
        fill = MAT.get(mat, mat)
        o.append(f'<path d="{d}" fill="{fill}"/>')
        if paint or detail:
            cid = nid("c")
            defs.append(f'<clipPath id="{cid}"><path d="{d}"/></clipPath>')
        if paint:
            o.append(f'<g clip-path="url(#{cid})">{paint}</g>')
        if rust:
            o.append(f'<path d="{d}" fill="url(#fade)" filter="url(#rust{rust})"/>')
        if detail:
            o.append(f'<g clip-path="url(#{cid})">{detail}</g>')
        o.append(f'<path d="{d}" fill="url(#shade)"/>')
        if outline:
            o.append(f'<path d="{d}" fill="none" stroke="#0E0F11" stroke-width="{sw}" stroke-linejoin="round"/>')

    def raw(self, s):
        self.out.append(s)

    def world(self, x, y):
        sx = -self.k if self.flip else self.k
        return (self.tx + sx * x, self.ty + self.k * y)

    def sensor(self, x, y, r, dead=False, cracks=True):
        """A round optic/sensor. Live ones glow dim olive (idle) to bright sickly yellow-green (sensing)."""
        o = self.out
        o.append(f'<circle cx="{f(x)}" cy="{f(y)}" r="{f(r * 1.32)}" fill="#111214" stroke="#050506" stroke-width="2"/>')
        if dead:
            o.append(f'<circle cx="{f(x)}" cy="{f(y)}" r="{f(r)}" fill="url(#deadLens)"/>')
        else:
            g = "senseLens" if self.sense > 0.5 else "idleLens"
            o.append(f'<circle cx="{f(x)}" cy="{f(y)}" r="{f(r * 4.2)}" fill="url(#{g}Halo)" style="mix-blend-mode:screen"/>')
            o.append(f'<circle cx="{f(x)}" cy="{f(y)}" r="{f(r)}" fill="url(#{g})"/>')
            wx, wy = self.world(x, y)
            self.glows.append((wx, wy, r * self.k))
        if cracks:
            c = [(x - r * 0.9, y - r * 0.25), (x - r * 0.25, y - r * 0.05), (x + r * 0.1, y - r * 0.6), (x + r * 0.35, y - r * 0.2), (x + r * 0.95, y + r * 0.15)]
            o.append(crack(c, max(1.4, r * 0.09)))
            o.append(crack([(x - r * 0.25, y - r * 0.05), (x - r * 0.15, y + r * 0.85)], max(1.2, r * 0.07)))
        o.append(f'<circle cx="{f(x - r * 0.38)}" cy="{f(y - r * 0.42)}" r="{f(r * 0.16)}" fill="#fff" opacity=".55"/>')

    def svg(self):
        sx = -self.k if self.flip else self.k
        return f'<g transform="translate({f(self.tx)},{f(self.ty)}) scale({sx:.4f},{self.k:.4f})">' + "".join(self.out) + "</g>"


# ---------------- variant A: hunched heavy loader (1.45 u) ----------------
def fig_a(F):
    p = F.part
    # back hump behind the head
    p(rpoly([(-160, -556), (-125, -626), (0, -640), (128, -626), (165, -556)], 34), "dark", "H",
      detail=vent(-70, -628, 140, 52, 5))
    # legs
    p(cap((-78, -300), (-106, -208), 64), "dark", "M")
    p(cap((78, -300), (96, -212), 64), "dark", "M")
    p(rpoly([(-138, -196), (-74, -196), (-70, -42), (-142, -42)], 10), "yellow", "H",
      detail=seam([(-138, -150), (-72, -150)]) + bolt(-126, -175) + bolt(-86, -175) + drip(-120, -150, 60) + hole(-105, -120))
    p(rpoly([(64, -200), (126, -200), (136, -44), (62, -44)], 10), "yellow", "H",
      detail=cavity([(70, -150), (100, -160), (128, -140), (124, -92), (96, -84), (74, -98)],
                    ribs=[[(78, -140), (120, -128)], [(80, -112), (122, -104)]])
      + wire([(84, -150), (100, -125), (90, -96)], COPPER, 4) + wire([(110, -152), (104, -120), (114, -92)], WIRE_RED, 4)
      + bolt(78, -185) + bolt(112, -185))
    p(ell(-106, -206, 36, 32), "steel", "M", detail=bolt(-106, -206, 9))
    p(ell(96, -210, 36, 32), "steel", "M", detail=bolt(96, -210, 9))
    p(rpoly([(-182, -50), (-56, -52), (-44, -18), (-48, 0), (-186, 0), (-192, -22)], 12), "dark", "H",
      detail=seam([(-186, -16), (-46, -16)]))
    p(rpoly([(52, -54), (162, -52), (180, -20), (176, 0), (46, 0), (40, -18)], 12), "dark", "H",
      detail=seam([(42, -16), (178, -16)]))
    # pelvis and accordion waist
    p(rpoly([(-104, -338), (104, -344), (96, -282), (56, -262), (-56, -262), (-98, -282)], 14), "dark", "M",
      detail=bolt(-80, -322) + bolt(80, -326) + seam([(0, -340), (0, -264)]))
    for i in range(5):
        y = -398 + i * 14
        p(rpoly([(-50 + i, y), (50 - i, y), (50 - i, y + 16), (-50 + i, y + 16)], 6), "rubber", "", sw=2)
    F.raw(wire([(-40, -400), (-70, -360), (-60, -330)], INSUL, 7) + wire([(30, -400), (66, -350), (44, -300)], COPPER, 5))
    # torso
    p(rpoly([(-188, -600), (-60, -616), (70, -620), (192, -606), (180, -470), (122, -390), (-120, -386), (-178, -462)], 26),
      "yellow", "H",
      paint=stripes(-200, -478, 200, -442, 22, 16),
      detail=vent(-56, -580, 112, 60, 5)
      + seam([(-180, -500), (180, -508)]) + seam([(-6, -612), (-4, -500)])
      + cavity([(60, -568), (112, -584), (160, -570), (166, -520), (140, -512), (150, -488), (102, -480), (84, -510), (66, -500)],
               ribs=[[(80, -560), (150, -566)], [(84, -532), (156, -540)]])
      + wire([(92, -560), (120, -520), (104, -486)], COPPER, 5) + wire([(140, -566), (128, -530), (142, -494)], WIRE_RED, 4)
      + wire([(112, -565), (98, -530), (118, -494)], INSUL, 5)
      + "".join(bolt(x, -428) for x in (-110, -60, 0, 60, 110))
      + hole(-150, -470) + bolt(-160, -560) + bolt(170, -470)
      + drip(-110, -422, 40) + drip(-60, -420, 55) + drip(60, -420, 34) + drip(-140, -540, 70, 9)
      + crack([(-120, -600), (-100, -570), (-108, -548), (-86, -530)]))
    # pauldrons (the left one has a bite out of it)
    p(pathd(ell_pts(-206, -568, 80, 66, -8)), "yellow", "H",
      paint=stripes(-290, -560, -120, -530, 18, 12),
      detail=cavity([(-262, -620), (-236, -598), (-246, -578), (-222, -560), (-246, -540), (-280, -556), (-286, -600)])
      + wire([(-252, -590), (-262, -560), (-250, -530)], COPPER, 3) + bolt(-170, -610) + bolt(-150, -560))
    p(pathd(ell_pts(208, -578, 84, 70, 10)), "yellow", "H",
      detail=bolt(160, -620) + bolt(150, -560) + bolt(262, -540) + drip(200, -526, 40) + seam([(140, -590), (276, -566)]))
    # head, sunk below the shoulder line
    p(rpoly([(-50, -606), (54, -610), (64, -572), (58, -532), (-54, -530), (-62, -570)], 16), "yellow", "M",
      detail=f'<path d="{rpoly([(-46, -586), (50, -588), (48, -552), (-44, -550)], 6)}" fill="#0C0D0E"/>'
      + crack([(10, -610), (16, -596), (8, -588)]))
    F.sensor(-20, -569, 13)
    F.sensor(22, -570, 11, dead=True)
    p(rpoly([(14, -630), (50, -630), (50, -607), (14, -607)], 4), "dark", "M",
      detail=crack([(18, -626), (30, -615), (26, -610), (46, -626)], 1.6))
    # arms, hanging forward; the left one drags its knuckles
    p(cap((-226, -540), (-252, -384), 66), "dark", "M")
    p(cap((228, -548), (260, -404), 64), "dark", "M")
    p(ell(-252, -378, 38, 36), "steel", "M", detail=bolt(-252, -378, 10))
    p(ell(260, -398, 36, 34), "steel", "M", detail=bolt(260, -398, 10))
    p(cap((-254, -372), (-234, -182), 90, 74), "yellow", "H",
      paint=stripes(-300, -260, -190, -232, 16, 10),
      detail=seam([(-298, -310), (-200, -310)]) + bolt(-276, -340) + bolt(-232, -342) + drip(-266, -306, 50) + hole(-250, -205))
    p(cap((262, -392), (264, -238), 84, 72), "yellow", "H",
      detail=cavity([(232, -360), (276, -372), (296, -340), (290, -290), (250, -282), (236, -312)],
                    ribs=[[(244, -350), (288, -340)], [(244, -322), (288, -312)]])
      + wire([(250, -356), (268, -320), (256, -286)], COPPER, 4) + wire([(278, -360), (270, -320), (282, -288)], INSUL, 5)
      + bolt(240, -262) + bolt(286, -262))
    F.raw(wire([(-206, -520), (-180, -420), (-212, -300), (-218, -210)], INSUL, 9))
    p(ell(-234, -170, 30, 26), "dark", "M")
    p(ell(264, -226, 28, 24), "dark", "M")
    # claw hands
    p(rpoly([(-276, -168), (-190, -168), (-184, -120), (-282, -120)], 14), "dark", "M", detail=bolt(-233, -146, 7))
    for bx, tx, ty in ((-268, -286, -58), (-234, -238, -46), (-200, -186, -60)):
        p(cap((bx, -126), (tx, ty), 26, 14), "steel", "M", sw=2.5)
    p(rpoly([(222, -224), (306, -224), (300, -180), (228, -180)], 14), "dark", "M", detail=bolt(264, -204, 7))
    p(cap((238, -186), (226, -124), 24, 13), "steel", "M", sw=2.5)
    p(cap((268, -186), (272, -120), 24, 13), "steel", "M", sw=2.5)
    p(cap((296, -186), (300, -168), 22, 18), "steel", "H", sw=2.5)   # snapped finger
    F.raw(wire([(298, -170), (304, -150), (296, -132)], COPPER, 3, frayed=True))


# ---------------- variant B: spindly maintenance bot (1.60 u) ----------------
def fig_b(F):
    p = F.part
    # legs (knock-kneed)
    p(cap((-56, -372), (-72, -206), 42), "grey", "M")
    p(cap((56, -372), (52, -206), 42), "grey", "M")
    F.raw(wire([(-40, -360), (-50, -280), (-58, -210)], COPPER, 3) + wire([(70, -360), (68, -290), (64, -212)], INSUL, 4))
    p(cap((-72, -198), (-98, -40), 36, 30), "grey", "M",
      paint=stripes(-130, -150, -60, -128, 12, 8),
      detail=drip(-82, -120, 40, 5) + bolt(-80, -176, 4))
    p(cap((52, -198), (84, -42), 36, 30), "grey", "H", detail=crack([(56, -160), (70, -130), (64, -104)]) + bolt(60, -176, 4))
    F.raw(f'<path d="M -60 -190 L -84 -50" stroke="#B3B8BD" stroke-width="5"/><path d="M 44 -190 L 70 -50" stroke="#B3B8BD" stroke-width="5"/>')
    p(ell(-72, -202, 25, 22), "dark", "M")
    p(ell(52, -202, 25, 22), "dark", "M")
    p(rpoly([(-148, -34), (-84, -40), (-62, -12), (-64, 0), (-154, 0)], 10), "dark", "M")
    p(rpoly([(64, -36), (128, -32), (150, -4), (146, 0), (58, 0), (56, -14)], 10), "dark", "M")
    # pelvis, exposed spine
    p(rpoly([(-74, -398), (74, -400), (62, -350), (-62, -348)], 12), "dark", "M", detail=bolt(-50, -384, 4.5) + bolt(50, -386, 4.5))
    for i in range(5):
        y = -476 + i * 16
        p(rpoly([(-16, y), (16, y), (16, y + 12), (-16, y + 12)], 4), "dark", "L", sw=2)
    F.raw(wire([(-30, -480), (-40, -430), (-24, -400)], INSUL, 5) + wire([(26, -480), (44, -440), (30, -398)], WIRE_RED, 4))
    # torso: a ribcage frame with the chest plating mostly gone
    torso = rpoly([(-112, -642), (106, -648), (98, -546), (62, -470), (-62, -468), (-102, -548)], 34)
    F.raw(f'<path d="{torso}" fill="#120F0D"/>')
    F.raw(wire([(-60, -600), (-80, -520), (-40, -480)], COPPER, 4) + wire([(50, -610), (70, -540), (44, -478)], INSUL, 6)
          + wire([(-20, -500), (-30, -420), (-46, -330), (-40, -290)], INSUL, 5, frayed=True)
          + wire([(30, -496), (38, -420), (58, -350), (52, -318)], COPPER, 3, frayed=True))
    for i, (y, w) in enumerate(((-600, 96), (-570, 98), (-540, 90), (-510, 74))):
        if i == 2:
            continue   # a broken rib
        pts = ell_pts(0, y - 20, w, 34, 0, 18, 20, 160)
        band = pts + [(x * 0.84, y - 20 + (yy - y + 20) * 0.62) for x, yy in reversed(pts)]
        p(pathd(band), "grey", "M", sw=2)
    p(cap((-70, -540), (-92, -520), 12), "grey", "H", sw=2)   # the broken rib's stub
    p(rpoly([(-110, -644), (40, -650), (30, -596), (-30, -584), (-106, -590)], 18), "grey", "M",
      paint=stripes(-120, -630, 50, -608, 12, 9),
      detail=bolt(-90, -600, 4.5) + bolt(20, -640, 4.5) + drip(-60, -606, 26, 5) + crack([(0, -648), (-6, -626), (6, -612)]))
    # chest sensor dish (the thing that "smells" energy)
    p(ell(0, -540, 40, 38), "dark", "M", detail=seam(ell_pts(0, -540, 33, 31, 0, 30)))
    F.sensor(0, -540, 22)
    # neck and lolling head with a snapped antenna (Rivet's antenna, gone wrong)
    p(cap((8, -640), (40, -656), 22), "dark", "L", sw=2)
    head = [(10, -712), (78, -700), (70, -604), (2, -616)]
    p(rpoly(head, 12), "grey", "M",
      detail=f'<path d="{rpoly([(18, -684), (66, -676), (62, -644), (14, -652)], 5)}" fill="#0C0D0E"/>'
      + vent(20, -638, 40, 20, 3) + crack([(60, -706), (52, -690), (60, -680)]))
    F.sensor(28, -666, 8, dead=True, cracks=False)
    F.sensor(52, -662, 9)
    F.raw(wire([(44, -706), (52, -738), (84, -744)], "#121314", 3) + wire([(84, -744), (96, -730), (92, -712)], "#121314", 2))
    F.raw(f'<circle cx="92" cy="-708" r="6" fill="#2A3A44" stroke="#08080A" stroke-width="2"/>')
    # shoulders and long thin arms
    p(ell(-118, -626, 26, 24), "dark", "M")
    p(ell(116, -630, 26, 24), "dark", "M")
    p(cap((-122, -620), (-152, -452), 32), "grey", "M", detail=bolt(-136, -560, 4))
    p(ell(-152, -446, 19, 18), "dark", "L")
    p(cap((-152, -440), (-138, -262), 32, 28), "grey", "H",
      paint=stripes(-180, -330, -100, -306, 11, 8), detail=drip(-150, -300, 30, 5))
    p(rpoly([(-160, -268), (-118, -268), (-114, -230), (-162, -232)], 10), "dark", "M")
    for bx, tx, ty in ((-158, -170, -170), (-146, -150, -158), (-132, -128, -164), (-120, -108, -186)):
        p(cap((bx, -236), (tx, ty), 10, 7), "steel", "M", sw=2)
    # right arm: forearm plating gone, just two rods and wires
    p(cap((118, -624), (160, -472), 32), "grey", "M", detail=bolt(140, -560, 4))
    p(ell(160, -466, 19, 18), "dark", "L")
    F.raw('<path d="M 154 -460 L 168 -302" stroke="#0C0C0D" stroke-width="10" stroke-linecap="round"/>'
          '<path d="M 154 -460 L 168 -302" stroke="#9EA3A8" stroke-width="6" stroke-linecap="round"/>'
          '<path d="M 170 -458 L 180 -304" stroke="#0C0C0D" stroke-width="9" stroke-linecap="round"/>'
          '<path d="M 170 -458 L 180 -304" stroke="#7A5040" stroke-width="5" stroke-linecap="round"/>')
    F.raw(wire([(150, -450), (140, -380), (166, -310)], COPPER, 3) + wire([(176, -452), (190, -380), (176, -308)], INSUL, 4))
    p(rpoly([(150, -312), (192, -306), (192, -272), (148, -276)], 10), "dark", "M")
    for bx, tx, ty in ((154, 146, -212), (166, 166, -196), (178, 186, -206), (190, 210, -236)):
        p(cap((bx, -280), (tx, ty), 10, 7), "steel", "M", sw=2)


# ---------------- variant C: top-heavy one-armed riveter (1.30 u) ----------------
def fig_c(F):
    p = F.part
    # exhaust stack behind the crushed head
    F.raw(wire([(60, -500), (64, -560), (92, -572)], "#2C2F33", 16))
    # legs: one straight, one buckled
    p(cap((-62, -252), (-82, -152), 58), "dark", "M")
    p(cap((62, -252), (112, -164), 58), "dark", "M")
    p(cap((-82, -146), (-92, -44), 60, 54), "gun", "H", detail=bolt(-92, -120, 5) + drip(-80, -110, 40))
    p(cap((112, -158), (102, -44), 58, 54), "gun", "H", detail=crack([(96, -140), (110, -112), (100, -90)]))
    p(ell(-82, -150, 32, 30), "steel", "M")
    p(ell(112, -162, 32, 30), "steel", "M")
    p(rpoly([(-150, -52), (-50, -54), (-34, -20), (-38, 0), (-156, 0), (-160, -24)], 12), "dark", "H")
    p(rpoly([(48, -52), (148, -50), (166, -20), (162, 0), (42, 0), (40, -20)], 12), "dark", "H")
    # pelvis
    p(rpoly([(-90, -292), (92, -296), (84, -238), (-84, -236)], 14), "dark", "M", detail=bolt(-66, -278) + bolt(68, -280))
    F.raw(wire([(-40, -300), (-60, -260), (-40, -230)], INSUL, 7) + wire([(10, -306), (30, -270), (12, -236)], COPPER, 5))
    # barrel torso, leaning toward the heavy arm, Rivet's hazard band round its belly
    p(rpoly([(-152, -502), (162, -524), (180, -420), (124, -326), (-102, -318), (-142, -398)], 30), "gun", "H",
      paint=stripes(-180, -392, 200, -352, 20, 15),
      detail=seam([(-146, -440), (176, -456)]) + seam([(10, -520), (14, -444)])
      + "".join(bolt(x, -420 - x * 0.05) for x in (-110, -50, 70, 130)) + hole(10, -424)
      + drip(-50, -412, 50) + drip(70, -416, 40) + drip(130, -414, 60, 9)
      + crack([(-120, -500), (-100, -470), (-116, -450), (-96, -430)]))
    # the torn-off left shoulder: a socket full of wires, one still sparking
    p(rpoly([(-196, -486), (-150, -510), (-108, -490), (-104, -430), (-150, -414), (-190, -432)], 18), "gun", "H",
      detail=cavity([(-184, -480), (-160, -496), (-136, -484), (-126, -464), (-140, -440), (-170, -436), (-188, -452), (-176, -466)],
                    ribs=[[(-176, -470), (-136, -462)]]))
    F.raw(wire([(-166, -462), (-196, -420), (-184, -360)], COPPER, 4, frayed=True)
          + wire([(-152, -456), (-170, -400), (-150, -340), (-162, -300)], INSUL, 6, frayed=True)
          + wire([(-140, -462), (-150, -420), (-132, -388)], WIRE_RED, 4, frayed=True)
          + spark(-184, -354, 11))
    # crushed head with one big cyclops sensor
    p(rpoly([(-70, -500), (-50, -548), (30, -560), (72, -530), (76, -496)], 22), "gun", "H",
      detail=crack([(-40, -548), (-30, -530), (-44, -516)]) + seam([(-66, -510), (74, -512)]))
    F.sensor(2, -516, 26)
    # the big rivet-driver arm, dragging on the floor
    p(cap((206, -446), (252, -286), 92), "dark", "M")
    p(ell(252, -282, 48, 44), "steel", "M", detail=bolt(252, -282, 13))
    p(cap((252, -270), (258, -110), 132, 112), "gun", "H",
      paint=stripes(180, -232, 330, -196, 20, 14),
      detail=seam([(190, -150), (322, -146)]) + bolt(210, -256) + bolt(294, -256) + bolt(204, -170) + bolt(310, -168)
      + hole(258, -246) + drip(220, -192, 40) + drip(292, -192, 30))
    p(rpoly([(214, -116), (302, -116), (296, -60), (220, -60)], 10), "dark", "M", detail=vent(226, -108, 64, 40, 4))
    p(rpoly([(236, -62), (280, -62), (272, -10), (244, -10)], 6), "steel", "H")
    p(rpoly([(246, -12), (270, -12), (266, 0), (250, 0)], 3), "dark", "", sw=2)
    F.raw(wire([(176, -470), (160, -380), (204, -300), (198, -220)], INSUL, 10) + wire([(196, -488), (300, -420), (310, -330), (300, -240)], INSUL, 9))
    p(pathd(ell_pts(196, -470, 86, 72, -12)), "gun", "H",
      paint=stripes(110, -486, 290, -456, 18, 14),
      detail=bolt(150, -520) + bolt(250, -520) + bolt(268, -432) + seam([(116, -500), (276, -510)]) + drip(196, -452, 30))


# ---------------- Rivet ----------------
def rivet(cx, ground, r):
    cy = ground - r
    cid = nid("rv")
    defs.append(f'<clipPath id="{cid}"><circle cx="{f(cx)}" cy="{f(cy)}" r="{f(r)}"/></clipPath>')
    s = f'<ellipse cx="{f(cx)}" cy="{f(ground + 1)}" rx="{f(r * 0.9)}" ry="{f(r * 0.12)}" fill="#000" opacity=".5"/>'
    # antenna
    s += (f'<path d="M {f(cx)} {f(cy - r)} L {f(cx - r * 0.07)} {f(cy - r * 1.3)} L {f(cx - r * 0.18)} {f(cy - r * 1.58)}" '
          f'fill="none" stroke="#121314" stroke-width="{f(max(1.2, r * 0.04))}"/>'
          f'<circle cx="{f(cx - r * 0.2)}" cy="{f(cy - r * 1.64)}" r="{f(r * 0.07)}" fill="{RIVET_BLUE}"/>')
    s += f'<circle cx="{f(cx)}" cy="{f(cy)}" r="{f(r)}" fill="url(#rivetSteel)"/>'
    st = stripes(cx - r, cy - r * 0.17, cx + r, cy + r * 0.17, r * 0.16, r * 0.12, faded=False).replace(HAZ_Y, "#F29E1A")
    s += f'<g clip-path="url(#{cid})">{st}<path d="M {f(cx)} {f(cy - r)} L {f(cx)} {f(cy + r)}" stroke="#1A1B1D" stroke-width="{f(r * 0.015)}"/></g>'
    s += f'<circle cx="{f(cx)}" cy="{f(cy)}" r="{f(r)}" fill="url(#rivetShade)"/>'
    s += f'<circle cx="{f(cx)}" cy="{f(cy)}" r="{f(r * 0.3)}" fill="#121314"/>'
    hexp = [(cx + r * 0.17 * math.cos(math.radians(60 * i)), cy + r * 0.17 * math.sin(math.radians(60 * i))) for i in range(6)]
    s += f'<circle cx="{f(cx)}" cy="{f(cy)}" r="{f(r * 0.7)}" fill="url(#rivetEye)" style="mix-blend-mode:screen"/>'
    s += f'<path d="{pathd(hexp)}" fill="{RIVET_BLUE}"/>'
    s += f'<circle cx="{f(cx)}" cy="{f(cy)}" r="{f(r)}" fill="none" stroke="#0E0F11" stroke-width="{f(max(1, r * 0.025))}"/>'
    return s


# ---------------- defs ----------------
def rust_filter(fid, t, seed):
    t2 = t + 1.0
    return f'''<filter id="{fid}" x="0" y="0" width="1" height="1" color-interpolation-filters="sRGB">
<feTurbulence type="fractalNoise" baseFrequency="0.028" numOctaves="4" seed="{seed}" result="n"/>
<feColorMatrix in="n" type="matrix" values="0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 9 0 0 0 {-t}" result="m1"/>
<feColorMatrix in="n" type="matrix" values="0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 9 0 0 0 {-t2}" result="m2"/>
<feColorMatrix in="n" type="matrix" values="0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 10 0 0 -5.6" result="m3"/>
<feTurbulence type="fractalNoise" baseFrequency="0.05 0.012" numOctaves="2" seed="{seed + 7}" result="s"/>
<feColorMatrix in="s" type="matrix" values="0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 4 0 0 0 -2.3" result="m4"/>
<feTurbulence type="turbulence" baseFrequency="0.21" numOctaves="1" seed="{seed + 3}" result="p"/>
<feColorMatrix in="p" type="matrix" values="0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 16 0 0 0 -5.4" result="m5"/>
<feFlood flood-color="{GRIME}" flood-opacity=".35"/><feComposite in2="m4" operator="in" result="c4"/>
<feFlood flood-color="{RUST}"/><feComposite in2="m1" operator="in" result="c1"/>
<feFlood flood-color="{RUST_BLOOM}" flood-opacity=".85"/><feComposite in2="m3" operator="in" result="c3a"/>
<feComposite in="c3a" in2="m1" operator="in" result="c3"/>
<feFlood flood-color="{RUST_DEEP}"/><feComposite in2="m2" operator="in" result="c2"/>
<feFlood flood-color="#120A07" flood-opacity=".9"/><feComposite in2="m5" operator="in" result="c5a"/>
<feComposite in="c5a" in2="m1" operator="in" result="c5"/>
<feMerge result="all"><feMergeNode in="c4"/><feMergeNode in="c1"/><feMergeNode in="c3"/><feMergeNode in="c2"/><feMergeNode in="c5"/></feMerge>
<feComposite in="all" in2="SourceGraphic" operator="in"/>
</filter>'''


def lens_grad(gid, core, mid, edge, halo_op):
    return (f'<radialGradient id="{gid}" cx=".42" cy=".4" r=".65"><stop offset="0" stop-color="{GLOW_CORE}"/>'
            f'<stop offset=".35" stop-color="{core}"/><stop offset=".8" stop-color="{mid}"/><stop offset="1" stop-color="{edge}"/></radialGradient>'
            f'<radialGradient id="{gid}Halo"><stop offset="0" stop-color="{core}" stop-opacity="{halo_op}"/>'
            f'<stop offset=".35" stop-color="{core}" stop-opacity="{halo_op * 0.35}"/><stop offset="1" stop-color="{core}" stop-opacity="0"/></radialGradient>')


def base_defs():
    defs.append(rust_filter("rustL", 5.7, 11))
    defs.append(rust_filter("rustM", 5.15, 5))
    defs.append(rust_filter("rustH", 4.7, 23))
    defs.append('<linearGradient id="fade" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff" stop-opacity=".55"/>'
                '<stop offset="1" stop-color="#fff" stop-opacity="1"/></linearGradient>')
    defs.append('<linearGradient id="shade" x1=".15" y1="0" x2=".7" y2="1"><stop offset="0" stop-color="#fff" stop-opacity=".22"/>'
                '<stop offset=".32" stop-color="#fff" stop-opacity="0"/><stop offset=".62" stop-color="#000" stop-opacity="0"/>'
                '<stop offset="1" stop-color="#000" stop-opacity=".45"/></linearGradient>')
    defs.append(f'<linearGradient id="drip" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#7A3112" stop-opacity=".85"/>'
                f'<stop offset="1" stop-color="#5A2410" stop-opacity="0"/></linearGradient>')
    defs.append('<filter id="blur8" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="8"/></filter>')
    defs.append('<filter id="blur3"><feGaussianBlur stdDeviation="3"/></filter>')
    defs.append(lens_grad("idleLens", GLOW_IDLE, "#55601E", "#2A300F", 0.45))
    defs.append(lens_grad("senseLens", GLOW_SENSE, "#8E9E36", "#3E4614", 0.9))
    defs.append('<radialGradient id="deadLens" cx=".4" cy=".38" r=".7"><stop offset="0" stop-color="#3A3F44"/>'
                '<stop offset="1" stop-color="#0A0B0C"/></radialGradient>')
    defs.append('<radialGradient id="sparkHalo"><stop offset="0" stop-color="#FFE9A0" stop-opacity=".9"/>'
                '<stop offset="1" stop-color="#FFB040" stop-opacity="0"/></radialGradient>')
    defs.append('<radialGradient id="rivetSteel" cx=".36" cy=".3" r=".8"><stop offset="0" stop-color="#F2F4F6"/>'
                '<stop offset=".45" stop-color="#A8ADB2"/><stop offset="1" stop-color="#3A3E43"/></radialGradient>')
    defs.append('<radialGradient id="rivetShade" cx=".36" cy=".3" r=".85"><stop offset=".55" stop-color="#000" stop-opacity="0"/>'
                '<stop offset="1" stop-color="#000" stop-opacity=".45"/></radialGradient>')
    defs.append(f'<radialGradient id="rivetEye"><stop offset="0" stop-color="{RIVET_BLUE}" stop-opacity=".7"/>'
                f'<stop offset="1" stop-color="{RIVET_BLUE}" stop-opacity="0"/></radialGradient>')
    defs.append(f'<pattern id="grid" width="32" height="32" patternUnits="userSpaceOnUse"><path d="M 32 0 L 0 0 0 32" fill="none" stroke="{GRID}" stroke-width="1"/></pattern>')
    defs.append('<linearGradient id="panel" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#24272D"/><stop offset="1" stop-color="#1E2126"/></linearGradient>')


# ---------------- layout ----------------
body = []


def text(x, y, s, size=18, col=WHITE, weight="400", anchor="start", family="Segoe UI", style="", ls=0):
    s = s.replace("&", "&amp;")
    return (f'<text x="{f(x)}" y="{f(y)}" font-family="{family}" font-size="{size}" font-weight="{weight}" fill="{col}" '
            f'text-anchor="{anchor}" letter-spacing="{ls}" {style}>{s}</text>')


def panel(x, y, w, h):
    return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="10" fill="url(#panel)" stroke="#3A3F47" stroke-width="1.5"/>'


def build():
    base_defs()
    body.append(f'<rect width="{W}" height="{H}" fill="{BG}"/><rect width="{W}" height="{H}" fill="url(#grid)"/>')
    # header
    body.append(text(48, 104, "CORRUPTED ROBOT", 76, ORANGE, "700", family="Bahnschrift", ls=1))
    body.append(text(52, 150, "Enemy concept sheet  ·  2D concept, before modelling  ·  v0.1", 30, WHITE, "300"))
    body.append(text(830, 66, "Humanoid robots corroded by the warehouse's hazards. Not sentient: they wander, and when they sense an", 19, GREY))
    body.append(text(830, 92, "energy source they converge on it and try to destroy it. Three silhouette directions below, all built from", 19, GREY))
    body.append(text(830, 118, "Rivet's own palette family (steel, hazard yellow, copper) gone to rust, with one dim, sickly sensor glow", 19, GREY))
    body.append(text(830, 144, "as the focal point. Scale: 100 game px = 1 Unity unit; Rivet is 0.36 u across.", 19, GREY))

    # ---- variant panels ----
    variants = [
        ("A", "HEAVY LOADER", "1.45 u", fig_a, ["Top-heavy warehouse loader. Head sunk between the", "shoulders, knuckles dragging: big, slow, unmistakable."]),
        ("B", "MAINTENANCE BOT", "1.60 u", fig_b, ["Spindly service frame in Rivet's grey and hazard band:", "a lanky sibling gone wrong. Senses with a chest dish."]),
        ("C", "ONE-ARMED RIVETER", "1.30 u", fig_c, ["Lopsided: one arm torn off, the other a huge rivet", "driver dragged along the floor. Crushed cyclops head."]),
    ]
    glows_all = []
    for i, (tag, name, hgt, fn, lines) in enumerate(variants):
        x0 = 40 + i * 520
        body.append(panel(x0, 190, 500, 830))
        body.append(text(x0 + 22, 232, tag, 34, ORANGE, "700", family="Bahnschrift"))
        body.append(text(x0 + 56, 230, name, 25, WHITE, "600"))
        body.append(text(x0 + 478, 230, hgt, 22, GREY, "400", anchor="end"))
        ground = 930
        body.append(f'<line x1="{x0 + 20}" y1="{ground}" x2="{x0 + 480}" y2="{ground}" stroke="#3A3F47" stroke-width="2"/>')
        F = Fig(x0 + 250, ground, 0.85)
        fn(F)
        body.append(F.svg())
        for j, ln in enumerate(lines):
            body.append(text(x0 + 22, 966 + j * 24, ln, 17.5, GREY))

    # ---- colour & material panel ----
    px, py = 1600, 190
    body.append(panel(px, py, 760, 830))
    body.append(text(px + 24, py + 42, "COLOUR & MATERIAL", 26, ORANGE, "700", family="Bahnschrift"))
    body.append(text(px + 24, py + 70, "Rivet's palette, aged. Matte: rust and grime kill the highlights (SurfaceMatte).", 16.5, GREY))
    sw = [
        (MAT["yellow"], "Loader yellow (A)", "Rivet yellow #F29E1A, faded"),
        (MAT["grey"], "Service grey (B)", "Rivet shell #9EA3A8, weathered"),
        (MAT["gun"], "Gunmetal (C)", "Rivet face plate #5C6168"),
        (MAT["dark"], "Frame / joints", "Rivet seam/bezel"),
        (RUST, "Rust", "edges and lower plates"),
        (RUST_DEEP, "Deep rust / pitting", "patch cores, lost rivets"),
        (RUST_BLOOM, "Rust bloom", "fresh flakes in patches"),
        (GRIME, "Grime streaks", "runs from seams, bolts"),
        (COPPER, "Exposed copper", "Rivet's coil copper #C76B38"),
        (VERDI, "Verdigris", "copper only; not acid"),
        (INSUL, "Insulation", "black, faded red"),
        (HAZ_Y, "Hazard chevrons", "Rivet's band, chipped"),
    ]
    for i, (col, name, note) in enumerate(sw):
        cx = px + 24 + (i % 2) * 370
        cy = py + 96 + (i // 2) * 58
        body.append(f'<rect x="{cx}" y="{cy}" width="44" height="44" rx="5" fill="{col}" stroke="#0E0F11" stroke-width="1.5"/>')
        body.append(text(cx + 56, cy + 19, f"{name}", 17, WHITE, "600"))
        body.append(text(cx + 56, cy + 39, f"{col}  ·  {note}", 13.5, DIM, family="Consolas"))
    # glow strip
    gy = py + 448
    body.append(text(px + 24, gy, "ENERGY-SENSING GLOW", 19, ORANGE, "700", family="Bahnschrift"))
    body.append(text(px + 24, gy + 24, "Dim sickly olive at rest, flaring yellow-green when it senses energy. Deliberately clear of", 15.5, GREY))
    body.append(text(px + 24, gy + 44, "Rivet's blue/green/red eye states, acid green, orb cyan and the bay's yellow field.", 15.5, GREY))
    chips = [(GLOW_IDLE, "Idle #8E9E36"), (GLOW_SENSE, "Sensing #C9DA55"), (GLOW_CORE, "Core #F0F6A8"),
             ("#73FF4D", "acid (avoid)"), ("#8CEBFF", "orb (avoid)"), (RIVET_BLUE, "Rivet (avoid)")]
    for i, (col, lab) in enumerate(chips):
        cx = px + 24 + i * 120
        op = "1" if i < 3 else ".55"
        body.append(f'<rect x="{cx}" y="{gy + 60}" width="104" height="26" rx="4" fill="{col}" opacity="{op}"/>')
        body.append(text(cx, gy + 104, lab, 13, WHITE if i < 3 else DIM))
    # detail callouts
    dy = py + 598
    body.append(text(px + 24, dy, "DETAILS", 19, ORANGE, "700", family="Bahnschrift"))
    det = Fig(0, 0, 1, shadow=False)
    callouts = []
    # 1 pitted plate
    c1 = Fig(px + 120, dy + 102, 1.0, shadow=False)
    c1.part(rpoly([(-86, -86), (86, -86), (86, 86), (-86, 86)], 4), "yellow", "H",
            paint=stripes(-90, 20, 90, 54, 18, 14),
            detail=bolt(-60, -60, 8) + hole(60, -60, 6) + bolt(-60, 60, 8) + drip(-60, -50, 70, 9) + crack([(10, -86), (20, -40), (6, -10), (30, 20)]))
    callouts.append((c1, "Pitted plate", "rust from edges in; a lost rivet"))
    c2 = Fig(px + 370, dy + 102, 1.0, shadow=False)
    c2.part(rpoly([(-86, -86), (86, -86), (86, 86), (-86, 86)], 4), "gun", "M",
            detail=cavity([(-60, -70), (40, -76), (70, -30), (52, 40), (0, 70), (-54, 50), (-70, 0)],
                          ribs=[[(-50, -40), (50, -46)], [(-50, 10), (52, 4)]])
            + wire([(-40, -66), (-10, -10), (-30, 64)], COPPER, 6) + wire([(-10, -70), (20, 0), (0, 66)], INSUL, 8)
            + wire([(20, -70), (40, -20), (30, 60)], WIRE_RED, 6) + wire([(36, -60), (60, 0), (50, 30)], VERDI, 5))
    callouts.append((c2, "Exposed wiring", "missing plate, torn bright edge"))
    c3 = Fig(px + 590, dy + 102, 1.0, shadow=False)
    c3.part(rpoly([(-110, -86), (110, -86), (110, 86), (-110, 86)], 4), "dark", "L")
    c3.sensor(-52, 0, 34)
    c3s = Fig(px + 590 + 52, dy + 102, 1.0, shadow=False, sense=1.0)
    c3s.sensor(0, 0, 34)
    callouts.append((c3, "Cracked sensor", "idle (left) / sensing (right)"))
    for F, t1, t2 in callouts:
        body.append(F.svg())
    body.append(c3s.svg())
    for i, (F, t1, t2) in enumerate(callouts):
        cx = (px + 120, px + 370, px + 590)[i]
        body.append(text(cx, dy + 206, t1, 16, WHITE, "600", anchor="middle"))
        body.append(text(cx, dy + 224, t2, 13.5, DIM, anchor="middle"))

    # ---- scale lineup ----
    sx0, sy0, sw_, sh_ = 40, 1040, 1030, 440
    body.append(panel(sx0, sy0, sw_, sh_))
    body.append(text(sx0 + 22, sy0 + 38, "SCALE  ·  next to Rivet", 24, ORANGE, "700", family="Bahnschrift"))
    body.append(text(sx0 + sw_ - 22, sy0 + 36, "All three are at or above Rivet's single jump: he double-jumps them (~2.2 u) or goes round.", 15, GREY, anchor="end"))
    U = 200.0
    ground = sy0 + sh_ - 32
    for v in (0.5, 1.0, 1.5):
        yy = ground - v * U
        body.append(f'<line x1="{sx0 + 80}" y1="{f(yy)}" x2="{sx0 + sw_ - 20}" y2="{f(yy)}" stroke="#4A5059" stroke-width="1" stroke-dasharray="4 6"/>')
        body.append(text(sx0 + 70, yy + 5, f"{v:.1f} u", 14, DIM, anchor="end", family="Consolas"))
    jy = ground - 1.29 * U
    body.append(f'<line x1="{sx0 + 80}" y1="{f(jy)}" x2="{sx0 + sw_ - 20}" y2="{f(jy)}" stroke="{ORANGE}" stroke-width="1.5" stroke-dasharray="10 6" opacity=".8"/>')
    body.append(text(sx0 + sw_ - 24, jy - 8, "Rivet single jump ~1.29 u", 14, ORANGE, anchor="end"))
    body.append(f'<line x1="{sx0 + 20}" y1="{ground}" x2="{sx0 + sw_ - 20}" y2="{ground}" stroke="#5A616B" stroke-width="2"/>')
    body.append(text(sx0 + 70, ground + 5, "0", 14, DIM, anchor="end", family="Consolas"))
    k = U / REF
    body.append(rivet(sx0 + 140, ground, 0.18 * U))
    body.append(text(sx0 + 140, ground + 24, "Rivet 0.36 u", 15, WHITE, anchor="middle"))
    for (tag, fn, hgt), x in zip((("A", fig_a, "1.45"), ("B", fig_b, "1.60"), ("C", fig_c, "1.30")), (sx0 + 330, sx0 + 585, sx0 + 830)):
        F = Fig(x, ground, k)
        fn(F)
        body.append(F.svg())
        body.append(text(x, ground + 24, f"{tag}  {hgt} u", 15, WHITE, anchor="middle"))

    # ---- behaviour vignette ----
    vx, vy, vw, vh = 1090, 1040, 1270, 440
    cid = nid("vig")
    defs.append(f'<clipPath id="{cid}"><rect x="{vx}" y="{vy}" width="{vw}" height="{vh}" rx="10"/></clipPath>')
    orb_x, vg = vx + 690, vy + vh - 40
    defs.append(f'<linearGradient id="wall" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#14171B"/><stop offset="1" stop-color="#1F242A"/></linearGradient>')
    defs.append(f'<radialGradient id="dark" cx="{orb_x}" cy="{vg - 30}" r="760" gradientUnits="userSpaceOnUse">'
                f'<stop offset="0" stop-color="#05070A" stop-opacity="0"/><stop offset=".22" stop-color="#05070A" stop-opacity=".12"/>'
                f'<stop offset="1" stop-color="#05070A" stop-opacity=".78"/></radialGradient>')
    defs.append(f'<radialGradient id="orbLight" cx="{orb_x}" cy="{vg - 40}" r="300" gradientUnits="userSpaceOnUse">'
                f'<stop offset="0" stop-color="#8CEBFF" stop-opacity=".55"/><stop offset=".3" stop-color="#8CEBFF" stop-opacity=".16"/>'
                f'<stop offset="1" stop-color="#8CEBFF" stop-opacity="0"/></radialGradient>')
    v = [f'<g clip-path="url(#{cid})">', f'<rect x="{vx}" y="{vy}" width="{vw}" height="{vh}" fill="url(#wall)"/>']
    for i in range(14):   # wall panels
        xx = vx + i * 96
        v.append(f'<rect x="{xx + 4}" y="{vy + 60}" width="88" height="{vg - vy - 70}" fill="#1B1F24" stroke="#262B31" stroke-width="2"/>')
    v.append(f'<rect x="{vx}" y="{vy + 34}" width="{vw}" height="14" fill="#101215"/>')
    v.append(f'<rect x="{vx}" y="{vg}" width="{vw}" height="{vh}" fill="#24282E"/><rect x="{vx}" y="{vg}" width="{vw}" height="4" fill="#3A3F47"/>')
    # crate with Rivet watching from the left
    v.append(f'<rect x="{vx + 40}" y="{vg - 120}" width="120" height="120" fill="#5A3E26" stroke="#2A1D12" stroke-width="3"/>'
             f'<path d="M {vx + 46} {vg - 6} L {vx + 154} {vg - 114}" stroke="#3A2716" stroke-width="12"/>'
             f'<rect x="{vx + 40}" y="{vg - 120}" width="120" height="120" fill="none" stroke="#3A2716" stroke-width="12"/>')
    v.append(rivet(vx + 100, vg - 120, 0.18 * 150))
    # far background bot (smaller, dimmer)
    vgl = []
    Fb = Fig(vx + 1150, vg - 26, 0.28, flip=True, sense=1.0)
    fig_b(Fb)
    v.append(f'<g opacity=".75">{Fb.svg()}</g>')
    vgl += Fb.glows
    # the orb on a broken pallet
    v.append(f'<rect x="{orb_x - 70}" y="{vg - 20}" width="140" height="20" fill="#3A2A1A" stroke="#1A120B" stroke-width="2"/>')
    hexo = [(orb_x + 26 * math.cos(math.radians(60 * i + 30)), vg - 52 + 26 * math.sin(math.radians(60 * i + 30))) for i in range(6)]
    hexi = [(orb_x + 19 * math.cos(math.radians(60 * i + 30)), vg - 52 + 19 * math.sin(math.radians(60 * i + 30))) for i in range(6)]
    # robots converging
    Fa = Fig(vx + 420, vg, 0.38, sense=1.0)
    fig_a(Fa)
    Fc = Fig(vx + 960, vg, 0.4, flip=True, sense=1.0)
    fig_c(Fc)
    v.append(Fa.svg())
    v.append(Fc.svg())
    vgl += Fa.glows + Fc.glows
    v.append(f'<rect x="{vx}" y="{vy}" width="{vw}" height="{vh}" fill="url(#dark)"/>')
    v.append(f'<circle cx="{orb_x}" cy="{vg - 40}" r="300" fill="url(#orbLight)" style="mix-blend-mode:screen"/>')
    v.append(f'<path d="{pathd(hexo)}" fill="#121314" stroke="#050506" stroke-width="2"/><path d="{pathd(hexi)}" fill="#BFF4FF"/>')
    for gx, gy_, gr in vgl:   # sensors re-lit over the darkness: they are the only warm-sick lights in the room
        v.append(f'<circle cx="{f(gx)}" cy="{f(gy_)}" r="{f(gr * 5)}" fill="url(#senseLensHalo)" style="mix-blend-mode:screen"/>')
        v.append(f'<circle cx="{f(gx)}" cy="{f(gy_)}" r="{f(gr)}" fill="url(#senseLens)"/>')
    # converge arrows
    defs.append(f'<marker id="arrow" viewBox="0 0 10 10" refX="8" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">'
                f'<path d="M 0 0 L 10 5 L 0 10 z" fill="{GLOW_SENSE}"/></marker>')
    for d in (f"M {vx + 300} {vg - 250} Q {vx + 480} {vg - 300} {orb_x - 60} {vg - 120}",
              f"M {vx + 1090} {vg - 270} Q {vx + 900} {vg - 320} {orb_x + 60} {vg - 120}",
              f"M {vx + 1220} {vg - 170} Q {vx + 1180} {vg - 230} {vx + 1100} {vg - 220}"):
        v.append(f'<path d="{d}" fill="none" stroke="{GLOW_SENSE}" stroke-width="2.5" stroke-dasharray="9 7" opacity=".75" marker-end="url(#arrow)"/>')
    v.append("</g>")
    body.append("".join(v))
    body.append(f'<rect x="{vx}" y="{vy}" width="{vw}" height="{vh}" rx="10" fill="none" stroke="#3A3F47" stroke-width="1.5"/>')
    body.append(text(vx + 22, vy + 38, "BEHAVIOUR  ·  drawn to energy", 24, ORANGE, "700", family="Bahnschrift"))
    body.append(text(vx + vw - 22, vy + 36, "wander  >  sense (glow flares)  >  converge  >  destroy", 17, WHITE, anchor="end"))
    body.append(text(vx + vw - 22, vy + 58, "Rivet is an energy source too: hide, lure, or deny them the orb.", 15, GREY, anchor="end"))
    body.append(text(48, H - 8, "Drawn procedurally by Tools/Concept/corrupted_robot_concept.py (SVG, rendered with Edge). Concept only: proportions to be confirmed before modelling.", 13, DIM))


build()
svg = (f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}">'
       f'<defs>{"".join(defs)}</defs>{"".join(body)}</svg>')
svg_path = os.path.join(WORK, "CorruptedRobot_Concept_v0.1.svg")
html_path = os.path.join(WORK, "CorruptedRobot_Concept_v0.1.html")
with open(svg_path, "w", encoding="utf-8") as fh:
    fh.write(svg)
with open(html_path, "w", encoding="utf-8") as fh:
    fh.write(f'<!doctype html><html><head><meta charset="utf-8"><style>html,body{{margin:0;padding:0;background:{BG};overflow:hidden}}'
             f'svg{{display:block}}</style></head><body>{svg}</body></html>')
edge = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
os.makedirs(os.path.dirname(OUT), exist_ok=True)
subprocess.run([edge, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1",
                f"--window-size={W},{H}", f"--user-data-dir={os.path.join(WORK, 'edge_profile')}",
                "--virtual-time-budget=8000", f"--screenshot={OUT}", "file:///" + html_path.replace("\\", "/")], check=True, timeout=180)
print("CONCEPT_WRITTEN", OUT)
