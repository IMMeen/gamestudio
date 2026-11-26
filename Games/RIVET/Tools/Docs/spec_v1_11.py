"""Design spec v1.10 -> v1.11 (build v0.5.3). Pages 27-29 are rebuilt and new pages are added after them:
  16 Open Items (p27): Act Two, Flingers and the Static Burst unlock replace the rooftop-act item.
  17 Sandbox and Test Powers (pp28-29): the Heavy Loader by the start and section 9, the Sandbox in the level editor,
     Static Burst as lightning arcs with a live hit window, the Heavy Loader threat; the burst still re-captured.
  18 Corrupted Robots (pp30-31): the three varieties (Flingers planned), the Heavy Loader, Static Burst against them.
  19 Act Two: The Devastation (pp32-35): the ruined city, its hazards, the Scamper, Levels 11-13, the orb rule.
Contents, bookmarks, cover line and metadata updated. Layout and type match the earlier pages (spec_v1_10.py).
Usage: python -I spec_v1_11.py <v1.10.pdf> <v1.11.pdf> <stills dir> <Art/Concept dir>
  stills: Tools/Docs/capture_act2.ps1 (A11_chamber, A11_deck, A11_street, A12_pile, A12_tremor, A13_glide,
  A13_street) plus the thread stills static_burst_bots, static_burst_loader, hit_loader_rigid, loader_windup, sc_flung.
"""
import os, re, sys, pymupdf

sys.stdout.reconfigure(encoding="utf-8", errors="replace")
src_path, dst, caps, concept = sys.argv[1:5]
doc = pymupdf.open(src_path)
src = pymupdf.open(src_path)
ARIAL, ARIAL_B = r"C:\Windows\Fonts\arial.ttf", r"C:\Windows\Fonts\arialbd.ttf"
INK, MUTED, ORANGE = (0x1f / 255, 0x23 / 255, 0x28 / 255), (0x5b / 255, 0x61 / 255, 0x68 / 255), (0xc9 / 255, 0x82 / 255, 0x1f / 255)
HEAD_BG, ROW_ALT, RULE = (0.1216, 0.1373, 0.1569), (0.9569, 0.9451, 0.9176), (0.8471, 0.8235, 0.7765)
L, R_ = 60, 552
FONTS = {False: pymupdf.Font(fontfile=ARIAL), True: pymupdf.Font(fontfile=ARIAL_B)}
log = []


def text(page, x, y, s, size, color, bold=False):
    # unique font names: the copied running header carries its own F_r
    page.insert_text((x, y), s, fontname="SB_b" if bold else "SB_r", fontfile=ARIAL_B if bold else ARIAL, fontsize=size, color=color)


def wrap(s, size, width, bold=False):
    out, line = [], ""
    for word in s.split(" "):
        trial = (line + " " + word).strip()
        if FONTS[bold].text_length(trial, fontsize=size) <= width or not line:
            line = trial
        else:
            out.append(line); line = word
    if line: out.append(line)
    return out


def para(page, y, s, size=9.6, color=INK, x0=L, x1=R_, lh=1.45):
    for ln in wrap(s, size, x1 - x0):
        text(page, x0, y + size, ln, size, color)
        y += size * lh
    return y + 4


def bullets(page, y, items, size=9.6):
    """The spec's bullet lists: a bold lead-in, then the text, hanging under the bullet."""
    for lead, body in items:
        lines = wrap(lead + " " + body, size, R_ - L - 12)
        text(page, L, y + size, "\u2022", size, INK)
        for k, ln in enumerate(lines):
            if k == 0 and ln.startswith(lead):
                text(page, L + 12, y + size, lead, size, INK, bold=True)
                rest = ln[len(lead):]
                text(page, L + 12 + FONTS[True].text_length(lead, fontsize=size), y + size, rest, size, INK)
            else:
                text(page, L + 12, y + size, ln, size, INK)
            y += size * 1.45
        y += 3
    return y + 4


def heading(page, y, s, size=13.5, color=ORANGE):
    text(page, L, y + size, s, size, color, bold=True)
    return y + size + 10


def title(page, y, s):
    text(page, L, y + 20.3, s, 19, INK, bold=True)
    return y + 34


