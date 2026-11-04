using NUnit.Framework;
using Rivet.Game;
using UnityEngine;

namespace Rivet.Tests
{
    // The intro "The stasis beam" after its production pass (intro review, approved by Matt 2026-10-30): the shot
    // list's timing, Rivet's fall, bounce and roll, the cable's choreography, and the rig and rope they rely on.
    public class IntroTests
    {
        static IntroTimeline Defaults => IntroTimeline.Default();

        [Test]
        public void Timeline_CutsAtTheReviewedTimes_AndEndsAt18_4()
        {
            var tl = Defaults;
            Assert.AreEqual(18.4f, tl.length, 1e-4f);
            float[] main = { 0, 4.8f, 7.0f, 9.8f, 12.8f, 15.0f };
            foreach (var c in main)
                Assert.That(System.Array.Exists(tl.shots, s => Mathf.Abs(s.start - c) < 1e-4f), $"a cut at {c}");
            for (int i = 1; i < tl.shots.Length; i++) Assert.Greater(tl.shots[i].start, tl.shots[i - 1].start, "shots in order");
            // the lens insert: 0.4 s at 8.6
            var insert = System.Array.Find(tl.shots, s => s.name.Contains("insert"));
            Assert.IsNotNull(insert);
            Assert.AreEqual(8.6f, insert.start, 1e-4f);
            Assert.AreEqual(0.4f, tl.shots[System.Array.IndexOf(tl.shots, insert) + 1].start - insert.start, 1e-4f);
            Assert.AreEqual(18.4f, Cutscenes.IntroLength, 1e-4f, "the game uses the timeline's length");
        }

        [Test]
        public void Timeline_EveryCameraKeySitsInsideItsShot()
        {
            var tl = Defaults; var cuts = tl.Cuts();
            for (int i = 0; i < tl.shots.Length; i++)
                foreach (var k in tl.shots[i].keys)
                    Assert.That(k.time, Is.InRange(cuts[i] - 1e-4f, cuts[i + 1] + 1e-4f), $"{tl.shots[i].name} key at {k.time}");
        }

        [Test]
        public void Timeline_CuesFollowTheStory()
        {
            var tl = Defaults;
            foreach (var c in tl.cues) Assert.That(c.time, Is.InRange(0f, tl.length), c.name);
            Assert.AreEqual(2.6f, tl["lensTurn"], 1e-4f);
            Assert.AreEqual(0.2f, tl["boomSound"] - tl["boomFlash"], 1e-4f, "the light leads the sound by 0.2 s");
            Assert.Greater(tl["shake1"], tl["boomSound"], "then the shake");
            Assert.AreEqual(1.0f, tl["shake2"] - tl["shake1"], 1e-4f, "the second hit 1 s after the first");
            Assert.AreEqual(tl["shake2"], tl["alarm"], 1e-4f, "the alarm's first tone under the second hit");
            Assert.AreEqual(8.0f, tl["impact"], 1e-4f);
            Assert.AreEqual(10.15f, tl["beamDeath"], 1e-4f);
            Assert.AreEqual(0.6f, tl["drop"] - tl["beamDeath"], 1e-4f, "0.6 s of dark and silence from the beam's death to the drop");
            Assert.AreEqual(0.15f, tl["drop"] - tl["rise"], 1e-4f, "he rises for 0.15 s first");
            Assert.That(tl["blip1"] < tl["blip2"] && tl["blip2"] < tl["eyeCatch"] && tl["eyeCatch"] < tl["lookLeft"] && tl["lookLeft"] < tl["lookRight"]);
            Assert.AreEqual(tl.length - 0.8f, tl["jCut"], 1e-4f, "the J-cut is the last 0.8 s");
            Assert.Throws<IntroTimeline.KeyException>(() => { var _ = tl["noSuchCue"]; });
        }

        [Test]
        public void Timeline_TheTunedAssetKeepsTheShotListShape()
        {
            var asset = Resources.Load<IntroTimeline>("RivetIntro/IntroTimeline");
            if (!asset) Assert.Ignore("no tuned asset; the game uses the defaults");
            var d = Defaults;
            Assert.AreEqual(d.shots.Length, asset.shots.Length);
            foreach (var c in d.cues) Assert.DoesNotThrow(() => { var _ = asset[c.name]; }, c.name);
        }

        [Test]
        public void Fall_TakesAbout0_53s_AtSixMetresPerSecondSquared()
        {
            Assert.AreEqual(6f, Cutscenes.FallG);
            Assert.AreEqual(0.53f, Cutscenes.FallTime, 0.02f);
        }

        [Test]
        public void Bounce_ClearsTheEmitterRingAndTheLip()
        {
            // his shell never meets the lower emitter ring's tube on the way out
            for (float ht = 0; ht <= Cutscenes.BounceFlight; ht += 0.002f)
            {
                var c = Cutscenes.BounceAt(ht);
                var flat = new Vector2(c.x, c.z);
                var nearestOnRing = (flat.sqrMagnitude > 1e-8f ? flat.normalized : new Vector2(Cutscenes.RollDir.x, Cutscenes.RollDir.z)) * Cutscenes.RingRadius;
                float d = Vector3.Distance(c, new Vector3(nearestOnRing.x, Cutscenes.BeamBottom, nearestOnRing.y));
                Assert.Greater(d, Cutscenes.RivetR + Cutscenes.RingTube - 0.005f, $"through the ring at {ht:F3} s");
            }
            // and he comes down on the floor, past the dais's front edge (z -0.65)
            var landing = Cutscenes.BounceAt(Cutscenes.BounceFlight);
            Assert.AreEqual(Cutscenes.RivetR, landing.y, 0.005f);
            Assert.Less(landing.z, -0.65f - 0.05f);
        }

