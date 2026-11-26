using UnityEngine;

namespace Rivet.Sim
{
    // The Mega Loader (Matt, 2026-11-09): the city's Heavy Loader mini-boss, about 43% larger (scaled down 5% in v0.13.2) than the warehouse Loader, with
    // everything the Heavy Loader does (wander, sense, haymaker smash) plus the SPIN SLASH.
    //
    //   Spin slash. When it senses Rivet from further than SPIN_MIN_DIST (and the attack has cooled down) it plants itself,
    //   flings its arms out and starts to spin up for SPIN_WIND s: the telegraph (the model winds up to a blur, the optic goes
    //   red, a red lane lights up the floor along the path, claws throw sparks). Then it rushes along the strip at SPIN_SPEED
    //   to the strip's end on Rivet's side, the edge of the arena. The spinning claws sweep the band SPIN_ARMS_LO..SPIN_ARMS_HI px
    //   above the floor, SPIN_REACH px either side of it: Rivet in that band loses a hexagon (a Shield blocks it);
    //   Rivet hugging the floor rolls under the blades. The body itself is solid and shoves him along ahead of it. It cannot
    //   be hurt while it spins.
    //   At the edge it stops and RECALIBRATES for SPIN_RECAL s (head lolling, servos stuttering): the window to act.
    //
    //   Beating it (Matt, v0.13.2): a Ground Slam within slam range (on its head or on the floor beside it) takes
    //   MEGA_SLAM_DAMAGE (half a hexagon) off its MEGA_HEX hexagons whenever it is not spinning. A Static Burst never hurts it; while it
    //   is recalibrating it stubs it for MEGA_STUB s (a stunned one is jolted awake by a Slam). Otherwise the Burst is deflected.
    //   Retuning: every number is a constant here or on LoaderDef.mega; Levels.MegaLoader* place it.
    public partial class RivetSim
    {
        public const float MEGA_SCALE = 1.425f, MEGA_HW = LOADER_HW * MEGA_SCALE, MEGA_H = 190;   // 5% smaller than the first 1.5x (Matt, v0.13.2) so a double jump clears it more easily
        public const float MEGA_HEX = 3, MEGA_SLAM_DAMAGE = 0.5f;
        public const float MEGA_SENSE = 700, MEGA_STUB = 4.5f, MEGA_HEAD_DX = 40, MEGA_HEAD_DY = 45, MEGA_JOLT = 0.8f;
        public const float SPIN_WIND = 1.3f, SPIN_SPEED = 430, SPIN_REACH = 170, SPIN_ARMS_LO = 60, SPIN_ARMS_HI = 190;
        public const float SPIN_RECAL = 3.5f, SPIN_COOL = 5f, SPIN_MIN_DIST = 300;

        // Can the Mega Loader take a hit now? Only while stunned.
        public static bool MegaStunned(Loader l) => l.def.mega && !l.destroyed && l.downT > 0;

        public bool MegaDead   // true when there is none (a level without one never locks its exit) or every one is down
        {
            get
            {
                foreach (var l in loaders) if (l.def.mega && !l.destroyed) return false;
                return true;
            }
        }

