using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    // Deep Storage's sentries (spec v1.13 section 21): the Watcher's Rollers and Sparkers, its faulty energy fields and the
    // hatches only a Slam breaks. Minor enemies: no health bar, one hit destroys them. Starting values, in game px.
    //
    // Roller: a wheeled turret 55 px tall and 75 px long. It patrols its strip at 60 px/s, senses Rivet within 420 px
    // ahead or 180 behind (120 up or down), turns to him (0.4 s) and pursues at 150 px/s, keeping 160-420 px away. It
    // charges 0.6 s, then fires a short bolt of energy (40 px) straight ahead at 520 px/s, 30 px above the floor, out to
    // 480 px: Rivet jumps it or ducks behind cover. Walls, barriers, crates and live fields stop it. 1 hexagon. 1.4 s
    // cooldown (Matt, v0.8.0 playtest: a dodgeable burst, not the long beam). A live field between it and Rivet blocks
    // its shot, so it drives forward to get past (into the field, if it's live: that's the lure). Landing on its dome
    // only bounces Rivet off; its body shoves him aside. A Slam onto it or its shockwave, a Sparker's burst or a live
    // field destroys it.
    //
    // Sparker: a 30 px drone patrolling 180-220 px above the floor at 70 px/s. It senses Rivet within 360 px across and
    // anywhere below, locks on for 1 s (a ring on the floor under him), then dives in a straight line at 600 px/s to that
    // spot. It bursts on touching the floor, a wall, Rivet or a Roller: anything within 75 px is hit (Rivet loses a
    // hexagon, a Roller is destroyed). A live field bursts it; a Slam shockwave pops a low one harmlessly.
    public partial class RivetSim
    {
        public const float ROLLER_HW = 37, ROLLER_H = 55, ROLLER_PATROL = 60, ROLLER_CHASE = 150, ROLLER_TURN = 0.4f;
        public const float ROLLER_SEE_AHEAD = 420, ROLLER_SEE_BEHIND = 180, ROLLER_SEE_DY = 120, ROLLER_NEAR = 160, ROLLER_FAR = 420;
        public const float ROLLER_CHARGE = 0.6f, ROLLER_FIRE = 0.15f, ROLLER_COOL = 1.4f, ROLLER_RANGE = 480, ROLLER_BEAM_Y = 30;
        public const float BOLT_SPEED = 520, BOLT_HALF = 20, ROLLER_BOLT_R = 7, ROLLER_PUSH = 230;
        public const float SPARKER_R = 15, SPARKER_PATROL = 70, SPARKER_SEE = 360, SPARKER_LOCK = 1.0f, SPARKER_DIVE = 600, SPARKER_BURST = 75;
        // Sparkers from the wall (Matt): a hexagon door on the back wall slides up (SPARKER_DOOR s), the Sparker comes
        // out of it (until SPARKER_EMERGE s) and, if Rivet is below, dives at once after a short lock (SPARKER_SNAP s).
        public const float SPARKER_DOOR = 0.15f, SPARKER_EMERGE = 0.45f, SPARKER_SNAP = 0.4f, DOOR_INSET = 160;

        public enum RollerState { Patrol, Turn, Pursue, Charge, Fire, Cool, Destroyed }
        public class Roller
        {
            public RollerDef def; public RollerState state; public float x, t, cool, seenT; public int dir;
            public float y => def.y;
            public float BeamY => def.y - ROLLER_BEAM_Y;
            public float Muzzle => x + dir * (ROLLER_HW + 6);
            public bool Alert => state is RollerState.Turn or RollerState.Pursue or RollerState.Charge or RollerState.Fire or RollerState.Cool;
        }

        public enum SparkerState { Emerge, Hover, Lock, Dive, Gone }
        public class Sparker
        {
            public SparkerDef def; public SparkerState state; public float x, y, t, phase; public int dir = 1, dock = -1;
            public Vector2 target, from, door;
            public float lockTime = SPARKER_LOCK;
            public bool fromLevel => dock == -1;   // -1: placed in the level; 0+: from a dock; -2: from the Watcher's wall doors
            public bool Alive => state != SparkerState.Gone;
        }

        public class Hatch { public Rect r; public bool broken; public readonly List<Seg> segs = new(); }
        public class RollerBolt { public float x, y, travelled; public int dir; }

        public readonly List<RollerBolt> rollerBolts = new();
        public readonly List<Vector2> boltHits = new();     // where bolts ended this step: walls, barriers, fields (for the visuals)

        public readonly List<Roller> rollers = new();
        public readonly List<Sparker> sparkers = new();
        public readonly List<Hatch> hatches = new();
        public readonly List<Vector2> bursts = new();      // Sparker bursts this step (for the visuals)
        readonly List<float> dockT = new();
        bool watcherAttacking;   // set by the Watcher each step (last step's value is read here)
        public bool SentrySeesRivet { get; private set; }

        void InitSentries(LevelDef def)
        {
            foreach (var r in def.rollers) rollers.Add(new Roller { def = r });
            foreach (var s in def.sparkers) sparkers.Add(new Sparker { def = s });
            foreach (var d in def.docks) dockT.Add(d.interval * 0.5f);
            foreach (var h in def.hatches)
            {
                var hatch = new Hatch { r = h };
                var pts = new[] { new Vector2(h.x, h.y + h.height), new Vector2(h.x, h.y), new Vector2(h.x + h.width, h.y), new Vector2(h.x + h.width, h.y + h.height) };
                for (int k = 0; k < 4; k++)
                {
                    var a = pts[k]; var b = pts[(k + 1) % 4];
                    hatch.segs.Add(new Seg { ax = a.x, ay = a.y, bx = b.x, by = b.y, minx = Mathf.Min(a.x, b.x) - R, maxx = Mathf.Max(a.x, b.x) + R, miny = Mathf.Min(a.y, b.y) - R, maxy = Mathf.Max(a.y, b.y) + R });
                }
                hatches.Add(hatch);
            }
            ResetSentries(true);
        }

        // After a fall or a respawn, live sentries go back to their posts and dock Sparkers are recalled; destroyed ones
        // stay destroyed unless everything is being put back (a new start, or resuming after game over).
        void ResetSentries(bool all)
        {
            foreach (var r in rollers)
            {
                if (r.state == RollerState.Destroyed && !all) continue;
                r.state = RollerState.Patrol; r.x = r.def.x; r.dir = r.def.dir; r.t = 0; r.cool = 0; r.seenT = 0;
            }
            sparkers.RemoveAll(s => !s.fromLevel);
            rollerBolts.Clear();
            foreach (var s in sparkers)
            {
                if (s.state == SparkerState.Gone && !all) continue;
                s.state = SparkerState.Hover; s.x = s.def.x; s.y = s.def.y; s.t = 0;
            }
            for (int i = 0; i < dockT.Count; i++) dockT[i] = level.docks[i].interval * 0.5f;
            if (all) foreach (var h in hatches) h.broken = false;
        }

        // Fields that are live this step (a faulty field's dropouts and blips included).
        public bool ZapperOn(ZapperDef z)
        {
            if (z.late && !lateFields) return false;
            if (z.period <= 0) return true;
            float c = hazardClock / z.period + z.phase;
            int n = Mathf.FloorToInt(c); float f = c - n;
            bool on = f < z.onFrac;
            if (z.fault != 0)
            {
                uint h = Hash((uint)z.fault, (uint)(n + 100000));
                float u = (h & 0xffff) / 65535f;
                switch ((h >> 16) % 3)
                {
                    case 0: { float at = z.onFrac * (0.2f + 0.5f * u); if (f > at && f < at + 0.35f / z.period) on = false; break; }   // drops out
                    case 1: { float at = z.onFrac + (1 - z.onFrac) * (0.15f + 0.55f * u); if (f > at && f < at + 0.3f / z.period) on = true; break; } // flicks on
                }
            }
            return on;
        }

        static uint Hash(uint a, uint b)
        {
            uint h = a * 0x9E3779B1u ^ (b + 0x7F4A7C15u) * 0x85EBCA77u;
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
            return h;
        }

        // a live field crossing the line at height py between x0 and x1
        bool FieldBetween(float x0, float x1, float py)
        {
            float lo = Mathf.Min(x0, x1), hi = Mathf.Max(x0, x1);
            foreach (var z in level.zappers)
                if (z.x > lo && z.x < hi && py > z.yTop && py < z.yBottom && ZapperOn(z)) return true;
            return false;
        }

        bool FieldAt(float px, float py, float pad)
        {
            foreach (var z in level.zappers)
                if (ZapperOn(z) && Mathf.Abs(px - z.x) < pad && py > z.yTop && py < z.yBottom) return true;
            return false;
        }

        // The first wall, barrier or crate along a horizontal line at height y from x0 toward dir, within range.
        float RayX(float x0, float y, int dir, float range)
        {
            float best = range;
            foreach (var s in segs) best = Mathf.Min(best, SegCross(s, x0, y, dir));
            foreach (var h in hatches) if (!h.broken) foreach (var s in h.segs) best = Mathf.Min(best, SegCross(s, x0, y, dir));
            return x0 + dir * best;
        }

        static float SegCross(Seg s, float x0, float y, int dir)
        {
            if ((s.ay - y) * (s.by - y) > 0 || s.ay == s.by) return float.MaxValue;
            float cx = s.ax + (s.bx - s.ax) * (y - s.ay) / (s.by - s.ay);
            float d = (cx - x0) * dir;
            return d >= 0 ? d : float.MaxValue;
        }

        // The floor straight below (x, y), counting gantries, lifts and unbroken hatches (FloorBelow is terrain only).
        public float FloorUnder(float x, float y)
        {
            float best = DEATH_Y + 200;
            foreach (var s in segs)
            {
                if ((s.ax - x) * (s.bx - x) > 0 || s.ax == s.bx) continue;
                float sy = s.ay + (s.by - s.ay) * (x - s.ax) / (s.bx - s.ax);
                if (sy >= y - 1 && sy < best) best = sy;
            }
            foreach (var h in hatches) if (!h.broken && x > h.r.x && x < h.r.xMax && h.r.y >= y - 1) best = Mathf.Min(best, h.r.y);
            foreach (var c in catwalks) if (c.state is CatwalkState.Ok or CatwalkState.Shaking && x > c.x && x < c.x + c.w && c.y >= y - 1) best = Mathf.Min(best, c.y);
            foreach (var e in lifts) if (x > e.x && x < e.x + e.w && e.y >= y - 1) best = Mathf.Min(best, e.y);
            return best;
        }

        // Returns true if Rivet was defeated this step.
        bool UpdateSentries(float dt)
        {
            bursts.Clear();
            SentrySeesRivet = false;
            bool hit = false;
            var me = new Vector2(x, y);
            bool live = exiting <= 0 && !gone;

            foreach (var r in rollers)
            {
                if (r.state == RollerState.Destroyed) continue;
                float dx = x - r.x, dy = y - (r.y - ROLLER_H / 2);
                bool sees = live && Mathf.Abs(dy) < ROLLER_SEE_DY && (dx * r.dir >= 0 ? Mathf.Abs(dx) < ROLLER_SEE_AHEAD : Mathf.Abs(dx) < ROLLER_SEE_BEHIND);
                if (sees) r.seenT = 2.5f; else r.seenT = Mathf.Max(0, r.seenT - dt);
                int toward = dx >= 0 ? 1 : -1;
                r.cool = Mathf.Max(0, r.cool - dt);
                switch (r.state)
                {
                    case RollerState.Patrol:
                        if (r.x < r.def.x0 - 1 || r.x > r.def.x1 + 1) r.dir = r.x < r.def.x0 ? 1 : -1;   // back to its strip after a chase
                        r.x += r.dir * ROLLER_PATROL * dt;
                        if (r.x > r.def.x1 && r.dir > 0) { r.x = r.def.x1; r.dir = -1; } else if (r.x < r.def.x0 && r.dir < 0) { r.x = r.def.x0; r.dir = 1; }
                        if (sees) { r.state = RollerState.Turn; r.t = 0; events.Add(SimEvent.SentrySense); }
                        break;
                    case RollerState.Turn:
                        r.t += dt;
                        if (r.t >= ROLLER_TURN) { r.dir = toward; r.state = RollerState.Pursue; r.t = 0; }
                        break;
                    case RollerState.Pursue:
                    {
                        if (r.seenT <= 0) { r.state = RollerState.Patrol; break; }
                        if (toward != r.dir) { r.state = RollerState.Turn; r.t = 0; break; }
                        float dist = Mathf.Abs(dx), move = dist > ROLLER_FAR ? 1 : dist < ROLLER_NEAR ? -1 : 0;
                        // a live field in the way blocks its shot: it pushes forward to get past (and shorts out in it)
                        bool blocked = FieldBetween(r.x, x, r.BeamY);
                        r.x = Mathf.Clamp(r.x + (blocked ? r.dir * ROLLER_PUSH : move * r.dir * ROLLER_CHASE) * dt, r.def.chaseX0, r.def.chaseX1);
                        if (!blocked && sees && r.cool <= 0 && dist < ROLLER_RANGE && Mathf.Abs(y - r.BeamY) < 90) { r.state = RollerState.Charge; r.t = 0; events.Add(SimEvent.RollerCharge); }
                        break;
                    }
                    case RollerState.Charge:
                        r.t += dt;
                        if (r.t >= ROLLER_CHARGE)
                        {
                            r.state = RollerState.Fire; r.t = 0; events.Add(SimEvent.RollerFire);
                            rollerBolts.Add(new RollerBolt { x = r.Muzzle + r.dir * BOLT_HALF, y = r.BeamY, dir = r.dir });
                        }
                        break;
                    case RollerState.Fire:   // the recoil
                        r.t += dt;
                        if (r.t >= ROLLER_FIRE) { r.state = RollerState.Cool; r.t = 0; r.cool = ROLLER_COOL; }
                        break;
                    case RollerState.Cool:
                        if (r.cool <= 0) r.state = r.seenT > 0 ? RollerState.Pursue : RollerState.Patrol;
                        break;
                }
                if (r.Alert) SentrySeesRivet = true;
                // a live field shorts it out
                if (FieldAt(r.x, r.y - ROLLER_H / 2, ROLLER_HW)) { DestroyRoller(r); continue; }
                // touching it: slammed from above it's wrecked; otherwise the dome bounces him and the body shoves him
                if (live && Mathf.Abs(dx) < ROLLER_HW + R && y + R > r.y - ROLLER_H && y - R < r.y)
                {
                    bool above = prevY + R <= r.y - ROLLER_H + 10 && vy >= 0;
                    if (above && slamming) DestroyRoller(r);
                    else if (above) { y = r.y - ROLLER_H - R; vy = -420; grounded = false; jumping = false; events.Add(SimEvent.Bonk); }
                    else { x = r.x + (dx >= 0 ? 1 : -1) * (ROLLER_HW + R + 0.5f); if (vx * (dx >= 0 ? 1 : -1) < 0) vx = (dx >= 0 ? 1 : -1) * 160; }
                }
            }
            if (hit && defeated) return true;

            // the bolts fly until they hit Rivet, a wall, a barrier or a live field, or run out of range
            boltHits.Clear();
            for (int i = rollerBolts.Count - 1; i >= 0; i--)
            {
                var b = rollerBolts[i];
                float step = BOLT_SPEED * dt;
                float wall = RayX(b.x, b.y, b.dir, BOLT_HALF + step);
                bool stopped = Mathf.Abs(wall - b.x) < BOLT_HALF + step - 0.01f;
                b.x += b.dir * step; b.travelled += step;
                if (live && Mathf.Abs(y - b.y) < R + ROLLER_BOLT_R && Mathf.Abs(x - b.x) < R + BOLT_HALF)
                {
                    rollerBolts.RemoveAt(i); boltHits.Add(new Vector2(b.x, b.y));
                    if (Hurt(TRAP_DAMAGE, b.x - b.dir * 30)) return true;
                    continue;
                }
                if (stopped || FieldAt(b.x, b.y, BOLT_HALF) || b.travelled > ROLLER_RANGE)
                {
                    rollerBolts.RemoveAt(i);
                    if (b.travelled <= ROLLER_RANGE) boltHits.Add(new Vector2(stopped ? wall : b.x, b.y));
                }
            }

            // docks release Sparkers while Rivet is near
            for (int i = 0; i < level.docks.Count; i++)
            {
                var d = level.docks[i];
                if (!live || Vector2.Distance(me, new Vector2(d.x, d.y)) > d.reach) continue;
                int mine = 0; foreach (var s in sparkers) if (s.dock == i && s.Alive) mine++;
                dockT[i] -= dt;
                if (dockT[i] <= 0 && mine < d.max)
                {
                    dockT[i] = d.interval;
                    var door = DockDoor(d);
                    sparkers.Add(new Sparker { def = new SparkerDef(door.x, door.y, d.x0, d.x1), state = SparkerState.Emerge, x = door.x, y = door.y, door = door, dock = i, dir = d.dir, phase = i * 0.37f });
                    events.Add(SimEvent.SparkerLaunch);
                }
            }

            foreach (var s in sparkers)
            {
                if (s.state == SparkerState.Gone) continue;
                switch (s.state)
                {
                    case SparkerState.Emerge:
                        // the door slides up, it comes out of the wall, and goes straight for him if he's below
                        s.t += dt;
                        if (s.t >= SPARKER_EMERGE)
                        {
                            s.t = 0;
                            if (live && Mathf.Abs(x - s.x) < SPARKER_SEE && y > s.y + 20) { s.state = SparkerState.Lock; s.lockTime = SPARKER_SNAP; events.Add(SimEvent.SparkerLock); }
                            else s.state = SparkerState.Hover;
                        }
                        continue;   // inside the wall until then: nothing touches it
                    case SparkerState.Hover:
                    {
                        s.t += dt;
                        s.x += s.dir * SPARKER_PATROL * dt;
                        if (s.x > s.def.x1) { s.x = s.def.x1; s.dir = -1; } else if (s.x < s.def.x0) { s.x = s.def.x0; s.dir = 1; }
                        s.y = s.def.y + 6 * Mathf.Sin((s.t + s.phase * 3) * 3.1f);
                        if (live && Mathf.Abs(x - s.x) < SPARKER_SEE && y > s.y + 20 && !(s.dock == -2 && watcherAttacking)) { s.state = SparkerState.Lock; s.t = 0; events.Add(SimEvent.SparkerLock); }
                        break;
                    }
                    case SparkerState.Lock:
                        s.t += dt;
                        s.target = new Vector2(x, FloorUnder(x, y));    // the ring follows him until the dive starts
                        SentrySeesRivet = true;
                        if (s.t >= s.lockTime) { s.state = SparkerState.Dive; s.t = 0; s.from = new Vector2(s.x, s.y); events.Add(SimEvent.SparkerDive); }
                        break;
                    case SparkerState.Dive:
                    {
                        SentrySeesRivet = true;
                        var p = new Vector2(s.x, s.y); var to = s.target - p;
                        float step = SPARKER_DIVE * dt;
                        if (to.magnitude <= step) { s.x = s.target.x; s.y = s.target.y - 4; Burst(s); break; }
                        p += to.normalized * step; s.x = p.x; s.y = p.y;
                        if (SparkerTouches(s)) Burst(s);
                        break;
                    }
                }
                if (s.state == SparkerState.Gone) continue;
                if (FieldAt(s.x, s.y, SPARKER_R + 4)) { Burst(s); continue; }
                if (live && Vector2.Distance(new Vector2(s.x, s.y), me) < R + SPARKER_R) Burst(s);   // jumping into one sets it off
            }
            sparkers.RemoveAll(s => s.state == SparkerState.Gone && !s.fromLevel);
            return defeated;
        }

        // A dock's hexagon door on the back wall, in from the side wall it used to sit on
        public static Vector2 DockDoor(DockDef d) => new(d.x + d.dir * DOOR_INSET, d.y);

        bool SparkerTouches(Sparker s)
        {
            float px = x, py = y; x = s.x; y = s.y;   // CircleSeg tests against (x, y) with radius R
            bool touch = false;
            foreach (var g in segs)
                if (s.x > g.minx && s.x < g.maxx && s.y > g.miny && s.y < g.maxy && CircleSeg(g.ax, g.ay, g.bx, g.by, out _, out _, out _)) { touch = true; break; }
            x = px; y = py;
            if (touch) return true;
            foreach (var r in rollers)
                if (r.state != RollerState.Destroyed && Mathf.Abs(s.x - r.x) < ROLLER_HW + SPARKER_R && s.y > r.y - ROLLER_H - SPARKER_R && s.y < r.y) return true;
            return false;
        }

        // The EMP: Rivet within 75 px loses a hexagon; a Roller within it is destroyed.
        void Burst(Sparker s)
        {
            s.state = SparkerState.Gone;
            var at = new Vector2(s.x, s.y);
            bursts.Add(at);
            events.Add(SimEvent.SparkerBurst);
            if (exiting <= 0 && Vector2.Distance(at, new Vector2(x, y)) < SPARKER_BURST + R * 0.5f) Hurt(TRAP_DAMAGE, s.x);
            foreach (var r in rollers)
                if (r.state != RollerState.Destroyed && Vector2.Distance(at, new Vector2(r.x, r.y - ROLLER_H / 2)) < SPARKER_BURST + ROLLER_HW * 0.5f) DestroyRoller(r);
        }

        public readonly List<Vector2> sentryWrecks = new();   // where sentries were destroyed this step (for the visuals)

        void DestroyRoller(Roller r)
        {
            if (r.state == RollerState.Destroyed) return;
            r.state = RollerState.Destroyed;
            sentryWrecks.Add(new Vector2(r.x, r.y - ROLLER_H / 2));
            events.Add(SimEvent.SentryDestroyed);
        }

        // A Slam landing: the shockwave wrecks Rollers and pops low Sparkers; a Slam onto a hatch breaks it.
        void SlamSentries(float feet)
        {
            foreach (var r in rollers)
                if (r.state != RollerState.Destroyed && Mathf.Max(0, Mathf.Abs(r.x - x) - ROLLER_HW) < SLAM_REACH && Mathf.Abs(r.y - feet) < SLAM_DY) DestroyRoller(r);
            foreach (var s in sparkers)
                if (s.Alive && Mathf.Abs(s.x - x) < SLAM_REACH && s.y < feet && feet - s.y < 120)
                { s.state = SparkerState.Gone; sentryWrecks.Add(new Vector2(s.x, s.y)); events.Add(SimEvent.SentryDestroyed); }
            foreach (var h in hatches)
                if (!h.broken && x > h.r.x - 4 && x < h.r.xMax + 4 && Mathf.Abs(feet - h.r.y) < 8)
                {
                    h.broken = true; events.Add(SimEvent.HatchBreak);
                    grounded = false; slamming = true; vy = SLAM_VY;   // straight on through
                }
        }

        void CollideHatches()
        {
            foreach (var h in hatches)
            {
                if (h.broken) continue;
                foreach (var s in h.segs)
                {
                    if (x < s.minx || x > s.maxx || y < s.miny || y > s.maxy) continue;
                    if (CircleSeg(s.ax, s.ay, s.bx, s.by, out float cnx, out float cny, out float pen)) ApplyContact(cnx, cny, pen, null);
                }
            }
        }
    }
}
