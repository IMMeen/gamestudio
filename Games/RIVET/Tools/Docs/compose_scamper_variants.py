"""Composes the Lookout and Climber Scamper concept sheets from build_scamper_variants.py's renders -> Docs/Scamper_<Variant>_Concept_v0.2.png"""
import os, sys
from PIL import Image, ImageDraw, ImageFont
root = os.path.abspath(sys.argv[1]); src = os.path.join(root, "Art", "Concept", "src", "scamper_variants")
F = lambda n, s: ImageFont.truetype(f"C:/Windows/Fonts/{n}", s)
ORANGE, WHITE, GREY = (245, 166, 35), (232, 234, 237), (154, 160, 166)
INFO = {
 "Lookout": ("a tall, lanky Scamper that keeps its distance", ["Role: it stands back on a rubble heap or a wreck, spots Rivet from far off", "and calls the pack: an early warning that sends packs converging.", "It does not drain him. Its eye lens has a laser-sight mode: a thin red beam tracks Rivet (no damage) while it sounds the alarm."],
             [("Height", "0.78 u (78 px), 1.6x a Scamper"), ("Legs", "stretched 1.55x, neck 1.9x, upright"), ("Head", "clean: nothing on top (periscope and aerial removed)"), ("Eye lens", "laser-sight mode: red lens, thin beam"), ("Cords", "same two cords, tucked back"), ("Eye", "same cracked sensor eye"), ("Rig", "the Scamper rig as it is; new clips: scan, call, flee")]),
 "Climber": ("a long-armed Scamper that climbs to reach him", ["Role: it scales walls, vehicles and ledges and drops onto Rivet from", "above, so ground and low-ledge play are not safe from it. It then", "behaves as a normal Scamper (clings, drains)."],
             [("Height", "0.5 u crouched, 0.8 u with an arm up"), ("Arms", "1.3x, one up in a climbing reach"), ("Legs", "0.85x, crouched"), ("Hands", "hooked grapple claws with a barb"), ("Back", "a coil of cord with a hook"), ("Cords", "same two cords"), ("Rig", "the Scamper rig; new clips: climb up, climb hold, drop")]),
}
for v, (tag, note, rows) in INFO.items():
    W, H = (2400, 2900) if v == "Lookout" else (2400, 1400)
    im = Image.new("RGB", (W, H), (42, 46, 53)); d = ImageDraw.Draw(im)
    for x in range(0, W, 40): d.line([(x, 0), (x, H)], fill=(48, 53, 61))
    for y in range(0, H, 40): d.line([(0, y), (W, y)], fill=(48, 53, 61))
    ld = lambda n: Image.open(os.path.join(src, f"{v}_{n}.png")).convert("RGBA")
    def put(i, xy, size):
        i = i.resize(size, Image.LANCZOS); im.paste(i, xy, i)
    d.text((60, 30), "CORRUPTED ROBOT", font=F("bahnschrift.ttf", 78), fill=ORANGE)
    d.text((60, 130), f"Scamper {v}  ·  concept v0.2", font=F("segoeui.ttf", 40), fill=WHITE)
    d.text((60, 190), tag.capitalize() + ".", font=F("segoeui.ttf", 26), fill=WHITE)
    for i, t in enumerate(note): d.text((60, 235 + i * 30), t, font=F("segoeui.ttf", 22), fill=GREY)
    x = 780
    d.text((x, 40), "FRONT  ·  SIDE (orthographic)  ·  3/4 BACK", font=F("bahnschrift.ttf", 24), fill=ORANGE)
    for n, cap in (("front", "FRONT"), ("side", "SIDE"), ("back34", "3/4 BACK")):
        put(ld(n), (x, 70), (400, 400)); d.text((x + 200 - d.textlength(cap, font=F("bahnschrift.ttf", 24)) / 2, 475), cap, font=F("bahnschrift.ttf", 24), fill=WHITE); x += 400
    put(ld("hero"), (40, 380), (700, 840)); d.text((300, 1230), "HERO VIEW  ·  3/4 front", font=F("bahnschrift.ttf", 24), fill=GREY)
    d.rectangle([780, 540, 1980, 1330], outline=(60, 65, 74)); d.text((800, 555), "SCALE  ·  next to Rivet (0.36 u)", font=F("bahnschrift.ttf", 24), fill=ORANGE)
    put(ld("scale"), (800, 600), (1160, 663)); d.text((800, 1290), "Rivet 0.36 u, Scamper 0.50 u, Flinger 1.07 u, Heavy Loader 1.45 u.", font=F("segoeui.ttf", 22), fill=GREY)
    d.text((2000, 40), "DESIGN NOTES", font=F("bahnschrift.ttf", 24), fill=ORANGE)
    for i, (a, b) in enumerate(rows):
        d.text((2000, 85 + i * 54), a + ":", font=F("segoeui.ttf", 18), fill=WHITE); d.text((2000, 108 + i * 54), b, font=F("consola.ttf", 14), fill=GREY)
    d.text((2000, 520), "GAMEPLAY SIZE", font=F("bahnschrift.ttf", 24), fill=ORANGE)
    g = ld("game"); box = Image.new("RGB", (380, 260), (35, 38, 44)); im.paste(box, (2000, 560)); im.paste(g, (2060, 580), g); gg = g.resize((130, 80)); im.paste(gg, (2010, 760), gg)
    if v == "Lookout":
        ld2 = lambda n: Image.open(os.path.join(src, n + ".png")).convert("RGBA")
        def put2(i, xy, size):
            i = i.resize(size, Image.LANCZOS); im.paste(i, xy, i)
        d.text((60, 1370), "LASER-SIGHT MODE  ·  new in v0.2", font=F("bahnschrift.ttf", 30), fill=ORANGE)
        for k, (n, cap, x) in enumerate((("LookoutLaser_scale", "TARGETING: lens turns red, a thin beam tracks Rivet (no damage)", 40), ("LookoutAlarm_scale", "ALARM: head thrown back, arms up, sound rings call the pack, beam stays on him", 1240))):
            d.rectangle([x, 1420, x + 1160, 2083], outline=(60, 65, 74)); put2(ld2(n), (x, 1420), (1160, 663))
            d.text((x + 10, 2095), cap, font=F("segoeui.ttf", 22), fill=WHITE)
        d.text((60, 2160), "EYE LENS CLOSE-UP  ·  hero views", font=F("bahnschrift.ttf", 24), fill=ORANGE)
        put2(ld2("LookoutLaser_face"), (40, 2200), (540, 540)); put2(ld2("LookoutLaser_hero"), (620, 2200), (770, 550)); put2(ld2("LookoutAlarm_hero"), (1420, 2200), (770, 550))
        for i, t in enumerate(("Scan: the Scamper's own yellow eye, nothing on its head.", "Target: the lens swaps to a red laser sight; the beam tracks Rivet's body. A dot lands on him. No damage.", "Alarm: it throws its head back, raises both arms and calls the pack; the beam stays on Rivet so he can see he is marked.", "In game: a red line plus dot (additive card), the alarm is a ring pulse and a siren sound; packs within range converge.")):
            d.text((2200 - 0, 2200 + i * 0) if False else (60, 2765 + i * 28), t, font=F("segoeui.ttf", 20), fill=GREY)
    d.text((60, H - 36), "Blockout from Tools/Blender/build_scamper_variants.py (the real Scamper rig, frozen, with accessories), composed by Tools/Docs/compose_scamper_variants.py. For sign-off: not in the game.", font=F("consola.ttf", 16), fill=(111, 118, 126))
    out = os.path.join(root, "Docs", f"Scamper_{v}_Concept_v0.2.png"); im.save(out); print(out)
