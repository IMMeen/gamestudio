using NUnit.Framework;
using Rivet.Sim;
using UnityEngine;
namespace Rivet.Tests
{
    // Matt (2026-11-04): Level 12 couldn't be finished: its first landing covered the gantry under it. Every step of the
    // Ventilation Spine, from the floor to the top floor, is jumped here with the double jump.
    public class VentilationSpineClimbTests
    {
        // surfaces (x0, x1, y) in climbing order
        static readonly float[,] S = {
            {-60,1100,460},{80,380,290},{430,730,120},{780,1080,-50},{430,730,-220},{80,380,-390},{440,1100,-560},{700,1000,-730},{350,650,-900},{0,300,-1070},
            {500,1100,-1240},{150,450,-1410},{550,850,-1580},{800,1100,-1750},{400,700,-1920},{-40,260,-2090},{260,820,-2260}};
        [Test]
        public void EveryStepUpTheShaft_CanBeJumped()
        {
            var log = new System.Text.StringBuilder();
            for (int k = 1; k < S.GetLength(0); k++)
            {
                float ax0 = S[k-1,0], ax1 = S[k-1,1], ay = S[k-1,2], bx0 = S[k,0], bx1 = S[k,1], by = S[k,2];
                bool ok = false;
                for (float sx = ax0 + 20; sx <= ax1 - 20 && !ok; sx += 20)
                for (int dir = -1; dir <= 1 && !ok; dir += 2)
                for (float dj = 0.05f; dj <= 0.5f && !ok; dj += 0.05f)
                for (float wait = 0; wait <= 0.6f && !ok; wait += 0.2f)
                {
                    var def = Levels.Get(11); def.docks.Clear(); def.rollers.Clear(); def.zappers.Clear(); var sim = Levels.NewSim(11, 0, def); sim.hurtT = 999;
                    sim.x = sx; sim.y = ay - RivetSim.R - 1; sim.vx = sim.vy = 0; sim.prevY = sim.y;
                    for (int f = 0; f < 30; f++) sim.Step(RivetSim.STEP, new SimInput());
                    bool jumped = false, dbl = false; float t = 0;
                    for (int f = 0; f < 3 / RivetSim.STEP; f++)
                    {
                        t += RivetSim.STEP;
                        int mv = t < wait ? 0 : dir;
                        if (!jumped && sim.grounded) { sim.PressJump(); jumped = true; t = 0; }
                        else if (jumped && !dbl && t > dj) { sim.PressJump(); dbl = true; }
                        sim.Step(RivetSim.STEP, new SimInput { move = mv, jumpHeld = true });
                        if (jumped && sim.grounded && Mathf.Abs(sim.y + RivetSim.R - by) < 4 && sim.x > bx0 - 5 && sim.x < bx1 + 5) { ok = true; break; }
                        if (sim.y > ay + 50) break;
                    }
                }
                if (!ok) log.Append($"step {k} ({ay} to {by}) can't be reached; ");
            }
            Assert.IsEmpty(log.ToString());
        }
    }
}
