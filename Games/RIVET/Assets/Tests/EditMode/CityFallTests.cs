using NUnit.Framework;
using Rivet.Sim;

namespace Rivet.Tests
{
    // Matt, 2026-11-09: in the city a fall into a crack or toxic pit costs a hexagon (never the last) and puts Rivet back on
    // the edge he fell from. No instant death anywhere in the act, finale included.
    public class CityFallTests
    {
        const float Dt = RivetSim.STEP;

        static RivetSim RunIntoTheFirstCrack(float health)
        {
            var def = Levels.Get(Levels.CityStart); def.vehicles.Clear();   // The Fallen Overpass without its wrecks: a crack at x 1150-1350
            var sim = Levels.NewSim(Levels.CityStart, 0, def);
            sim.canDouble = false;
            sim.x = 1000; sim.y = 460 - RivetSim.R - 1; sim.vx = 0; sim.vy = 0; sim.prevY = sim.y; sim.spawnGrace = 0; sim.scampers.Clear();
            for (int k = 0; k < 90; k++) { sim.Step(Dt, new SimInput()); }
            sim.vx = 0;   // settle on the street
            sim.health = health;
            for (int k = 0; k < 30 / Dt && sim.deaths == 0; k++) sim.Step(Dt, new SimInput { move = 1 });
            Debug = $"x={sim.x:0} y={sim.y:0} grounded={sim.grounded} deaths={sim.deaths} hp={sim.health} vx={sim.vx:0} clingers={sim.clingers.Count} t={sim.runTime:0.0}";
            return sim;
        }
        static string Debug;

        [Test]
        public void EveryCityLevelResetsToTheEdge_AndNoOtherLevelDoes()
        {
            for (int i = 0; i < Levels.Count; i++) Assert.AreEqual(i >= Levels.CityStart, Levels.NewSim(i).edgeReset, $"level {i + 1}");
        }

        [Test]
        public void FallingIntoACrack_CostsOneHexagon_AndPutsHimBackOnTheEdge()
        {
            var sim = RunIntoTheFirstCrack(5);
            Assert.AreEqual(1, sim.deaths, Debug);
            Assert.AreEqual(4f, sim.health, 1e-3f);
            Assert.IsFalse(sim.defeated);
            Assert.Greater(sim.x, 900f, "not back at the start");
            Assert.Less(sim.x, 1180f, "on the near lip");
        }

        [Test]
        public void ACityFall_NeverTakesTheLastHexagon()
        {
            var sim = RunIntoTheFirstCrack(1);
            Assert.AreEqual(1, sim.deaths, Debug);
            Assert.IsFalse(sim.defeated, "no outright death");
            Assert.AreEqual(1f, sim.health, 1e-3f);
        }

        [Test]
        public void TheWarehouseStillResetsToTheCheckpoint()
        {
            var sim = Levels.NewSim(Levels.WarehouseStart);
            sim.x = 200; sim.y = 440;
            for (int k = 0; k < 60 / Dt && sim.deaths == 0; k++) sim.Step(Dt, new SimInput { move = 1 });
            Assert.AreEqual(1, sim.deaths, Debug);
            Assert.Less(sim.x, 200f, "back at the checkpoint");
        }
    }
}