def table(page, y, cols, rows, size=8.6):
    """cols: [(header, x0)]; rows: lists of cell strings. Wraps cells; alternate rows shaded like the spec's tables."""
    xs = [c[1] for c in cols] + [R_ + 6]
    page.draw_rect(pymupdf.Rect(L - 6, y, R_ + 6, y + 18.2), color=None, fill=HEAD_BG)
    for (h, x) in cols:
        text(page, x, y + 12.1, h, size, (1, 1, 1), bold=True)
    y += 18.2
    for k, row in enumerate(rows):
        cells = [wrap(c, size, xs[i + 1] - xs[i] - 10, bold=(i == 0)) for i, c in enumerate(row)]
        h = max(len(c) for c in cells) * size * 1.3 + 9
        if k % 2 == 1:
            page.draw_rect(pymupdf.Rect(L - 6, y, R_ + 6, y + h), color=None, fill=ROW_ALT)
        for i, c in enumerate(cells):
            for j, ln in enumerate(c):
                text(page, xs[i], y + 4 + size + j * size * 1.3, ln, size, INK, bold=(i == 0))
        y += h
        page.draw_line((L - 6, y), (R_ + 6, y), color=RULE, width=0.4)
    return y + 10


def new_page(number):
    p = doc.new_page(width=612, height=792)
    p.show_pdf_page(pymupdf.Rect(0, 0, 612, 56), src, 26, clip=pymupdf.Rect(0, 0, 612, 56))   # running header
    text(p, 558 - FONTS[False].text_length(f"Page {number}", fontsize=7.8), 755.6, f"Page {number}", 7.8, MUTED)
    return p


def image_bytes(path, clip=None, width=960):
    """JPEG of an image (or of a clip of it, in its own pixels), scaled to width."""
    pix = pymupdf.Pixmap(path)
    if pix.alpha: pix = pymupdf.Pixmap(pix, 0)
    if clip:
        tmp = pymupdf.open(); pg = tmp.new_page(width=pix.width, height=pix.height)
        pg.insert_image(pg.rect, pixmap=pix)
        pix = pg.get_pixmap(clip=pymupdf.Rect(clip))
    h = round(width * pix.height / pix.width)
    return pymupdf.Pixmap(pix, width, h, None).tobytes("jpeg", jpg_quality=88), pix.width / pix.height


def picture(page, path, rect, clip=None):
    data, _ = image_bytes(path, clip)
    page.insert_image(rect, stream=data)


