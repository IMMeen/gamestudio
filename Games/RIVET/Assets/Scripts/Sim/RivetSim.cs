using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    public enum SimEvent { Jump, DoubleJump, Land, HardLand, Bonk, Orb, Checkpoint, Die, Dud, InfuseStart, SkillUnlocked, NotEnoughOrbs, ExitLockedBuzz, ExitStart, LevelDone }

    public struct SimInput
    {
        public int move;        // -1, 0, 1
        public bool jumpHeld;
    }

    // Deterministic port of the prototype's player physics (Docs/Rivet_ The Abandoned Warehouse.html, update/collide).
    // Units are prototype pixels, y down, fixed 1/120 s steps, so every tuned number in the design spec applies as-is.
    // Not yet ported: chains/magnetism, freight lifts, catwalks, acid.
    public class RivetSim
    {
        public const float R = 18, G = 1900, JUMP = 700, ACC = 1500, AIR = 950, MAXV = 380, FRIC = 900, STEP = 1f / 120f;
        public const float ACC_START = 1000, ACC_CREEP = 110, MAXV_HELD = 520, HOLD_FULL = 3f;
        public const float DEATH_Y = 880, EXIT_T = 1.6f, EXIT_W = 72, EXIT_H = 112;

        public struct Seg { public float ax, ay, bx, by, minx, maxx, miny, maxy; }

        public class Orb { public Vector2 pos; public bool got; }
        public class Checkpoint { public Vector2 pos; public bool active; }

        public readonly LevelDef level;
        public readonly List<Seg> segs = new();
        public readonly List<Orb> orbs = new();
        public readonly List<Checkpoint> checkpoints = new();
        public readonly List<SimEvent> events = new();

        // Player state (names follow the prototype's `p` object)
        public float x, y, vx, vy, angle, spin, nx, ny = -1, coyote, jumpBuf, squash, prevY, power = 0.3f, infuse, exiting;
        public bool grounded, jumping, canJump = true, canMagnet, canDouble, usedDouble, gone;
        public float lastImpact, lastBonk;

        public int wallet;
        public int deaths;
        public float runTime;
        public bool cubbyUsed;
        public Checkpoint cp;
        public float bayMsg, skillMsg;
        public string skillName = "jump";

        int holdDir; float holdT, dudCool, bayMsgCool;
        bool contactGround; float contactNx, contactNy = -1, contactImpact, contactBonk;

        public RivetSim(LevelDef def, int startingWallet)
        {
            level = def;
            wallet = startingWallet;
            BuildSegments();
            foreach (var c in def.cells) orbs.Add(new Orb { pos = c });
            foreach (var c in def.checkpoints) checkpoints.Add(new Checkpoint { pos = c });
            canJump = !def.noJump;
            cp = checkpoints[0]; cp.active = true;
            SpawnAt(cp);
        }

        void BuildSegments()
        {
            var polys = new List<Vector2[]>(level.polys);
            foreach (var r in level.ramps) polys.Add(r.Points);
            foreach (var c in level.crates)
                polys.Add(new[] { new Vector2(c.x, c.y + c.height), new Vector2(c.x, c.y), new Vector2(c.x + c.width, c.y), new Vector2(c.x + c.width, c.y + c.height) });
            foreach (var pts in polys)
                for (int k = 0; k < pts.Length; k++)
                {
                    var a = pts[k]; var b = pts[(k + 1) % pts.Length];
                    if (a.y >= Levels.FB - 1 && b.y >= Levels.FB - 1) continue;
                    segs.Add(new Seg
                    {
                        ax = a.x, ay = a.y, bx = b.x, by = b.y,
                        minx = Mathf.Min(a.x, b.x) - R, maxx = Mathf.Max(a.x, b.x) + R,
                        miny = Mathf.Min(a.y, b.y) - R, maxy = Mathf.Max(a.y, b.y) + R,
                    });
                }
        }

        public bool HasSkill(string k) => k switch { "jump" => canJump, "magnet" => canMagnet, "double" => canDouble, _ => true };
        public bool ExitLocked => !string.IsNullOrEmpty(level.requires) && !HasSkill(level.requires);
        public Vector2 ExitPos => level.exit;

        public void SpawnAt(Checkpoint c)
        {
            x = c.pos.x; y = c.pos.y - R - 1; vx = vy = 0; spin = 0; grounded = false; jumping = false;
            coyote = 0; jumpBuf = 0; power = 0.3f; usedDouble = false; exiting = 0; gone = false;
        }

        // Called on the frame the jump button goes down (the prototype sets this from the keydown event).
        public void PressJump() => jumpBuf = 0.13f;

        public void Step(float dt, SimInput inp)
        {
            if (exiting > 0) { ExitStep(dt); return; }
            if (gone) return;
            runTime += dt;

            int input = inp.move;
            if (input != 0 && input == holdDir) holdT += dt; else { holdDir = input; holdT = 0; }
            dudCool = Mathf.Max(0, dudCool - dt);
            bayMsg = Mathf.Max(0, bayMsg - dt);
            skillMsg = Mathf.Max(0, skillMsg - dt);

            var cubby = level.cubby;
            if (infuse > 0)
            {
                input = 0; jumpBuf = 0;
                vx += (cubby.x0 + 45 - x) * dt * 14; vx *= Mathf.Exp(-dt * 5);
                infuse -= dt; power = 1.15f + 0.3f * Mathf.Sin(runTime * 30);
                if (infuse <= 0)
                {
                    infuse = 0;
                    if (cubby.grants == "magnet") canMagnet = true; else if (cubby.grants == "double") canDouble = true; else canJump = true;
                    skillName = cubby.grants; cubbyUsed = true; skillMsg = 4.5f; events.Add(SimEvent.SkillUnlocked);
                }
            }
            else if (cubby != null && !cubbyUsed && !HasSkill(cubby.grants) && x > cubby.x0 + 22 && y > cubby.top)
            {
                if (wallet >= cubby.cost) { wallet -= cubby.cost; infuse = 2.3f; bayMsg = 0; events.Add(SimEvent.InfuseStart); }
                else if (bayMsgCool <= 0) { bayMsg = 3; bayMsgCool = 1.2f; events.Add(SimEvent.NotEnoughOrbs); }
            }
            bayMsgCool = Mathf.Max(0, bayMsgCool - dt);

            if (!canJump && jumpBuf > 0 && coyote > 0 && infuse <= 0)
            {
                jumpBuf = 0;
                if (dudCool <= 0) { events.Add(SimEvent.Dud); dudCool = 0.4f; }
            }
            jumpBuf -= dt;
            coyote = grounded ? 0.1f : coyote - dt;
            if (canJump && jumpBuf > 0 && coyote > 0)
            {
                vy = Mathf.Min(vy, 0) - JUMP; vx += nx * 120;
                grounded = false; coyote = 0; jumpBuf = 0; jumping = true; power = 1.4f;
                events.Add(SimEvent.Jump);
            }
            if (jumpBuf > 0 && coyote <= 0 && canDouble && !usedDouble && infuse <= 0)
            {
                usedDouble = true; jumpBuf = 0; vy = -JUMP * 0.85f; jumping = true; power = 1.6f; squash = 0.5f;
                events.Add(SimEvent.DoubleJump);
            }
            if (jumping && !inp.jumpHeld && vy < -220) { vy *= 0.5f; jumping = false; }

            if (grounded)
            {
                float tx = -ny, ty = nx; float vt = vx * tx + vy * ty;
                if (input != 0)
                {
                    float cap = MAXV + (MAXV_HELD - MAXV) * Mathf.Min(1, holdT / HOLD_FULL);
                    float sp = input * vt;
                    float a = sp < 0 ? ACC * 1.8f : sp < MAXV ? ACC_START : sp < cap ? ACC_CREEP : 0;
                    float uphill = -ty * input; if (uphill > 0 && sp >= 0 && sp < cap) a += G * uphill * 0.95f;
                    vx += tx * input * a * dt; vy += ty * input * a * dt;
                }
                else
                {
                    float dv = -Mathf.Sign(vt) * Mathf.Min(Mathf.Abs(vt), FRIC * dt);
                    if (vt == 0) dv = 0;
                    vx += tx * dv; vy += ty * dv;
                }
            }
            else if (input != 0 && input * vx < MAXV) vx += input * AIR * dt;

            vy = Mathf.Min(vy + G * dt, 1150);
            prevY = y;
            x += vx * dt; y += vy * dt;

            bool was = grounded;
            Collide();
            grounded = contactGround; nx = contactNx; ny = contactNy;
            lastImpact = contactImpact; lastBonk = contactBonk;
            if (grounded)
            {
                jumping = false; usedDouble = false;
                float vt = vx * -ny + vy * nx; spin = vt / R;
                if (!was && contactImpact > 350)
                {
                    events.Add(contactImpact > 800 ? SimEvent.HardLand : SimEvent.Land);
                    squash = Mathf.Min(1, contactImpact / 1100);
                }
            }
            else spin *= 0.999f;
            if (contactBonk > 0) events.Add(SimEvent.Bonk);
            angle += spin * dt;

            {   // core power: bright while rolling or airborne, dim (never off) when still
                float spd = Mathf.Sqrt(vx * vx + vy * vy);
                bool moving = !grounded || spd > 25 || input != 0;
                float target = moving ? (grounded ? 0.72f + 0.28f * Mathf.Min(1, spd / MAXV) : 1.0f) : 0.3f;
                float rate = target > power ? 9 : 2.2f;
                power += (target - power) * (1 - Mathf.Exp(-dt * rate));
            }
            squash = Mathf.Max(0, squash - dt * 5);

            foreach (var o in orbs)
                if (!o.got && Vector2.Distance(new Vector2(x, y), o.pos) < R + 10) { o.got = true; wallet++; events.Add(SimEvent.Orb); }
            foreach (var c in checkpoints)
                if (!c.active && Mathf.Abs(x - c.pos.x) < 36 && Mathf.Abs(y - (c.pos.y - 30)) < 70) { c.active = true; cp = c; events.Add(SimEvent.Checkpoint); }

            float ex = level.exit.x, ey = level.exit.y;
            if (ExitLocked && x > ex - R && x < ex + EXIT_W + R && y > ey - EXIT_H && y < ey)
            {
                if (dudCool <= 0) { events.Add(SimEvent.ExitLockedBuzz); dudCool = 0.45f; }
            }
            if (!ExitLocked && x > ex + 14 && x < ex + EXIT_W - 14 && y > ey - EXIT_H && y < ey)
            {
                exiting = EXIT_T; events.Add(SimEvent.ExitStart); return;
            }
            if (y > DEATH_Y) Die();
        }

        void ExitStep(float dt)
        {
            exiting -= dt;
            float cx = level.exit.x + EXIT_W / 2, cy = level.exit.y - EXIT_H * 0.45f;
            float k = 1 - Mathf.Exp(-dt * 9);
            x = Mathf.Lerp(x, cx, k); y = Mathf.Lerp(y, cy, k); vx = vy = 0; spin += dt * 30; angle += spin * dt; power = 1.6f;
            if (exiting <= 0) { exiting = 0; gone = true; events.Add(SimEvent.LevelDone); }
        }

        public void Die()
        {
            if (exiting > 0) return;
            deaths++; events.Add(SimEvent.Die);
            SpawnAt(cp);
        }

        bool CircleSeg(in Seg s, out float cnx, out float cny, out float pen)
        {
            cnx = cny = pen = 0;
            float dx = s.bx - s.ax, dy = s.by - s.ay, l2 = dx * dx + dy * dy;
            float t = ((x - s.ax) * dx + (y - s.ay) * dy) / l2; t = t < 0 ? 0 : t > 1 ? 1 : t;
            float px = x - (s.ax + dx * t), py = y - (s.ay + dy * t); float d2 = px * px + py * py;
            if (d2 >= R * R || d2 == 0) return false;
            float d = Mathf.Sqrt(d2); cnx = px / d; cny = py / d; pen = R - d;
            return true;
        }

        void Collide()
        {
            contactGround = false; contactNx = 0; contactNy = -1; contactImpact = 0; contactBonk = 0;
            for (int it = 0; it < 2; it++)
                for (int i = 0; i < segs.Count; i++)
                {
                    var s = segs[i];
                    if (x < s.minx || x > s.maxx || y < s.miny || y > s.maxy) continue;
                    if (!CircleSeg(s, out float cnx, out float cny, out float pen)) continue;
                    x += cnx * pen; y += cny * pen;
                    float vn = vx * cnx + vy * cny;
                    if (vn < 0)
                    {
                        bool wall = Mathf.Abs(cny) < 0.5f; float e = wall && vn < -160 ? 0.35f : 0;
                        vx -= cnx * vn * (1 + e); vy -= cny * vn * (1 + e);
                        if (wall && vn < -160) contactBonk = Mathf.Max(contactBonk, -vn); else contactImpact = Mathf.Max(contactImpact, -vn);
                    }
                    if (cny < -0.5f) { contactGround = true; contactNx = cnx; contactNy = cny; }
                }
        }
    }
}
