"""Design spec v1.27 -> v1.28: builds v0.13.0 to v0.13.5 (Matt, 2026-11-26).
  - Cover: version 1.28.
  - New pages 64-66, section 33: the city flow retune and bigger packs (0.13.0), sound on at launch (0.13.1-0.13.2), the Watcher's voice (0.13.2, 0.13.5),
    the background Flingers (0.13.2-0.13.4), the Mega Loader (0.13.2), the vehicle collision profiles (0.13.3), the time-scale reset (0.13.4), and the 0.13.5
    work: the power-card fix, veins clear of the teleporter, the intro close-up, the Watcher on rails and cables, its defeat (yanked up), the rooftop beam.
Layout and type as spec_v1_21.py (whose helpers this reuses).
Usage: python -I spec_v1_28.py <v1.27.pdf> <v1.28.pdf> <project root>
"""
import os, re, sys

here = os.path.dirname(os.path.abspath(__file__))
src_text = open(os.path.join(here, "spec_v1_21.py"), encoding="utf-8").read()
helpers = src_text[src_text.index("import os"):src_text.index("# ---------------- 1. cover ----------------")]
helpers = helpers.replace('fontname="L_b" if bold else "L_r"', 'fontname="R28_b" if bold else "R28_r"')
exec(helpers)
rev = lambda *p: os.path.join(proj, "Docs", *p)

cover = doc[0]
for b in cover.get_text("dict")["blocks"]:
    for l in b.get("lines", []):
        for s in l["spans"]:
            if re.match(r"Version\W+1\.27", s["text"]):
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], "Version 1.28  |  26 November 2026  |  Matches build v0.13.6", fontname="L_v",
                                  fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
                log.append("cover: version 1.28")

# ---------------- page 64: the city retuned ----------------
p = new_page(64)
y = title(p, 64, "33. Builds v0.13: The City Retuned")
y = para(p, y, "Matt's notes on the outdoor levels (27-41) became one retune (v0.13.0), then a run of fixes and additions to v0.13.5. Reviews: "
               "Docs/Reviews/City_Flow_Review_v1.md, City_Flow_Retune_v1.md, Flinger and wreck pages on the review page.", size=8.4)
y = heading(p, y, "Flow retune and bigger packs (0.13.0)", size=11)
y = bullets(p, y, blt([
    "Orbs: the y-410 hop orbs became roll lines at y 430 (inside the pickup of a rolling centre), in phrases of 3-4 placed just past each encounter so the trail "
    "leads out of the fight; every short gap (180-280 px) has a three-orb jump hump. Every level still has exactly 20 orbs; the hidden one, the free bay, the Glide bay and Level 27's Glide chamber are unchanged.",
    "Encounters: at least 700 px between encounters, one verb each, no Flinger strip inside a pack strip, 300 px clear after every gap.",
    "Bigger packs, escalating (Matt: more Scampers so the player escapes rather than fights): Levels 27-41 hold 10 to 30 Scampers and Climbers each (was 5 to 21) "
    "and the biggest pack in a level is 7 to 10 (was 3 to 5). The first lone Scamper of Levels 27 and 28 stays as the single-enemy tutorial.",
    "Reinforcements: in a pack of 5 or more, half the Scampers wait out of sight. While Rivet lingers in the strip (after 1.2 s, then one every 0.9 s) a reserve drops in at "
    "the far end, never within 150 px of him. A destroyed reserve returns up to twice, after 2.5 s, while he stays. Leaving the strip stops it. A Lookout's alarm does not wake reserves.",
    "Static Burst grace and the drain cap: nothing can grab him for 0.6 s after a Burst, so he can roll clear; a heap of Scampers drains for at most five Scampers' worth (0.25 hexagon/s), however many are on him.",
]), size=7.9)
y = heading(p, y, "Flingers, now in the background (0.13.2-0.13.4)", size=11)
y = bullets(p, y, blt([
    "Where: all 15 Flingers (Levels 28-41) stand on perches behind the lane: ruined roofs (28-31, 37, 40, 41), steel gantries with a lamp (38, 39) and low warm-lit gantries in the tunnels (32-35, depth 3.6 so the station furniture clears them). "
    "Unattackable and not solid; a Burst or Slam cannot reach them. They are turned 50 degrees toward the camera. Data: FlingerDef.depth, perch, range.",
    "Throw cycle: one continuous overarm turn. The arm rests back over the hopper with a stone in the scoop, cocks back (wind-up), whips up and over, the stone leaves the hand at the top of the arc, "
    "follows through, and the arm carries on round behind to load a new one. A stone every 3.65 s; the sim's launch point is the hand (154 px up, 1.7x for a background Flinger). "
    "The shadow on the street is the warning; the stone aims at the floor under him and costs half a hexagon; rolling out of the shadow always dodges it.",
    "Holds and range: it holds its throw while Rivet is grabbed by Scampers or over a gap. Sight range 800 px along the street, 600-750 where a pack strip or a gap's landing would fall inside its window; no Flinger window overlaps a pack strip.",
]), size=7.9)
y = heading(p, y, "Mega Loader and wrecks (0.13.2-0.13.3)", size=11)
y = bullets(p, y, blt([
    "Mega Loader: a Ground Slam within range (on its head, or on the floor beside it) takes half a hexagon with no stun needed, six Slams to finish it; the spin blades still protect it and a Burst still does no damage. "
    "It is 5% smaller (1.425x a Heavy Loader, head 190 px) so a double jump clears it more easily; a bot beats it in about 5 s.",
    "Vehicle collision profiles: the car, van and bus outlines were hand-written for the old boxy models, 8-15 px off the rounded kit-v2 ones. They are now measured from the models (roof line and underside, with the tyres: "
    "VehicleSilhouette, Tools/Docs/vehicle_profiles.cs), tilts pivot about the tyre contact, and a test checks every model in 15 poses against its rendered silhouette. "
    "Levels 27, 28, 31 and 36 were re-seated for the true heights.",
]), size=7.9)
check(64, y)

