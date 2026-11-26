using NUnit.Framework;
using Rivet.Game;
using Rivet.Sim;

namespace Rivet.Tests
{
    public class LevelLookTests
    {
        [Test]
        public void OriginalVaultLevelsKeepTheirRows()
        {
            Assert.AreEqual(0, LevelLook.OldIndex(Levels.VaultLevel));
            Assert.AreEqual(1, LevelLook.OldIndex(Levels.CorridorLevel));
            Assert.AreEqual(2, LevelLook.OldIndex(Levels.HallsLevel));
            Assert.AreEqual(3, LevelLook.OldIndex(Levels.ShaftLevel));
            Assert.AreEqual(4, LevelLook.OldIndex(Levels.WellLevel));
        }

        [Test]
        public void WarehouseAndCityResolveToTheirOwnLooks()
        {
            Assert.AreEqual(5, LevelLook.OldIndex(Levels.WarehouseStart));      // Loading Floor
            Assert.AreEqual(15, LevelLook.OldIndex(Levels.CityStart - 1));      // Chain Tower
            Assert.AreEqual(19, LevelLook.OldIndex(Levels.CityStart));          // Fallen Overpass: the Streets look (Phase 1, approved on Level 28)
            Assert.AreEqual(18, LevelLook.OldIndex(Levels.Count - 1));          // Burning Blocks
            Assert.AreEqual(-1, LevelLook.OldIndex(-1));
        }

        [Test]
        public void TheFifteenCityLevels_EachResolveToACityRow_AndBurningBlocksKeepsItsOwn()
        {
            Assert.AreEqual(41, Levels.Count);
            for (int i = 26; i <= 30; i++) Assert.AreEqual(19, LevelLook.OldIndex(i), $"Level {i + 1}: the Streets stratum carries the Phase 1 look");
            Assert.IsTrue(CityAtmosphere.Enabled(26) && CityAtmosphere.Enabled(30) && !CityAtmosphere.Enabled(31) && !CityAtmosphere.Enabled(25));
            Assert.AreEqual(20, LevelLook.OldIndex(31));    // The Subway Stairs: the Phase 2 Underground look test (Level 32 only, until approved)
            for (int i = 31; i <= 34; i++) Assert.AreEqual(20, LevelLook.OldIndex(i), $"Level {i + 1}: the Underground look");
            Assert.AreEqual(18, LevelLook.OldIndex(Levels.BurningBlocksLevel));
            Assert.AreEqual("The Burning Blocks", Levels.Get(Levels.BurningBlocksLevel).name);
            for (int i = Levels.CityStart; i < Levels.Count; i++)
            {
                int row = LevelLook.OldIndex(i);
                Assert.That(row, Is.InRange(16, 20), $"Level {i + 1} must not fall outside the city rows");
                Assert.AreEqual("city", Levels.Get(i).backdrop, $"Level {i + 1}");
            }
        }

        [Test]
        public void EveryCityLevelSlot_StartsAFreshRunWithFiveHexagonsAndBurst()
        {
            for (int i = Levels.CityStart; i < Levels.Count; i++)
            {
                var s = Levels.NewSim(i);
                Assert.AreEqual(i > Levels.UndergroundBayLevel ? 6 : 5, s.HexMax, $"Level {i + 1}");
                Assert.IsTrue(s.canBurst, $"Level {i + 1}");
            }
        }
    }
}
