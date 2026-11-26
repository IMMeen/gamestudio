using NUnit.Framework;
using Rivet.Game;

namespace Rivet.Tests
{
    // Matt (2026-11-04): a new game starts from a clean save state, and three save slots in Options let the player come
    // back to an in-progress game. Every test runs on a memory store, never the real save.
    public class SaveSlotTests
    {
        SaveSlots.IStore real;
        SaveSlots.MemoryStore mem;

        [SetUp] public void SetUp() { real = SaveSlots.Store; SaveSlots.Store = mem = new SaveSlots.MemoryStore(); }
        [TearDown] public void TearDown() { SaveSlots.Store = real; }

        static readonly System.DateTime Now = new(2026, 11, 4, 11, 52, 0);

        void PlaySomeOf(int level, int wallet)
        {
            SaveSlots.SetProgress(level, wallet, 2.5f, 4);
            mem.SetInt(RivetGame.WalletKey, wallet + 5);
            mem.SetString(PowerTutorial.PrefsKey, "move,jump,double");
            mem.SetInt(RivetGame.EyeSeenKey, 1);
        }

        // 2026-11-10: the Burning Blocks moved from level index 28 to 35 (the Storefronts took 28), so older saves move with it
        [Test]
        public void OldProgress_AtTheBurningBlocks_MovesToItsNewPlace_AndNewProgressIsNotMoved()
        {
            mem.SetInt(SaveSlots.ProgressKey, 28);   // saved before the layout key existed
            Assert.AreEqual(Rivet.Sim.Levels.BurningBlocksLevel, SaveSlots.Current().level);
            SaveSlots.SetProgress(28, 10);            // now 28 is the Storefronts
            Assert.AreEqual(28, SaveSlots.Current().level);
            mem.SetInt(SaveSlots.ProgressKey, 20); mem.Delete(SaveSlots.LayoutKey);
            Assert.AreEqual(20, SaveSlots.Current().level, "other levels never move");
        }

        [Test]
        public void ASlotSavedBeforeTheNewLayout_MovesItsBurningBlocks()
        {
            mem.SetString(SaveSlots.SlotKey + "0", "{\"level\":28,\"wallet\":3,\"savedAt\":\"2026-11-04 11:52\"}");
            Assert.AreEqual(Rivet.Sim.Levels.BurningBlocksLevel, SaveSlots.Get(0).level);
            SaveSlots.Restore(SaveSlots.Get(0));
            Assert.AreEqual(Rivet.Sim.Levels.BurningBlocksLevel, SaveSlots.Current().level);
            Assert.IsTrue(SaveSlots.SaveTo(1, Now));
            Assert.AreEqual(Rivet.Sim.Levels.BurningBlocksLevel, SaveSlots.Get(1).level, "saved under the new layout, it is not moved again");
        }

        [Test]
        public void ANewGame_WipesEveryTraceOfTheLastOne_ButNotTheSlots()
        {
            PlaySomeOf(6, 41);
            mem.SetInt(RivetGame.RooftopKey, 1);
            Assert.IsTrue(SaveSlots.SaveTo(0, Now));
            SaveSlots.WipeCurrent();
            var c = SaveSlots.Current();
            Assert.AreEqual(-1, c.level); Assert.AreEqual(0, c.wallet); Assert.AreEqual("", c.seen);
            Assert.AreEqual(0, c.eyeSeen); Assert.AreEqual(0, c.rooftop);
            Assert.AreEqual(0, mem.GetInt(RivetGame.WalletKey, 0));
            Assert.IsFalse(SaveSlots.InProgress);
            Assert.IsNotNull(SaveSlots.Get(0), "the slots are kept");
        }

        [Test]
        public void ASlot_RoundTrips_TheGameInProgress()
        {
            PlaySomeOf(9, 22);
            Assert.IsTrue(SaveSlots.SaveTo(2, Now));
            SaveSlots.WipeCurrent();
            PlaySomeOf(1, 3);   // a different game since
            SaveSlots.Restore(SaveSlots.Get(2));
            var c = SaveSlots.Current();
            Assert.AreEqual(9, c.level); Assert.AreEqual(22, c.wallet);
            Assert.AreEqual(22, mem.GetInt(RivetGame.WalletKey, 0), "the wallet is what the level began with");
            Assert.AreEqual("move,jump,double", c.seen);
            Assert.AreEqual(1, c.eyeSeen);
            Assert.AreEqual(2.5f, c.health, 1e-4f, "his health carries (v0.10.3)"); Assert.AreEqual(4f, c.hexMax);
        }

        [Test]
        public void Slots_StartEmpty_AndNothingSavesBeforeAGameBegins()
        {
            for (int n = 0; n < SaveSlots.Count; n++) { Assert.IsNull(SaveSlots.Get(n)); Assert.AreEqual("Empty", SaveSlots.Describe(n, i => "")); }
            Assert.IsFalse(SaveSlots.SaveTo(1, Now));
            Assert.IsNull(SaveSlots.Get(1));
        }

        [Test]
        public void ASlot_DescribesItsLevelOrbsAndTime()
        {
            PlaySomeOf(6, 41);
            SaveSlots.SaveTo(1, Now);
            Assert.AreEqual("Level 7  Sentry Halls  ·  41 orbs  ·  4 Nov 11:52", SaveSlots.Describe(1, i => Rivet.Sim.Levels.Get(i).name));
        }

        [Test]
        public void ABrokenSlot_ReadsAsEmpty()
        {
            mem.SetString(SaveSlots.SlotKey + 0, "{not json");
            Assert.IsNull(SaveSlots.Get(0));
        }
    }
}
