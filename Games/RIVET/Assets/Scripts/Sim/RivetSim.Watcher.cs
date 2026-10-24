using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    // The Watcher (spec v1.13 section 21): the act boss, hanging over its arena with six tentacles, one red hexagon each.
    // Tentacle Lash: a tentacle rears and crackles (0.7 s), then whips down across 220 px of floor centred where Rivet was and stays
    // pinned there, electrified, for 2 s (1.5 s once it's down to four): touching it costs a hexagon. A pinned tentacle
    // shows a glowing joint (the middle of the pinned stretch); a Slam onto the joint snaps it. A Slam elsewhere on it
    // does nothing (and doesn't hurt). Eye Blast: the iris closes for 1.2 s, then a ray strikes the floor at one side
    // of the arena and sweeps across at 450 px/s. Its damaging foot is the bottom 110 px (a jump clears it); a blast
    // shield (a crate) between the eye and Rivet blocks it. Phases by tentacles left: 6-5 one lash at a time, an Eye
    // Blast after every second lash; 4-3 lashes in pairs, the blast sweeps there and back, Sparkers drop from its mantle
    // vents (between attacks, and a Sparker locking on holds back the next attack, so threats come one at a time); 2-1 the arena's late fields flicker on and the tells get faster. The last tentacle snapped: it overloads
    // and crashes into the well, and the teleporter (the exit) powers up.
    public partial class RivetSim
    {
        public const int WATCHER_HP = 6;
        public const float WATCHER_EYE_Y = 0;                       // the eye's height (px, y down) above the arena floor at 460
        public const float LASH_REAR = 0.7f, LASH_REAR_FAST = 0.45f, LASH_PIN = 2f, LASH_PIN_LATER = 1.5f, LASH_RETRACT = 0.6f;
        public const float LASH_HALF = 110, LASH_THICK = 26, JOINT_REACH = 38;
        public const float BLAST_CHARGE = 1.2f, BLAST_CHARGE_FAST = 0.9f, BLAST_SPEED = 450, BLAST_FOOT = 110, BLAST_HW = 24;

        public enum WatcherState { Dormant, Fight, Dying, Dead }
        public enum TentacleState { Rest, Rear, Pinned, Retract, Broken }
        public enum BlastState { None, Charge, Sweep }

        public class Tentacle
        {
            public int index; public TentacleState state; public float t, rootX, aim, x0, x1;
            public float JointX => aim;
        }

        public class Watcher
        {
            public WatcherDef def; public WatcherState state; public int hp = WATCHER_HP; public float t, rest, dyingT;
            public readonly List<Tentacle> tentacles = new();
            public BlastState blast; public float blastT, blastX; public int blastDir, blastLegs, lashesSinceBlast;
            public float ventT;
            public int Phase => hp >= 5 ? 1 : hp >= 3 ? 2 : 3;
            public float EyeY => def.y - 400;   // the eye hangs at the top of the view; the mantle is up in the dark
            public bool Fighting => state == WatcherState.Fight;
        }

        public Watcher watcher;
        public bool lateFields;
        float lashGrace;                 // just bounced off a tentacle with a Slam: it can't shock him for a moment          // the arena's late fields (ZapperDef.late) are live: the Watcher's last phase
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
                foreach (var tn in w.tentacles) { tn.state = TentacleState.Rest; tn.t = 0; }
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

            lateFields = w.Phase == 3;
            bool fast = w.Phase == 3;
            bool busy = w.blast != BlastState.None;
            foreach (var tn in w.tentacles) if (tn.state is TentacleState.Rear or TentacleState.Pinned) busy = true;
            // one threat at a time to read: a vent Sparker locking on or diving holds back the next attack
            foreach (var s in sparkers) if (s.dock == -2 && s.state is SparkerState.Lock or SparkerState.Dive) busy = true;

            // the tentacles
            foreach (var tn in w.tentacles)
            {
                switch (tn.state)
                {
                    case TentacleState.Rear:
                        tn.t += dt;
                        if (tn.t >= (fast ? LASH_REAR_FAST : LASH_REAR))
                        {
                            tn.state = TentacleState.Pinned; tn.t = 0;
                            tn.x0 = Mathf.Max(d.x0, tn.aim - LASH_HALF); tn.x1 = Mathf.Min(d.x1, tn.aim + LASH_HALF);
                            events.Add(SimEvent.LashStrike);
                        }
                        break;
                    case TentacleState.Pinned:
                        tn.t += dt;
                        if (tn.t >= (w.Phase == 1 ? LASH_PIN : LASH_PIN_LATER)) { tn.state = TentacleState.Retract; tn.t = 0; }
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
                if (w.blastT >= (fast ? BLAST_CHARGE_FAST : BLAST_CHARGE)) { w.blast = BlastState.Sweep; events.Add(SimEvent.EyeBlastFire); }
            }
            else if (w.blast == BlastState.Sweep)
            {
                w.blastX += w.blastDir * BLAST_SPEED * dt;
                if (w.blastX > d.x1 || w.blastX < d.x0)
                {
                    w.blastLegs--;
                    if (w.blastLegs > 0) { w.blastDir = -w.blastDir; w.blastX = Mathf.Clamp(w.blastX, d.x0, d.x1); }
                    else { w.blast = BlastState.None; w.rest = fast ? 1.0f : 1.6f; }
                }
                if (live && w.blast == BlastState.Sweep && Mathf.Abs(x - w.blastX) < BLAST_HW + R && y + R > d.y - BLAST_FOOT && !Shielded(new Vector2(d.cx, w.EyeY), new Vector2(x, y)))
                    if (Hurt(TRAP_DAMAGE, w.blastX)) return true;
            }

            // Sparkers from the mantle vents (phase 2 on), at most two at a time
            if (w.Phase >= 2)
            {
                w.ventT -= dt;
                int alive = 0; foreach (var s in sparkers) if (s.dock == -2 && s.Alive) alive++;
                if (w.ventT <= 0 && alive < 2 && !busy)
                {
                    w.ventT = 5.5f;
                    int side = (int)(w.t * 7) % 2 == 0 ? -1 : 1;
                    var start = new Vector2(d.cx + side * 140, w.EyeY + 160);
                    sparkers.Add(new Sparker { def = new SparkerDef(start.x, d.y - 200, d.x0 + 60, d.x1 - 60), state = SparkerState.Emerge, x = start.x, y = start.y, dock = -2, dir = side });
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
                    if (w.lashesSinceBlast >= 2)
                    {
                        w.lashesSinceBlast = 0;
                        w.blast = BlastState.Charge; w.blastT = 0;
                        // it strikes the side Rivet is farther from and sweeps toward him
                        w.blastDir = x > d.cx ? 1 : -1; w.blastX = w.blastDir > 0 ? d.x0 : d.x1;
                        w.blastLegs = w.Phase >= 2 ? 2 : 1;
                        events.Add(SimEvent.EyeBlastCharge);
                    }
                    else
                    {
                        int n = w.Phase >= 2 ? 2 : 1;
                        for (int k = 0; k < n; k++)
                        {
                            float aim = k == 0 ? x : (x < d.cx ? x + 2 * LASH_HALF + 60 : x - 2 * LASH_HALF - 60);
                            aim = Mathf.Clamp(aim, d.x0 + 40, d.x1 - 40);
                            var tn = PickTentacle(aim);
                            if (tn == null) break;
                            tn.state = TentacleState.Rear; tn.t = 0; tn.aim = aim;
                        }
                        w.lashesSinceBlast++;
                        events.Add(SimEvent.LashRear);
                        w.rest = fast ? 0.9f : w.Phase == 2 ? 1.3f : 1.8f;
                    }
                }
            }
            return defeated;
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

        // A Slam landing in the arena: onto a pinned tentacle's joint, it snaps; anywhere else on it, he bounces off.
        void SlamWatcher(float feet)
        {
            if (watcher == null || !watcher.Fighting) return;
            foreach (var tn in watcher.tentacles)
                if (tn.state == TentacleState.Pinned && Mathf.Abs(feet - watcher.def.y) < 40 && Mathf.Abs(x - tn.JointX) >= JOINT_REACH && x > tn.x0 - R && x < tn.x1 + R)
                {
                    vy = -520; grounded = false; jumping = false; lashGrace = 0.3f; events.Add(SimEvent.Bonk);
                    return;
                }
            foreach (var tn in watcher.tentacles)
                if (tn.state == TentacleState.Pinned && Mathf.Abs(x - tn.JointX) < JOINT_REACH && Mathf.Abs(feet - watcher.def.y) < 40)
                {
                    tn.state = TentacleState.Broken; tn.t = 0;
                    watcher.hp--;
                    events.Add(SimEvent.TentacleSnap);
                    if (watcher.hp <= 0)
                    {
                        watcher.state = WatcherState.Dying; watcher.dyingT = 0; watcher.blast = BlastState.None; lateFields = false;
                        foreach (var s in sparkers) if (s.dock == -2 && s.Alive) { s.state = SparkerState.Gone; bursts.Add(new Vector2(s.x, s.y)); }
                        events.Add(SimEvent.WatcherDestroyed);
                    }
                    break;
                }
        }
    }
}
