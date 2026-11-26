using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    // Test powers (sandbox level, spec "Sandbox and test powers"): Wall Jump, Glide, Shield and Static Burst, plus the
    // hazards and enemies Shield and Static Burst act on (zappers, turret bolts and patrol bots). All deterministic, in
    // prototype pixels like the rest of the sim. Story levels never grant these powers, so they don't change Act 1.
    public partial class RivetSim
    {
        // Wall Jump: touching a wall in mid-air, jump pushes off it, up and away towards the opposite wall
        public const float WALL_JUMP_VY = JUMP * 0.98f, WALL_JUMP_VX = 380, WALL_COYOTE = 0.14f, WALL_LOCK = 0.16f, WALL_SLIDE = 240;
        // Glide (restored from the rolled-back prototype): after a jump, hold to fall at most GLIDE_FALL for GLIDE_TIME
        public const float GLIDE_TIME = 3f, GLIDE_FALL = 70;
        // Shield: hold for a forcefield lasting up to SHIELD_TIME, then SHIELD_COOL before it can come on again
        public const float SHIELD_TIME = 2f, SHIELD_COOL = 1f;
        // Static Burst: lightning that disables enemies within 3 ft (0.914 m = 91 px) of Rivet's shell. It stays live
        // for BURST_TIME (as long as the arcs show), so an enemy that moves into reach during it is hit too, and a
        // disabled one it strikes again is disabled afresh.
        public const float BURST_REACH = 91, BURST_TIME = 0.35f, BURST_COOL = 1.5f, BOT_DOWN_TIME = 5f, BOT_R = 14, BOLT_R = 5;

        public bool canWallJump, canGlide, canShield, canBurst;

        // wall jump state
        public int wallSide;            // +1: wall on Rivet's left (jump goes right); -1: wall on his right
        public float wallT, wallLock;
        int contactWall;

        // glide state
        public bool gliding, glideArmed;
        public float glideFuel = GLIDE_TIME;
        float glideMax = GLIDE_TIME;   // 3 s of glide; the Skybridge's optional bay stretches it to 5 s (Matt/coordinator, 2026-11-09)
        public float GlideMax { get => glideMax; set { glideMax = value; glideFuel = value; } }

        // shield and burst state
        public float shieldT, shieldCool, burstCool, burstT;
        public bool ShieldOn => shieldT > 0;
        bool shieldWasHeld, shieldNeedsRelease, burstReq;
        int burstNo;   // which burst is live, so each one hits an enemy at most once

        public class Bot { public BotDef def; public float u, dir = 1, downT; public Vector2 pos; public int hits, burstSeen; public bool Down => downT > 0; }
        public class Bolt { public Vector2 pos; public float vx, life; }
        public readonly List<Bot> bots = new();
        public readonly List<Bolt> bolts = new();
        public float hazardClock;
        readonly List<float> turretT = new();

        void InitPowers(LevelDef def)
        {
            canWallJump = def.powerWallJump; canGlide |= def.powerGlide; canShield = def.powerShield; canBurst = def.powerBurst;
            foreach (var b in def.bots) bots.Add(new Bot { def = b, u = b.phase, pos = Vector2.Lerp(b.A, b.B, b.phase) });
            foreach (var t in def.turrets) turretT.Add(t.phase * t.interval);
            InitLoaders(def);
            InitFlingers(def);
            InitScampers(def);
            InitTremors(def);
            InitSentries(def);
            InitWatcher(def);
        }

        void ResetPowers()
        {
            gliding = false; glideArmed = false; glideFuel = glideMax; wallT = 0; wallLock = 0;
            shieldT = 0; shieldCool = 0; shieldNeedsRelease = false; burstT = 0; burstCool = 0;   // the burst is ready on respawn
            bolts.Clear();
            hurtT = 0; slamming = false; slamReq = false;
            ResetLoaders();
            ResetFlingers();
            ResetScampers();
            ResetTremors();
            ResetSentries(resetAll);
            ResetWatcher(resetAll);
        }

        // Called on the frame the Static Burst button goes down.
        public void PressBurst() { if (canBurst) burstReq = true; }

        // Shield and burst input, at the start of each step.
        void PowerInput(float dt, in SimInput inp)
        {
            shieldCool = Mathf.Max(0, shieldCool - dt);
            burstCool = Mathf.Max(0, burstCool - dt);
            burstT = Mathf.Max(0, burstT - dt);
            wallLock = Mathf.Max(0, wallLock - dt);
            wallT = Mathf.Max(0, wallT - dt);

            bool held = canShield && inp.shieldHeld;
            if (!held) shieldNeedsRelease = false;
            if (shieldT > 0)
            {
                shieldT -= dt;
                if (!held || shieldT <= 0) { shieldT = 0; shieldCool = SHIELD_COOL; shieldNeedsRelease = held; events.Add(SimEvent.ShieldOff); }
            }
            else if (held && !shieldNeedsRelease && shieldCool <= 0)
            {
                shieldT = SHIELD_TIME; events.Add(SimEvent.ShieldOn);
            }
            shieldWasHeld = held;

            if (burstReq)
            {
                burstReq = false;
                if (burstCool <= 0 && exiting <= 0)
                {
                    burstCool = BURST_COOL; burstT = BURST_TIME; burstNo++; events.Add(SimEvent.Burst);
                }
            }
            if (burstT > 0) BurstHits();
        }

        // Every step the burst is live: disable whatever is in reach of Rivet now (once per burst each, even if
        // already disabled) and clear bolts.
        void BurstHits()
        {
            float reach = BURST_REACH + R;
            foreach (var b in bots)
                if (b.burstSeen != burstNo && Vector2.Distance(b.pos, new Vector2(x, y)) < reach + BOT_R)
                {
                    b.burstSeen = burstNo; b.downT = BOT_DOWN_TIME; b.hits++; events.Add(SimEvent.BotDown);
                }
            BurstLoaders(reach);
            BurstFlingers(reach);
            BurstScampers(reach);
            bolts.RemoveAll(o => Vector2.Distance(o.pos, new Vector2(x, y)) < reach);
        }

        // Wall jump, tried before the double jump so a press against a wall always pushes off it.
        bool TryWallJump()
        {
            if (!canWallJump || jumpBuf <= 0 || grounded || coyote > 0 || wallT <= 0 || infuse > 0) return false;
            vy = -WALL_JUMP_VY; vx = wallSide * WALL_JUMP_VX;
            jumpBuf = 0; jumping = true; usedDouble = false; glideArmed = true; gliding = false;
            wallT = 0; wallLock = WALL_LOCK; power = 1.4f; squash = 0.3f;
            events.Add(SimEvent.WallJump);
            return true;
        }

        // Glide and wall slide, applied just after gravity.
        void GlideAndSlide(float dt, int input, in SimInput inp)
        {
            if (canGlide && !grounded)
            {
                if (gliding) { if (!inp.glideHeld || glideFuel <= 0) gliding = false; }   // letting go and holding again resumes, while fuel lasts
                else if (glideArmed && inp.glideHeld && glideFuel > 0) { gliding = true; events.Add(SimEvent.GlideStart); }
            }
            else if (grounded) gliding = false;
            if (gliding)
            {
                if (vy >= 0) glideFuel = Mathf.Max(0, glideFuel - dt);   // fuel burns only while it's holding Rivet up
                power = Mathf.Max(power, 1.2f);
                if (vy > GLIDE_FALL) vy = Mathf.Max(GLIDE_FALL, vy - 3200 * dt);
            }
            // pressing into a wall while falling slides down it slowly, ready to push off
            if (canWallJump && !grounded && wallT > 0 && input == -wallSide && vy > WALL_SLIDE) vy = WALL_SLIDE;
        }

        // After collision: remember a wall touched in mid-air; landing refills glide.
        void AfterContact()
        {
            if (!grounded && contactWall != 0) { wallSide = contactWall; wallT = WALL_COYOTE; }
            if (grounded) { glideFuel = glideMax; glideArmed = false; gliding = false; wallT = 0; }
        }

        // Zappers, turret bolts and patrol bots. Returns true if Rivet died this step.
        bool UpdateThreats(float dt)
        {
            hazardClock += dt;
            var me = new Vector2(x, y);

            // patrol bots ping-pong between A and B; a disabled bot sits still until it reboots
            foreach (var b in bots)
            {
                if (b.Down) { b.downT -= dt; if (b.downT <= 0) { b.downT = 0; events.Add(SimEvent.BotUp); } continue; }
                float len = Mathf.Max(1, Vector2.Distance(b.def.A, b.def.B));
                b.u += b.dir * b.def.speed * dt / len;
                if (b.u > 1) { b.u = 2 - b.u; b.dir = -1; } else if (b.u < 0) { b.u = -b.u; b.dir = 1; }
                b.pos = Vector2.Lerp(b.def.A, b.def.B, b.u);
                if (exiting > 0) continue;
                if (Vector2.Distance(b.pos, me) < R + BOT_R)
                {
                    if (ShieldOn)
                    {
                        var away = (me - b.pos).normalized; if (away == Vector2.zero) away = Vector2.up;
                        x = b.pos.x + away.x * (R + BOT_R + 1); y = b.pos.y + away.y * (R + BOT_R + 1);
                        vx = away.x * 320; vy = Mathf.Min(vy, away.y * 320 - 120); events.Add(SimEvent.ShieldBlock);
                    }
                    else if (Hurt(TRAP_DAMAGE, b.pos.x)) return true;
                }
            }

            // turrets fire bolts along their facing; bolts fly until their range runs out
            for (int i = 0; i < level.turrets.Count; i++)
            {
                var t = level.turrets[i];
                turretT[i] += dt;
                if (turretT[i] >= t.interval)
                {
                    turretT[i] -= t.interval;
                    bolts.Add(new Bolt { pos = new Vector2(t.x + t.dir * 20, t.y), vx = t.dir * t.speed, life = t.range / t.speed });
                    events.Add(SimEvent.TurretFire);
                }
            }
            for (int i = bolts.Count - 1; i >= 0; i--)
            {
                var o = bolts[i];
                o.pos.x += o.vx * dt; o.life -= dt;
                if (o.life <= 0) { bolts.RemoveAt(i); continue; }
                if (exiting <= 0 && Vector2.Distance(o.pos, new Vector2(x, y)) < R + BOLT_R)
                {
                    bolts.RemoveAt(i);
                    if (ShieldOn) events.Add(SimEvent.ShieldBlock);
                    else if (Hurt(TRAP_DAMAGE, o.pos.x - o.vx)) return true;
                }
            }

            // live cable ends: a hexagon and knockback (Matt, 2026-11-04: Level 1's dangling cable, a reminder the vault bites)
            if (exiting <= 0)
                foreach (var c in level.sparks)
                    if (Vector2.Distance(new Vector2(x, y), new Vector2(c.x, c.y)) < R + c.z && !ShieldOn && Hurt(TRAP_DAMAGE, c.x)) return true;

            // zappers: a vertical arc between two emitters, on for part of each cycle (period 0 = always on)
            if (exiting <= 0)
                foreach (var z in level.zappers)
                    if (ZapperOn(z) && Mathf.Abs(x - z.x) < R + 4 && y + R > z.yTop && y - R < z.yBottom)
                    {
                        if (!ShieldOn && Hurt(TRAP_DAMAGE, z.x)) return true;
                    }
            return false;
        }
    }
}
