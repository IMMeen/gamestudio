using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    // Corrupted Robots, the Scampers (Act Two). Small humanoid robots that run in packs and overwhelm by piling on.
    // Each keeps to its pack's strip of street. When it senses Rivet (an energy source, like the Loader does) it runs
    // at him and, once close, leaps. Any touch grabs on and rides on top of Rivet. Matt's rules (2026-10-16): with one
    // on him Rivet can't jump but still rolls; with two he can't jump and rolls at half speed; with three or more he's
    // stuck where he is. Jumping doesn't shake them: he frees himself with his Static Burst, which flings the whole pile
    // off, flailing, and disables any in reach. Landing on one from above knocks it flat and bounces Rivet up; Shield
    // stops them grabbing. For SCAMPER_GRACE after a respawn they don't notice him.
    // Small enough for a single jump to clear (Matt's sizing rule for the smaller robots).
    // Matt (2026-10-18): in a level with scampersDrop they aren't on the street to begin with. Each lurks out of sight
    // above its spot until Rivet comes near, then drops in from above the top of the view like the tremor debris (a
    // pack rains down one after another), lands and comes for him. One that drops onto Rivet grabs straight on.
    // Matt (2026-10-20): a Scamper that spots Rivet alerts the others by flashing its eyes. Every Scamper wandering
    // within SCAMPER_ALERT_RANGE of it (on about the same level of street) flashes back and comes for him too, even if
    // it can't sense him itself yet; it keeps coming for SCAMPER_CALLED seconds before it needs to sense him. A called
    // Scamper doesn't pass the call on.
    public partial class RivetSim
    {
        public const float SCAMPER_H = 50, SCAMPER_HW = 13;                       // body box from its feet up
        public const float SCAMPER_WALK = 45, SCAMPER_RUN = 150;                   // px/s; Scamper_Run is authored at 150
        public const float SCAMPER_SENSE = 380, SCAMPER_SENSE_DY = 150, SCAMPER_LOSE = 560;
        public const float SCAMPER_LEAP_RANGE = 135, SCAMPER_LEAP_VX = 290, SCAMPER_LEAP_VY = 470, SCAMPER_LEAP_COOL = 0.9f;
        public const int SCAMPER_STUCK = 3;                                        // this many on the pile and Rivet can't move
        public const float SCAMPER_GRACE = 1.5f;                                   // after a respawn: unnoticed, no debris aimed at him
        public const float SCAMPER_DOWN = 2.2f, SCAMPER_STOMP_DOWN = 2.8f, SCAMPER_STOMP_BOUNCE = 520;
        const float SCAMPER_PACE = 2.2f, SCAMPER_PAUSE = 1.1f, SCAMPER_SENSE_T = 0.35f;
        public const float SCAMPER_DROP_RANGE = 520;   // px from its pack's strip: about when the strip comes into view
        public const float SCAMPER_DROP_STAGGER = 0.28f, SCAMPER_DROP_ABOVE = 70;   // s between a pack's drops; px above the view
        public const float SCAMPER_ALERT_RANGE = 320, SCAMPER_FLASH = 0.6f, SCAMPER_CALLED = 2.5f;   // px; s of eye flash; s it chases on the call

        // Lookout (Matt, approved 2026-11-09): tall, stands its ground on a heap or wreck. When Rivet is in sight its eye lens
        // lights a laser sight that tracks him (no damage); after LOCK it sounds the alarm, and every Scamper within range
        // comes for him. It never grabs; a stomp downs it, a Burst or Slam destroys it, like any Scamper. Climber: a Scamper
        // with grapples that can reach ledges and wrecks well above its street (a higher leap) and senses him from further.
        public const float LOOKOUT_H = 78, LOOKOUT_SIGHT = 640, LOOKOUT_SIGHT_DY = 300, LOOKOUT_LOCK = 0.9f, LOOKOUT_ALARM = 1.4f, LOOKOUT_COOL = 4f;
        public const float LOOKOUT_CALL_RANGE = 1300, LOOKOUT_CALLED = 5f;
        // Reinforcements (Matt, 2026-11-25: more and more Scampers should show up, so lingering in a pack's strip gets worse and rolling out is the answer):
        // a pack's reserves wait out of sight; once Rivet has stayed RESERVE_FIRST seconds inside the strip they drop in one after another, every
        // RESERVE_EVERY seconds, warned by a shadow RESERVE_WARN seconds ahead, at the end of the strip farthest from him (never within RESERVE_MIN_DIST
        // of him). After a Static Burst nothing can grab him for SCAMPER_BURST_GRACE seconds, so he can roll clear; a heap drains for at most five.
        public const float RESERVE_FIRST = 1.2f, RESERVE_EVERY = 0.9f, RESERVE_WARN = 0.8f, RESERVE_MIN_DIST = 150f, SCAMPER_BURST_GRACE = 0.6f;
        public const int SCAMPER_DRAIN_MAX = 5, RESERVE_REVIVES = 2;   // a destroyed reinforcement comes back (up to twice) while he is still in the strip
        public const float RESERVE_REVIVE_AFTER = 2.5f;
        public float grabGrace;
        public const float CLIMBER_SENSE = 460, CLIMBER_SENSE_DY = 330, CLIMBER_REACH = 270, CLIMBER_LEAP_VY = 1000, CLIMBER_LEAP_RANGE = 170;

        public enum ScamperState { Wander, Sense, Chase, Leap, Cling, Thrown, Down, Gone, Destroyed, Lurk, Drop }
        public class Scamper
        {
            public ScamperDef def;
            public ScamperState state;
            public float x, y, vx, vy, t, legT, leapCool, runDist, clock, downFor;
            public float stay; public bool warn; public int revived;   // reserve: s Rivet has lingered in its strip; its drop shadow is showing
            public float lock_, alarmT, alarmCool; public bool laser, climbing;   // Lookout: laser lit, s locked on, s of alarm left, s before the next; Climber: mid-grapple
            public float flash, called;   // s left of its alert flash; s left chasing on another's call
            public int dir, hits, burstSeen;
            public bool moving, pausing, doomed;   // doomed: flung by a Static Burst, destroyed when it lands
            public bool Active => state is ScamperState.Wander or ScamperState.Sense or ScamperState.Chase or ScamperState.Leap or ScamperState.Drop;
            public bool Hidden => state is ScamperState.Lurk;   // waiting out of sight above
            public bool Alert => state is ScamperState.Sense or ScamperState.Chase or ScamperState.Leap or ScamperState.Cling;
            public float H => def.kind == ScamperDef.Lookout ? LOOKOUT_H : SCAMPER_H;
            public Vector2 Centre => new(x, y - H / 2);
        }
        public readonly List<Scamper> scampers = new();
        public readonly List<Scamper> clingers = new();     // the pile on Rivet, bottom first
        public int Clinging => clingers.Count;

        // Rivet's rolling speed under the pile: full with one, half with two, none with three or more
        public float ScamperSpeedMul => clingers.Count <= 1 ? 1 : clingers.Count == 2 ? 0.5f : 0;
        public bool CanJumpFree => clingers.Count == 0;   // any Scamper on him stops every jump
        public bool Stuck => clingers.Count >= SCAMPER_STUCK;
        public float spawnGrace;

        void InitScampers(LevelDef def)
        {
            foreach (var d in def.scampers) scampers.Add(new Scamper { def = d });
            ResetScampers();
        }

        void ResetScampers()
        {
            clingers.Clear();
            foreach (var s in scampers)
            {
                if (s.state == ScamperState.Destroyed && !resetAll) continue;   // destroyed robots stay destroyed until a resume
                s.doomed = false;
                s.x = s.def.x; s.y = s.def.y; s.vx = s.vy = 0; s.state = (level.scampersDrop && s.def.kind != ScamperDef.Lookout) || s.def.reserve ? ScamperState.Lurk : ScamperState.Wander; s.t = -1; s.stay = 0; s.warn = false; s.revived = 0;
                if (s.state == ScamperState.Wander) s.t = 0;
                s.laser = s.climbing = false; s.lock_ = s.alarmT = s.alarmCool = 0;
                s.legT = s.def.phase * SCAMPER_PACE; s.leapCool = 0; s.pausing = false; s.flash = s.called = 0;
                s.dir = ((int)(s.def.x / 37)) % 2 == 0 ? 1 : -1;
            }
        }

        bool OnStrip(Scamper s) => s.x >= s.def.x0 - 4 && s.x <= s.def.x1 + 4 && Mathf.Abs(s.y - s.def.y) < 6;

        bool CanSenseRivet(Scamper s, float range) =>
            RivetSensable && spawnGrace <= 0 && Mathf.Abs(x - s.x) < (s.def.kind == ScamperDef.Climber ? Mathf.Max(range, CLIMBER_SENSE) : range) && Mathf.Abs(y - (s.def.y - SCAMPER_H * 0.6f)) < (s.def.kind == ScamperDef.Climber ? CLIMBER_SENSE_DY : SCAMPER_SENSE_DY);

        // Returns true if Rivet was overwhelmed this step.
        bool UpdateScampers(float dt)
        {
            if (scampers.Count == 0) return false;
            var me = new Vector2(x, y);
            grabGrace = Mathf.Max(0, grabGrace - dt);
            foreach (var s in scampers)
            {
                s.moving = false; s.clock += dt;
                s.leapCool = Mathf.Max(0, s.leapCool - dt);
                s.flash = Mathf.Max(0, s.flash - dt); s.called = Mathf.Max(0, s.called - dt);
                switch (s.state)
                {
                    case ScamperState.Destroyed:
                        // a reinforcement that was destroyed comes back, while he lingers, so staying to fight only brings more
                        if (s.def.reserve && s.revived < RESERVE_REVIVES)
                        {
                            bool inStrip = RivetSensable && spawnGrace <= 0 && x > s.def.x0 - 40 && x < s.def.x1 + 40 && Mathf.Abs(y - (s.def.y - R)) < 170;
                            s.stay = inStrip ? s.stay + dt : 0;
                            if (s.stay >= RESERVE_REVIVE_AFTER) { s.revived++; s.state = ScamperState.Lurk; s.t = -1; s.warn = false; s.stay = RESERVE_FIRST + s.def.phase * RESERVE_EVERY - 0.4f; s.x = s.def.x; s.y = s.def.y; }
                        }
                        break;

                    case ScamperState.Lurk:
                        if (s.def.reserve) { ReserveStep(s, dt); break; }
                        // t < 0: waiting for Rivet to come near; then a short stagger (by its place in the pack) and it drops
                        if (s.t < 0)
                        {
                            // the whole pack comes down together, one after another, as Rivet nears its patch of street
                            if (RivetSensable && spawnGrace <= 0 && Mathf.Abs(x - Mathf.Clamp(x, s.def.x0, s.def.x1)) < SCAMPER_DROP_RANGE) s.t = s.def.phase * SCAMPER_DROP_STAGGER * 3;
                            break;
                        }
                        s.t -= dt;
                        if (s.t <= 0)
                        {
                            s.state = ScamperState.Drop; s.t = 0;
                            s.x = ClearDropX(s); s.y = ViewTop - SCAMPER_DROP_ABOVE; s.vx = 0; s.vy = 0;
                            s.dir = x >= s.x ? 1 : -1;
                            events.Add(SimEvent.ScamperDrop);
                        }
                        break;

                    case ScamperState.Drop:
                        s.t += dt;
                        if (Fly(s, dt, keepToStrip: true))
                        {
                            // landed on its patch of street: it already knows where Rivet is
                            s.state = ScamperState.Sense; s.t = 0; s.dir = x >= s.x ? 1 : -1; s.y = s.def.y;
                            events.Add(SimEvent.ScamperSense);
                            RaiseAlert(s);
                        }
                        break;

                    case ScamperState.Wander:
                        if (s.def.kind == ScamperDef.Lookout) { LookoutStep(s, dt); break; }
                        if (CanSenseRivet(s, SCAMPER_SENSE)) { s.state = ScamperState.Sense; s.t = 0; s.dir = x >= s.x ? 1 : -1; events.Add(SimEvent.ScamperSense); RaiseAlert(s); break; }
                        s.legT += dt;
                        if (s.pausing) { if (s.legT >= SCAMPER_PAUSE) { s.pausing = false; s.legT = 0; } }
                        else
                        {
                            Scurry(s, s.dir * SCAMPER_WALK * dt);
                            if (s.x <= s.def.x0) s.dir = 1; else if (s.x >= s.def.x1) s.dir = -1;
                            if (s.legT >= SCAMPER_PACE) { s.pausing = true; s.legT = 0; if (((int)(s.clock * 3)) % 3 == 0) s.dir = -s.dir; }
                        }
                        break;

                    case ScamperState.Sense:   // a twitch toward the energy, then it runs
                        s.t += dt;
                        if (s.t >= SCAMPER_SENSE_T) { s.state = ScamperState.Chase; s.t = 0; }
                        break;

                    case ScamperState.Chase:
                    {
                        bool onCall = s.called > 0 && RivetSensable && spawnGrace <= 0;
                        if (!onCall && !CanSenseRivet(s, SCAMPER_LOSE)) { s.state = ScamperState.Wander; s.legT = 0; break; }
                        float dx = x - s.x;
                        if (Mathf.Abs(dx) > 4) s.dir = dx > 0 ? 1 : -1;
                        bool climber = s.def.kind == ScamperDef.Climber;
                        bool level = y > s.def.y - SCAMPER_H - (climber ? CLIMBER_REACH : 90);   // Rivet low enough to jump at (a Climber grapples higher)
                        if (Mathf.Abs(dx) < (climber ? CLIMBER_LEAP_RANGE : SCAMPER_LEAP_RANGE) && level && s.leapCool <= 0)
                        {
                            s.state = ScamperState.Leap; s.t = 0;
                            s.climbing = climber && y < s.def.y - SCAMPER_H - 90;
                            s.vx = s.dir * Mathf.Min(SCAMPER_LEAP_VX, Mathf.Abs(dx) * 2.6f + 60); s.vy = s.climbing ? -CLIMBER_LEAP_VY : -SCAMPER_LEAP_VY;
                            events.Add(SimEvent.ScamperLeap);
                            break;
                        }
                        Scurry(s, s.dir * SCAMPER_RUN * dt);
                        break;
                    }

                    case ScamperState.Leap:
                        s.t += dt;
                        if (Fly(s, dt, keepToStrip: true)) { s.state = ScamperState.Chase; s.leapCool = SCAMPER_LEAP_COOL; s.climbing = false; }
                        break;

                    case ScamperState.Cling:
                        break;   // placed on the pile below

                    case ScamperState.Thrown:
                        s.t += dt;
                        if (Fly(s, dt, keepToStrip: false))
                        {
                            if (s.doomed) DestroyScamper(s);
                            else { s.state = ScamperState.Down; s.t = s.downFor; }
                        }
                        break;

                    case ScamperState.Down:
                        s.t -= dt;
                        if (s.vy != 0 || !OnGround(s)) Fly(s, dt, keepToStrip: false);
                        if (s.t <= 0)
                        {
                            // back up: rejoin its pack if it's still on its patch of street, otherwise it scurries off into the ruins
                            if (OnStrip(s)) { s.state = ScamperState.Wander; s.legT = 0; s.leapCool = 0.5f; s.y = s.def.y; }
                            else { s.state = ScamperState.Gone; events.Add(SimEvent.ScamperFlee); }
                        }
                        break;
                }
            }

            if (exiting > 0 || gone) return false;

            Drain(dt);   // each Scamper on him drains his health
            if (defeated) return true;

            // the pile rides on Rivet
            for (int k = 0; k < clingers.Count; k++)
            {
                var c = clingers[k];
                var off = PileOffset(k);
                c.x = x + off.x; c.y = y + off.y; c.vx = vx; c.vy = vy;
            }

            // touches: stomp from above, or a grab
            foreach (var s in scampers)
            {
                if (!s.Active) continue;
                float cx = Mathf.Clamp(x, s.x - SCAMPER_HW, s.x + SCAMPER_HW), cy = Mathf.Clamp(y, s.y - s.H, s.y);
                if ((me - new Vector2(cx, cy)).sqrMagnitude >= R * R) continue;
                bool fromAbove = vy > 60 && y < s.y - s.H + 6 && prevY < y;
                if (fromAbove && slamming) { DestroyScamper(s); continue; }   // slammed straight through it
                if (fromAbove)
                {
                    s.state = ScamperState.Down; s.t = SCAMPER_STOMP_DOWN; s.vx = 0; s.vy = 0; s.hits++;
                    vy = -SCAMPER_STOMP_BOUNCE; jumping = false; usedDouble = false; glideArmed = true;
                    events.Add(SimEvent.ScamperStomp);
                    continue;
                }
                if (s.def.kind == ScamperDef.Lookout) continue;   // it never grabs
                if (grabGrace > 0) continue;                       // just after a Static Burst nothing can grab him
                if (ShieldOn)
                {
                    Throw(s, s.x >= x ? 1 : -1);
                    events.Add(SimEvent.ShieldBlock);
                    continue;
                }
                s.state = ScamperState.Cling; s.t = 0; clingers.Add(s);
                events.Add(SimEvent.ScamperCling);
                if (clingers.Count == SCAMPER_STUCK) events.Add(SimEvent.Overwhelmed);   // pinned down
            }
            return false;
        }

        // A reinforcement: counts the seconds Rivet has lingered in its pack's strip; at its turn it picks a landing at the strip's far end, shows a
        // shadow for RESERVE_WARN seconds, then drops in. It waits if no landing is far enough from him or clear of wrecks.
        void ReserveStep(Scamper s, float dt)
        {
            if (!s.warn)
            {
                bool inStrip = RivetSensable && spawnGrace <= 0 && x > s.def.x0 - 40 && x < s.def.x1 + 40 && Mathf.Abs(y - (s.def.y - R)) < 170;
                s.stay = inStrip ? s.stay + dt : Mathf.Max(0, s.stay - dt * 2);
                if (s.stay < RESERVE_FIRST + s.def.phase * RESERVE_EVERY) return;
                float dx = ReserveLanding(s);
                if (float.IsNaN(dx)) return;
                s.warn = true; s.x = dx; s.y = s.def.y; s.t = RESERVE_WARN; events.Add(SimEvent.ScamperWarn);
                return;
            }
            s.t -= dt;
            if (s.t > 0) return;
            s.warn = false; s.state = ScamperState.Drop; s.t = 0;
            s.y = ViewTop - SCAMPER_DROP_ABOVE; s.vx = s.vy = 0; s.dir = x >= s.x ? 1 : -1;
            events.Add(SimEvent.ScamperDrop);
        }

        float ReserveLanding(Scamper s)
        {
            float top = ViewTop - SCAMPER_DROP_ABOVE;
            bool Clear(float px) => Mathf.Abs(FloorBelow(px, top) - s.def.y) < 2 && Mathf.Abs(FloorBelow(px - SCAMPER_HW, top) - s.def.y) < 2 && Mathf.Abs(FloorBelow(px + SCAMPER_HW, top) - s.def.y) < 2;
            float lo = s.def.x0 + 25, hi = s.def.x1 - 25;
            bool farIsHigh = Mathf.Abs(x - hi) >= Mathf.Abs(x - lo);   // the end farther from Rivet
            for (int pass = 0; pass < 2; pass++)
            {
                bool fromHigh = pass == 0 ? farIsHigh : !farIsHigh;
                for (float px = fromHigh ? hi : lo; px >= lo && px <= hi; px += fromHigh ? -10 : 10)
                    if (Clear(px) && Mathf.Abs(px - x) >= RESERVE_MIN_DIST) return px + ((int)s.def.phase % 3 - 1) * 14;
            }
            return float.NaN;
        }

        // The Lookout on its perch: the laser lights when Rivet is in sight and tracks him; after LOOKOUT_LOCK it sounds the
        // alarm (a pack call over a wide range), then waits LOOKOUT_COOL before it can sound it again.
        void LookoutStep(Scamper s, float dt)
        {
            s.alarmT = Mathf.Max(0, s.alarmT - dt); s.alarmCool = Mathf.Max(0, s.alarmCool - dt);
            bool see = RivetSensable && spawnGrace <= 0 && Mathf.Abs(x - s.x) < LOOKOUT_SIGHT && Mathf.Abs(y - (s.y - LOOKOUT_H * 0.85f)) < LOOKOUT_SIGHT_DY
                && !SegBlocked(new Vector2(s.x, s.y - LOOKOUT_H * 0.85f), new Vector2(x, y));   // solid geometry blocks the laser, and so the alarm
            if (!see) { s.laser = false; s.lock_ = 0; return; }
            s.dir = x >= s.x ? 1 : -1;
            if (!s.laser) { s.laser = true; s.lock_ = 0; events.Add(SimEvent.LookoutLock); return; }
            s.lock_ += dt;
            if (s.lock_ >= LOOKOUT_LOCK && s.alarmT <= 0 && s.alarmCool <= 0)
            {
                s.alarmT = LOOKOUT_ALARM; s.alarmCool = LOOKOUT_COOL; s.flash = SCAMPER_FLASH;
                foreach (var o in scampers)
                {
                    if (o == s || o.def.kind == ScamperDef.Lookout || Mathf.Abs(o.x - s.x) > LOOKOUT_CALL_RANGE) continue;
                    if (o.def.reserve) continue;   // reinforcements only come while he lingers in the strip
                    if (o.state == ScamperState.Lurk) { if (o.t < 0) o.t = o.def.phase * SCAMPER_DROP_STAGGER * 3; continue; }   // it drops in
                    if (o.state != ScamperState.Wander) continue;
                    o.state = ScamperState.Sense; o.t = 0; o.dir = x >= o.x ? 1 : -1; o.flash = SCAMPER_FLASH; o.called = LOOKOUT_CALLED;
                }
                events.Add(SimEvent.LookoutAlarm);
                events.Add(SimEvent.ScamperAlert);
            }
        }

        // It has spotted Rivet: its eyes flash, and every Scamper wandering near it flashes back and comes for him.
        void RaiseAlert(Scamper s)
        {
            s.flash = SCAMPER_FLASH;
            foreach (var o in scampers)
            {
                if (o == s || o.state != ScamperState.Wander) continue;
                if (Mathf.Abs(o.x - s.x) > SCAMPER_ALERT_RANGE || Mathf.Abs(o.y - s.y) > SCAMPER_SENSE_DY) continue;
                o.state = ScamperState.Sense; o.t = 0; o.dir = x >= o.x ? 1 : -1;
                o.flash = SCAMPER_FLASH; o.called = SCAMPER_CALLED;
            }
            events.Add(SimEvent.ScamperAlert);
        }

        // Where the k-th Scamper on the pile rides, relative to Rivet's centre: on top, then either shoulder, then
        // more of them heaped higher.
        public static Vector2 PileOffset(int k) => k switch
        {
            0 => new Vector2(0, -R + 6),
            1 => new Vector2(-R + 2, -R + 14),
            2 => new Vector2(R - 2, -R + 14),
            _ => new Vector2((k % 2 == 0 ? 1 : -1) * 10, -R - 10 - 14 * (k - 3)),
        };

        // Where along its strip a Scamper can drop with nothing overhead to land on (a wreck, the overpass deck): its
        // own spot if that's clear, else the nearest clear point.
        float ClearDropX(Scamper s)
        {
            float top = ViewTop - SCAMPER_DROP_ABOVE;
            bool Clear(float px) => Mathf.Abs(FloorBelow(px, top) - s.def.y) < 2 && Mathf.Abs(FloorBelow(px - SCAMPER_HW, top) - s.def.y) < 2 && Mathf.Abs(FloorBelow(px + SCAMPER_HW, top) - s.def.y) < 2;
            if (Clear(s.def.x)) return s.def.x;
            for (float d = 10; d < s.def.x1 - s.def.x0; d += 10)
            {
                if (s.def.x + d <= s.def.x1 && Clear(s.def.x + d)) return s.def.x + d;
                if (s.def.x - d >= s.def.x0 && Clear(s.def.x - d)) return s.def.x - d;
            }
            return s.def.x;   // nowhere clear: it lands on whatever is there and Fly keeps it to its strip
        }

        // Walk along its strip of flat street.
        void Scurry(Scamper s, float dx)
        {
            float nx = Mathf.Clamp(s.x + dx, s.def.x0, s.def.x1);
            s.runDist += Mathf.Abs(nx - s.x);
            s.moving = Mathf.Abs(nx - s.x) > 1e-4f;
            s.x = nx; s.y = s.def.y;
        }

        bool OnGround(Scamper s) => Mathf.Abs(FloorBelow(s.x, s.y - 2) - s.y) < 1f;

        // Ballistic flight (a leap, or flung off the pile). Returns true on landing; falling out of the level loses it.
        bool Fly(Scamper s, float dt, bool keepToStrip)
        {
            s.vy = Mathf.Min(s.vy + G * dt, 1150);
            float nx = s.x + s.vx * dt;
            if (keepToStrip) nx = Mathf.Clamp(nx, s.def.x0, s.def.x1);
            float floor = FloorBelow(nx, s.y - 2);
            s.x = nx; s.y += s.vy * dt;
            if (s.vy > 0 && s.y >= floor) { s.y = floor; s.vy = 0; s.vx = 0; return true; }
            if (s.y > DEATH_Y) { s.state = ScamperState.Gone; s.vy = 0; }
            return false;
        }

        // Off the pile (or bounced off the shield), flying until it lands, then down for downFor seconds.
        void Throw(Scamper s, int dir, float speed = 240, float up = 330, float downFor = SCAMPER_DOWN)
        {
            clingers.Remove(s);
            s.state = ScamperState.Thrown; s.t = 0; s.hits++; s.downFor = downFor;
            s.vx = dir * speed; s.vy = -up;
            s.y = Mathf.Min(s.y, y - R);
        }

        // Static Burst: the pile is flung off, the robots flailing through the air (each its own way, and down for
        // the full disable once they land), and every other Scamper in reach is disabled.
        void BurstScampers(float reach)
        {
            grabGrace = SCAMPER_BURST_GRACE;
            if (clingers.Count > 0)
            {
                for (int k = clingers.Count - 1; k >= 0; k--)
                {
                    var c = clingers[k];
                    int dir = k == 1 ? -1 : 1;   // top one up and to the right, the shoulders either way
                    c.burstSeen = burstNo;
                    Throw(c, dir, k == 0 ? 170 : 330 + 40 * k, 470 + 50 * k, BOT_DOWN_TIME);
                    c.doomed = true;   // minor enemies die to one hit: it flails through the air and breaks up where it lands
                }
                events.Add(SimEvent.ScamperShaken);
            }
            foreach (var s in scampers)
            {
                if (s.state is ScamperState.Gone or ScamperState.Destroyed or ScamperState.Lurk || s.burstSeen == burstNo) continue;
                if (Vector2.Distance(s.Centre, new Vector2(x, y)) < reach + SCAMPER_HW)
                {
                    s.burstSeen = burstNo;
                    if (s.state == ScamperState.Thrown) s.doomed = true;
                    else DestroyScamper(s);
                }
            }
        }

        // One hit from a Static Burst or Ground Slam: it's destroyed (and stays so until a resume from checkpoint).
        public readonly System.Collections.Generic.List<Vector2> wrecked = new();   // where robots were destroyed this step (for the visuals)
        void DestroyScamper(Scamper s)
        {
            clingers.Remove(s);
            s.state = ScamperState.Destroyed; s.hits++; s.vx = s.vy = 0; s.doomed = false; s.stay = 0;
            wrecked.Add(s.Centre);
            events.Add(SimEvent.ScamperDestroyed);
        }

        // The nearest walkable surface at or below (px, py): the top of any terrain segment under that x.
        public float FloorBelow(float px, float py)
        {
            float best = float.MaxValue;
            foreach (var s in segs)
            {
                float lo = Mathf.Min(s.ax, s.bx), hi = Mathf.Max(s.ax, s.bx);
                if (hi - lo < 0.01f || px < lo || px > hi) continue;
                float yy = Mathf.Lerp(s.ay, s.by, (px - s.ax) / (s.bx - s.ax));
                if (yy >= py && yy < best) best = yy;
            }
            return best;
        }
    }
}