        [Test]
        public void Landing_IsWhereHeStays_AndHeHasSettledByTheFloorShot()
        {
            // Matt (v0.8.9 notes): no roll; he stays where his bounce off the dais lands him, and play starts there
            var tl = Defaults;
            var (land1, land2, settled) = Cutscenes.Landings(tl);
            Assert.Less(land1, land2); Assert.Less(land2, settled);
            Assert.Less(settled, 12.8f, "settled before the cut to the floor shot");
            var landing = Cutscenes.BounceAt(Cutscenes.BounceFlight);
            Assert.That(Vector3.Distance(landing, Cutscenes.FloorSpot), Is.LessThan(0.01f), "the floor shots are staged where he lands");
        }

        [Test]
        public void Timeline_HasNoDustClump()
        {
            Assert.IsFalse(System.Array.Exists(Defaults.cues, c => c.name == "clumpSlide"), "he stays shiny: no dust to slide off");
        }

        [Test]
        public void Cable_FirstSlapsTheHousingOnTheImpactCue()
        {
            var tl = Defaults;
            float t = tl["cableDrop"];
            var sim = Cutscenes.NewIntroCable(tl["cableDrop"], tl["impact"], () => t);
            float first = -1;
            for (int f = 0; f < 60 * 3 && first < 0; f++)
            {
                t += 1f / 60; sim.Advance(1f / 60);
                foreach (var q in sim.p) if ((Cutscenes.HousingClosest(q) - q).magnitude < 0.04f) { first = t; break; }
            }
            Assert.AreEqual(tl["impact"], first, 0.1f, "the whip-pan lands on the hit");
        }

        [Test]
        public void IntroCable_NeverPassesThroughTheCradlesBandOrRings()
        {
            // Matt (2026-11-04): the cable clipped the stasis frame's top rim. Every rope point stays out of the housing's
            // band and both emitter rings for the whole drop and swing.
            var tl = Defaults;
            float t = tl["cableDrop"];
            var sim = Cutscenes.NewIntroCable(tl["cableDrop"], tl["impact"], () => t);
            for (int f = 0; f < 60 * 6; f++)
            {
                t += 1f / 60; sim.Advance(1f / 60);
                foreach (var q in sim.p)
                {
                    bool inBand = Mathf.Abs(q.x) < 0.74f && q.y > 2.24f && q.y < 2.36f && Mathf.Abs(q.z) < 0.54f;
                    Assert.IsFalse(inBand, $"in the band at {q} (t {t:0.00})");
                    float rho = new Vector2(q.x, q.z).magnitude;
                    foreach (float ry in new[] { Cutscenes.BeamTop, Cutscenes.BeamBottom })
                        Assert.IsFalse(rho > 0.41f && rho < 0.61f && Mathf.Abs(q.y - ry) < 0.06f, $"in a ring at {q} (t {t:0.00})");
                }
            }
        }

        [Test]
        public void Rope_KeepsItsLength_AndHangsFromItsAnchor()
        {
            var sim = new RopeSim(new Vector3(0, 3, 0), 2.32f);
            sim.Coil(new Vector3(0, -4, 0));
            for (int f = 0; f < 600; f++) sim.Advance(1f / 60);
            float len = 0;
            for (int i = 1; i < RopeSim.Count; i++) len += (sim.p[i] - sim.p[i - 1]).magnitude;
            Assert.AreEqual(2.32f, len, 0.05f);
            Assert.AreEqual(sim.anchor, sim.p[0]);
            Assert.AreEqual(3 - 2.32f, sim.Tip.y, 0.08f, "it ends up hanging straight down");
            Assert.AreEqual(24, RopeSim.Count); Assert.AreEqual(3, RopeSim.Passes);
        }

        [Test]
        public void Squash_IsBriefAndBodyOnly()
        {
            Assert.AreEqual(new Vector3(1.12f, 0.85f, 1.12f), RivetRig.SquashAt(0));
            Assert.AreEqual(new Vector3(1.12f, 0.85f, 1.12f), RivetRig.SquashAt(1.5f / 60));
            Assert.That((RivetRig.SquashAt(6 / 60f) - new Vector3(0.95f, 1.06f, 0.95f)).magnitude, Is.LessThan(0.01f));
            Assert.AreEqual(Vector3.one, RivetRig.SquashAt(0.12f));
            Assert.AreEqual(Vector3.one, RivetRig.SquashAt(-1));
        }

        [Test]
        public void Synth_PartialsRingDown_AndSweepsHoldTheirLevel()
        {
            var s = new RivetAudio.Synth();
            s.Partial(440, 1f, 0.05f, 5);
            var d = new float[44100]; s.ToClip("p").GetData(d, 0);
            float early = 0, late = 0;
            for (int i = 0; i < 2000; i++) early = Mathf.Max(early, Mathf.Abs(d[i]));
            for (int i = 30000; i < 32000; i++) late = Mathf.Max(late, Mathf.Abs(d[i]));
            Assert.AreEqual(0.05f, early, 0.005f);
            Assert.AreEqual(0.05f * Mathf.Exp(-5 * 0.7f), late, 0.004f);
            var w = new RivetAudio.Synth();
            w.Sweep(100, 200, 1f, RivetAudio.Wave.Square, 0.02f);
            var e = new float[44100]; w.ToClip("s").GetData(e, 0);
            float mid = 0; for (int i = 20000; i < 24000; i++) mid = Mathf.Max(mid, Mathf.Abs(e[i]));
            Assert.AreEqual(0.02f, mid, 0.001f);
        }
    }
}
