using NUnit.Framework;
using Rivet.Game;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Tests
{
    // The warehouse ambient beds: every warehouse level has one, none elsewhere, and the loops stay quiet and loop cleanly.
    public class WarehouseBedTests
    {
        [Test]
        public void EveryWarehouseLevelHasABed_AndNoOtherLevelDoes()
        {
            for (int i = 0; i < Levels.CityStart + 3; i++)
            {
                var b = WarehouseBeds.For(i, Levels.Get(i));
                Assert.AreEqual(i >= Levels.WarehouseStart && i < Levels.CityStart, b.Any, $"level {i + 1}");
            }
        }

        [Test]
        public void EveryCityLevelHasABedWithTheFarCity_AndTheWarehouseLevelsDoNot()
        {
            for (int i = 0; i < Levels.Count; i++)
            {
                var c = CityBeds.For(i, Levels.Get(i));
                Assert.AreEqual(i >= Levels.CityStart, c.Any, $"level {i + 1}");
                if (i >= Levels.CityStart) Assert.Greater(c.distant, 0f, $"level {i + 1}: the far city");
                if (i >= Levels.CityStart) Assert.AreEqual(Levels.Get(i).toxic.Count > 0, c.bubble > 0, $"level {i + 1}: bubbling only over toxic pits");
            }
        }

        [Test]
        public void AcidBubbling_OnlyWhereTheLevelHasAcid()
        {
            for (int i = Levels.WarehouseStart; i < Levels.CityStart; i++)
            {
                var def = Levels.Get(i);
                Assert.AreEqual(def.toxic.Count > 0, WarehouseBeds.For(i, def).bubble > 0, $"level {i + 1}");
            }
        }

        [Test]
        public void ShaftsGetTheStrongestWind()
        {
            float horizontalMax = 0;
            for (int i = Levels.WarehouseStart; i < Levels.CityStart; i++)
                if (!Levels.Get(i).vertical) horizontalMax = Mathf.Max(horizontalMax, WarehouseBeds.For(i, Levels.Get(i)).wind);
            for (int i = Levels.WarehouseStart; i < Levels.CityStart; i++)
                if (Levels.Get(i).vertical) Assert.Greater(WarehouseBeds.For(i, Levels.Get(i)).wind, horizontalMax, $"level {i + 1}");
        }

        [Test]
        public void LoopClips_AreQuietAndSeamless()
        {
            foreach (var clip in new[] { RivetAudio.BedHumClip(), RivetAudio.BedWindClip(), RivetAudio.BedBubbleClip() })
            {
                var d = new float[clip.samples]; clip.GetData(d, 0);
                float peak = 0; foreach (var v in d) peak = Mathf.Max(peak, Mathf.Abs(v));
                Assert.LessOrEqual(peak, 0.0901f, clip.name);
                Assert.Greater(peak, 0.05f, clip.name);
                Assert.Less(Mathf.Abs(d[0] - d[d.Length - 1]), 0.03f, clip.name + " joins without a click");
            }
        }
    }
}
