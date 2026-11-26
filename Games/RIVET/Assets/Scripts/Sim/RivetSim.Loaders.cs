using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    // Corrupted Robots, variant A: the Heavy Loader (sandbox section 9). Mindless: it wanders its strip of floor, and
    // when it senses an energy source (Rivet himself, or an orb) it snaps round, lumbers over and smashes it with a
    // two-arm haymaker. The wind-up is long on purpose, so Rivet can get out of the way. Its body is too tall for a
    // single jump (145 px vs ~129) and just shoves Rivet aside; only the smash kills. Shield blocks the smash; a
    // Static Burst disables it for BOT_DOWN_TIME. Timings match the Blender clips (Tools/Blender/anim_corrupted_loader.py).
    public partial class RivetSim
    {
        public const float LOADER_WALK = 30, LOADER_CHASE = 45;               // px/s; Loader_Wander is authored at 30
        public const float LOADER_HW = 40, LOADER_H = 140;                    // solid body box, from its feet up
        public const float LOADER_SENSE = 320, LOADER_SENSE_DY = 200, LOADER_LOSE = 480;
        public const float LOADER_SENSE_T = 1.2f, LOADER_ATTACK_T = 1.8f, LOADER_IMPACT_T = 0.85f;
        public const float LOADER_REACH = 95;                                 // start the swing when the target is this close in front
        public const float LOADER_SMASH_X0 = 20, LOADER_SMASH_X1 = 135, LOADER_SMASH_H = 120;   // the hit zone, in front of its centre
        public const int BOSS_HEX = 3;                                        // the Heavy Loader is a boss: three red hexagons
        const float LOADER_LEG = 6f, LOADER_IDLE = 3f, LOADER_SENSE_COOL = 1.5f;

        public enum LoaderState { Wander, Idle, Sense, Converge, Attack, SpinWind, SpinRush, Recal }
        public class Loader
        {
            public LoaderDef def;
            public LoaderState state;
            public float x, t, legT, downT, senseCool, walkDist, idleClock;
            public int dir, target = -2, idles;   // target: -1 Rivet, 0.. an orb, -2 none
            public int hits, burstSeen;           // times a Static Burst has struck it; the burst that last did
            public bool struck, moving;
            public float hp = BOSS_HEX; public int hpMax = BOSS_HEX;   // red hexagons; each Static Burst or Ground Slam hit takes one (a Mega Loader: half, from a Slam on its head)
            public float spin, recalT, spinCool; public int spinDir;    // Mega Loader: spin-up 0..1, recalibration timer, cooldown, rush direction
            public float Hw => def.mega ? MEGA_HW : LOADER_HW;
            public float H => def.mega ? MEGA_H : LOADER_H;
            public float S => def.mega ? MEGA_SCALE : 1f;
            public bool destroyed;                    // out of hexagons: a dead wreck, no longer solid
            public bool Down => downT > 0 || destroyed;
            public bool Alert => !Down && (state == LoaderState.Sense || state == LoaderState.Converge || state == LoaderState.Attack || state == LoaderState.SpinWind || state == LoaderState.SpinRush);
            public Vector2 Centre => new(x, def.y - H / 2);
        }
        public readonly List<Loader> loaders = new();

        void InitLoaders(LevelDef def)
        {
            foreach (var d in def.loaders) loaders.Add(d.mega ? new Loader { def = d, hp = MEGA_HEX, hpMax = (int)MEGA_HEX } : new Loader { def = d });
            ResetLoaders();
        }

        // On every respawn: the robots go back to their posts and any orbs they smashed come back, so the section can be retried.
        void ResetLoaders()
        {
            foreach (var l in loaders)
            {
                if (resetAll) { l.hp = l.hpMax; l.destroyed = false; }
                l.x = l.def.x; l.dir = l.def.dir >= 0 ? 1 : -1; l.state = LoaderState.Wander; l.t = 0;
                l.legT = l.def.phase * LOADER_LEG; l.downT = 0; l.senseCool = 0; l.target = -2; l.struck = false; l.idles = 0;
            }
            foreach (var o in orbs) o.smashed = false;
        }

        bool RivetSensable => exiting <= 0 && !gone;

        // Nearest energy source the loader can sense, or -2. Rivet counts as one (Matt, 2026-10-13).
        int SenseTarget(Loader l, float range)
        {
            int best = -2; float bestD = range;
            float eyeY = l.def.y - l.H * 0.6f;
            if (RivetSensable && Mathf.Abs(y - eyeY) < LOADER_SENSE_DY)
            {
                float d = Mathf.Abs(x - l.x);
                if (d < bestD) { bestD = d; best = -1; }
            }
            for (int i = 0; i < orbs.Count; i++)
            {
                var o = orbs[i];
                // only orbs low enough for its smash to reach (it ignores ones floating overhead)
                if (o.got || o.smashed || o.pos.y < l.def.y - LOADER_SMASH_H * l.S - 10 || o.pos.y > l.def.y) continue;
                float d = Mathf.Abs(o.pos.x - l.x);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        bool TargetValid(Loader l, out Vector2 at)
        {
            at = default;
            if (l.target == -1) { at = new Vector2(x, y); return RivetSensable && Mathf.Abs(x - l.x) < LOADER_LOSE; }
            if (l.target < 0 || l.target >= orbs.Count) return false;
            var o = orbs[l.target]; at = o.pos;
            return !o.got && !o.smashed && Mathf.Abs(o.pos.x - l.x) < LOADER_LOSE;
        }

        // Static Burst: disables any loader whose body is within reach of Rivet (once per burst, even if already down).
        void BurstLoaders(float reach)
        {
            foreach (var l in loaders)
                if (!l.destroyed && l.burstSeen != burstNo && DistToBody(l) < reach)
                {
                    l.burstSeen = burstNo;
                    if (l.def.mega) BurstMega(l); else HitLoader(l);
                }
        }

        // A Static Burst or Ground Slam hit: one red hexagon off, and it's disabled for BOT_DOWN_TIME; the last one
        // destroys it.
        void HitLoader(Loader l)
        {
            l.hits++; l.hp = Mathf.Max(0, l.hp - 1);
            l.state = LoaderState.Wander; l.target = -2; l.t = 0;
            if (l.hp == 0) { l.destroyed = true; l.downT = 0; events.Add(SimEvent.LoaderDestroyed); }
            else { l.downT = BOT_DOWN_TIME; events.Add(SimEvent.LoaderDown); }
        }

        float DistToBody(Loader l)
        {
            float cx = Mathf.Clamp(x, l.x - l.Hw, l.x + l.Hw), cy = Mathf.Clamp(y, l.def.y - l.H, l.def.y);
            return Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
        }

        // Returns true if Rivet died this step.
        bool UpdateLoaders(float dt)
        {
            foreach (var l in loaders)
            {
                l.moving = false;
                if (l.destroyed) continue;
                l.idleClock += l.Down ? dt * 0.25f : dt;
                l.senseCool = Mathf.Max(0, l.senseCool - dt);
                if (l.Down)
                {
                    l.downT -= dt;
                    if (l.downT <= 0) { l.downT = 0; l.senseCool = 0.5f; events.Add(SimEvent.LoaderUp); }
                    Shove(l);
                    continue;
                }

                if (l.def.mega)
                {
                    int m = MegaStep(l, dt);
                    if (m == 2) return true;
                    if (m == 1) { Shove(l); continue; }
                }

                switch (l.state)
                {
                    case LoaderState.Wander:
                    case LoaderState.Idle:
                        if (l.senseCool <= 0 && (l.target = SenseTarget(l, LOADER_SENSE)) != -2 && TargetValid(l, out var seen))
                        {
                            l.state = LoaderState.Sense; l.t = 0;
                            l.dir = seen.x >= l.x ? 1 : -1;
                            events.Add(SimEvent.LoaderSense);
                            break;
                        }
                        l.legT += dt;
                        if (l.state == LoaderState.Idle)
                        {
                            if (l.legT >= LOADER_IDLE) { l.state = LoaderState.Wander; l.legT = 0; if (l.idles++ % 2 == 1) l.dir = -l.dir; }
                        }
                        else
                        {
                            Walk(l, l.dir * LOADER_WALK * dt);
                            if (l.x <= l.def.x0) l.dir = 1; else if (l.x >= l.def.x1) l.dir = -1;
                            if (l.legT >= LOADER_LEG) { l.state = LoaderState.Idle; l.legT = 0; }
                        }
                        break;

                    case LoaderState.Sense:
                        l.t += dt;
                        if (l.t >= LOADER_SENSE_T) { l.state = LoaderState.Converge; l.t = 0; }
                        break;

                    case LoaderState.Converge:
                    {
                        if (!TargetValid(l, out var at)) { LoseTarget(l); break; }
                        // a nearer source can pull it round (Rivet stepping between it and an orb)
                        int nearer = SenseTarget(l, Mathf.Abs(at.x - l.x) - 1);
                        if (nearer != -2) { l.target = nearer; TargetValid(l, out at); }
                        float dx = at.x - l.x;
                        if (Mathf.Abs(dx) > 8) l.dir = dx > 0 ? 1 : -1;
                        float ahead = dx * l.dir;
                        bool low = at.y > l.def.y - l.H - 60;   // don't swing at Rivet high overhead
                        // at the end of its strip it can't step closer, so it swings at anything within the hit zone
                        bool atEdge = (l.dir < 0 && l.x <= l.def.x0 + 0.5f) || (l.dir > 0 && l.x >= l.def.x1 - 0.5f);
                        float reach = atEdge ? LOADER_SMASH_X1 * l.S + (l.target == -1 ? R : 0) - 5 : LOADER_REACH * l.S;
                        if (ahead < reach && low) { l.state = LoaderState.Attack; l.t = 0; l.struck = false; break; }
                        Walk(l, l.dir * LOADER_CHASE * dt);
                        break;
                    }

                    case LoaderState.Attack:
                        l.t += dt;
                        if (!l.struck && l.t >= LOADER_IMPACT_T)
                        {
                            l.struck = true;
                            events.Add(SimEvent.LoaderSmash);
                            if (Smash(l)) return true;
                        }
                        if (l.t >= LOADER_ATTACK_T)
                        {
                            l.t = 0;
                            if (TargetValid(l, out _)) l.state = LoaderState.Converge;
                            else LoseTarget(l);
                        }
                        break;
                }
                Shove(l);
            }
            return false;
        }

        void LoseTarget(Loader l) { l.state = LoaderState.Wander; l.target = -2; l.t = 0; l.legT = 0; l.senseCool = LOADER_SENSE_COOL; }

        void Walk(Loader l, float dx)
        {
            float nx = Mathf.Clamp(l.x + dx, l.def.x0, l.def.x1);
            l.walkDist += Mathf.Abs(nx - l.x);
            l.moving = Mathf.Abs(nx - l.x) > 1e-4f;
            l.x = nx;
        }

        // The swing lands: kills Rivet in the zone (unless shielded) and destroys any orb in it.
        bool Smash(Loader l)
        {
            float x0 = l.x + l.dir * LOADER_SMASH_X0 * l.S, x1 = l.x + l.dir * LOADER_SMASH_X1 * l.S;
            float lo = Mathf.Min(x0, x1), hi = Mathf.Max(x0, x1), top = l.def.y - LOADER_SMASH_H * l.S;
            for (int i = 0; i < orbs.Count; i++)
            {
                var o = orbs[i];
                if (!o.got && !o.smashed && o.pos.x > lo - 10 && o.pos.x < hi + 10 && o.pos.y > top - 10 && o.pos.y < l.def.y)
                { o.smashed = true; events.Add(SimEvent.OrbSmashed); }
            }
            if (exiting > 0 || gone) return false;
            if (x + R > lo && x - R < hi && y + R > top && y - R < l.def.y)
            {
                if (ShieldOn)
                {
                    vx = l.dir * 420; vy = Mathf.Min(vy, -320); events.Add(SimEvent.ShieldBlock);
                }
                else if (Hurt(LOADER_DAMAGE, l.x)) return true;
            }
            return false;
        }

        // Its body is solid but harmless: Rivet is pushed out of it, and rolled off its head if he lands there.
        bool Shove(Loader l)
        {
            if (exiting > 0 || gone) return false;
            float cx = Mathf.Clamp(x, l.x - l.Hw, l.x + l.Hw), cy = Mathf.Clamp(y, l.def.y - l.H, l.def.y);
            var d = new Vector2(x - cx, y - cy);
            float m = d.magnitude;
            if (m >= R) return false;
            Vector2 n = m > 1e-3f ? d / m : new Vector2(x >= l.x ? 1 : -1, 0);
            x = cx + n.x * (R + 0.5f); y = cy + n.y * (R + 0.5f);
            if (n.y < -0.5f)   // on its head
            {
                if (l.def.mega && slamming)   // a Slam landing on a Mega Loader's head (it is solid: no ground contact, so it is caught here)
                {
                    slamming = false; squash = 1; power = 1.6f; events.Add(SimEvent.SlamLand);
                    SlamMega(l, y + R);
                }
                vx = (x >= l.x ? 1 : -1) * 260; vy = Mathf.Min(vy, -180);   // slide off
            }
            else if (Mathf.Abs(n.x) > 0.5f) { vx = n.x * Mathf.Max(160, Mathf.Abs(vx) * 0.4f); }
            else if (n.y > 0.5f && vy < 0) vy = 0;                                                  // bumped its underside
            return true;
        }
    }
}
