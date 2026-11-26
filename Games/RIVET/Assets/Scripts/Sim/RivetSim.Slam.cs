using UnityEngine;

namespace Rivet.Sim
{
    // Ground Slam (minimum version, 2026-10-17): in mid-air, press F / (Y) and Rivet drives straight down; when he hits the
    // ground a shockwave runs SLAM_REACH either way along it. Like a Static Burst it destroys any Scamper it reaches
    // (minor enemies die to one hit) and takes one red hexagon off a Heavy Loader. Slamming down onto a Scamper
    // destroys it too, and he carries on down. Bought at the Level 4 bay (canSlam); Rivet also has it wherever he has
    // his Static Burst (the sandbox). In Deep Storage it wrecks Rollers, pops low Sparkers, breaks hatches and snaps the
    // Watcher's tentacles at their joints.
    public partial class RivetSim
    {
        public const float SLAM_VY = 1150, SLAM_REACH = 130, SLAM_DY = 70;

        public bool canSlam;
        public bool SlamAvailable => canSlam || canBurst;
        public bool slamming;
        bool slamReq;

        // Requests the dive; SlamStart ignores it unless he's in mid-air.
        public void PressSlam() { if (SlamAvailable) slamReq = true; }

        // Called on the frame the F / (Y) button goes down (Matt, 2026-10-30: jump, then Y slams). In mid-air, off a
        // chain, with the Slam owned, it's a Ground Slam; anywhere else it's a Static Burst.
        public void PressAction()
        {
            if (SlamAvailable && !grounded && coyote <= 0 && chain == null) PressSlam();
            else PressBurst();
        }

        // Before gravity: start the dive.
        void SlamStart()
        {
            if (!slamReq) return;
            slamReq = false;
            if (slamming || grounded || coyote > 0 || chain != null || infuse > 0 || exiting > 0) return;
            slamming = true; vy = SLAM_VY; vx *= 0.25f;
            jumping = false; gliding = false; glideArmed = false; power = 1.5f;
            events.Add(SimEvent.Slam);
        }

        // After collision: hold the dive until he lands, then the shockwave.
        void SlamStep()
        {
            if (!slamming) return;
            if (!grounded) { vy = Mathf.Max(vy, SLAM_VY * 0.9f); vx *= 0.9f; return; }
            slamming = false; squash = 1; power = 1.6f;
            events.Add(SimEvent.SlamLand);
            float feet = y + R;
            foreach (var s in scampers)
                if (s.state is ScamperState.Wander or ScamperState.Sense or ScamperState.Chase or ScamperState.Leap or ScamperState.Down
                    && Mathf.Abs(s.x - x) < SLAM_REACH + SCAMPER_HW && Mathf.Abs(s.y - feet) < SLAM_DY)
                    DestroyScamper(s);
            foreach (var l in loaders)
            {
                if (l.destroyed) continue;
                if (l.def.mega) { SlamMega(l, feet); continue; }   // a Mega Loader takes a Slam only on its head, while stunned
                float gap = Mathf.Max(0, Mathf.Abs(l.x - x) - LOADER_HW);
                if (gap < SLAM_REACH && Mathf.Abs(l.def.y - feet) < SLAM_DY) HitLoader(l);
            }
            foreach (var b in bots)
                if (Vector2.Distance(b.pos, new Vector2(x, feet)) < SLAM_REACH)
                { b.downT = BOT_DOWN_TIME; b.hits++; events.Add(SimEvent.BotDown); }
            SlamWatcher(feet);
            SlamSentries(feet);
            SlamFlingers(feet);
        }
    }
}
