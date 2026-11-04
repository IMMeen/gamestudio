using NUnit.Framework;
using Rivet.Game;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // The cutscene production pass on "The teleporter", "The beacon" and the Watcher's descent (cutscene review,
    // approved by Matt 2026-10-30): their shot lists and timings, and Rivet's eye turning red for the boss fight.
    public class CutsceneTests
    {
        [Test]
        public void Descent_RunsItsBeatsInOrder_InAbout6_4s()
        {
            Assert.AreEqual(7.15f, WatcherVisuals.DescentLength, 1e-4f);
            float[] order = { 0.4f, WatcherVisuals.LowerAt, WatcherVisuals.JoltAt, WatcherVisuals.LensesAt, WatcherVisuals.EyeOpensAt,
                              WatcherVisuals.InsertAt, WatcherVisuals.RedAt, WatcherVisuals.BackAt, WatcherVisuals.DescentLength };
            for (int i = 1; i < order.Length; i++) Assert.Greater(order[i], order[i - 1], $"beat {i}");
            Assert.AreEqual(0.8f, WatcherVisuals.LowerAt, 1e-4f); Assert.AreEqual(2.6f, WatcherVisuals.JoltAt, 1e-4f);
            Assert.AreEqual(WatcherVisuals.DescentLength - 0.8f, WatcherVisuals.BackAt, 1e-4f, "back in the play frame for the last 0.8 s");
            Assert.Less(WatcherVisuals.LensesAt + 3 * 0.06f, WatcherVisuals.EyeOpensAt - 0.3f, "the four lenses are on (60 ms apart) before the twitches and the pause");
            Assert.AreEqual(1.5f, WatcherVisuals.BackAt - WatcherVisuals.InsertAt, 1e-4f, "a 1.5 s insert of Rivet: fright, then resolve (2026-11-04)");
            Assert.Greater(WatcherVisuals.RedAt - WatcherVisuals.InsertAt, 0.6f, "long enough to read his fright");
        }

        [Test]
        public void Eye_GoesRedInTheDescentInsert_StaysRedForTheFight_AndBlueAfter()
        {
            // in the descent, blue until the insert, red from there (the fight counts as a threat)
            Assert.AreEqual(RivetGame.EyeBlue, RivetGame.EyeFor(1.0f, false, true));
            Assert.AreEqual(RivetGame.EyeBlue, RivetGame.EyeFor(WatcherVisuals.RedAt - 0.01f, false, true));
            Assert.AreEqual(RivetGame.EyeRed, RivetGame.EyeFor(WatcherVisuals.RedAt + 0.01f, false, true));
            // the fight: red while the Watcher fights, blue once it's destroyed (it no longer fights)
            Assert.AreEqual(RivetGame.EyeRed, RivetGame.EyeFor(-1, false, true));
            Assert.AreEqual(RivetGame.EyeBlue, RivetGame.EyeFor(-1, false, false));
            Assert.AreEqual(RivetGame.EyeBeacon, RivetGame.EyeFor(-1, true, true), "teleporting out is green");
        }

        [Test]
        public void Watcher_FightsUntilItIsDestroyed()
        {
            // the eye rule above leans on this: Fighting is true only in the fight state
            var w = new RivetSim.Watcher();
            w.state = RivetSim.WatcherState.Fight; Assert.IsTrue(w.Fighting);
            w.state = RivetSim.WatcherState.Dying; Assert.IsFalse(w.Fighting);
            w.state = RivetSim.WatcherState.Dead; Assert.IsFalse(w.Fighting);
        }

        [Test]
        public void Teleporter_KeepsItsLength_AndItsBeats()
        {
            var tl = IntroTimeline.TeleporterDefault();
            Assert.AreEqual(12.6f, tl.length, 1e-4f);
            float[] cuts = { 0, 2.6f, 3.8f, 4.6f, 6.8f };
            for (int i = 0; i < cuts.Length; i++) Assert.AreEqual(cuts[i], tl.shots[i].start, 1e-4f);
            Assert.AreEqual(0.6f, tl["flash"], 1e-4f, "it opens 0.6 s before the flash");
            Assert.AreEqual(1.2f, tl.shots[2].start - tl.shots[1].start, 1e-4f, "a 1.2 s insert on the last lens");
            Assert.AreEqual(6.6f, tl["topFlash"], 1e-4f);
            Assert.That(tl["padFlicker"] < tl["padRing"] && tl["padRing"] < tl["padFlare"] && tl["padFlare"] < tl["stream"] && tl["stream"] < tl["assemble"] && tl["assemble"] < tl["drop"], "the pad wakes in stages, then he condenses");
            Assert.AreEqual(1.0f, tl["padFlicker"] - tl.shots[4].start, 1e-4f, "a second of stillness in the dead corner first");
            Assert.AreEqual(2.6f, tl.length - tl["lookLeft"], 1e-4f, "the look-around takes 2.6 s");
            Assert.AreEqual(12.6f, Cutscenes.TeleLength, 1e-4f);
        }

        [Test]
        public void Rooftop_IsAbout16_8s_AndEndsOnTheDrop()
        {
            var tl = IntroTimeline.RooftopDefault();
            Assert.AreEqual(16.8f, tl.length, 1e-4f);
            float[] cuts = { 0, 3.2f, 7.4f, 10.8f, 14.6f };
            for (int i = 0; i < cuts.Length; i++) Assert.AreEqual(cuts[i], tl.shots[i].start, 1e-4f);
            Assert.Less(tl["rim"] + 0.6f, tl["green"], "the beacon's rim first, held, then the eye turns");
            Assert.AreEqual(0.2f, tl["go"] - tl["anticipation"], 1e-4f, "0.2 s of anticipation before the hard roll");
            Assert.Less(tl["drop"], tl.length, "he goes over the edge before the cut to Level 17");
            Assert.AreEqual(16.8f, Cutscenes.RoofLength, 1e-4f);
        }
    }
}