# ---------------- page 65: sound, time scale, the power cards ----------------
p = new_page(65)
y = title(p, 65, "33.1 Sound, the Watcher's Voice and the Fixes")
y = heading(p, y, "Sound (0.13.1-0.13.2)", size=11)
y = bullets(p, y, blt([
    "On at launch: the mute is no longer saved. Every launch starts with sound on; the M key and the Sound button mute for that session only (an old saved mute is ignored). The Options volume is unchanged. "
    "The stored value is read through one helper with a test, and M no longer toggles mute while the level editor is open.",
    "The Watcher's voice: when it appears in a window it barks a command, once per window (WatcherVoice.cs), through the usual mute and volume. v0.13.5 made it more commanding and unhinged: "
    "an original synthesis (a pulse train through two formant filters, a ring modulator at 26-52 Hz over the whole voice, a hard gate, bit-crush, drive, a long hall reverb), nothing sampled. "
    "Three variants were rendered for Matt (1 Commander, 2 Overlord, 3 Unhinged); he chose 3, Unhinged, which is the game's voice (WatcherVoice.Default, build v0.13.6).",
]), size=7.9)
y = heading(p, y, "The time scale (0.13.4)", size=11)
y = bullets(p, y, blt([
    "A stray Time.timeScale (a capture script once saved 0 into the project's TimeManager and a build shipped with it) froze the sim, the fade and the card timers. "
    "The game now sets it to 1 as it starts and at every level start (RivetGame.ResetTimeScale), with a test. Capture tooling no longer writes Matt's progress or seen list (RivetGame.NoSaveWrites, an in-memory tutorial list).",
]), size=7.9)
y = heading(p, y, "The power cards (0.13.5; section 28)", size=11)
y = bullets(p, y, blt([
    "The report: the power cards were missing in v0.13.4. Checked in a built, windowed player on an isolated copy of Matt's profile (a build named RIVETFresh, so its registry key and logs are separate): "
    "New Game, the intro skipped, Level 1's Roll card opened and closed on Space; from the title grid Level 29's Glide and Static Burst cards opened in turn, each with its picture, over the level (Docs/Reviews/PowerCards_v0.13.5). "
    "A missing card was not reproduced. The one earlier self-test log that showed none is what a card closed by an early press looks like (it opens, is closed, and is marked seen).",
    "The fix: a card now stays up 1.2 s (was 0.6 s) before any press can close it, so a player mashing Jump to try the new power cannot dismiss it unread; and a card is written to the save as seen only when it is closed, "
    "so a card that was open when the game quit or crashed comes back. Tests: a mashed Jump cannot close a card, and the save holds a card only once it is closed. "
    "The self-tests (-rivet-selftest-tutorial, -rivet-selftest-flow) never write to the real profile; the flow test refuses to run under the product name RIVET.",
]), size=7.9)
y = still(p, y, rev("Reviews", "PowerCards_v0.13.5", "3_level1_card.png"), "Level 1 after New Game, in the built player: the Roll card", 300)
check(65, y)

