using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    // The Watcher (spec v1.13 section 21, reworked from Matt's v0.8.0 playtest): the act boss, hanging over its arena
    // with six tentacles, one red hexagon each. Tentacle Lash: a tentacle rears and crackles, then whips down across
    // 200 px of floor centred where Rivet was and stays pinned there, electrified: touching it costs a hexagon. A Slam
    // onto any part of a pinned tentacle damages it: the first hit yanks it back sparking (half its hexagon goes), the
    // second breaks it. Eye Blast: the iris closes, then a ray strikes the floor at one side of the arena and sweeps
    // across. Its damaging foot is the bottom 110 px (a jump clears it). It never passes through a blast shield (a
    // crate): the ray stops on the shield in a shower of sparks, and Rivet behind it is safe. Phases by health:
    // above 4 one lash at a time, an Eye Blast after every second lash; above 2 lashes in pairs with a blast after
    // each pair, sweeping there and back, and Sparkers from hexagon doors in the wall (between attacks; one locking on holds
    // back the next attack); the rest, the arena's late fields flicker on and the tells get faster still. The last
    // tentacle broken: it overloads and crashes into the well, and the teleporter (the exit) powers up.
    public partial class RivetSim
    {
        public const int WATCHER_HP = 6;
        public const float WATCHER_EYE_Y = 0;                       // the eye's height (px, y down) above the arena floor at 460
        // faster since v0.8.1 (Matt: the player should feel the threat): tells, pins and rests by phase 1/2/3
        static readonly float[] LashRear = { 0.6f, 0.55f, 0.5f }, LashPin = { 1.7f, 1.4f, 1.2f }, Rest = { 1.0f, 0.75f, 0.55f }, BlastCharge = { 0.9f, 0.8f, 0.65f };
        public const float LASH_RETRACT = 0.4f, LASH_HALF = 100, LASH_THICK = 26, SHIELD_GAP = 10;   // a dodge from a standstill (118 px) takes about 0.49 s
        public const float BLAST_SPEED = 600, BLAST_FOOT = 110, BLAST_HW = 24;
        public static float RearTime(int phase) => LashRear[phase - 1];
        public static float ChargeTime(int phase) => BlastCharge[phase - 1];
        // the two hexagon doors in the well's back wall the Sparkers come out of, either side of the Watcher
        public static Vector2 VentDoor(WatcherDef d, int side) => new(d.cx + side * 330, d.y - 250);

        public enum WatcherState { Dormant, Fight, Dying, Dead }
        public enum TentacleState { Rest, Rear, Pinned, Retract, Broken }
        public enum BlastState { None, Charge, Sweep }

        public class Tentacle
        {
            public int index; public TentacleState state; public float t, rootX, aim, x0, x1;
            public bool damaged;     // hit once by a Slam: sparking; the next hit breaks it
        }

        public class Watcher
        {
            public WatcherDef def; public WatcherState state; public int hp = WATCHER_HP; public float t, rest, dyingT;
            public readonly List<Tentacle> tentacles = new();
            public BlastState blast; public float blastT, blastX; public int blastDir, blastLegs, lashesSinceBlast;
            public Vector2 blastEnd; public bool blastBlocked;   // where the ray ends: the floor, or a blast shield it hit
            public float ventT;
            // red hexagons left: a broken tentacle 0, a damaged one half, a whole one 1
            public float Health { get { float h = 0; foreach (var tn in tentacles) h += tn.state == TentacleState.Broken ? 0 : tn.damaged ? 0.5f : 1; return h; } }
            public int Phase => Health > 4 ? 1 : Health > 2 ? 2 : 3;
            public float EyeY => def.y - 400;   // the eye hangs at the top of the view; the mantle is up in the dark
            public bool Fighting => state == WatcherState.Fight;
        }

        public Watcher watcher;
        public bool lateFields;
        float lashGrace;                 // just bounced off a tentacle with a Slam: it can't shock him for a moment
        public bool WatcherDead => watcher != null && watcher.state == WatcherState.Dead;

        void InitWatcher(LevelDef def)
        {
            if (def.watcher == null) return;
            watcher = new Watcher { def = def.watcher };
            float[] roots = { -210, -130, -50, 50, 130, 210 };
            for (int i = 0; i < WATCHER_HP; i++) watcher.tentacles.Add(new Tentacle { index = i, rootX = def.watcher.cx + roots[i] });
            ResetWatcher(true);
        }

        void ResetWatcher(bool all)
        {
            if (watcher == null) return;
            var w = watcher;
            if (!all && w.state != WatcherState.Fight) return;
            if (all)
            {
                w.state = WatcherState.Dormant; w.hp = WATCHER_HP;
                foreach (var tn in w.tentacles) { tn.state = TentacleState.Rest; tn.t = 0; tn.damaged = false; }
            }
            else
            {
                // a fall mid-fight: the fight calms down but the tentacles stay broken
                foreach (var tn in w.tentacles) if (tn.state != TentacleState.Broken) { tn.state = TentacleState.Rest; tn.t = 0; }
                w.state = WatcherState.Dormant;
            }
            w.blast = BlastState.None; w.rest = 1.5f; w.lashesSinceBlast = 0; w.ventT = 3; lateFields = false;
        }

        // Returns true if Rivet was defeated this step.
        bool UpdateWatcher(float dt)
        {
            if (watcher == null) return false;
            var w = watcher; var d = w.def;
            bool live = exiting <= 0 && !gone;
            switch (w.state)
            {
                case WatcherState.Dormant:
                    if (live && x > d.doorX) { w.state = WatcherState.Fight; w.rest = 1.2f; events.Add(SimEvent.WatcherWakes); }
                    return false;
                case WatcherState.Dying:
                    w.dyingT += dt;
                    if (w.dyingT > 2.6f) { w.state = WatcherState.Dead; events.Add(SimEvent.WatcherCrash); events.Add(SimEvent.TeleporterOn); }
                    return false;
                case WatcherState.Dead:
                    return false;
            }

            int ph = w.Phase;
            lateFields = ph == 3;
            bool busy = w.blast != BlastState.None;
            foreach (var tn in w.tentacles) if (tn.state is TentacleState.Rear or TentacleState.Pinned) busy = true;
            watcherAttacking = busy;   // its wall Sparkers wait while it attacks: one threat at a time
            // one threat at a time to read: a wall-door Sparker coming out, locking on or diving holds back the next attack
            foreach (var s in sparkers) if (s.dock == -2 && s.state is SparkerState.Emerge or SparkerState.Lock or SparkerState.Dive) busy = true;

            // the tentacles
            foreach (var tn in w.tentacles)
            {
                switch (tn.state)
                {
                    case TentacleState.Rear:
                        tn.t += dt;
                        if (tn.t >= LashRear[ph - 1])
                        {
                            tn.state = TentacleState.Pinned; tn.t = 0;
                            tn.aim = ShieldStop(tn.rootX, tn.aim);
                            tn.x0 = Mathf.Max(d.x0, tn.aim - LASH_HALF); tn.x1 = Mathf.Min(d.x1, tn.aim + LASH_HALF);
                            // never over a shield: it lies on the floor beside one
                            foreach (var c in level.crates)
                            {
                                if (c.xMax <= tn.aim && c.xMax + SHIELD_GAP > tn.x0) tn.x0 = c.xMax + SHIELD_GAP;
                                else if (c.x >= tn.aim && c.x - SHIELD_GAP < tn.x1) tn.x1 = c.x - SHIELD_GAP;
                            }
                            events.Add(SimEvent.LashStrike);
                        }
                        break;
                    case TentacleState.Pinned:
                        tn.t += dt;
                        if (tn.t >= LashPin[ph - 1]) { tn.state = TentacleState.Retract; tn.t = 0; }
                        break;
                    case TentacleState.Retract:
                        tn.t += dt;
                        if (tn.t >= LASH_RETRACT) { tn.state = TentacleState.Rest; tn.t = 0; }
                        break;
                }
            }

            // a pinned tentacle is electrified along its length (a Slam onto it doesn't hurt)
            lashGrace = Mathf.Max(0, lashGrace - dt);
            if (live && !slamming && lashGrace <= 0)
                foreach (var tn in w.tentacles)
                    if (tn.state == TentacleState.Pinned && x > tn.x0 - R && x < tn.x1 + R && y + R > d.y - LASH_THICK)
                        if (Hurt(TRAP_DAMAGE, x < tn.aim ? x + 1 : x - 1)) return true;   // knocked off toward the nearer end

            // the Eye Blast
            if (w.blast == BlastState.Charge)
            {
                w.blastT += dt;
                if (w.blastT >= BlastCharge[ph - 1]) { w.blast = BlastState.Sweep; events.Add(SimEvent.EyeBlastFire); }
            }
            else if (w.blast == BlastState.Sweep)
            {
                w.blastX += w.blastDir * BLAST_SPEED * dt;
                if (w.blastX > d.x1 || w.blastX < d.x0)
                {
                    w.blastLegs--;
                    if (w.blastLegs > 0) { w.blastDir = -w.blastDir; w.blastX = Mathf.Clamp(w.blastX, d.x0, d.x1); }
                    else { w.blast = BlastState.None; w.rest = Rest[ph - 1]; }
                }
                // the ray stops on the first blast shield in its way
                var eye = new Vector2(d.cx, w.EyeY);
                w.blastEnd = new Vector2(w.blastX, d.y); w.blastBlocked = false;
                foreach (var c in level.crates)
                    if (RayIntoRect(eye, w.blastEnd, c, out var hit)) { w.blastEnd = hit; w.blastBlocked = true; }
                if (live && w.blast == BlastState.Sweep && !w.blastBlocked && Mathf.Abs(x - w.blastX) < BLAST_HW + R && y + R > d.y - BLAST_FOOT && !Shielded(eye, new Vector2(x, y)))
                    if (Hurt(TRAP_DAMAGE, w.blastX)) return true;
            }

            // Sparkers from the wall doors (phase 2 on), at most two at a time
            if (w.Phase >= 2)
            {
                w.ventT -= dt;
                int alive = 0; foreach (var s in sparkers) if (s.dock == -2 && s.Alive) alive++;
                if (w.ventT <= 0 && alive < 2 && !busy)
                {
                    w.ventT = 5.5f;
                    int side = (int)(w.t * 7) % 2 == 0 ? -1 : 1;
                    var start = VentDoor(d, side);   // a hexagon door in the well's back wall (Matt)
                    sparkers.Add(new Sparker { def = new SparkerDef(start.x, start.y, d.x0 + 60, d.x1 - 60), state = SparkerState.Emerge, x = start.x, y = start.y, door = start, dock = -2, dir = side });
                    events.Add(SimEvent.SparkerLaunch);
                }
            }
            w.t += dt;

            // the next attack (only while he's in the arena: backing into the corridor buys a breather)
            if (!busy && x > d.x0 - R && x < d.x1 + R)
            {
                w.rest -= dt;
                if (w.rest <= 0)
                {
                    if (w.lashesSinceBlast >= (ph == 1 ? 2 : 1))
                    {
                        w.lashesSinceBlast = 0;
                        w.blast = BlastState.Charge; w.blastT = 0;
                        // it strikes the side Rivet is farther from and sweeps toward him
                        w.blastDir = x > d.cx ? 1 : -1; w.blastX = w.blastDir > 0 ? d.x0 : d.x1;
                        w.blastLegs = ph >= 2 ? 2 : 1;
                        events.Add(SimEvent.EyeBlastCharge);
                    }
                    else
                    {
                        int n = ph >= 2 ? 2 : 1;
                        float first = x;
                        for (int k = 0; k < n; k++)
                        {
                            float aim = k == 0 ? x : (first < d.cx ? first + 2 * LASH_HALF + 60 : first - 2 * LASH_HALF - 60);
                            aim = Mathf.Clamp(aim, d.x0 + 40, d.x1 - 40);
                            var tn = PickTentacle(aim);
                            if (tn == null) break;
                            tn.state = TentacleState.Rear; tn.t = 0; tn.aim = ShieldStop(tn.rootX, aim);
                            if (k == 0) first = tn.aim;
                        }
                        w.lashesSinceBlast++;
                        events.Add(SimEvent.LashRear);
                        w.rest = Rest[ph - 1];
                    }
                }
            }
            return defeated;
        }

        // A blast shield between a tentacle's root and its aim stops it (Matt): it comes down against the shield's near
        // face instead, and Rivet behind the shield is safe. Returns the aim it actually strikes.
        float ShieldStop(float rootX, float aim)
        {
            Rect? stop = null;
            foreach (var c in level.crates)
            {
                bool between = rootX < aim ? c.xMax > rootX && c.x < aim + LASH_HALF : c.x < rootX && c.xMax > aim - LASH_HALF;
                if (between && (stop == null || Mathf.Abs(c.center.x - rootX) < Mathf.Abs(stop.Value.center.x - rootX))) stop = c;
            }
            if (stop is Rect s) return rootX < aim ? Mathf.Min(aim, s.x - SHIELD_GAP - LASH_HALF) : Mathf.Max(aim, s.xMax + SHIELD_GAP + LASH_HALF);
            return aim;
        }

        // The resting, unbroken tentacle whose root is nearest the aim.
        Tentacle PickTentacle(float aim)
        {
            Tentacle best = null;
            foreach (var tn in watcher.tentacles)
                if (tn.state == TentacleState.Rest && (best == null || Mathf.Abs(tn.rootX - aim) < Mathf.Abs(best.rootX - aim))) best = tn;
            return best;
        }

        // A blast shield (any crate) on the line from the eye to Rivet.
        bool Shielded(Vector2 eye, Vector2 me)
        {
            foreach (var c in level.crates)
                if (SegHitsRect(eye, me, c)) return true;
            return false;
        }

        // Where the segment a -> b first enters the rectangle (if it does).
        static bool RayIntoRect(Vector2 a, Vector2 b, Rect r, out Vector2 hit)
        {
            hit = b;
            float t0 = 0, t1 = 1, dx = b.x - a.x, dy = b.y - a.y;
            float[] p = { -dx, dx, -dy, dy }, q = { a.x - r.xMin, r.xMax - a.x, a.y - r.yMin, r.yMax - a.y };
            for (int i = 0; i < 4; i++)
            {
                if (p[i] == 0) { if (q[i] < 0) return false; continue; }
                float t = q[i] / p[i];
                if (p[i] < 0) { if (t > t1) return false; if (t > t0) t0 = t; }
                else { if (t < t0) return false; if (t < t1) t1 = t; }
            }
            hit = a + (b - a) * t0;
            return true;
        }

        static bool SegHitsRect(Vector2 a, Vector2 b, Rect r)
        {
            // Liang-Barsky clip of the segment against the rectangle
            float t0 = 0, t1 = 1, dx = b.x - a.x, dy = b.y - a.y;
            float[] p = { -dx, dx, -dy, dy }, q = { a.x - r.xMin, r.xMax - a.x, a.y - r.yMin, r.yMax - a.y };
            for (int i = 0; i < 4; i++)
            {
                if (p[i] == 0) { if (q[i] < 0) return false; continue; }
                float t = q[i] / p[i];
                if (p[i] < 0) { if (t > t1) return false; if (t > t0) t0 = t; }
                else { if (t < t0) return false; if (t < t1) t1 = t; }
            }
            return true;
        }

        // A Slam landing on any part of a pinned tentacle: the first hit damages it (it's yanked back, sparking), the
        // second breaks it. Either way Rivet bounces off it, clear of its shock for a moment.
        void SlamWatcher(float feet)
        {
            if (watcher == null || !watcher.Fighting) return;
            foreach (var tn in watcher.tentacles)
            {
                if (tn.state != TentacleState.Pinned || Mathf.Abs(feet - watcher.def.y) > 40 || x < tn.x0 - R || x > tn.x1 + R) continue;
                vy = -480; grounded = false; jumping = false; lashGrace = 0.35f;
                if (!tn.damaged)
                {
                    tn.damaged = true; tn.state = TentacleState.Retract; tn.t = 0;
                    events.Add(SimEvent.TentacleHit);
                }
                else
                {
                    tn.state = TentacleState.Broken; tn.t = 0;
                    watcher.hp--;
                    events.Add(SimEvent.TentacleSnap);
                    if (watcher.hp <= 0)
                    {
                        watcher.state = WatcherState.Dying; watcher.dyingT = 0; watcher.blast = BlastState.None; lateFields = false;
                        foreach (var sp in sparkers) if (sp.dock == -2 && sp.Alive) { sp.state = SparkerState.Gone; bursts.Add(new Vector2(sp.x, sp.y)); }
                        events.Add(SimEvent.WatcherDestroyed);
                    }
                }
                return;
            }
        }
    }
}