        // The spin attack's states; returns 0 when the normal Heavy Loader logic should run this step, 1 when handled, 2 if Rivet died.
        int MegaStep(Loader l, float dt)
        {
            l.spinCool = Mathf.Max(0, l.spinCool - dt);
            switch (l.state)
            {
                case LoaderState.SpinWind:
                    l.t += dt; l.spin = Mathf.Min(1, l.t / SPIN_WIND);
                    if (l.t >= SPIN_WIND) { l.state = LoaderState.SpinRush; l.t = 0; events.Add(SimEvent.MegaSpinRush); }
                    return 1;

                case LoaderState.SpinRush:
                {
                    l.t += dt; l.spin = 1;
                    float nx = Mathf.Clamp(l.x + l.spinDir * SPIN_SPEED * dt, l.def.x0, l.def.x1);
                    l.walkDist += Mathf.Abs(nx - l.x); l.moving = true; l.x = nx;
                    if (SpinHitsRivet(l) && Hurt(LOADER_DAMAGE, l.x)) return 2;
                    bool atEnd = (l.spinDir > 0 && l.x >= l.def.x1 - 0.5f) || (l.spinDir < 0 && l.x <= l.def.x0 + 0.5f);
                    if (atEnd) { l.state = LoaderState.Recal; l.t = 0; l.recalT = SPIN_RECAL; events.Add(SimEvent.MegaRecal); }
                    return 1;
                }

                case LoaderState.Recal:
                    l.t += dt; l.spin = Mathf.MoveTowards(l.spin, 0, dt * 2.5f);
                    l.recalT -= dt;
                    if (l.recalT <= 0) MegaRecover(l);
                    return 1;

                case LoaderState.Wander:
                case LoaderState.Idle:
                case LoaderState.Sense:
                case LoaderState.Converge:
                    l.spin = Mathf.MoveTowards(l.spin, 0, dt * 2.5f);
                    if (l.spinCool <= 0 && RivetSensable && Mathf.Abs(y - (l.def.y - 18)) < 220)
                    {
                        float d = Mathf.Abs(x - l.x);
                        if (d > SPIN_MIN_DIST && d < MEGA_SENSE)
                        {
                            l.state = LoaderState.SpinWind; l.t = 0; l.target = -2;
                            l.spinDir = x >= l.x ? 1 : -1; l.dir = l.spinDir;
                            events.Add(SimEvent.MegaSpinWind);
                            return 1;
                        }
                    }
                    return 0;
            }
            return 0;
        }

        void MegaRecover(Loader l)
        {
            l.state = LoaderState.Wander; l.t = 0; l.legT = 0; l.target = -2;
            l.dir = -l.spinDir; l.spinCool = SPIN_COOL; l.senseCool = 1f;
        }

        // The claws sweep a disc at shoulder height; the band is clear of the floor, so rolling under it is safe.
        bool SpinHitsRivet(Loader l)
        {
            if (!RivetSensable || hurtT > 0) return false;
            if (Mathf.Abs(x - l.x) > SPIN_REACH + R) return false;
            float top = l.def.y - SPIN_ARMS_HI, bottom = l.def.y - SPIN_ARMS_LO;
            if (!(y + R > top && y - R < bottom)) return false;
            if (ShieldOn) { vx = Mathf.Sign(x - l.x) * 420; vy = Mathf.Min(vy, -320); events.Add(SimEvent.ShieldBlock); return false; }
            return true;
        }

        // A Static Burst reaches it: stubs it if it is recalibrating or already stunned, otherwise it shrugs it off.
        void BurstMega(Loader l)
        {
            if (l.state == LoaderState.Recal || l.downT > 0)
            {
                l.state = LoaderState.Recal; l.downT = MEGA_STUB; l.hits++; l.spin = 0;
                events.Add(SimEvent.LoaderDown);
            }
            else events.Add(SimEvent.MegaDeflect);
        }

        // A Slam landed (Matt, v0.13.2: the fight was too hard): it hurts the Mega Loader whenever it is within slam range,
        // on its head or on the floor beside it, no stun needed. Only the spinning blades protect it. Half a hexagon each.
        void SlamMega(Loader l, float feet)
        {
            if (l.state == LoaderState.SpinRush || l.state == LoaderState.SpinWind) return;
            float gap = Mathf.Max(0, Mathf.Abs(x - l.x) - l.Hw);
            if (gap > SLAM_REACH) return;
            if (feet < l.def.y - l.H - MEGA_HEAD_DY || feet > l.def.y + SLAM_DY) return;
            l.hits++; l.hp = Mathf.Max(0, l.hp - MEGA_SLAM_DAMAGE);
            events.Add(SimEvent.MegaHit);
            if (l.hp <= 0) { l.destroyed = true; l.downT = 0; events.Add(SimEvent.LoaderDestroyed); }
            else if (l.downT > 0) l.downT = Mathf.Min(l.downT, MEGA_JOLT);   // a stunned one is jolted awake
        }
    }
}