def captioned(page, y, shots, cols=2, gap=12):
    """A grid of 16:9 pictures with centred captions. shots: [(path, caption, clip or None)]. Returns the y below."""
    w = (R_ - L - gap * (cols - 1)) / cols; h = w * 9 / 16
    for k, (path, cap, clip) in enumerate(shots):
        x0 = L + (k % cols) * (w + gap); y0 = y + 4 + (k // cols) * (h + 26)
        picture(page, path, pymupdf.Rect(x0, y0, x0 + w, y0 + h), clip)
        tw = FONTS[False].text_length(cap, fontsize=8.3)
        text(page, x0 + (w - tw) / 2, y0 + h + 12, cap, 8.3, MUTED)
    rows = (len(shots) + cols - 1) // cols
    return y + 4 + rows * (h + 26)


def sheet(page, y, path, cap, width=R_ - L):
    """A concept or model sheet at its own aspect, centred, with a caption."""
    data, aspect = image_bytes(path, width=1600)
    h = width / aspect; x0 = L + (R_ - L - width) / 2
    page.insert_image(pymupdf.Rect(x0, y + 4, x0 + width, y + 4 + h), stream=data)
    tw = FONTS[False].text_length(cap, fontsize=8.3)
    text(page, L + (R_ - L - tw) / 2, y + 4 + h + 12, cap, 8.3, MUTED)
    return y + h + 26


C = lambda name: os.path.join(caps, name + ".png")
A = lambda name: os.path.join(concept, name + ".png")

# The v1.9 sandbox stills (Wall Jump, Glide, Shield) are reused from page 29 as they are.
old29 = [src.extract_image(x[0])["image"] for x in src[28].get_images(full=True)]
doc.delete_pages(26, 28)   # pages 27-29 are rebuilt below

# ---------------- page 27: open items ----------------
p = new_page(27)
y = title(p, 62, "16. Open Items")
y = bullets(p, y, [
    ("Act Two, Levels 14 on.", "Levels 11-13 are built (section 19). The rest of the act is still to design. Matt's description "
     "puts only Scampers in its first three levels, so Heavy Loaders and Flingers are free for the later ones."),
    ("Flingers.", "Planned, not built: man-sized Corrupted Robots that fling chunks of rubble at Rivet from afar (section 18). "
     "No concept, model, behaviour or numbers exist yet; the concept goes to Matt before any rigging."),
    ("Static Burst unlock.", "Rivet simply has Static Burst from Level 11; nothing marks the moment. The Level 11 flow review "
     "(Docs/Reviews/Level11_Flow_Review_v1.md, item 3) suggests the usual unlock banner and sound as Level 11 starts, or an "
     "Upgrade Chamber at the top of Level 10 for about 15 orbs, since Levels 8-10's orbs buy nothing. Not decided."),
    ("Wall Jump and Shield.", "Still sandbox-only test powers; no story level grants them yet."),
    ("Act Two in the editor.", "The level editor opens Levels 1-10 and the Sandbox. Levels 11-13 are built in code and cannot "
     "be edited there yet, and the editor has no tools for Scampers, vehicles, toxic pits or debris zones."),
    ("Unity-era text.", "Sections 11 (Audio), 13 (Level Editor) and 14 (Technical Notes) still describe the browser prototype "
     "in places (Web Audio, browser storage, one HTML file) and need a rewrite for the Unity build."),
    ("Level 7 economy.", "Consider lowering the 50-orb cost or adding orbs if playtesters arrive short."),
    ("Level 10 opening.", "Consider lengthening the first climb chain or moving the third gantry closer if the jump proves "
     "too strict."),
    ("Leaderboard reach.", "Viewers and outside visitors cannot post to the shared board. Opening it to them would need a "
     "different sharing setup."),
    ("More challenges.", "New challenges slot into the same list, timer, ghost and leaderboard; each needs its own access "
     "rules for the shared board."),
])
log.append(f"p27 ends at y={y:.0f}")

# ---------------- page 28: sandbox ----------------
p = new_page(28)
y = title(p, 62, "17. Sandbox and Test Powers")
y = para(p, y, "The sandbox is a long test level for movement, new powers and enemies, opened from the title screen's level grid "
               "(the S tile after Level 13). It has nine sections: one per power, each with easy elements first and harder ones "
               "after, then the Corrupted Robots before the exit. Each starts with a checkpoint and a sign naming it and its "
               "controls. A Heavy Loader also waits on the flat just past section 1's hill, so it can be tried straight away. Rivet "
               "starts with every power. The sandbox never touches the story wallet or progress. Wall Jump and Shield are granted "
               "nowhere else yet; Static Burst is Rivet's from Level 11 and Glide is bought in Level 11 (section 19).")
y = para(p, y, "The level editor can open and save the Sandbox (the S tile in its picker). A Threats group places Heavy Loaders "
               "(R), patrol bots (U), zappers (Z) and turrets (Y), and the panel sets a Loader's wander strip. Edits replace the "
               "Sandbox in play; Reset level restores the original. Level documents keep the test powers and these threats.")
y = heading(p, y, "Test powers")
y = table(p, y, [("Power", 59), ("Control", 140), ("Behaviour", 262)], [
    ["Wall Jump", "Jump (Space / A) while touching a wall in mid-air",
     "Pushes off up and away from the wall (rise 686 px/s, sideways 380 px/s), towards the opposite wall of a shaft. "
     "0.14 s grace after touching the wall; steering returns 0.16 s after the push. Pressing into a wall slides down it at "
     "most 240 px/s. Each wall jump refreshes the double jump."],
    ["Glide", "After a jump, hold G / right trigger",
     "Falls at most 70 px/s. 3 s of glide per jump, used only while descending; letting go and holding again resumes "
     "while any is left. Refills on landing. Bought in Level 11's Upgrade Chamber."],
    ["Shield", "Hold C / left trigger",
     "A forcefield around Rivet for as long as the trigger is held, up to 2 s, then a 1 s cooldown; it needs a fresh "
     "press to come back. Blocks zappers, turret bolts, the Heavy Loader's smash and falling debris; bots bounce Rivet "
     "off, and Scampers bounce off instead of grabbing on. No help in acid or a fall."],
    ["Static Burst", "F / Y",
     "Forked lightning arcs out to 3 ft (91 px) from Rivet's shell with a white-hot flash (section 18). It stays live "
     "for the 0.35 s the arcs show: every bot, Heavy Loader or Scamper in reach, or that comes into reach, is disabled "
     "for 5 s (once per burst), and bolts in reach are cleared. Striking an enemy that is already down restarts its 5 s. "
     "Flings a pile of Scampers off Rivet. 1.5 s cooldown."],
])
y = heading(p, y, "Threats")
y = table(p, y, [("Threat", 59), ("Behaviour", 140)], [
    ["Zapper", "A vertical electric arc between two emitters. Some cycle on and off (and stutter just before switching on); "
               "some are always on. Deadly unless shielded."],
    ["Turret", "Wall-mounted; fires a glowing bolt along its facing at a fixed interval. A bolt kills unless shielded and "
               "is absorbed by the shield."],
    ["Bot", "A domed crawler on treads, or a hovering drone, patrolling back and forth with a red eye. Touching an active "
            "bot is deadly unless shielded; a Static Burst shuts it down for 5 s (rigid in a lightning outline, then dark, "
            "slumped and sparking)."],
    ["Heavy Loader", "A Corrupted Robot (section 18). Wanders its strip, senses Rivet or an orb and smashes it with a slow "
                     "haymaker. Only the smash kills; its body just shoves Rivet aside and takes a double jump to clear."],
])
log.append(f"p28 ends at y={y:.0f}")

# ---------------- page 29: the nine sections ----------------
p = new_page(29)
y = heading(p, 62, "The nine sections")
y = table(p, y, [("Section", 59), ("Easy", 160), ("Hard", 356)], [
    ["1  Roll (x 0-2300)", "Two small ramps", "A ramp-launched 140 px pit; a hill; then a Heavy Loader on the flat, with an orb to smash"],
    ["2  Jump (2300-4700)", "Crate steps, a 120 px pit, a 110 px block", "A 240 px gap off the block; catwalk stairs"],
    ["3  Magnetism (4700-6650)", "Two long chains 340 px apart over acid, then a rest pillar",
     "Three shorter chains, wider apart"],
    ["4  Double Jump (6650-8900)", "A 200 px step", "A 400 px gap; a ledge 160 px higher across a void"],
    ["5  Wall Jump (8900-11000)", "Shaft A: 150 px wide, 400 tall", "Shaft B: 110 px wide, 700 tall"],
    ["6  Glide (11000-13600)", "A 450 px glide over acid", "A 900 px glide over acid"],
    ["7  Shield (13600-15800)", "Two timed zappers under a ceiling",
     "Two always-on zappers, a fast one, then two turrets firing down the corridor"],
    ["8  Static Burst (15800-18450)", "One slow crawler, then a pair",
     "A crawler on a catwalk, a drone over the floor, a pack of three"],
    ["9  Corrupted Robots (18450-22000)", "One Heavy Loader wandering towards two orbs",
     "A pair converging on an orb on a pallet; two guarding the exit (x 21850): double jump over, burst or shield"],
])
y = para(p, y, "Each hard element was checked with a scripted test run of the real movement code: the narrow shaft can't be "
               "climbed without Wall Jump, the 900 px gap is fatal without Glide, the always-on zappers and bolts kill "
               "without the Shield, and a bot or Loader in reach of the Static Burst lets Rivet roll past. A Loader's smashed "
               "orbs, and the robots, come back on every respawn so a section can be retried.", size=9.0)
w = (R_ - L - 12) / 2 * 0.86; h = w * 9 / 16; xL = L + (R_ - L - 2 * w - 12) / 2   # smaller: nine rows above
caps29 = ["Wall Jump: the narrow shaft", "Glide: the ring shows the glide left", "Shield: the bubble, zappers and the turret step",
          "Static Burst: lightning arcs at 3 ft"]
for k, cap in enumerate(caps29):
    x0 = xL + (k % 2) * (w + 12); y0 = y + 4 + (k // 2) * (h + 26)
    r = pymupdf.Rect(x0, y0, x0 + w, y0 + h)
    if k < 3: p.insert_image(r, stream=old29[k])
    else: picture(p, C("static_burst_bots"), r)
    tw = FONTS[False].text_length(cap, fontsize=8.3)
    text(p, x0 + (w - tw) / 2, y0 + h + 12, cap, 8.3, MUTED)
log.append(f"p29 pictures end at y={y + 4 + 2 * (h + 26):.0f}")

# ---------------- page 30: Corrupted Robots ----------------
p = new_page(30)
y = title(p, 62, "18. Corrupted Robots")
y = para(p, y, "Act Two's enemies are humanoid robots corroded by hundreds of years in the hazardous ruins. They are not sentient. "
               "They wander, drawn to energy sources, and when they sense one they converge on it and try to destroy it. Rivet "
               "himself counts as an energy source, and so do orbs. They come in three varieties. The largest needs a double "
               "jump to get over; the smaller ones are kept under about 1.0 unit tall so a single jump (about 1.29 units) clears "
               "them. Each new robot's concept is shown to Matt and signed off before it is rigged or rendered.")
y = table(p, y, [("Variety", 59), ("Description", 150), ("Status", 410)], [
    ["Heavy Loader", "Big, hulking brutes that pummel their opponents with clawed metal hands. A hunched, faded-yellow loader "
                     "1.45 units (145 px) tall, about four times Rivet's size.",
     "Built (build v0.4.0): Sandbox only so far."],
    ["Scamper", "Small humanoid robots that travel in packs and overwhelm their enemies by piling on top of them. 0.50 units "
                "(50 px) tall, rusty red.",
     "Built (v0.5.0-v0.5.3): Levels 11-13 (section 19)."],
    ["Flinger", "Man-sized robots that attack from afar by flinging chunks of rubble at Rivet.",
     "Planned. Not built: no concept, model, behaviour or numbers yet."],
])
y = heading(p, y, "Heavy Loader")
y = para(p, y, "Modelled, rigged (20 bones) and animated in Blender and textured with painted rust and grime (the first textured "
               "model in the game); its hazard stripes survive only as chipped remnants. Its sensor eye glows a dull olive, kept "
               "apart from Rivet's eye colours, the orbs and acid, and flares yellow-green when it senses energy.", size=9.2)
y = table(p, y, [("Behaviour", 59), ("Detail", 150)], [
    ["Wander", "A limping shamble along its strip of floor at 30 px/s (0.30 units/s), dragging its right claws, with pauses "
               "where it sways and searches side to side."],
    ["Sense", "Rivet or an orb within about 3 units (320 px across, 200 px up or down): the eye flares, the head snaps up and "
              "it turns to face it (1.2 s). It ignores orbs too high for its smash. It gives up past 480 px."],
    ["Converge", "Lumbers towards the target at 45 px/s."],
    ["Smash", "Within 95 px it swings a two-arm overhead haymaker (1.8 s) with a long wind-up on purpose, so Rivet can get "
              "out of the way; the hit lands 0.85 s in, over a zone 20-135 px in front of it and 120 px high. An orb it "
              "smashes is lost until Rivet respawns."],
    ["Against Rivet", "Only the smash kills. Its body shoves Rivet aside and is too tall for a single jump. Shield blocks the "
                      "smash; Static Burst disables it for 5 s."],
])
y = captioned(p, y, [(A("CorruptedRobot_Loader_Render_v0.1"), "The Heavy Loader model sheet", (0, 0, 2400, 1350)),
                     (C("loader_windup"), "Winding up the haymaker in the Sandbox", None)])
log.append(f"p30 ends at y={y:.0f}")

# ---------------- page 31: Static Burst against the robots ----------------
p = new_page(31)
y = heading(p, 62, "Static Burst against the robots")
y = para(p, y, "Static Burst is a burst of forked lightning, not a ring. Arcs strike out to exactly 3 ft (91 px, 0.91 units at "
               "100 px = 1 unit) from Rivet's shell: one the way Rivet faces, one to each enemy it disables and a couple more "
               "around him, so it reads as reaching all round. They re-strike 30 times a second and flicker out over 0.35 s, "
               "and every fork stays inside the 3 ft reach. A white-hot flash at Rivet lights nearby walls and floor, each arc "
               "tip carries a light, and a glow swells and fades.")
y = para(p, y, "Hits match what is drawn: the burst stays live while the arcs show, so an enemy that walks into them, or that "
               "Rivet rolls up to mid-burst, is struck too and gets its own arc. Each burst hits an enemy once; striking one "
               "that is already disabled restarts its 5 s. Reach, the 1.5 s cooldown and the 5 s disable are unchanged.")
y = table(p, y, [("Hit reaction", 59), ("What it looks like", 160)], [
    ["Shocked (0.55 s)", "The enemy locks rigid mid-pose with a slight shiver, its eye or optic overloaded white, inside a "
                         "crackling lightning outline traced from its own mesh, with lightning jumping across its body."],
    ["Disabled (to 5 s)", "It slumps into its disabled pose with the eye dark, spitting falling sparks and the odd small zap "
                          "for about 2 s, then lies still until it recovers."],
    ["Scampers", "A pile on Rivet is flung off in different directions, spinning end over end with arms and legs flailing; "
                 "they stay down 5 s after they land (section 19)."],
])
y = captioned(p, y, [(C("static_burst_loader"), "Lightning arcs striking a Heavy Loader", None),
                     (C("hit_loader_rigid"), "Shocked: rigid in a lightning outline", None)])
log.append(f"p31 ends at y={y:.0f}")

# ---------------- page 32: Act Two ----------------
p = new_page(32)
y = title(p, 62, "19. Act Two: The Devastation")
y = para(p, y, "After the rooftop scene Rivet leaves the warehouse for the city, which has been annihilated by war and overrun "
               "with killer robots for hundreds of years. What remains of the buildings are skeletal ruins with exposed, twisted "
               "rebar, shattered wall sections, broken windows and doors, and billowing smoke from long-burning fires. "
               "Occasional tremors shake loose sections of stone and metal that crash down around him. Bubbling pits of toxic "
               "waste lie in the broken streets, and the burnt-out, rusted wrecks of small and large vehicles are obstacles to "
               "get up and over. The act introduces the Corrupted Robots (section 18).")
y = para(p, y, "The first three levels (11-13) feature only Scampers and physical obstacles: deep cracks in the pavement, wrecked "
               "vehicles to climb, and debris shaken loose by tremors. Orbs are found on every level to pay for upgrades. Rivet "
               "carries Jump, Magnetism and Double Jump from Act 1 and has Static Burst from Level 11 on; the Level 11 Upgrade "
               "Chamber sells Glide.")
y = heading(p, y, "City elements")
y = table(p, y, [("Element", 59), ("Behaviour", 150)], [
    ["Street", "Street level is y 460. The street runs back behind the play strip, so ruins and lamps stand on ground; ruins "
               "are only placed on solid, level street."],
    ["Deep crack", "A gap in the street with jagged walls going down. A fall is fatal."],
    ["Toxic pit", "A gap holding bubbling waste (surface y 500). Deadly like acid."],
    ["Wrecked vehicles", "Burnt-out car, van and bus wrecks from the city prop kit (Tools/Blender/build_city_props.py), "
                         "climbed up and over along their profiles. No orb sits inside a wreck."],
    ["Tremors", "Every so often (9-12 s, per level) the ground shakes for about 3-3.5 s. In Levels 11 and 12 the first one "
                "starts at a set place, under a TREMORS! WATCH ABOVE sign."],
    ["Falling debris", "During a tremor, over the debris stretches under the ruins, chunks shake loose about every 0.55 s, "
                       "aimed near where Rivet is heading. Each hangs and trickles grit over a shadow for 0.75 s, then falls "
                       "and smashes. A chunk kills Rivet unless shielded and flattens a Scamper it lands on. Seeded, so every "
                       "run sees the same tremors."],
    ["Respawn grace", "For 1.5 s after a respawn Scampers ignore Rivet, no debris is aimed at him, and Static Burst is ready."],
    ["Look", "Smoky dusk skyline of gutted towers, skeletal ruins, fires with smoke and embers, firelight and street lamps. "
             "Rivet's eye turns red (aggression) while Scampers are on him or coming for him."],
])
log.append(f"p32 ends at y={y:.0f}")

# ---------------- page 33: the Scamper ----------------
p = new_page(33)
y = heading(p, 62, "The Scamper")
y = para(p, y, "A scrappy, hunched little robot 0.50 units (50 px) tall, so a single jump clears it: one big cracked sensor eye in "
               "the Loader's olive, long arms ending in three-fingered claws that hang to its shins, short bent-back legs and "
               "wires spilling from its chest. Matt approved the size and shape and had it recoloured so it can't be mistaken "
               "for the Heavy Loader: oxide red plating mottled with brick rust and darker rust-brown, grey only in small worn "
               "spots and the dark joints, darkened claws and a dull ochre scrap plate (concept v0.2). Rigged and animated in "
               "Blender with six clips: run, idle, leap, cling, tumble, and flung (flailing through the air).", size=9.2)
y = table(p, y, [("Behaviour", 59), ("Detail", 150)], [
    ["Pack", "Each keeps to its pack's strip of street, scurrying at 45 px/s with pauses."],
    ["Sense and chase", "Senses Rivet within 380 px (150 px up or down), twitches towards him (0.35 s), then runs at 150 px/s. "
                        "Gives up past 560 px."],
    ["Leap", "Within 135 px it leaps at him; a touch grabs on and it rides on top of Rivet. More pile on at his shoulders, "
             "then heap higher."],
    ["Pile on Rivet", "1 Scamper: Rivet can't jump but rolls at full speed. 2: he can't jump and rolls at half speed. 3 or "
                      "more: he is stuck in place. Being piled on never kills him."],
    ["Getting free", "Only Static Burst: it flings the whole pile off, flailing, and they stay down 5 s after landing. Jumping "
                     "does not shake them off."],
    ["Other answers", "Landing on one from above flattens it (down 2.8 s) and bounces Rivet up; the Shield bounces them off "
                      "instead of letting them grab; a falling chunk flattens one. One that lands off its patch of street "
                      "scurries away into the ruins."],
])
y = captioned(p, y, [(A("Scamper_Concept_v0.2"), "Scamper concept v0.2, approved", (0, 0, 2400, 1350)),
                     (C("sc_flung"), "Static Burst flinging a pile off Rivet", (240, 300, 880, 660)),
                     (C("A12_pile"), "Three on him: stuck until he bursts", (340, 260, 980, 620)),
                     (C("A13_street"), "A Scamper on the street, Level 13", (340, 260, 980, 620))])
log.append(f"p33 ends at y={y:.0f}")

# ---------------- page 34: Levels 11-13 ----------------
p = new_page(34)
y = heading(p, 62, "Levels 11-13")
y = para(p, y, "Matt swapped the first two levels so the Glide chamber comes first in Act Two. Every level must hold one or two "
               "orbs more than its purchases need (at most 20 per level), and a test checks that no orb sits inside terrain or "
               "a wreck. Signs show keyboard or controller text.", size=9.2)
y = table(p, y, [("Level", 59), ("Layout", 150)], [
    ["11  The Fallen Overpass (x 0-6400)",
     "Teaches the act. A lone Scamper waits under the PILED ON? F: STATIC BURST and LAND ON ONE TO FLATTEN IT signs. The "
     "street runs on under a broken overpass deck that holds the exit, out of reach; packs of two and three, two toxic pits "
     "and a first tremor as Rivet reaches the street under the deck. A rubble slope climbs to a rooftop Upgrade Chamber "
     "that sells Glide for 16 orbs (18 orbs come before it, so 2 are spare). Rivet then glides back from the roof edge to "
     "the deck, which has 2 more orbs. 20 orbs."],
    ["12  The Broken Streets (x 0-7200)",
     "Cars, a van and a bus to climb, two cracks and a toxic pit. A lone Scamper on screen under the signs, then packs of "
     "two and three (the three start 200 px past their checkpoint). The first tremor starts at the van roof, under its "
     "sign; the first debris stretch ends before the widest (280 px) crack, the second runs over the bus. 20 orbs."],
    ["13  The Burning Blocks (x 0-7600)",
     "Glide put to work: a crevasse too wide to jump, a toxic lake, debris over the middle blocks and a long glide off a "
     "van's roof over a second crevasse, with three packs of three. Its sign reads TOO FAR? JUMP, THEN HOLD G. 20 orbs."],
])
y = para(p, y, "Level 12 carries the Level 11 flow review's fixes 1, 2, 4 and 5 (written when it was Level 11): the respawn "
               "grace and the pack moved off the checkpoint, the lone Scamper and the stomp sign on screen where they are "
               "needed, the debris ending before the widest crack, and the first tremor starting at the van roof.", size=9.0)
y = captioned(p, y, [(C("A11_street"), "Level 11: under the overpass deck", None),
                     (C("A11_chamber"), "Level 11: the rooftop Upgrade Chamber, 16 orbs", None),
                     (C("A12_tremor"), "Level 12: the tremor sign at the van", None),
                     (C("A13_glide"), "Level 13: gliding over the crevasse", None)])
log.append(f"p34 ends at y={y:.0f}")

# ---------------- page 35: testing and props ----------------
p = new_page(35)
y = heading(p, 62, "Testing Act Two")
y = para(p, y, "Act Two's checks run against the real simulation (109 tests in all at build v0.5.3): a runner bot completes each "
               "level; every orb can be collected and none sits inside terrain or a vehicle; each level leaves orbs to spare "
               "after its chamber; Level 11's overpass deck can't be reached without Glide; the Scamper pile rules, the Static "
               "Burst fling and stomps; and the tremors and debris.")
y = sheet(p, y, A("CityProps_Render_v0.1"), "City prop kit: car, van and bus wrecks, ruins and debris chunks", width=300)
log.append(f"p35 ends at y={y:.0f}")

# ---------------- contents (page 3) ----------------
toc = doc[2]
for k, (name, page_no) in enumerate([("18. Corrupted Robots", 30), ("19. Act Two: The Devastation", 32)]):
    y = 284.4 + 20.9 * (k + 2)
    text(toc, 66, y + 10.7, name, 10.0, INK, bold=True)
    text(toc, 541, y + 10.7, str(page_no), 10.0, INK, bold=True)
    toc.insert_link({"kind": pymupdf.LINK_GOTO, "from": pymupdf.Rect(66, y, 552, y + 13), "page": page_no - 1, "to": pymupdf.Point(0, 0)})
items = [t for t in doc.get_toc() if t[2] < 27 or t[2] > 29] + [
    [1, "16. Open Items", 27],
    [1, "17. Sandbox and Test Powers", 28], [2, "Test powers", 28], [2, "Threats", 28], [2, "The nine sections", 29],
    [1, "18. Corrupted Robots", 30], [2, "Heavy Loader", 30], [2, "Static Burst against the robots", 31],
    [1, "19. Act Two: The Devastation", 32], [2, "City elements", 32], [2, "The Scamper", 33], [2, "Levels 11-13", 34],
    [2, "Testing Act Two", 35]]
doc.set_toc([t for t in items if t[2] >= 1])

# ---------------- cover ----------------
cover = doc[0]
for b in cover.get_text("dict")["blocks"]:
    for l in b.get("lines", []):
        for s in l["spans"]:
            c = s["color"]; col = (((c >> 16) & 255) / 255, ((c >> 8) & 255) / 255, (c & 255) / 255)
            new = None
            if re.match(r"Version\W+1\.10", s["text"]):
                new = "Version 1.11  |  17 October 2026  |  Matches build v0.5.3"
            elif s["text"].startswith("Act 1: The Abandoned Warehouse"):
                new = "Act 1 and Act Two: The Devastation (Levels 1-13), Challenge Mode, cutscenes, level editor"
            if new:
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], new, fontname="F_v", fontfile=ARIAL, fontsize=s["size"], color=col)
                log.append(f"cover: {new[:30]}")
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.11"})
doc.save(dst, garbage=4, deflate=True)
print("\n".join(log))