# ---------------- page 66: the Watcher, the veins, the cutscenes ----------------
p = new_page(66)
y = title(p, 66, "33.2 Rails, Veins and the Cutscenes (0.13.5)")
y = para(p, y, "All of this was posted to Matt's review page as before-and-after frames and approved by him on 26 November 2026 (build v0.13.6); Docs/Reviews/Veins_v0.13.5, IntroCloseup_v0.13.5, WatcherRails_v0.13.5, WatcherYank_v0.13.5, RooftopBeacon_v0.13.5 and WatcherVoice_v2.", size=8.2)
y = bullets(p, y, blt([
    "Veins clear of the teleporter: no pink vein piece runs within 110 px (front, back, above, below) of the teleporter in Levels 1-15 (DeepStorageVisuals.VeinPlan with a keep-out; "
    "Levels 4, 6, 9, 10, 12, 13, 14 and 15 had pieces removed, the rest of each level's veins are where they were). A test fails on any overlap.",
    "The Watcher on rails and cables: in each observation slot it rides a graphite I-beam rail with a magenta stripe, on a trolley with two cables to its body (a vertical rail beside it where it rises or descends); "
    "its moves are eased and overshoot a hair at each stop, and it swings on the cables like a pendulum pushed by the trolley (WatcherRail.cs; Blender model Tools/Blender/build_watcher_rail.py). "
    "In the Well it hangs from the two winch drums on cables that pay out as it is lowered and go taut for its exit.",
    "The Watcher's defeat: when its last tentacle breaks it no longer goes dark and falls. The eye overloads for 1 s, the cables snap taut and it drops 0.28 u, then they yank it up out of sight (gone by 2.45 s). "
    "It is not dead: it comes back for a later rooftop fight (not built). The sim is unchanged (Dying for 2.6 s, then the teleporter powers up), so the level still completes; a test covers it.",
    "Intro close-up: the eight shiny hex studs round Rivet's faceplate are their own mesh (Rivet_Studs) and are hidden in the intro only; the game's Rivet is unchanged.",
    "Rooftop: the green beam stands 1.8x further away on the same bearing, thinner and dimmer, a clear green (it read greenish yellow after bloom); the sky behind the city moved back to 400 so it stays behind it. "
    "Cutting back to Rivet, his eye ramps to green in 0.3 s (was 0.5 s) with a bright flare, his antenna and light flare with it, and the eye colour (EyeBeacon) is the same clearer green everywhere. His aperture keeps its timing.",
]), size=7.9)
y = still(p, y, rev("Reviews", "WatcherYank_v0.13.5", "yank_strip.png"), "The Watcher yanked up on its cables (0.4, 1.1, 1.45, 1.75, 2.0, 2.2, 2.6 s)", 470)
y = still(p, y, rev("Reviews", "Veins_v0.13.5", "compare_L13.png"), "Level 13's teleporter area: veins before (left) and after (right)", 330)
check(66, y)

doc.set_toc(doc.get_toc() + [[1, "33. Builds v0.13: The City Retuned", 64], [2, "33.1 Sound, the Watcher's Voice and the Fixes", 65], [2, "33.2 Rails, Veins and the Cutscenes", 66]])
print(chr(10).join(log))
if any(s.startswith("NOT FOUND") or "OVERFLOW" in s for s in log):
    sys.exit(1)
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.28"})
doc.save(dst, garbage=4, deflate=True)
