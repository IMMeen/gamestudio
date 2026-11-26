using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    // Corrupted Robots, variant D: the Flinger (concept v0.1, approved by Matt 2026-11-09). A heavy tracked artillery robot
    // that scoops rubble from the hopper on its back and lobs it over the nose with a long sling arm. Minor enemy: no
    // health bar, one Static Burst or Ground Slam destroys it.
    //
    // It patrols its strip of floor. When it SEES Rivet (clear line from its head to him, between FLINGER_MIN and
    // FLINGER_RANGE px away across, not more than 320 px above or 200 below) it turns to him and flares its eye for
    // FLINGER_ALERT s, winds the arm back for FLINGER_WINDUP s and throws. The throw leaves the scoop FLINGER_RELEASE s into
    // the Throw clip, aimed at where Rivet stands at that moment (no lead: rolling on out of the spot is what dodges it).
    // The chunk takes FLINGER_FLIGHT_MIN..MAX s to land (long throws fly longer), and from the moment it leaves the arm a
    // shadow marks the spot it will hit, exactly as for tremor debris. It lands, or strikes a wall, ceiling or crate on
    // the way (so cover works), and bursts for FLINGER_BLAST px around: Rivet inside loses FLINGER_DAMAGE (half a hexagon);
    // a Shield blocks it. A chunk in flight also hits him if it passes through him. Then the arm lowers and reloads for
    // FLINGER_RELOAD s, and it winds up again if it still sees him.
    //
    // Counterplay (Matt: fair, completable): the shadow and the 1+ s flight give time to roll clear; Rivet closer than
    // FLINGER_MIN is inside the arm's dead zone, so rushing it is safe and a Burst or Slam there wrecks it; any wall or
    // wreck between them blocks both its sight and the chunk. Its body is solid but harmless: Rivet is shoved aside and
    // rolls off its roof. Timings match the Blender clips (Tools/Blender/anim_corrupted_flinger.py).
    public partial class RivetSim
    {
        public const float FLINGER_HW = 50, FLINGER_H = 105, FLINGER_PATROL = 36;   // body box, px/s
        public const float FLINGER_RANGE = 600, FLINGER_MIN = 130, FLINGER_UP = 320, FLINGER_DOWN = 200, FLINGER_LOSE = 760;
        public const float FLINGER_ALERT = 0.7f, FLINGER_WINDUP = 1.0f, FLINGER_THROW = 0.95f, FLINGER_RELEASE = 0.35f, FLINGER_RELOAD = 1.7f;
        public const float FLINGER_FLIGHT_MIN = 0.95f, FLINGER_FLIGHT_MAX = 1.5f, FLINGER_SPEED = 430;   // px/s of horizontal carry sets the flight time
        public const float FLINGER_G = 900, FLINGER_BLAST = 46, FLINGER_CHUNK_R = 22, FLINGER_HEAD = 95, FLINGER_SCOOP_UP = 154, FLINGER_SCOOP_OUT = 0, FLINGER_ROLL_SPEED = 37.7f;   // the Roll clip's feet-planted speed
        const float FLINGER_PATROL_LEG = 5f, FLINGER_IDLE = 2.5f;
        // Background Flingers: sight is by distance along the street alone, and a chunk only meets the level in its last FLINGER_BG_CLEAR s.
        public const float FLINGER_BG_RANGE = 950, FLINGER_BG_CLEAR = 0.45f, FLINGER_BG_SCALE = 1.7f;

        public enum FlingerState { Patrol, Idle, Alert, Windup, Throw, Reload }
        public class Flinger
        {
            public FlingerDef def;
            public FlingerState state;
            public float x, t, legT, rollDist, idleClock;
            public int dir = 1, lobs, idles;
            public bool destroyed, moving, released, sees;
            public Vector2 aim;                        // where the chunk was aimed (Rivet at the release)
            public bool Alert => !destroyed && sees && state is FlingerState.Alert or FlingerState.Windup or FlingerState.Throw or FlingerState.Reload;
            public Vector2 Head => new(x, def.y - FLINGER_HEAD);
            // the hand at the moment of release (v0.13.3): the shoulder turns a full circle, so the stone leaves the hand at the top of the arc,
            // straight above the body (Flinger_Throw frame 10.5: 154 px up, level with the shoulder front to back); the background one is 1.7x
            public Vector2 Scoop { get { float k = def.Background ? FLINGER_BG_SCALE : 1; return new(x + dir * FLINGER_SCOOP_OUT * k, def.y - FLINGER_SCOOP_UP * k); } }
        }
        // A lobbed chunk of rubble in flight: pos and vel in game px (y down), the precomputed landing spot for its shadow.
        public class Rubble { public Vector2 pos, vel, land, start; public float age, spin, flight; public int from; public bool bg; }

        public readonly List<Flinger> flingers = new();
        public readonly List<Rubble> rubble = new();
        public readonly List<Vector2> rubbleLandings = new();   // where chunks burst this step (for the visuals)

        void InitFlingers(LevelDef def)
        {
            foreach (var d in def.flingers) flingers.Add(new Flinger { def = d });
            ResetFlingers();
        }

        public void ResetFlingersForTest() => ResetFlingers();   // tests that swap the Flingers
        void ResetFlingers()
        {
            rubble.Clear();
            foreach (var f in flingers)
            {
                if (resetAll) f.destroyed = false;
                f.x = f.def.x; f.dir = f.def.dir >= 0 ? 1 : -1; f.state = FlingerState.Patrol; f.t = 0; f.legT = f.def.phase * FLINGER_PATROL_LEG;
                f.released = false; f.sees = false; f.idles = 0;
            }
        }

        // Clear sight from its head to Rivet within range, and not inside the dead zone.
        bool FlingerSees(Flinger f)
        {
            if (!RivetSensable || spawnGrace > 0) return false;
            if (f.def.Background)
            {
                // up on its ledge it sees the whole street; it holds its throw while he is grabbed or over a gap (nothing to aim at, no way to dodge)
                if (Clinging >= 1 || FloorBelow(x, y - 1) > 3000) return false;
                return Mathf.Abs(x - f.x) <= (f.def.range > 0 ? f.def.range : FLINGER_BG_RANGE);
            }
            float dx = x - f.x;
            float ad = Mathf.Abs(dx);
            if (ad > FLINGER_RANGE || ad < FLINGER_MIN) return false;
            float dy = y - f.def.y;
            if (dy < -FLINGER_UP || dy > FLINGER_DOWN) return false;
            return !SegBlocked(f.Head, new Vector2(x, y));
        }

        // Is the straight line a to b cut by solid level geometry? (Rivet's own hatch gates and barriers count.)
        bool SegBlocked(Vector2 a, Vector2 b)
        {
            foreach (var s in segs) if (SegSeg(a, b, new Vector2(s.ax, s.ay), new Vector2(s.bx, s.by), out _)) return true;
            foreach (var h in hatches) if (!h.broken) foreach (var s in h.segs) if (SegSeg(a, b, new Vector2(s.ax, s.ay), new Vector2(s.bx, s.by), out _)) return true;
            return false;
        }

        static bool SegSeg(Vector2 p, Vector2 p2, Vector2 q, Vector2 q2, out float tAlong)
        {
            tAlong = 0;
            Vector2 r = p2 - p, s = q2 - q;
            float den = r.x * s.y - r.y * s.x;
            if (Mathf.Abs(den) < 1e-6f) return false;
            Vector2 qp = q - p;
            float t = (qp.x * s.y - qp.y * s.x) / den, u = (qp.x * r.y - qp.y * r.x) / den;
            if (t < 0 || t > 1 || u < 0 || u > 1) return false;
            tAlong = t; return true;
        }

        // The chunk's launch velocity so it reaches (tx, ty) from p after the flight time that suits the distance.
        static Vector2 LobVelocity(Vector2 p, Vector2 target, out float flight)
        {
            float dx = target.x - p.x;
            flight = Mathf.Clamp(Mathf.Abs(dx) / FLINGER_SPEED, FLINGER_FLIGHT_MIN, FLINGER_FLIGHT_MAX);
            float vy = (target.y - p.y - 0.5f * FLINGER_G * flight * flight) / flight;
            return new Vector2(dx / flight, vy);
        }

        // One step of a chunk's flight. Returns true when it hit something (pos is the burst point).
        bool StepRubble(Rubble r, float dt)
        {
            var from = r.pos;
            r.age += dt;
            r.vel.y += FLINGER_G * dt;
            r.pos += r.vel * dt;
            if (r.bg)
            {
                // from the background: nothing in the lane stops it until its last moments, and it bursts where it was aimed on time
                if (r.age >= r.flight) return true;
                if (r.age < r.flight - FLINGER_BG_CLEAR) return false;
            }
            float best = 2; Vector2 hit = r.pos;
            foreach (var s in segs)
            {
                if (Mathf.Max(from.x, r.pos.x) < s.minx - 30 || Mathf.Min(from.x, r.pos.x) > s.maxx + 30) continue;
                if (SegSeg(from, r.pos, new Vector2(s.ax, s.ay), new Vector2(s.bx, s.by), out float t) && t < best) { best = t; hit = from + (r.pos - from) * t; }
            }
            foreach (var h in hatches) if (!h.broken) foreach (var s in h.segs)
                if (SegSeg(from, r.pos, new Vector2(s.ax, s.ay), new Vector2(s.bx, s.by), out float t) && t < best) { best = t; hit = from + (r.pos - from) * t; }
            if (best <= 1) { r.pos = hit; return true; }
            return r.pos.y > 6000;   // fell out of the world
        }

        // Where a chunk launched like this will burst, by flying it on a scratch copy with the same steps as the real flight.
        Vector2 PredictLanding(Vector2 p, Vector2 v, bool bg = false, float flight = 0)
        {
            var r = new Rubble { pos = p, vel = v, bg = bg, flight = flight };
            for (int i = 0; i < 600; i++) if (StepRubble(r, STEP)) break;
            return r.pos;
        }

        // Static Burst: wrecks any Flinger whose body is within reach of Rivet.
        void BurstFlingers(float reach)
        {
            foreach (var f in flingers)
                if (!f.destroyed && !f.def.Background && DistToFlinger(f) < reach) DestroyFlinger(f);
        }

        float DistToFlinger(Flinger f)
        {
            float cx = Mathf.Clamp(x, f.x - FLINGER_HW, f.x + FLINGER_HW), cy = Mathf.Clamp(y, f.def.y - FLINGER_H, f.def.y);
            return Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
        }

        void DestroyFlinger(Flinger f)
        {
            if (f.destroyed) return;
            f.destroyed = true; f.state = FlingerState.Patrol; f.t = 0;
            events.Add(SimEvent.FlingerDestroyed);
        }

        // A Slam landing: the shockwave wrecks a Flinger on the same floor within its reach.
        void SlamFlingers(float feet)
        {
            foreach (var f in flingers)
            {
                float gap = Mathf.Max(0, Mathf.Abs(f.x - x) - FLINGER_HW);
                if (!f.destroyed && !f.def.Background && gap < SLAM_REACH && Mathf.Abs(f.def.y - feet) < SLAM_DY) DestroyFlinger(f);
            }
        }

        // Returns true if Rivet died this step.
        bool UpdateFlingers(float dt)
        {
            rubbleLandings.Clear();
            foreach (var f in flingers)
            {
                f.moving = false;
                if (f.destroyed) continue;
                f.idleClock += dt;
                bool sees = FlingerSees(f);
                f.sees = sees;
                switch (f.state)
                {
                    case FlingerState.Patrol:
                    case FlingerState.Idle:
                        if (sees)
                        {
                            f.state = FlingerState.Alert; f.t = 0;
                            f.dir = x >= f.x ? 1 : -1;
                            events.Add(SimEvent.FlingerSense);
                            break;
                        }
                        f.legT += dt;
                        if (f.state == FlingerState.Idle)
                        {
                            if (f.legT >= FLINGER_IDLE) { f.state = FlingerState.Patrol; f.legT = 0; if (f.idles++ % 2 == 1) f.dir = -f.dir; }
                        }
                        else
                        {
                            float nx = Mathf.Clamp(f.x + f.dir * FLINGER_PATROL * dt, f.def.x0, f.def.x1);
                            f.rollDist += Mathf.Abs(nx - f.x); f.moving = Mathf.Abs(nx - f.x) > 1e-4f; f.x = nx;
                            if (f.x <= f.def.x0) f.dir = 1; else if (f.x >= f.def.x1) f.dir = -1;
                            if (f.legT >= FLINGER_PATROL_LEG) { f.state = FlingerState.Idle; f.legT = 0; }
                        }
                        break;

                    case FlingerState.Alert:
                        f.t += dt;
                        if (RivetSensable) f.dir = x >= f.x ? 1 : -1;
                        if (f.t >= FLINGER_ALERT) { f.state = sees ? FlingerState.Windup : FlingerState.Patrol; f.t = 0; f.legT = 0; if (sees) events.Add(SimEvent.FlingerWindup); }
                        break;

                    case FlingerState.Windup:
                        f.t += dt;
                        if (RivetSensable) f.dir = x >= f.x ? 1 : -1;
                        // lost him behind cover or out of range during the wind-up: lowers the arm without throwing
                        if (!sees && f.t < FLINGER_WINDUP - 0.2f) { f.state = FlingerState.Reload; f.t = FLINGER_RELOAD * 0.5f; break; }
                        if (f.t >= FLINGER_WINDUP) { f.state = FlingerState.Throw; f.t = 0; f.released = false; }
                        break;

                    case FlingerState.Throw:
                        f.t += dt;
                        if (!f.released && f.t >= FLINGER_RELEASE)
                        {
                            f.released = true; f.lobs++;
                            bool bgf = f.def.Background;
                            Vector2 aim = RivetSensable ? new Vector2(x, y + R * 0.5f) : new Vector2(f.x + f.dir * 300, f.def.y);
                            if (bgf && RivetSensable)
                            {
                                // aimed at the floor under him, so the shadow shows where it will burst even if he is in the air
                                var floor = PredictLanding(new Vector2(x, y), Vector2.zero);
                                aim = floor.y < 3000 ? floor : aim;
                            }
                            f.aim = aim;
                            var from = f.Scoop;
                            var v = LobVelocity(from, aim, out float flight);
                            var r = new Rubble { pos = from, start = from, vel = v, land = bgf ? aim : PredictLanding(from, v), flight = flight, from = flingers.IndexOf(f), bg = bgf };
                            rubble.Add(r);
                            events.Add(SimEvent.FlingerThrow);
                        }
                        if (f.t >= FLINGER_THROW) { f.state = FlingerState.Reload; f.t = 0; }
                        break;

                    case FlingerState.Reload:
                        f.t += dt;
                        if (f.t >= FLINGER_RELOAD) { f.t = 0; if (sees) { f.state = FlingerState.Windup; events.Add(SimEvent.FlingerWindup); } else { f.state = FlingerState.Patrol; f.legT = 0; } }
                        break;
                }
                if (!f.def.Background) ShoveFlinger(f);
            }

            // chunks in flight
            for (int i = rubble.Count - 1; i >= 0; i--)
            {
                var r = rubble[i];
                r.spin += dt * 360;
                // passing through Rivet counts as a hit
                if (RivetSensable && (!r.bg || r.age >= r.flight - FLINGER_BG_CLEAR) && Vector2.Distance(r.pos, new Vector2(x, y)) < FLINGER_CHUNK_R + R)
                {
                    rubble.RemoveAt(i); rubbleLandings.Add(r.pos); events.Add(SimEvent.RubbleBurst);
                    if (ShieldOn) { vx = Mathf.Sign(x - r.pos.x) * 360; vy = Mathf.Min(vy, -280); events.Add(SimEvent.ShieldBlock); }
                    else if (Hurt(FLINGER_DAMAGE, r.pos.x)) return true;
                    continue;
                }
                if (StepRubble(r, dt))
                {
                    rubble.RemoveAt(i); rubbleLandings.Add(r.pos); events.Add(SimEvent.RubbleBurst);
                    if (RivetSensable && Vector2.Distance(r.pos, new Vector2(x, y)) < FLINGER_BLAST + R)
                    {
                        if (ShieldOn) { vx = Mathf.Sign(x - r.pos.x) * 360; vy = Mathf.Min(vy, -280); events.Add(SimEvent.ShieldBlock); }
                        else if (Hurt(FLINGER_DAMAGE, r.pos.x)) return true;
                    }
                }
            }
            return false;
        }

        // Its body is solid but harmless, like the Heavy Loader's.
        bool ShoveFlinger(Flinger f)
        {
            if (exiting > 0 || gone) return false;
            float cx = Mathf.Clamp(x, f.x - FLINGER_HW, f.x + FLINGER_HW), cy = Mathf.Clamp(y, f.def.y - FLINGER_H, f.def.y);
            var d = new Vector2(x - cx, y - cy);
            float m = d.magnitude;
            if (m >= R) return false;
            Vector2 n = m > 1e-3f ? d / m : new Vector2(x >= f.x ? 1 : -1, 0);
            x = cx + n.x * (R + 0.5f); y = cy + n.y * (R + 0.5f);
            if (n.y < -0.5f) { vx = (x >= f.x ? 1 : -1) * 260; vy = Mathf.Min(vy, -180); }
            else if (Mathf.Abs(n.x) > 0.5f) { vx = n.x * Mathf.Max(160, Mathf.Abs(vx) * 0.4f); }
            else if (n.y > 0.5f && vy < 0) vy = 0;
            return true;
        }
    }
}
