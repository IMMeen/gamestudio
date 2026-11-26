using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // Per-level visual effects: orb pickup sparkle, bubbling and steaming acid, the charging bay's entrance field
    // and its charging sparks and arcs, and the exit field's shimmer and sparkle. Built with the level, removed with it.
    public class LevelEffects : MonoBehaviour
    {
        static readonly Color OrbCyan = new(0.55f, 0.92f, 1f), AcidGreen = new(0.45f, 1f, 0.3f), BayYellow = new(1f, 0.83f, 0.25f);

        ParticleSystem sparks;            // shared world-space burst emitter (orbs, charging)
        Material bayFieldMat, bayDoorMat, exitFieldMat;
        float bayDoorAlpha = 0;
        ParticleSystem baySparkle, exitSparkle;
        readonly List<LineRenderer> arcs = new();
        Cubby bay; Color bayColor;
        float bayActive;                  // eases the bay field up and down
        Vector2 exitPos;
        GameObject beam; Material beamMat; // teleport-out beam

        public static LevelEffects Build(LevelDef def, Transform parent, Color bayColor)
        {
            var go = new GameObject("Effects");
            go.transform.SetParent(parent, false);
            var fx = go.AddComponent<LevelEffects>();
            fx.sparks = Particles("Sparks", go.transform, Additive(), 600, worldSpace: true);
            foreach (var a in def.toxic) fx.Acid(a.x, a.y, a.z);
            if (def.cubby != null) fx.BuildBay(def.cubby, bayColor);
            fx.BuildExit(def.exit);
            fx.drips = Particles("Acid Drips", go.transform, Additive(), 400, worldSpace: true);
            var dm = fx.drips.main; dm.gravityModifier = 0.9f;
            var dr = fx.drips.GetComponent<ParticleSystemRenderer>();
            dr.renderMode = ParticleSystemRenderMode.Stretch; dr.velocityScale = 0.06f; dr.lengthScale = 1.5f;
            foreach (var b in def.barrels) fx.Barrel(b);
            fx.BuildImpactSystems();
            return fx;
        }

        // ---------------- leaking toxic barrels ----------------
        // Each drum weeps acid from a split low on its front: drops run down and fall into a glowing puddle at its foot.
        readonly List<(Vector3 hole, Material puddle, float phase)> barrels = new();
        ParticleSystem drips;

        void Barrel(Vector2 b)
        {
            float side = (b.x * 13 % 2) < 1 ? -1 : 1; // vary which side the split is on
            var hole = RivetSpace.ToWorld(b.x + side * 9, b.y - 16, 0.27f);
            var q = Quad("Acid Puddle", RivetSpace.ToWorld(b.x + side * 12, b.y - 1, 0.24f), new Vector2(0.62f, 0.26f));
            q.transform.localRotation = Quaternion.Euler(78, 0, 0); // lying nearly flat on the floor
            var m = Additive(); q.GetComponent<Renderer>().sharedMaterial = m;
            // a wet streak down the drum from the split
            var lr = new GameObject("Acid Streak").AddComponent<LineRenderer>();
            lr.transform.SetParent(transform, false);
            lr.useWorldSpace = true; lr.positionCount = 2; lr.SetPosition(0, hole); lr.SetPosition(1, RivetSpace.ToWorld(b.x + side * 10, b.y - 1, 0.27f));
            lr.widthCurve = AnimationCurve.Linear(0, 0.05f, 1, 0.03f);
            lr.sharedMaterial = Additive(); lr.sharedMaterial.SetColor("_BaseColor", new Color(0.7f, 1f, 0.45f, 0.95f));
            barrels.Add((hole, m, b.x * 0.37f));
        }

        void Update()
        {
            UpdateDecals();
            foreach (var (hole, puddle, phase) in barrels)
            {
                float pulse = 0.8f + 0.15f * Mathf.Sin(Time.time * 2.3f + phase) + 0.08f * Mathf.Sin(Time.time * 5.1f + phase * 2);
                puddle.SetColor("_BaseColor", new Color(AcidGreen.r, AcidGreen.g, AcidGreen.b, pulse));
                if (Random.value < Time.deltaTime * 9) Drip(hole + new Vector3(0, 0, -0.02f), 0.2f, 0.2f); // lands in the puddle
            }
        }

        void Drip(Vector3 at, float speed, float life)
        {
            drips.Emit(new ParticleSystem.EmitParams
            {
                position = at, velocity = new Vector3(Random.Range(-0.05f, 0.05f), -Random.Range(0, speed), 0),
                startColor = Color.Lerp(new Color(0.7f, 1f, 0.4f), Color.white, Random.value * 0.35f),
                startSize = Random.Range(0.04f, 0.07f), startLifetime = life * Random.Range(0.85f, 1.15f),
            }, 1);
        }

        // ---------------- lifts dripping as they rise out of the acid ----------------
        readonly Dictionary<int, float> liftWet = new();

        // i: the lift's index; submerged: its deck is under the acid; underside: world point under the deck's centre.
        public void UpdateLiftDrip(int i, bool submerged, Vector3 underside, float width)
        {
            liftWet.TryGetValue(i, out float wet);
            wet = submerged ? 1 : Mathf.Max(0, wet - Time.deltaTime / 3.5f); // drips thin out over a few seconds
            liftWet[i] = wet;
            if (submerged || wet <= 0) return;
            float rate = 90 * wet * wet * width;
            for (int n = 0; n < 4 && Random.value < rate * Time.deltaTime - n; n++)
                Drip(underside + new Vector3(Random.Range(-width / 2, width / 2), 0, Random.Range(-0.4f, 0.4f)), 0.1f, 0.55f);
        }

        // ---------------- orbs ----------------
        public void OrbCollected(Vector3 world)
        {
            Burst(world, 26, OrbCyan, 0.6f, 1.8f, 0.3f, 0.6f, 0.02f, 0.05f, gravity: 0.6f);
            var flash = new ParticleSystem.EmitParams { position = world + new Vector3(0, 0, -0.2f), startColor = Color.white, startSize = 0.6f, startLifetime = 0.15f, velocity = Vector3.zero };
            sparks.Emit(flash, 1);
        }

        void Burst(Vector3 at, int n, Color c, float vMin, float vMax, float lifeMin, float lifeMax, float sMin, float sMax, float gravity = 0, Vector3? toward = null)
        {
            for (int i = 0; i < n; i++)
            {
                var dir = Random.insideUnitSphere; dir.z *= 0.3f;
                var v = toward.HasValue ? (toward.Value - at) / Random.Range(lifeMin, lifeMax) : dir.normalized * Random.Range(vMin, vMax);
                var p = new ParticleSystem.EmitParams
                {
                    position = at + new Vector3(0, 0, -0.15f), velocity = v,
                    startColor = Color.Lerp(c, Color.white, Random.value * 0.4f),
                    startSize = Random.Range(sMin, sMax), startLifetime = Random.Range(lifeMin, lifeMax),
                };
                sparks.Emit(p, 1);
            }
        }

        // ---------------- acid: bubbles popping at the surface, and rising steam ----------------
        void Acid(float x0, float x1, float surf)
        {
            float w = (x1 - x0) / 100f;
            var center = RivetSpace.ToWorld((x0 + x1) / 2, surf - 3, -0.2f); // just above the surface, or the opaque acid hides them

            var bubbles = Particles("Acid Bubbles", transform, Additive(), Mathf.CeilToInt(40 * w), worldSpace: false);
            bubbles.transform.localPosition = center;
            var m = bubbles.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 1.0f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f); m.startColor = new Color(0.8f, 1f, 0.6f, 0.9f); // paler than the acid so they read against it
            var e = bubbles.emission; e.rateOverTime = 14 * w;
            var sh = bubbles.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(w * 0.96f, 1.2f, 0.02f); sh.rotation = new Vector3(-90, 0, 0); // rotated so particles leave upward
            // bubbles swell, then pop
            var sol = bubbles.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.3f), new Keyframe(0.8f, 1.2f), new Keyframe(1, 0)));
            bubbles.Play();

            var steam = Particles("Acid Steam", transform, AlphaBlend(), Mathf.CeilToInt(30 * w), worldSpace: false);
            steam.transform.localPosition = center;
            m = steam.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.55f); m.startColor = new Color(0.5f, 0.8f, 0.45f, 0.18f); // thinner, so chains read through it
            m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            e = steam.emission; e.rateOverTime = 6 * w;
            sh = steam.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(w * 0.9f, 1f, 0.02f); sh.rotation = new Vector3(-90, 0, 0);
            sol = steam.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.6f, 1, 2f));
            var col = steam.colorOverLifetime; col.enabled = true; col.color = Fade();
            var noise = steam.noise; noise.enabled = true; noise.strength = 0.15f; noise.frequency = 0.4f;
            steam.Play();
        }

        // ---------------- charging bay ----------------
        void BuildBay(Cubby cb, Color color)
        {
            bay = cb; bayColor = color;
            // the bay's shimmering yellow energy field over the whole alcove: dark while it's dormant, building with the
            // meter as Rivet's orbs drain into it, full when the meter is (Matt, v0.8.8). The door quad (the old energy
            // wall across the opening) only flashes as the bay comes fully alive.
            var q = Quad("Bay Field", RivetSpace.ToWorld((cb.x0 + cb.x1) / 2, (cb.top + cb.floor) / 2, -0.42f), new Vector2((cb.x1 - cb.x0) / 100f, (cb.floor - cb.top) / 100f));
            bayFieldMat = Additive(); bayFieldMat.SetTexture("_BaseMap", Streaks());
            q.GetComponent<Renderer>().sharedMaterial = bayFieldMat;
            var door = Quad("Bay Door", RivetSpace.ToWorld(cb.x0 + 3, (cb.top + cb.floor) / 2, -0.44f), new Vector2(0.1f, (cb.floor - cb.top) / 100f));
            bayDoorMat = Additive(); bayDoorMat.SetTexture("_BaseMap", Streaks());
            bayDoorMat.SetTextureScale("_BaseMap", new Vector2(0.25f, 1));
            door.GetComponent<Renderer>().sharedMaterial = bayDoorMat;
            baySparkle = Particles("Bay Sparkle", transform, Additive(), 60, worldSpace: false);
            baySparkle.transform.localPosition = RivetSpace.ToWorld((cb.x0 + cb.x1) / 2, (cb.top + cb.floor) / 2, -0.45f);
            Twinkle(baySparkle, new Vector3((cb.x1 - cb.x0) / 100f, (cb.floor - cb.top) / 100f, 0.05f), BayYellow, 0);
            for (int i = 0; i < 3; i++)
            {
                var lr = new GameObject("Charge Arc").AddComponent<LineRenderer>();
                lr.transform.SetParent(transform, false);
                lr.useWorldSpace = true; lr.positionCount = 8; lr.widthMultiplier = 0.018f;
                lr.sharedMaterial = Additive(); lr.sharedMaterial.SetColor("_BaseColor", new Color(color.r, color.g, color.b, 0.9f));
                lr.enabled = false;
                arcs.Add(lr);
            }
        }

        // fill: the meter (0 dormant .. 1 full); charging: the 2.3 s infusion is running; used: he has the power.
        // Returns how alive the bay is (0..1) for the frame glow and light.
        public float UpdateBay(bool inside, bool charging, bool used, float fill, Vector3 rivetWorld)
        {
            if (bay == null) return 0;
            // dormant: nothing; powering up: a weak, unsteady field that grows with the meter; full: a strong shimmer;
            // spent (after charging him): a faint glow
            bool full = fill >= 1;
            float target = used && !charging ? 0.12f : full ? 1f : fill * 0.55f;
            if (!full && fill > 0) target *= 0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 6, 0.3f) + (Mathf.PerlinNoise(Time.time * 13, 2) > 0.8f ? -0.3f : 0);
            bayActive = Mathf.MoveTowards(bayActive, target, Time.deltaTime * 2.5f);
            float shimmer = 0.85f + 0.15f * Mathf.Sin(Time.time * 11) + 0.08f * Mathf.Sin(Time.time * 29);
            bayFieldMat.SetColor("_BaseColor", new Color(BayYellow.r, BayYellow.g, BayYellow.b, 0.55f * bayActive * shimmer));
            bayFieldMat.SetTextureOffset("_BaseMap", new Vector2(Time.time * 0.15f, Time.time * -0.6f * (0.3f + 0.7f * bayActive)));
            bayDoorAlpha = Mathf.MoveTowards(bayDoorAlpha, 0, Time.deltaTime * 2);
            bayDoorMat.SetColor("_BaseColor", new Color(1f, 0.9f, 0.45f, 0.9f * bayDoorAlpha * (0.8f + 0.2f * Mathf.Sin(Time.time * 17))));
            bayDoorMat.SetTextureOffset("_BaseMap", new Vector2(0, Time.time * 1.4f));
            var e = baySparkle.emission; e.rateOverTime = 40 * bayActive;

            // charging: sparks pour in from the bay's walls and arcs jump from the contacts to Rivet
            foreach (var lr in arcs) lr.enabled = charging;
            if (!charging) return bayActive;
            if (Random.value < 0.7f)
            {
                float wx = Random.value < 0.5f ? bay.x0 : bay.x1, wy = Random.Range(bay.top, bay.floor);
                Burst(RivetSpace.ToWorld(wx, wy, 0), 3, bayColor, 0, 0, 0.25f, 0.45f, 0.02f, 0.045f, toward: rivetWorld);
            }
            Burst(rivetWorld, 2, Color.Lerp(bayColor, Color.white, 0.5f), 0.4f, 1.2f, 0.15f, 0.3f, 0.015f, 0.035f);
            for (int i = 0; i < arcs.Count; i++)
            {
                var lr = arcs[i];
                float sx = Mathf.Lerp(bay.x0 + 12, bay.x1 - 12, (i + 0.5f) / arcs.Count);
                var a = RivetSpace.ToWorld(sx, bay.top + 6, -0.3f); var b = rivetWorld + new Vector3(0, 0, -0.3f);
                for (int k = 0; k < lr.positionCount; k++)
                {
                    float u = k / (lr.positionCount - 1f);
                    var p = Vector3.Lerp(a, b, u);
                    if (k > 0 && k < lr.positionCount - 1) p += (Vector3)(Random.insideUnitCircle * 0.05f);
                    lr.SetPosition(k, p);
                }
            }
            return bayActive;
        }

        // A spray of sparks for the test powers (wall jumps, shield hits, bots going down).
        public void Spray(Vector3 at, int n, Color c, float vMin = 0.4f, float vMax = 1.6f, float gravity = 0.4f) =>
            Burst(at, n, c, vMin, vMax, 0.2f, 0.5f, 0.02f, 0.05f, gravity: gravity);

        // Electrical sparks off something shorting out: bigger and longer-lived than a spray, and they fall.
        public void Sparks(Vector3 at, int n, Color c) => Burst(at, n, c, 0.5f, 2f, 0.3f, 0.7f, 0.03f, 0.07f, gravity: 1.3f);

        // An orb drained from Rivet: a cyan cell of light streaming from him to the top of the meter's fill.
        public void OrbToMeter(Vector3 from, Vector3 meterTop, float time)
        {
            time = Mathf.Clamp(time, 0.2f, 0.5f);
            sparks.Emit(new ParticleSystem.EmitParams
            {
                position = from + new Vector3(0, 0, -0.3f), velocity = (meterTop - from) / time,
                startColor = OrbCyan, startSize = 0.09f, startLifetime = time,
            }, 1);
            Burst(from, 3, OrbCyan, 0, 0, time * 0.9f, time, 0.02f, 0.04f, toward: meterTop);
        }

        // The meter is full: the bay comes fully alive in a flash and a shower of yellow sparks.
        public void BayOpened()
        {
            if (bay == null) return;
            bayDoorAlpha = 1;
            for (int i = 0; i < 8; i++)
            {
                var p = RivetSpace.ToWorld(bay.x0 + 3, Mathf.Lerp(bay.top, bay.floor, (i + 0.5f) / 8), 0);
                Burst(p, 6, BayYellow, 0.3f, 1.4f, 0.3f, 0.7f, 0.02f, 0.05f, gravity: 0.5f);
            }
            sparks.Emit(new ParticleSystem.EmitParams { position = RivetSpace.ToWorld((bay.x0 + bay.x1) / 2, (bay.top + bay.floor) / 2, -0.5f), startColor = Color.white, startSize = 1.2f, startLifetime = 0.25f }, 1);
        }

        // ---------------- exit field ----------------
        void BuildExit(Vector2 exit)
        {
            exitPos = exit;
            var q = Quad("Exit Field", RivetSpace.ToWorld(exit.x + RivetSim.EXIT_W / 2, exit.y - RivetSim.EXIT_H / 2 - 4, RivetGame.ExitZ),
                new Vector2((RivetSim.EXIT_W - 10) / 100f, (RivetSim.EXIT_H - 10) / 100f));
            exitFieldMat = Additive(); exitFieldMat.SetTexture("_BaseMap", Streaks());
            q.GetComponent<Renderer>().sharedMaterial = exitFieldMat;
            exitSparkle = Particles("Exit Sparkle", transform, Additive(), 80, worldSpace: false);
            exitSparkle.transform.localPosition = RivetSpace.ToWorld(exit.x + RivetSim.EXIT_W / 2, exit.y - RivetSim.EXIT_H / 2, -0.1f);
            Twinkle(exitSparkle, new Vector3((RivetSim.EXIT_W - 14) / 100f, (RivetSim.EXIT_H - 8) / 100f, 0.05f), Color.white, 26);
        }

        public void UpdateExit(Color color)
        {
            float shimmer = 0.75f + 0.18f * Mathf.Sin(Time.time * 9) + 0.07f * Mathf.Sin(Time.time * 23);
            exitFieldMat.SetColor("_BaseColor", new Color(color.r, color.g, color.b, 0.5f * shimmer));
            exitFieldMat.SetTextureOffset("_BaseMap", new Vector2(Time.time * 0.1f, Time.time * -0.45f));
            var m = exitSparkle.main; m.startColor = Color.Lerp(color, Color.white, 0.35f);
        }

        // ---------------- teleport out ----------------
        // k runs 0..1 over the exit sequence; Rivet blinks out at 0.5. Before that, energy spirals in and a beam of light
        // gathers over it; at the pop a flash and a ring of sparks burst out and motes stream up the beam as it fades.
        public void UpdateTeleport(bool active, float k, Vector3 rivetWorld)
        {
            if (!active) { if (beam) beam.SetActive(false); return; }
            var green = new Color(0.45f, 1f, 0.6f);
            if (!beam)
            {
                beam = Quad("Teleport Beam", Vector3.zero, new Vector2(0.5f, 3f));
                beamMat = Additive(); beamMat.SetTexture("_BaseMap", Streaks());
                beam.GetComponent<Renderer>().sharedMaterial = beamMat;
            }
            beam.SetActive(true);
            // centred in the transporter (Rivet is still being drawn in to its centre as the beam starts)
            var centre = RivetSpace.ToWorld(exitPos.x + RivetSim.EXIT_W / 2, exitPos.y - RivetSim.EXIT_H * 0.45f, 0);
            beam.transform.position = centre + new Vector3(0, 0.9f, RivetGame.ExitZ); // in the pylons' plane, so perspective can't shift it off-centre
            float width = k < 0.5f ? Mathf.Lerp(0.05f, 0.45f, k * 2) : Mathf.Lerp(0.45f, 0f, (k - 0.5f) * 2);
            beam.transform.localScale = new Vector3(width, 3f, 1);
            float a = k < 0.5f ? k * 2 : 1 - (k - 0.5f) * 2;
            beamMat.SetColor("_BaseColor", new Color(green.r, green.g, green.b, 0.7f * a));
            beamMat.SetTextureOffset("_BaseMap", new Vector2(0, Time.time * -2.5f));

            if (k < 0.5f)
            {
                // sparks drawn in from a ring around Rivet
                for (int i = 0; i < 3; i++)
                {
                    var off = (Vector3)(Random.insideUnitCircle.normalized * Random.Range(0.45f, 0.8f));
                    Burst(rivetWorld + off, 1, Color.Lerp(green, Color.white, 0.3f), 0, 0, 0.25f, 0.4f, 0.02f, 0.045f, toward: rivetWorld);
                }
            }
            else if (Random.value < 0.6f)
            {
                // motes rising up the fading beam
                var p = new ParticleSystem.EmitParams
                {
                    position = rivetWorld + new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0f, 0.4f), -0.3f),
                    velocity = new Vector3(0, Random.Range(1.5f, 3f), 0), startColor = Color.Lerp(green, Color.white, Random.value * 0.5f),
                    startSize = Random.Range(0.02f, 0.05f), startLifetime = Random.Range(0.4f, 0.8f),
                };
                sparks.Emit(p, 1);
            }
        }

        public void TeleportPop(Vector3 world)
        {
            var green = new Color(0.45f, 1f, 0.6f);
            Burst(world, 60, green, 1.2f, 3.2f, 0.3f, 0.7f, 0.025f, 0.06f);
            sparks.Emit(new ParticleSystem.EmitParams { position = world + new Vector3(0, 0, -0.3f), startColor = Color.white, startSize = 1.6f, startLifetime = 0.2f, velocity = Vector3.zero }, 1);
            sparks.Emit(new ParticleSystem.EmitParams { position = world + new Vector3(0, 0, -0.25f), startColor = green, startSize = 0.9f, startLifetime = 0.45f, velocity = Vector3.zero }, 1);
        }

        // ---------------- gameplay moments (art review item 7) ----------------
        ParticleSystem dust, debris;
        static readonly Color DustCol = new(0.42f, 0.4f, 0.36f), RustCol = new(0.42f, 0.2f, 0.1f), SparkCol = new(1f, 0.72f, 0.35f);

        void BuildImpactSystems()
        {
            // soft grey puffs that swell and fade
            dust = Particles("Dust", transform, AlphaBlend(), 300, worldSpace: true);
            var m = dust.main; m.gravityModifier = -0.02f;
            var sol = dust.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.5f, 1, 1.6f));
            var col = dust.colorOverLifetime; col.enabled = true; col.color = Fade();
            var drag = dust.limitVelocityOverLifetime; drag.enabled = true; drag.drag = 3f; drag.limit = 100;
            // falling bits: grating chunks, rust flakes, grit
            debris = Particles("Debris", transform, AlphaBlend(), 300, worldSpace: true);
            m = debris.main; m.gravityModifier = 1f;
            var rot = debris.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-6, 6);
        }

        void Puff(Vector3 at, int n, float spread, float speed, float size, float alpha, Color? tint = null)
        {
            var c = tint ?? DustCol;
            for (int i = 0; i < n; i++)
            {
                var dir = new Vector3(Random.Range(-1f, 1f), Random.Range(0.1f, 0.6f), Random.Range(-0.3f, 0.3f)).normalized;
                dust.Emit(new ParticleSystem.EmitParams
                {
                    position = at + new Vector3(Random.Range(-spread, spread), 0, Random.Range(-0.1f, 0.1f) - 0.1f),
                    velocity = dir * Random.Range(speed * 0.4f, speed), startColor = new Color(c.r, c.g, c.b, alpha),
                    startSize = Random.Range(size * 0.6f, size), startLifetime = Random.Range(0.5f, 1.1f), rotation = Random.Range(0, 360),
                }, 1);
            }
        }

        void Bits(Vector3 at, int n, Color c, float sMin, float sMax, float up, float spread)
        {
            for (int i = 0; i < n; i++)
                debris.Emit(new ParticleSystem.EmitParams
                {
                    position = at + new Vector3(Random.Range(-spread, spread), Random.Range(-0.05f, 0.05f), Random.Range(-0.3f, 0.3f)),
                    velocity = new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(-0.2f, up), Random.Range(-0.2f, 0.2f)),
                    startColor = Color.Lerp(c, Color.black, Random.value * 0.4f), startSize = Random.Range(sMin, sMax),
                    startLifetime = Random.Range(0.8f, 1.6f), rotation = Random.Range(0, 360),
                }, 1);
        }

        // sparks flying out in a flat ring (in the screen plane), e.g. a power coming online
        void Ring(Vector3 at, int n, Color c, float speed, float life, float size, float downBias = 0)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n;
                var v = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * (1 - downBias) - downBias * 0.5f, 0) * speed;
                sparks.Emit(new ParticleSystem.EmitParams { position = at + new Vector3(0, 0, -0.3f), velocity = v, startColor = c, startSize = size, startLifetime = life }, 1);
            }
        }

        // Act Two: a chunk of the ruins smashing into the street, grit trickling off a chunk about to fall, a scuffle puff.
        public void Crash(Vector3 at, float scale = 1)
        {
            Puff(at, Mathf.RoundToInt(14 * scale), 0.3f * scale, 1.4f * scale, 0.5f * scale, 0.55f);
            Bits(at + new Vector3(0, 0.05f, 0), Mathf.RoundToInt(16 * scale), new Color(0.38f, 0.36f, 0.33f), 0.03f, 0.08f, 2.2f, 0.2f);
            Bits(at + new Vector3(0, 0.05f, 0), Mathf.RoundToInt(5 * scale), RustCol, 0.02f, 0.05f, 2.6f, 0.15f);
        }
        public void Trickle(Vector3 at) => Bits(at, 1, new Color(0.4f, 0.38f, 0.35f), 0.012f, 0.025f, 0f, 0.12f);
        public void Scuffle(Vector3 at) => Puff(at, 6, 0.12f, 0.6f, 0.22f, 0.4f);

        // rivetBottom: world point under Rivet's ball. hard: a hard landing.
        public void Land(Vector3 rivetBottom, bool hard)
        {
            Puff(rivetBottom, hard ? 10 : 4, 0.12f, hard ? 1.2f : 0.6f, hard ? 0.3f : 0.2f, hard ? 0.45f : 0.3f);
            if (!hard) return;
            Bits(rivetBottom + new Vector3(0, 0.03f, 0), 12, DustCol * 0.8f, 0.015f, 0.03f, 1.6f, 0.15f);
            Decal(rivetBottom, 0.7f, CrackTexture(), 4f);
        }

        // a catwalk gives way: chunks of grating and rust flakes drop, dust rolls out along it
        public void Collapse(Vector3 left, Vector3 right)
        {
            for (int i = 0; i < 6; i++)
            {
                var at = Vector3.Lerp(left, right, (i + 0.5f) / 6);
                Bits(at, 5, new Color(0.3f, 0.3f, 0.32f), 0.04f, 0.08f, 0.6f, 0.2f);
                Bits(at, 6, RustCol, 0.015f, 0.03f, 0.3f, 0.25f);
                Puff(at, 3, 0.2f, 0.8f, 0.35f, 0.35f);
            }
        }

        // Rivet is lost: a scatter of sparks (or an acid splash) and his eye light blinking out where he went
        public void Death(Vector3 at, Color eye, bool acid)
        {
            if (acid)
            {
                Burst(at, 40, AcidGreen, 0.8f, 2.4f, 0.4f, 0.9f, 0.03f, 0.07f, gravity: 1f);
                Puff(at, 14, 0.3f, 1.4f, 0.5f, 0.4f, new Color(0.6f, 0.95f, 0.55f));
            }
            else Burst(at, 30, SparkCol, 0.8f, 2.6f, 0.4f, 0.8f, 0.015f, 0.04f);
            sparks.Emit(new ParticleSystem.EmitParams { position = at + new Vector3(0, 0, -0.3f), startColor = eye, startSize = 0.5f, startLifetime = 0.5f, velocity = Vector3.zero }, 1);
        }

        // checkpoint lantern catches: a flash and embers rising from the glass
        public void Ignite(Vector3 lantern)
        {
            sparks.Emit(new ParticleSystem.EmitParams { position = lantern + new Vector3(0, 0, -0.3f), startColor = new Color(1f, 0.75f, 0.4f), startSize = 0.7f, startLifetime = 0.25f, velocity = Vector3.zero }, 1);
            for (int i = 0; i < 16; i++)
                sparks.Emit(new ParticleSystem.EmitParams
                {
                    position = lantern + new Vector3(Random.Range(-0.05f, 0.05f), 0, -0.25f), velocity = new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(0.4f, 1f), 0),
                    startColor = Color.Lerp(SparkCol, new Color(1f, 0.4f, 0.1f), Random.value), startSize = Random.Range(0.015f, 0.03f), startLifetime = Random.Range(0.6f, 1.3f),
                }, 1);
        }

        public void PowerOnline(Vector3 rivet, Color power)
        {
            Ring(rivet, 36, Color.Lerp(power, Color.white, 0.2f), 2.2f, 0.45f, 0.05f);
            Ring(rivet, 24, power, 1.2f, 0.6f, 0.035f);
            sparks.Emit(new ParticleSystem.EmitParams { position = rivet + new Vector3(0, 0, -0.3f), startColor = power, startSize = 1.1f, startLifetime = 0.35f, velocity = Vector3.zero }, 1);
        }

        public void Bonk(Vector3 at) => Burst(at, Random.Range(4, 7), SparkCol, 0.6f, 1.6f, 0.15f, 0.3f, 0.012f, 0.025f, gravity: 0.8f);

        public void DoubleJump(Vector3 rivetBottom) => Ring(rivetBottom, 20, new Color(1f, 0.85f, 0.45f, 0.6f), 0.9f, 0.25f, 0.025f, downBias: 0.7f);

        // rolling fast: sparks off steel, dust off concrete (rate per second scales with speed)
        public void Roll(Vector3 rivetBottom, float speed, bool steel)
        {
            float rate = Mathf.InverseLerp(260, 380, speed) * (steel ? 14 : 6);
            if (Random.value > rate * Time.deltaTime) return;
            if (steel) Burst(rivetBottom, 2, SparkCol, 0.5f, 1.4f, 0.12f, 0.25f, 0.01f, 0.02f, gravity: 1f);
            else Puff(rivetBottom, 1, 0.05f, 0.4f, 0.16f, 0.22f);
        }

        // ---------------- floor decals (cracks) ----------------
        readonly List<(GameObject go, Material m, float life, float t)> decals = new();

        void Decal(Vector3 at, float size, Texture2D tex, float life)
        {
            var q = Quad("Crack", at + new Vector3(0, 0.007f, 0), new Vector2(size, size * 0.6f));
            q.transform.localRotation = Quaternion.Euler(90, Random.Range(-15f, 15f), 0);
            var m = AlphaBlend(); m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", new Color(0, 0, 0, 0.7f));
            var r = q.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
            decals.Add((q, m, life, 0));
        }

        void UpdateDecals()
        {
            for (int i = decals.Count - 1; i >= 0; i--)
            {
                var (go, m, life, t) = decals[i];
                t += Time.deltaTime;
                if (t >= life) { Destroy(go); decals.RemoveAt(i); continue; }
                m.SetColor("_BaseColor", new Color(0, 0, 0, 0.7f * Mathf.Clamp01((life - t) / 1.5f)));
                decals[i] = (go, m, life, t);
            }
        }

        // a starburst of hairline cracks
        static Texture2D crack;
        static Texture2D CrackTexture()
        {
            if (crack) return crack;
            const int n = 128;
            crack = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Crack" };
            var alpha = new float[n * n];
            var rng = new System.Random(9);
            for (int k = 0; k < 9; k++)
            {
                float a = k * Mathf.PI * 2 / 9 + (float)rng.NextDouble() * 0.5f, x = n / 2f, y = n / 2f;
                float len = 30 + (float)rng.NextDouble() * 30;
                for (float d = 0; d < len; d += 0.5f)
                {
                    a += ((float)rng.NextDouble() - 0.5f) * 0.25f;
                    x += Mathf.Cos(a) * 0.5f; y += Mathf.Sin(a) * 0.5f;
                    int ix = (int)x, iy = (int)y;
                    if (ix < 1 || iy < 1 || ix >= n - 1 || iy >= n - 1) break;
                    float w = 1 - d / len;
                    for (int oy = -1; oy <= 1; oy++)
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int i = (iy + oy) * n + ix + ox;
                            alpha[i] = Mathf.Max(alpha[i], (ox == 0 && oy == 0 ? 1 : 0.35f) * w);
                        }
                }
            }
            var px = new Color[n * n];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(1, 1, 1, alpha[i]);
            crack.SetPixels(px); crack.Apply();
            return crack;
        }

        // ---------------- helpers ----------------
        static void Twinkle(ParticleSystem ps, Vector3 box, Color c, float rate)
        {
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.8f); m.startSpeed = 0;
            m.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f); m.startColor = c;
            var e = ps.emission; e.rateOverTime = rate;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box;
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f); vel.y = new ParticleSystem.MinMaxCurve(0.02f, 0.15f); vel.z = new ParticleSystem.MinMaxCurve(0, 0);
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.3f, 1), new Keyframe(1, 0)));
            ps.Play();
        }

        internal static ParticleSystem Particles(string name, Transform parent, Material mat, int max, bool worldSpace)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main;
            m.loop = true; m.playOnAwake = true; m.maxParticles = Mathf.Max(8, max);
            m.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            m.startSpeed = 0; m.startLifetime = 1;
            var e = ps.emission; e.rateOverTime = 0;
            var sh = ps.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        GameObject Quad(string name, Vector3 pos, Vector2 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.name = name; go.transform.SetParent(transform, false);
            go.transform.localPosition = pos; go.transform.localScale = new Vector3(size.x, size.y, 1);
            return go;
        }

        internal static Gradient Fade()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0, 1) });
            return g;
        }

        internal static Material Additive()
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            LevelLighting.SetAdditive(m);
            m.SetTexture("_BaseMap", SoftDot());
            return m;
        }

        internal static Material AlphaBlend()
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent;
            m.SetTexture("_BaseMap", SoftDot());
            return m;
        }

        static Texture2D softDot, streaks;
        internal static Texture2D SoftDot()
        {
            if (softDot) return softDot;
            const int n = 64;
            softDot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SoftDot" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1;
                    float d = Mathf.Clamp01(1 - Mathf.Sqrt(u * u + v * v));
                    softDot.SetPixel(x, y, new Color(1, 1, 1, d * d));
                }
            softDot.Apply();
            return softDot;
        }

        // Tileable vertical energy streaks for the bay and exit fields (alpha only), feathered at the sides.
        static Texture2D Streaks()
        {
            if (streaks) return streaks;
            const int w = 64, h = 128;
            streaks = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, name = "Streaks" };
            var rng = new System.Random(4);
            var cols = new float[w]; for (int x = 0; x < w; x++) cols[x] = (float)rng.NextDouble();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = y / (float)h;
                    float band = 0.35f + 0.65f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin((v * 3 + cols[x]) * Mathf.PI * 2), 3);
                    float col = 0.5f + 0.5f * Mathf.Sin(x / (float)w * Mathf.PI * 6 + cols[(x * 7) % w] * 2);
                    streaks.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(band * (0.4f + 0.6f * col))));
                }
            streaks.Apply();
            return streaks;
        }
    }
}
