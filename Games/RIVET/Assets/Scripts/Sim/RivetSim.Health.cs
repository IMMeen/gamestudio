using UnityEngine;

namespace Rivet.Sim
{
    // Rivet's health (Matt, 2026-10-17): a row of green hexagons, three at the start of the game, more as it goes on
    // (Levels.HexagonsFor). Falling into a bottomless or acid pit, or being zapped by a trap (zapper, turret bolt,
    // falling debris, patrol bot), costs one hexagon. Enemies do their own damage: each Scamper on him drains 5% of a
    // hexagon a second (they stack), a Heavy Loader's smash takes a whole one and a Flinger's rubble half of one.
    // A pit still puts him back at the last checkpoint; any other hit knocks him back and gives a moment of grace.
    // With no hexagons left the run stops (defeated) and the game offers: resume from the checkpoint with the
    // hexagons he had when he reached it, restart the level, or go to the main menu.
    // Challenge Mode is timed, not survived: its levels aren't mortal, so every hazard just respawns him as before.
    public partial class RivetSim
    {
        public const float HEX_START = 3, PIT_DAMAGE = 1, TRAP_DAMAGE = 1, LOADER_DAMAGE = 1, FLINGER_DAMAGE = 0.5f;
        public const float SCAMPER_DRAIN = 0.05f;              // hexagons per second, per Scamper on the pile
        public const float HURT_GRACE = 1.2f, HURT_KNOCK_VX = 300, HURT_KNOCK_VY = 330;

        public bool mortal = true;
        public bool edgeReset;                                  // the city: a fall costs a hexagon (never the last) and puts him back on the edge he fell from
        float safeX, safeY; bool haveSafe;                      // the last solid ground he stood on (the city's edge reset)
        float hexMax = HEX_START;
        public float health = HEX_START, cpHealth = HEX_START, hurtT;
        public int hurts;                                       // hits taken (pit falls count in deaths)
        public bool defeated;                                   // out of hexagons: the run is over
        public bool Draining => clingers.Count > 0 && mortal && !defeated;

        // Setting the hexagon count fills them (a level starts at full health).
        public float HexMax { get => hexMax; set { hexMax = Mathf.Max(1, value); health = cpHealth = hexMax; } }

        // Takes damage from a hit at srcX. Returns true if that was the last of his health.
        public bool Hurt(float amount, float srcX)
        {
            if (exiting > 0 || gone || defeated) return false;
            if (!mortal) { Die(false); return true; }
            if (hurtT > 0) return false;
            health = Mathf.Max(0, health - amount);
            hurts++; hurtT = HURT_GRACE;
            events.Add(SimEvent.Hurt);
            if (health <= 1e-4f) { Defeat(); return true; }
            int dir = x > srcX ? 1 : x < srcX ? -1 : -(int)Mathf.Sign(vx == 0 ? 1 : vx);
            if (chain != null) { lastChain = chain; chain = null; regrab = 0.5f; }
            vx = dir * HURT_KNOCK_VX; vy = Mathf.Min(vy, -HURT_KNOCK_VY);
            grounded = false; onElev = null; jumping = false; gliding = false; slamming = false; squash = 0.6f;
            return false;
        }

        // A bottomless or acid pit: one hexagon, and back to the checkpoint if any are left.
        void Fall(bool acid)
        {
            if (!mortal) { Die(acid); return; }
            if (edgeReset && haveSafe)
            {
                // the city (Matt, 2026-11-09): a fall costs one hexagon but never the last, and puts him back on the edge he fell from
                health = Mathf.Max(Mathf.Min(health, 1f), health - PIT_DAMAGE);
                deaths++; events.Add(acid ? SimEvent.AcidDeath : SimEvent.Die); events.Add(SimEvent.Hurt);
                hurts++; hurtT = HURT_GRACE;
                foreach (var c in catwalks) ResetCatwalk(c);
                SpawnAt(new Checkpoint { pos = new Vector2(safeX, safeY) });
                return;
            }
            health = Mathf.Max(0, health - PIT_DAMAGE);
            if (health > 1e-4f) { Die(acid); return; }
            deaths++; events.Add(acid ? SimEvent.AcidDeath : SimEvent.Die);
            Defeat();
        }

        void Drain(float dt)
        {
            if (!Draining) return;
            health = Mathf.Max(0, health - SCAMPER_DRAIN * Mathf.Min(clingers.Count, SCAMPER_DRAIN_MAX) * dt);   // a heap of more than five drains no faster than five
            if (health <= 1e-4f) Defeat();
        }

        void Defeat()
        {
            health = 0; defeated = true;
            vx = vy = 0; spin = 0; power = 0; gliding = false; slamming = false; chain = null;
            events.Add(SimEvent.GameOver);
        }

        // Game over: start again from the last checkpoint with the health he had when he reached it. Everything is put
        // back as it was (enemies, bosses' hexagons, destroyed robots).
        public void ResumeFromCheckpoint()
        {
            defeated = false;
            health = cpHealth > 1e-4f ? cpHealth : hexMax;
            resetAll = true;
            foreach (var c in catwalks) ResetCatwalk(c);
            SpawnAt(cp);
            resetAll = false;
        }

        bool resetAll = true;   // the next reset also restores destroyed robots and bosses' health (start, resume)
    }
}
