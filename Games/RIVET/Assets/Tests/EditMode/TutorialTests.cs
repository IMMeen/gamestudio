using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rivet.Game;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // Power tutorial pop-ups (v0.9.3): a card for rolling and one for every power Rivet gains, each shown once.
    public class TutorialTests
    {
        GameObject host;
        RivetUI ui;
        PowerTutorial tut;

        [SetUp]
        public void Make()
        {
            host = new GameObject("Tutorial test");
            ui = RivetUI.Create(host.transform, 1, i => "Test");
            ui.ShowGame();
            tut = PowerTutorial.Create(ui, persist: false);
        }

        [TearDown]
        public void Clean()
        {
            Object.DestroyImmediate(host);
            var es = Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (es) Object.DestroyImmediate(es.gameObject);
        }

        [Test]
        public void EveryPowerRivetGains_HasACard_WithItsPicture()
        {
            var ids = new HashSet<string> { "move", "burst" };   // rolling, and the Static Burst he has from Level 17
            for (int i = 0; i < Levels.Count; i++) if (Levels.Get(i).cubby?.grants is string g && g != "hexagon" && g != "hexagon6" && g != "glide5") ids.Add(g);   // the fourth hexagon is not a power
            CollectionAssert.IsSubsetOf(new[] { "jump", "double", "slam", "magnet", "glide" }, ids, "the story's bays");
            foreach (var id in ids)
            {
                Assert.IsTrue(PowerTutorial.Cards.ContainsKey(id), $"a card for {id}");
                var c = PowerTutorial.Cards[id];
                Assert.IsNotNull(Resources.Load<Texture2D>("RivetTutorial/" + c.image), $"{id}'s picture");
                Assert.IsNotEmpty(c.pad, $"{id} shows the controller"); Assert.IsNotEmpty(c.keys, $"{id} shows the keyboard");
            }
        }

        static string Seq(PowerTutorial.Step[] s) => string.Join(" ", s.Select(x => x.glyph switch
        {
            PowerTutorial.Glyph.Then => ">", PowerTutorial.Glyph.Or => "/", _ => x.label,
        }));

        [Test]
        public void Cards_ShowTheControlsTheGameReads()
        {
            Assert.AreEqual("A", Seq(PowerTutorial.Cards["jump"].pad));
            Assert.AreEqual("A > A", Seq(PowerTutorial.Cards["double"].pad));
            Assert.AreEqual("A > X", Seq(PowerTutorial.Cards["magnet"].pad), "Magnetism is jump, then X");
            Assert.AreEqual("A > Y", Seq(PowerTutorial.Cards["slam"].pad), "Slam is jump, then Y (v1.17)");
            Assert.AreEqual("Y", Seq(PowerTutorial.Cards["burst"].pad), "the Burst is Y on the ground");
            Assert.AreEqual("A > RT", Seq(PowerTutorial.Cards["glide"].pad));
            Assert.AreEqual("Space > F", Seq(PowerTutorial.Cards["slam"].keys));
            Assert.AreEqual("F", Seq(PowerTutorial.Cards["burst"].keys));
            Assert.AreEqual("Space > G", Seq(PowerTutorial.Cards["glide"].keys));
            StringAssert.StartsWith("Space > X", Seq(PowerTutorial.Cards["magnet"].keys));
        }

        [Test]
        public void QueuedCard_OpensAfterItsWait_AndHoldsPlayUntilClosed()
        {
            tut.Queue("jump", 1f);
            Assert.IsFalse(tut.Tick(0.5f, false), "not yet");
            Assert.IsTrue(tut.Tick(0.6f, false), "opens once the wait is up");
            Assert.AreEqual("jump", tut.Showing);
            Assert.IsTrue(tut.Seen("jump"));
            Assert.IsTrue(tut.Tick(0.1f, true), "a jump pressed as it opens doesn't close it");
            Assert.IsTrue(tut.Tick(PowerTutorial.InputLock, false), "still open with nothing pressed");
            Assert.IsFalse(tut.Tick(0.016f, true), "closed");
            Assert.IsFalse(tut.Open);
        }

        [Test]
        public void EachCard_ShowsOnce()
        {
            tut.Show("magnet");
            tut.Close();
            tut.Queue("magnet", 0);
            Assert.IsFalse(tut.Tick(0.1f, false), "already seen: it doesn't come back");
            tut.Queue("glide", 0); tut.Queue("glide", 0);
            Assert.IsTrue(tut.Tick(0.1f, false));
            tut.Tick(2, true);
            Assert.IsFalse(tut.Tick(0.1f, false), "queued twice, shown once");
        }

        [Test]
        public void SeenList_RoundTripsThroughPrefsText()
        {
            var l = PowerTutorial.Log.Parse("move,jump");
            l.Mark("slam");
            Assert.AreEqual("jump,move,slam", l.ToString());
            var back = PowerTutorial.Log.Parse(l.ToString());
            Assert.IsTrue(back.Seen("move") && back.Seen("jump") && back.Seen("slam"));
            Assert.IsFalse(back.Seen("glide"));
            Assert.IsFalse(PowerTutorial.Log.Parse("").Seen(""));
        }

        [Test]
        public void Card_FillsItsRows_AndSitsOverTheHud()
        {
            tut.Show("magnet");
            var card = ui.transform.Find("Power Tutorial");
            Assert.IsTrue(card.gameObject.activeSelf);
            var pad = card.Find("Card/Pad");
            Assert.AreEqual(3, pad.childCount, "A, then, X");
            Assert.Greater(card.GetSiblingIndex(), ui.transform.Find("HUD").GetSiblingIndex(), "drawn over the HUD");
            tut.Close();
            Assert.IsFalse(card.gameObject.activeSelf);
        }

        // ---------------- a power's card is never lost (v0.9.6) ----------------
        // Matt bought Jump in Level 1 and no card showed. The exit is right above the bay; the quickest way onto it found
        // (a search of roll-left / turn / jump timings, 920 routes) takes 1.31 s after JUMP ONLINE, so the card (due at
        // 1.1 s) opens on the way. This drives the sim and the card together the way RivetGame does, along that route.
        [Test]
        public void Level1_TheQuickestExitAfterUnlock_StillShowsTheJumpCard()
        {
            const float dt = RivetSim.STEP;
            var sim = new RivetSim(Levels.Get(0), 6);
            sim.x = 5700; sim.y = 460 - RivetSim.R - 1;
            bool turned = false, jumped = false, unlocked = false;
            for (int k = 0; k < 30 / dt && sim.exiting <= 0; k++)
            {
                if (tut.Tick(dt, tut.CanDismiss, sim.exiting > 0 || sim.infuse > 0)) continue;   // the card holds the sim
                var inp = new SimInput { move = 1 };
                if (unlocked)
                {   // out of the bay, back left under the ledge, turn and jump up onto it
                    if (!turned && sim.x < 5670) turned = true;
                    if (turned && !jumped && sim.grounded && sim.vx > -80) { sim.PressJump(); jumped = true; }
                    inp = new SimInput { move = !turned ? -1 : sim.x < 5700 ? 1 : 0, jumpHeld = true };
                }
                else if (sim.infuse > 0) inp.move = 0;
                sim.events.Clear();
                sim.Step(dt, inp);
                if (sim.events.Contains(SimEvent.SkillUnlocked)) { unlocked = true; tut.Queue("jump", PowerTutorial.AfterUnlock); }
            }
            Assert.IsTrue(unlocked, "the bay charged him");
            Assert.Greater(sim.exiting, 0f, "he teleports out");
            Assert.IsTrue(tut.Seen("jump"), "the card showed before the exit");
        }

        [Test]
        public void PowerCard_WaitsOutTheExitTeleport_AndOpensAtTheNextLevelStart()
        {
            tut.Queue("jump", PowerTutorial.AfterUnlock);
            Assert.IsFalse(tut.Tick(0.5f, false));
            for (int k = 0; k < 40; k++) Assert.IsFalse(tut.Tick(0.05f, false, hold: true), "never during the exit teleport");
            Assert.IsFalse(tut.Seen("jump"), "not marked seen until it opens");
            tut.QueueLevel(true, 1, Levels.NewSim(1));   // Level 2 begins
            Assert.IsTrue(tut.Queued("jump"));
            Assert.IsFalse(tut.Tick(PowerTutorial.AtStart - 0.1f, false), "after the fade-in");
            Assert.IsTrue(tut.Tick(0.2f, false));
            Assert.AreEqual("jump", tut.Showing);
            Assert.IsTrue(tut.Seen("jump"));
        }

        [Test]
        public void HeldCard_OpensAsSoonAsTheHoldEnds()
        {
            tut.Queue("slam", PowerTutorial.AfterUnlock);
            Assert.IsFalse(tut.Tick(2f, false, hold: true));
            Assert.IsTrue(tut.Tick(0.016f, false), "already due");
            Assert.AreEqual("slam", tut.Showing);
        }

        [Test]
        public void LevelStart_QueuesEveryOwnedPowerNotYetShown_AndNothingOutsideTheStory()
        {
            tut.QueueLevel(true, 0, Levels.NewSim(0));
            Assert.IsTrue(tut.Queued("move"));
            Assert.IsFalse(tut.Queued("jump"), "Level 1 starts without the jump");

            tut.Show("double"); tut.Close();
            tut.QueueLevel(true, Levels.WellLevel, Levels.NewSim(Levels.WellLevel));   // the Well: jump, double and slam from the bays before it
            Assert.IsFalse(tut.Queued("move"), "roll only in Level 1");
            Assert.IsTrue(tut.Queued("jump") && tut.Queued("slam"), "cards he never saw come back");
            Assert.IsFalse(tut.Queued("double"), "seen: not again");

            var city = Levels.NewSim(Levels.CityStart);
            Assert.IsTrue(city.canBurst);
            tut.QueueLevel(true, Levels.CityStart, city);
            Assert.IsTrue(tut.Queued("burst"), "Act Three brings the Static Burst's card");

            tut.QueueLevel(false, Levels.WellLevel, Levels.NewSim(Levels.WellLevel));
            Assert.IsFalse(tut.Tick(5f, false), "challenges, custom levels and the sandbox show none, and drop any waiting");
        }

        [Test]
        public void ResetSeen_BringsEveryCardBack()
        {
            tut.Show("jump"); tut.Close();
            tut.ResetSeen();
            Assert.IsFalse(tut.Seen("jump"));
            tut.Queue("jump", 0);
            Assert.IsTrue(tut.Tick(0.1f, false));
        }

        // v0.13.4: on a fresh profile every level opens exactly the cards it should (Roll in Level 1, then each power he owns), one after another,
        // and every card in the game is reached somewhere; with his real list (move to slam seen) the first unseen power's card opens at once.
        [Test]
        public void OnAFreshProfile_EveryLevelOpensItsCards_AndEveryCardIsReached()
        {
            var reached = new HashSet<string>();
            for (int i = 0; i < Levels.Count; i++)
            {
                var sim = Levels.NewSim(i);
                tut.UseMemoryOnly("");
                tut.QueueLevel(true, i, sim);
                var shown = new List<string>();
                for (int k = 0; k < 20; k++) { tut.Tick(2f, false); if (tut.Open) { shown.Add(tut.Showing); tut.Close(); } }
                var want = new List<string>(); if (i == 0) want.Add("move");
                foreach (var id in PowerTutorial.PowerCards) if (PowerTutorial.Owns(sim, id)) want.Add(id);
                CollectionAssert.AreEquivalent(want, shown, $"Level {i + 1}");
                foreach (var id in shown) reached.Add(id);
            }
            CollectionAssert.AreEquivalent(new[] { "move", "jump", "double", "slam", "magnet", "glide", "burst" }, reached);
        }

        [Test]
        public void WithTheRealSeenList_TheNextUnseenPowerCard_OpensAtOnce()
        {
            tut.UseMemoryOnly("double,jump,magnet,move,slam");
            var sim = Levels.NewSim(28);
            tut.QueueLevel(true, 28, sim);
            Assert.IsTrue(tut.Tick(2f, false), "a card opens within the first seconds of Level 29");
            Assert.AreEqual("glide", tut.Showing);
        }

        [Test]
        public void AStrayTimeScale_CannotStopTheCards_BecauseTheGameResetsIt()
        {
            Time.timeScale = 0;
            try { RivetGame.ResetTimeScale(); Assert.AreEqual(1f, Time.timeScale); }
            finally { Time.timeScale = 1; }
        }

        // v0.13.5 (Matt: the power cards were missing in v0.13.4): a card a player mashes Jump through must stay up long enough to read, and must be
        // written to the save only once it has been closed, so a card he never saw (quit, crash, alt-tab) comes back.
        [Test]
        public void MashedJump_CannotCloseACardBeforeItIsRead_AndItIsSavedOnlyWhenClosed()
        {
            tut.Queue("slam", 0);
            Assert.IsTrue(tut.Tick(0.016f, false));
            Assert.AreEqual("", tut.Saved, "open, not saved yet");
            for (float t = 0; t < PowerTutorial.InputLock - 0.1f; t += 0.05f) Assert.IsTrue(tut.Tick(0.05f, true), "a press at " + t.ToString("0.00") + " s");
            Assert.GreaterOrEqual(PowerTutorial.InputLock, 1.0f);
            Assert.IsTrue(tut.Open && tut.Saved == "");
            Assert.IsFalse(tut.Tick(0.5f, true), "a press after the lock closes it");
            Assert.AreEqual("slam", tut.Saved);
        }
    }
}
