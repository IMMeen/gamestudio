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
            for (int i = 0; i < Levels.Count; i++) if (Levels.Get(i).cubby?.grants is string g) ids.Add(g);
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
            tut.Tick(1, true);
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
    }
}
