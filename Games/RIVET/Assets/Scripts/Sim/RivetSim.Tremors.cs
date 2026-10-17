using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    // Act Two tremors: every level.tremorPeriod seconds the ground shakes for level.tremorLength seconds, and along the
    // stretches of street under ruins (level.debris) chunks of stone and metal shake loose and crash down near Rivet.
    // Each chunk is fair: it first hangs and trickles dust for DEBRIS_WARN (with a shadow where it will land), then
    // falls. A chunk kills Rivet unless he's shielded, flattens a Scamper it lands on, and shatters on the ground.
    // Deterministic: chunk positions come from a seeded generator, so playtest bots see the same tremors every run.
    public partial class RivetSim
    {
        public const float DEBRIS_WARN = 0.75f, DEBRIS_EVERY = 0.55f, DEBRIS_R = 22, DEBRIS_NEAR = 520, DEBRIS_LEAD = 0.9f, DEBRIS_SPREAD = 150;

        public class Chunk { public float x, y, vy, warn, floor, spin; public int kind; public bool landed; }
        public readonly List<Chunk> chunks = new();
        public float tremorClock;
        public bool Tremor { get; private set; }
        public bool debrisOff;   // tests: walk the level without tremor debris
        bool tremorsArmed;       // level.tremorFromX reached
        float debrisT;
        System.Random debrisRng;

        public float TremorStrength => !Tremor ? 0 : Mathf.Clamp01(Mathf.Min(TremorAge, level.tremorLength - TremorAge) / 0.4f);
        float TremorAge => level.tremorPeriod <= 0 ? 0 : Frac(tremorClock / level.tremorPeriod + level.tremorPhase) * level.tremorPeriod;

        void InitTremors(LevelDef def)
        {
            debrisRng = new System.Random(7919 + (int)def.xMax);
        }

        void ResetTremors() { chunks.Clear(); debrisT = 0; }

        // Returns true if Rivet died this step.
        bool UpdateTremors(float dt)
        {
            if (level.tremorPeriod <= 0) return false;
            if (!tremorsArmed)
            {
                if (x < level.tremorFromX) return false;
                // the first tremor starts the moment Rivet gets there, then every tremorPeriod
                tremorsArmed = true;
                tremorClock = Frac(1 - level.tremorPhase) * level.tremorPeriod;
            }
            else tremorClock += dt;
            bool now = TremorAge < level.tremorLength;
            if (now != Tremor) { Tremor = now; events.Add(now ? SimEvent.TremorStart : SimEvent.TremorEnd); }

            if (Tremor && !debrisOff && exiting <= 0 && !gone && spawnGrace <= 0)
            {
                debrisT -= dt;
                if (debrisT <= 0)
                {
                    debrisT += DEBRIS_EVERY;
                    foreach (var z in level.debris)
                    {
                        if (x < z.x0 - DEBRIS_NEAR || x > z.x1 + DEBRIS_NEAR) continue;
                        // aimed where Rivet is heading, give or take, so standing still or rolling on both need watching
                        float tx = x + vx * DEBRIS_LEAD + ((float)debrisRng.NextDouble() * 2 - 1) * DEBRIS_SPREAD;
                        if (tx < z.x0 || tx > z.x1) continue;
                        float top = Mathf.Min(z.top, y - 300);   // overhead, in view, so the warning can be seen
                        chunks.Add(new Chunk { x = tx, y = top, warn = DEBRIS_WARN, floor = FloorBelow(tx, top + 1), kind = debrisRng.Next(2), spin = (float)debrisRng.NextDouble() * 2 - 1 });
                        events.Add(SimEvent.DebrisLoose);
                    }
                }
            }

            var me = new Vector2(x, y);
            for (int i = chunks.Count - 1; i >= 0; i--)
            {
                var c = chunks[i];
                if (c.landed) { chunks.RemoveAt(i); continue; }   // shattered last step (the visuals saw it land)
                if (c.warn > 0) { c.warn -= dt; continue; }
                c.vy = Mathf.Min(c.vy + G * dt, 1400);
                c.y += c.vy * dt;
                foreach (var s in scampers)
                    if (s.Active && Mathf.Abs(s.x - c.x) < SCAMPER_HW + DEBRIS_R && c.y + DEBRIS_R > s.y - SCAMPER_H && c.y < s.y)
                    { s.state = ScamperState.Down; s.t = SCAMPER_STOMP_DOWN; s.vx = 0; s.hits++; }
                if (exiting <= 0 && !gone && Vector2.Distance(new Vector2(c.x, c.y), me) < R + DEBRIS_R)
                {
                    if (ShieldOn) { c.landed = true; c.y = y - R - DEBRIS_R; events.Add(SimEvent.ShieldBlock); continue; }
                    c.landed = true; c.y = y - R - DEBRIS_R; events.Add(SimEvent.DebrisCrash);
                    if (Hurt(TRAP_DAMAGE, c.x)) return true;
                    continue;
                }
                if (c.y + DEBRIS_R * 0.5f >= c.floor) { c.y = c.floor - DEBRIS_R * 0.5f; c.landed = true; events.Add(SimEvent.DebrisCrash); }
                else if (c.y > DEATH_Y) chunks.RemoveAt(i);
            }
            return false;
        }
    }
}
