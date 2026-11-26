using System;
using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Sim
{
    public enum SimEvent { Jump, DoubleJump, Land, HardLand, Bonk, Orb, Checkpoint, Die, AcidDeath, Dud, InfuseStart, SkillUnlocked, NotEnoughOrbs, ExitLockedBuzz, ExitStart, LevelDone, CatwalkCreak, CatwalkCollapse, LiftClank, Magnetize, Latch, Release, ChainBonk, ExitPop, BayDrain, BayOpen,
        WallJump, GlideStart, ShieldOn, ShieldOff, ShieldBlock, Burst, BotDown, BotUp, TurretFire,
        LoaderSense, LoaderSmash, LoaderDown, LoaderUp, OrbSmashed,
        ScamperSense, ScamperLeap, ScamperCling, ScamperShaken, ScamperStomp, ScamperFlee, Overwhelmed, TremorStart, TremorEnd, DebrisLoose, DebrisCrash,
        Hurt, GameOver, Slam, SlamLand, LoaderDestroyed, ScamperDestroyed, ScamperDrop, ScamperAlert, LookoutLock, LookoutAlarm, ScamperWarn,
        SentrySense, RollerCharge, RollerFire, SparkerLaunch, SparkerLock, SparkerDive, SparkerBurst, SentryDestroyed, HatchBreak,
        WatcherWakes, LashRear, LashStrike, EyeBlastCharge, EyeBlastFire, TentacleHit, TentacleSnap, WatcherDestroyed, WatcherCrash, TeleporterOn, GateSink, GateRise,
        FlingerSense, FlingerWindup, FlingerThrow, RubbleBurst, FlingerDestroyed,
        MegaSpinWind, MegaSpinRush, MegaRecal, MegaHit, MegaDeflect }

    public enum JumpSource { Key, Up, PadA }

    public struct SimInput
    {
        public int move;          // -1, 0, 1 (left/right)
        public int climb;         // -1 up, 0, 1 down
        public bool jumpHeld;     // Space / Z
        public bool upHeld;       // Up / W (doubles as jump off a chain-free surface)
        public bool padAHeld;
        public bool magKeyHeld;   // X / Shift
        public bool padXHeld;
        public bool glideHeld;    // G / right trigger (Glide)
        public bool shieldHeld;   // C / left trigger (Shield)
    }

    // Deterministic port of the prototype's player physics (Docs/Rivet_ The Abandoned Warehouse.html, update/collide).
    // Units are prototype pixels, y down, fixed 1/120 s steps, so every tuned number in the design spec applies as-is.
    // Not yet ported: chains/magnetism.
    public partial class RivetSim
    {
        public const float R = 18, G = 1900, JUMP = 700, ACC = 1500, AIR = 950, MAXV = 380, FRIC = 900, STEP = 1f / 120f;
        public const float ACC_START = 1000, ACC_CREEP = 110, MAXV_HELD = 520, HOLD_FULL = 3f;
        public const float DEATH_Y = 880, TOX = 545, EXIT_T = 1.6f, EXIT_W = 72, EXIT_H = 112;
        public const float CATWALK_SHAKE = 0.55f, CATWALK_RETURN = 5f;

        public struct Seg { public float ax, ay, bx, by, minx, maxx, miny, maxy; }

        public class Orb { public Vector2 pos; public bool got, smashed; }   // smashed: destroyed by a Corrupted Robot
        public class Checkpoint { public Vector2 pos; public bool active; }

        public enum CatwalkState { Ok, Shaking, Falling, Gone }
        public class Catwalk
        {
            public CatwalkDef def; public CatwalkState state; public float t, dy, vy, rot, rotDir;
            public float x => def.x; public float y => def.y; public float w => def.w; public bool rotting => def.rotting;
        }

        public class Lift
        {
            public LiftDef def; public float y, prevY, dy;
            public float x => def.x; public float w => def.w;
            public bool Dips => Mathf.Max(def.y0, def.y1) > TOX;
        }

        // Pendulum chain. theta is the swing angle from vertical (positive swings right), d is where Rivet hangs.
        public class Chain
        {
            public ChainDef def; public float theta, omega, d, seed;
            public float x => def.x; public float len => def.len; public float ay => def.ay;
            public Vector2 End => new(def.x + def.len * Mathf.Sin(theta), def.ay + def.len * Mathf.Cos(theta));
        }

        public readonly LevelDef level;
        public readonly List<Seg> segs = new();
        public readonly List<Chain> chains = new();
        public readonly List<Orb> orbs = new();
        public readonly List<Checkpoint> checkpoints = new();
        public readonly List<Catwalk> catwalks = new();
        public readonly List<Lift> lifts = new();
        public readonly List<SimEvent> events = new();

        // Player state (names follow the prototype's `p` object)
        public float x, y, vx, vy, angle, spin, nx, ny = -1, coyote, jumpBuf, squash, prevY, power = 0.3f, infuse, exiting;
        public bool grounded, jumping, canJump = true, canMagnet, canDouble, usedDouble, gone;
        public Lift onElev;
        public float lastImpact; // speed into the ground on the last step (drives the landing thud)
        public Chain chain, lastChain;
        public float magnetT, regrab, magReq;
        public bool magHeld, releaseReq, padJump;
        public bool MagnetOn => chain == null && !grounded && (magnetT > 0 || magHeld);

        public int wallet;
        public int deaths;
        public float runTime, liftClock, chainClock;
        public bool cubbyUsed;
        // The charging bay starts dormant and open (Matt, v0.8.8). While Rivet is inside it his orbs drain one at a
        // time into the meter beside it and the bay powers up with the meter; if he runs out, it keeps what it has
        // until he comes back with more. When the meter is full the bay is fully active (bayOpen) and charges him.
        public bool bayOpen, bayDraining, inBay;
        public int bayDrained;
        float bayDrainT;
        public float BayFill => level.cubby == null || level.cubby.cost <= 0 ? 1 : (float)bayDrained / level.cubby.cost;
        public float BayDrainInterval => level.cubby == null ? 0 : Mathf.Clamp(1.8f / Mathf.Max(1, level.cubby.cost), 0.05f, 0.3f);
        public Checkpoint cp;
        public float bayMsg, skillMsg;
        public string skillName = "jump";

        int holdDir; float holdT, dudCool, bayMsgCool;
        bool contactGround; float contactNx, contactNy = -1, contactImpact, contactBonk; Lift contactElev;

        public RivetSim(LevelDef def, int startingWallet, bool canMagnet = false, bool canDouble = false, bool canGlide = false)
        {
            level = def;
            wallet = startingWallet;
            BuildSegments();
            foreach (var c in def.cells) orbs.Add(new Orb { pos = c });
            foreach (var c in def.checkpoints) checkpoints.Add(new Checkpoint { pos = c });
            for (int k = 0; k < def.catwalks.Count; k++)
                catwalks.Add(new Catwalk { def = def.catwalks[k], rotDir = (k % 2 == 0 ? -1 : 1) * (0.6f + 0.6f * Frac(k * 0.618f)) });
            foreach (var l in def.lifts) lifts.Add(new Lift { def = l, y = l.y0, prevY = l.y0 });
            for (int k = 0; k < def.chains.Count; k++)
                chains.Add(new Chain { def = def.chains[k], theta = 0.05f * Mathf.Sin(k * 1.7f), d = def.chains[k].len, seed = k * 2.3f });
            canJump = !def.noJump;
            this.canMagnet = canMagnet;
            this.canDouble = canDouble;
            this.canGlide = canGlide;
            cp = checkpoints[0]; cp.active = true;
            SpawnAt(cp);
            // nothing to pay for: no bay, a free one, or a power Rivet already has
            bayOpen = def.cubby == null || def.cubby.cost <= 0 || HasSkill(def.cubby.grants);
            InitPowers(def);
            mortal = !def.challenge;   // Challenge Mode is timed, not survived
            resetAll = false;
        }

        static float Frac(float v) => v - Mathf.Floor(v);

        void BuildSegments()
        {
            var polys = new List<Vector2[]>(level.polys);
            foreach (var r in level.ramps) polys.Add(r.Points);
            foreach (var v in level.vehicles) polys.Add(v.Points);
            foreach (var c in level.crates)
                if (!IsGateSlot(level, c)) polys.Add(new[] { new Vector2(c.x, c.y + c.height), new Vector2(c.x, c.y), new Vector2(c.x + c.width, c.y), new Vector2(c.x + c.width, c.y + c.height) });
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

        public bool HasSkill(string k) => k switch { "jump" => canJump, "magnet" => canMagnet, "double" => canDouble, "glide" => canGlide, "slam" => canSlam, "watcher" => WatcherDead, "megaloader" => MegaDead, "hexagon" => HexMax >= 4, "hexagon6" => HexMax >= 6, "glide5" => GlideMax >= 5, _ => true };
        public bool ExitLocked => !string.IsNullOrEmpty(level.requires) && !HasSkill(level.requires);

        public void SpawnAt(Checkpoint c)
        {
            x = c.pos.x; y = c.pos.y - R - 1; vx = vy = 0; spin = 0; grounded = false; jumping = false; spawnGrace = SCAMPER_GRACE;
            // a checkpoint left below a floor that was raised or moved (Matt's saved Level 6 edit put the start floor 28 px
            // above its checkpoint, v0.9.7): he'd start inside it and drop through, every respawn. Lift him onto it instead.
            for (int k = 0; k < 150 && InSolid(x, y + R - 1); k++) y -= 2;
            coyote = 0; jumpBuf = 0; onElev = null; power = 0.3f; usedDouble = false; exiting = 0; gone = false;
            chain = null; magnetT = 0; magHeld = false; releaseReq = false; regrab = 0; magReq = 0;
            ResetPowers();
        }

        // Whether a point lies inside the level's solid ground (its polygons, ramps and crates).
        public bool InSolid(float px, float py)
        {
            foreach (var pts in level.polys) if (InPoly(pts, px, py)) return true;
            foreach (var r in level.ramps) if (InPoly(r.Points, px, py)) return true;
            foreach (var c in level.crates) if (!IsGateSlot(level, c) && c.Contains(new Vector2(px, py))) return true;
            return false;
        }

        static bool InPoly(Vector2[] pts, float px, float py)
        {
            bool inside = false;
            for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
                if ((pts[i].y > py) != (pts[j].y > py) && px < (pts[j].x - pts[i].x) * (py - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x)
                    inside = !inside;
            return inside;
        }

        // Called on the frame a jump button goes down (the prototype sets this from the keydown event).
        // On a chain, Space/Z or pad A let go instead.
        public void PressJump(JumpSource src = JumpSource.Key)
        {
            if (chain != null) { if (src != JumpSource.Up) releaseReq = true; return; }
            jumpBuf = 0.13f; padJump = src == JumpSource.PadA;
        }

        // Called on the frame X / Shift / pad X goes down.
        public void PressMagnet() { if (chain == null) magReq = 0.13f; }

        bool JumpHeld(in SimInput i) => i.jumpHeld || (i.upHeld && chain == null) || i.padAHeld;
        // Before Double Jump is owned, holding jump in mid-air also keeps the field on.
        bool MagnetHeld(in SimInput i) => i.magKeyHeld || ((i.jumpHeld || (i.upHeld && chain == null)) && !canDouble) || i.padXHeld;

        public void Step(float dt, SimInput inp)
        {
            if (exiting > 0) { ExitStep(dt); return; }
            if (gone || defeated) return;
            runTime += dt;
            hurtT = Mathf.Max(0, hurtT - dt);
            spawnGrace = Mathf.Max(0, spawnGrace - dt);
            UpdateLifts(dt);
            PowerInput(dt, inp);
            if (onElev != null) y += onElev.dy; // ride the lift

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
                    switch (cubby.grants) { case "magnet": canMagnet = true; break; case "double": canDouble = true; break; case "glide": canGlide = true; break; case "slam": canSlam = true; break; case "hexagon": HexMax += 1; break; case "hexagon6": HexMax += 1; break; case "glide5": GlideMax = 5; break; default: canJump = true; break; }   // hexagon: the Threshold's free bay adds a fourth (and heals him)
                    skillName = cubby.grants; cubbyUsed = true; skillMsg = 4.5f; events.Add(SimEvent.SkillUnlocked);
                }
            }
            else if (cubby != null && !cubbyUsed && !HasSkill(cubby.grants))
            {
                inBay = x > cubby.x0 + 22 && x < cubby.x1 + R && y > cubby.top && y - R < cubby.floor;
                if (bayOpen)
                {
                    if (inBay) { infuse = 2.3f; bayMsg = 0; events.Add(SimEvent.InfuseStart); }
                }
                else if (inBay && wallet > 0)
                {
                    // a steady stream of orbs into the meter while he stays inside
                    if (!bayDraining) { bayDraining = true; bayDrainT = 0; bayMsg = 0; }
                    bayDrainT += dt;
                    float every = BayDrainInterval;
                    while (bayDrainT >= every && bayDrained < cubby.cost && wallet > 0)
                    {
                        bayDrainT -= every; wallet--; bayDrained++;
                        events.Add(SimEvent.BayDrain);
                    }
                    if (bayDrained >= cubby.cost) { bayOpen = true; bayDraining = false; events.Add(SimEvent.BayOpen); }
                }
                else
                {
                    bayDraining = false;
                    // inside with nothing left to give: it stays part-charged until he brings more
                    if (inBay && bayMsgCool <= 0) { bayMsg = 3; bayMsgCool = 1.2f; events.Add(SimEvent.NotEnoughOrbs); }
                }
            }
            bayMsgCool = Mathf.Max(0, bayMsgCool - dt);
            regrab = Mathf.Max(0, regrab - dt);

            if (chain != null) ChainStep(dt, input, inp);
            else
            {
            if (!canJump && jumpBuf > 0 && coyote > 0 && infuse <= 0)
            {
                jumpBuf = 0;
                if (dudCool <= 0) { events.Add(SimEvent.Dud); dudCool = 0.4f; }
            }
            if (!CanJumpFree && jumpBuf > 0 && infuse <= 0)
            {
                // a Scamper on him: no jump of any kind (Matt); the press fizzles
                jumpBuf = 0;
                if (dudCool <= 0) { events.Add(SimEvent.Dud); dudCool = 0.4f; }
            }
            jumpBuf -= dt;
            coyote = grounded ? 0.1f : coyote - dt;
            if (canJump && jumpBuf > 0 && coyote > 0)
            {
                float lift = onElev != null ? Mathf.Min(0, onElev.dy / dt) : 0;
                vy = Mathf.Min(vy, 0) - JUMP + lift * 0.6f; vx += nx * 120;
                grounded = false; coyote = 0; jumpBuf = 0; jumping = true; onElev = null; power = 1.4f;
                events.Add(SimEvent.Jump); glideArmed = true; gliding = false;
            }
            TryWallJump();
            SlamStart();
            if (jumpBuf > 0 && coyote <= 0 && canDouble && !usedDouble && infuse <= 0)
            {
                usedDouble = true; jumpBuf = 0; vy = -JUMP * 0.85f; jumping = true; power = 1.6f; squash = 0.5f; glideArmed = true; gliding = false;
                events.Add(SimEvent.DoubleJump);
            }
            // magnetism: a magnet press (or, before Double Jump, a jump press) in mid-air energises the field
            bool wantMag = magReq > 0 || (jumpBuf > 0 && !padJump && !canDouble);
            if (wantMag && coyote <= 0 && canMagnet && chains.Count > 0 && infuse <= 0)
            {
                if (magReq <= 0) jumpBuf = 0;
                magReq = 0; magnetT = 0.45f; magHeld = true; power = 1.4f;
                events.Add(SimEvent.Magnetize);
            }
            magReq = Mathf.Max(0, magReq - dt);
            if (magHeld && !MagnetHeld(inp)) magHeld = false;
            magnetT = Mathf.Max(0, magnetT - dt);

            if (jumping && !JumpHeld(inp) && vy < -220) { vy *= 0.5f; jumping = false; }

            if (grounded)
            {
                float tx = -ny, ty = nx; float vt = vx * tx + (onElev != null ? 0 : vy * ty);
                float slow = ScamperSpeedMul;   // Scampers on the pile weigh Rivet down
                if (input != 0)
                {
                    float cap = (MAXV + (MAXV_HELD - MAXV) * Mathf.Min(1, holdT / HOLD_FULL)) * slow;
                    float sp = input * vt;
                    float a = sp < 0 ? ACC * 1.8f : sp < MAXV * slow ? ACC_START : sp < cap ? ACC_CREEP : 0;
                    if (slow < 1 && sp > cap) a = -FRIC;
                    float uphill = -ty * input; if (uphill > 0 && sp >= 0 && sp < cap) a += G * uphill * 0.95f;
                    vx += tx * input * a * dt; vy += ty * input * a * dt;
                }
                else if (vt != 0)
                {
                    float dv = -Mathf.Sign(vt) * Mathf.Min(Mathf.Abs(vt), FRIC * dt);
                    vx += tx * dv; vy += ty * dv;
                }
            }
            else if (input != 0 && input * vx < MAXV * ScamperSpeedMul && wallLock <= 0) vx += input * AIR * dt;

            vy = Mathf.Min(vy + G * dt, 1150);
            GlideAndSlide(dt, input, inp);
            if (Stuck) vx = 0;   // pinned under three or more Scampers
            prevY = y;
            x += vx * dt; y += vy * dt;
            // chain levels have a roof truss Rivet can bonk on
            if (chains.Count > 0 && y < level.roof + 40 + R + 14)
            {
                y = level.roof + 40 + R + 14;
                if (vy < 0) { vy *= -0.2f; events.Add(SimEvent.ChainBonk); }
            }

            bool was = grounded;
            Collide();
            grounded = contactGround; nx = contactNx; ny = contactNy;
            onElev = contactGround ? contactElev : null;
            AfterContact();
            SlamStep();
            lastImpact = contactImpact;
            if (onElev != null) vy = 0;
            if (grounded)
            {
                jumping = false; usedDouble = false;
                float vt = vx * -ny + (onElev != null ? 0 : vy * nx); spin = vt / R;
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
                float pvy = onElev != null ? 0 : vy;
                float spd = Mathf.Sqrt(vx * vx + pvy * pvy);
                bool moving = !grounded || spd > 25 || input != 0;
                float target = moving ? (grounded ? 0.72f + 0.28f * Mathf.Min(1, spd / MAXV) : 1.0f) : 0.3f;
                float rate = target > power ? 9 : 2.2f;
                power += (target - power) * (1 - Mathf.Exp(-dt * rate));
            }
            squash = Mathf.Max(0, squash - dt * 5);
            if (MagnetOn) TryLatch();
            }

            UpdateChains(dt);
            UpdateCatwalks(dt);

            foreach (var o in orbs)
                if (!o.got && !o.smashed && Vector2.Distance(new Vector2(x, y), o.pos) < R + 10) { o.got = true; wallet++; events.Add(SimEvent.Orb); }
            if (edgeReset && grounded && onElev == null && chain == null && !InToxicSpan(x) && y < DEATH_Y - 200) { safeX = x; safeY = y + R; haveSafe = true; }
            foreach (var c in checkpoints)
                if (!c.active && Mathf.Abs(x - c.pos.x) < 36 && Mathf.Abs(y - (c.pos.y - 30)) < 70) { c.active = true; cp = c; cpHealth = health; events.Add(SimEvent.Checkpoint); }

            float ex = level.exit.x, ey = level.exit.y;
            if (ExitLocked && x > ex - R && x < ex + EXIT_W + R && y > ey - EXIT_H && y < ey)
            {
                if (dudCool <= 0) { events.Add(SimEvent.ExitLockedBuzz); dudCool = 0.45f; }
            }
            if (!ExitLocked && x > ex + 14 && x < ex + EXIT_W - 14 && y > ey - EXIT_H && y < ey)
            {
                exiting = EXIT_T; chain = null; events.Add(SimEvent.ExitStart); return;
            }
            if (UpdateThreats(dt) || UpdateLoaders(dt) || UpdateFlingers(dt) || UpdateScampers(dt) || UpdateTremors(dt) || UpdateSentries(dt) || UpdateWatcher(dt)) return;
            foreach (var t in level.toxic)
                if (x > t.x && x < t.y && y + R * 0.3f > t.z) { Fall(true); return; }
            if (y > DEATH_Y) Fall(false);
        }

        void UpdateLifts(float dt)
        {
            liftClock += dt;
            foreach (var e in lifts)
            {
                e.prevY = e.y;
                float ph = (1 - Mathf.Cos(2 * Mathf.PI * (liftClock / e.def.T + e.def.ph))) / 2;
                e.y = e.def.y0 + (e.def.y1 - e.def.y0) * ph; e.dy = e.y - e.prevY;
            }
        }

        void TryLatch()
        {
            foreach (var ch in chains)
            {
                if (ch == lastChain && regrab > 0) continue;
                var end = ch.End; float dx = end.x - ch.x, dy = end.y - ch.ay, l2 = dx * dx + dy * dy;
                float t = Mathf.Clamp01(((x - ch.x) * dx + (y - ch.ay) * dy) / l2);
                float cx = ch.x + dx * t, cy = ch.ay + dy * t;
                if (Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) < 36)
                {
                    ch.d = Mathf.Clamp(t * ch.len, 45, ch.len);
                    float tx = Mathf.Cos(ch.theta), ty = -Mathf.Sin(ch.theta);
                    ch.omega = Mathf.Clamp((vx * tx + vy * ty) / ch.d, -3.2f, 3.2f);
                    usedDouble = false; chain = ch; magnetT = 0; magHeld = false; releaseReq = false; jumping = false; grounded = false; onElev = null;
                    x = ch.x + ch.d * Mathf.Sin(ch.theta); y = ch.ay + ch.d * Mathf.Cos(ch.theta);
                    events.Add(SimEvent.Latch);
                    return;
                }
            }
        }

        void ChainStep(float dt, int input, in SimInput inp)
        {
            var ch = chain;
            int climb = inp.climb;
            if (climb != 0)
            {
                float nd = Mathf.Clamp(ch.d + climb * 150 * dt, 45, ch.len);
                if (nd != ch.d) { ch.omega *= ch.d / nd; ch.d = nd; }
            }
            float alpha = -(G / ch.d) * Mathf.Sin(ch.theta);
            if (input != 0)
            {
                bool along = Math.Sign(ch.omega) == input || Mathf.Abs(ch.omega) < 0.35f;
                alpha += input * (along ? 900 : 350) / ch.d;
            }
            ch.omega += alpha * dt; ch.omega *= Mathf.Exp(-dt * 0.1f);
            if (Mathf.Abs(ch.theta) > 1.05f && ch.theta * ch.omega > 0) ch.omega *= Mathf.Exp(-dt * 10);
            float prevT = ch.theta; ch.theta += ch.omega * dt;
            x = ch.x + ch.d * Mathf.Sin(ch.theta); y = ch.ay + ch.d * Mathf.Cos(ch.theta);
            foreach (var s in segs)
            {
                if (x < s.minx || x > s.maxx || y < s.miny || y > s.maxy) continue;
                if (CircleSeg(s.ax, s.ay, s.bx, s.by, out _, out _, out _))
                {
                    ch.theta = prevT; ch.omega *= -0.3f;
                    x = ch.x + ch.d * Mathf.Sin(ch.theta); y = ch.ay + ch.d * Mathf.Cos(ch.theta);
                    events.Add(SimEvent.ChainBonk);
                    break;
                }
            }
            vx = ch.d * ch.omega * Mathf.Cos(ch.theta); vy = -ch.d * ch.omega * Mathf.Sin(ch.theta);
            spin = ch.omega * 2; angle += spin * dt;
            power += (1.05f - power) * (1 - Mathf.Exp(-dt * 8));
            jumpBuf = 0; coyote = 0;
            if (releaseReq)
            {
                releaseReq = false; chain = null; lastChain = ch; regrab = 0.35f;
                vy -= 160; jumping = false; grounded = false; power = 1.4f; glideArmed = true;
                events.Add(SimEvent.Release);
            }
        }

        void UpdateChains(float dt)
        {
            chainClock += dt;
            foreach (var ch in chains)
            {
                if (ch == chain) continue;
                float leff = ch.len * 0.6f;
                ch.omega += (-(G / leff) * Mathf.Sin(ch.theta) + 0.25f * Mathf.Sin(chainClock * 0.7f + ch.seed)) * dt;
                ch.omega *= Mathf.Exp(-dt * 0.6f); ch.theta += ch.omega * dt;
            }
        }

        void UpdateCatwalks(float dt)
        {
            foreach (var cw in catwalks)
            {
                switch (cw.state)
                {
                    case CatwalkState.Shaking:
                        cw.t += dt;
                        if (cw.t > CATWALK_SHAKE) { cw.state = CatwalkState.Falling; cw.vy = 0; events.Add(SimEvent.CatwalkCollapse); }
                        break;
                    case CatwalkState.Falling:
                        cw.vy += G * 0.8f * dt; cw.dy += cw.vy * dt; cw.rot += cw.rotDir * dt;
                        if (cw.dy > 900) { cw.state = CatwalkState.Gone; cw.t = 0; }
                        break;
                    case CatwalkState.Gone:
                        cw.t += dt;
                        if (cw.t > CATWALK_RETURN) ResetCatwalk(cw);
                        break;
                }
            }
        }

        static void ResetCatwalk(Catwalk c) { c.state = CatwalkState.Ok; c.t = 0; c.dy = 0; c.vy = 0; c.rot = 0; }

        void ExitStep(float dt)
        {
            float before = exiting;
            exiting -= dt;
            if (before > EXIT_T / 2 && exiting <= EXIT_T / 2) events.Add(SimEvent.ExitPop); // halfway: Rivet blinks out
            float cx = level.exit.x + EXIT_W / 2, cy = level.exit.y - EXIT_H * 0.45f;
            float k = 1 - Mathf.Exp(-dt * 9);
            x = Mathf.Lerp(x, cx, k); y = Mathf.Lerp(y, cy, k); vx = vy = 0; spin += dt * 30; angle += spin * dt; power = 1.6f;
            if (exiting <= 0) { exiting = 0; gone = true; events.Add(SimEvent.LevelDone); }
        }

        bool InToxicSpan(float px) { foreach (var t in level.toxic) if (px > t.x - 40 && px < t.y + 40) return true; return false; }

        public void Die(bool acid = false)
        {
            if (exiting > 0) return;
            deaths++; events.Add(acid ? SimEvent.AcidDeath : SimEvent.Die);
            foreach (var c in catwalks) ResetCatwalk(c);
            SpawnAt(cp);
        }

        // Respawn at the last checkpoint without counting a fall (the R key).
        public void Restart()
        {
            foreach (var c in catwalks) ResetCatwalk(c);
            SpawnAt(cp);
        }

        bool CircleSeg(float ax, float ay, float bx, float by, out float cnx, out float cny, out float pen)
        {
            cnx = cny = pen = 0;
            float dx = bx - ax, dy = by - ay, l2 = dx * dx + dy * dy;
            float t = ((x - ax) * dx + (y - ay) * dy) / l2; t = t < 0 ? 0 : t > 1 ? 1 : t;
            float px = x - (ax + dx * t), py = y - (ay + dy * t); float d2 = px * px + py * py;
            if (d2 >= R * R || d2 == 0) return false;
            float d = Mathf.Sqrt(d2); cnx = px / d; cny = py / d; pen = R - d;
            return true;
        }

        void ApplyContact(float cnx, float cny, float pen, Lift elev)
        {
            x += cnx * pen; y += cny * pen;
            float ev = elev != null ? elev.dy / STEP : 0; // platform vertical velocity
            float rvx = vx, rvy = vy - ev;
            float vn = rvx * cnx + rvy * cny;
            if (vn < 0)
            {
                bool wall = Mathf.Abs(cny) < 0.5f; float e = wall && vn < -160 ? 0.35f : 0;
                vx -= cnx * vn * (1 + e); vy -= cny * vn * (1 + e);
                if (wall && vn < -160) contactBonk = Mathf.Max(contactBonk, -vn); else contactImpact = Mathf.Max(contactImpact, -vn);
            }
            if (Mathf.Abs(cny) < 0.5f && elev == null) contactWall = cnx > 0 ? 1 : -1;
            if (cny < -0.5f) { contactGround = true; contactNx = cnx; contactNy = cny; if (elev != null) contactElev = elev; }
        }

        // One-way platform top (catwalks, lift decks): only catches Rivet coming down from above.
        bool OneWay(float px, float py, float w, float prevSurf, out float cnx, out float cny, out float pen)
        {
            cnx = cny = pen = 0;
            if (x < px - R || x > px + w + R) return false;
            if (prevY + R > prevSurf + 6) return false;
            return CircleSeg(px, py, px + w, py, out cnx, out cny, out pen) && cny < -0.3f;
        }

        void Collide()
        {
            contactGround = false; contactNx = 0; contactNy = -1; contactImpact = 0; contactBonk = 0; contactElev = null; contactWall = 0;
            for (int it = 0; it < 2; it++)
            {
                for (int i = 0; i < segs.Count; i++)
                {
                    var s = segs[i];
                    if (x < s.minx || x > s.maxx || y < s.miny || y > s.maxy) continue;
                    if (CircleSeg(s.ax, s.ay, s.bx, s.by, out float cnx, out float cny, out float pen)) ApplyContact(cnx, cny, pen, null);
                }
                CollideHatches();
                CollideGates();
                foreach (var cw in catwalks)
                {
                    if (cw.state != CatwalkState.Ok && cw.state != CatwalkState.Shaking) continue;
                    if (vy < -1) continue;
                    if (OneWay(cw.x, cw.y, cw.w, cw.y, out float cnx, out float cny, out float pen))
                    {
                        ApplyContact(cnx, cny, pen, null);
                        if (cw.rotting && cw.state == CatwalkState.Ok) { cw.state = CatwalkState.Shaking; cw.t = 0; events.Add(SimEvent.CatwalkCreak); }
                    }
                }
                foreach (var e in lifts)
                {
                    if (onElev != e && vy - e.dy / STEP < -1) continue;
                    if (OneWay(e.x, e.y, e.w, Mathf.Max(e.y, e.prevY), out float cnx, out float cny, out float pen))
                    {
                        bool wasOn = onElev == e;
                        ApplyContact(cnx, cny, pen, e);
                        if (!wasOn && it == 0 && contactImpact > 250) events.Add(SimEvent.LiftClank);
                    }
                }
            }
        }
    }
}
