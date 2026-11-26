using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // City art pass, Phase 2 TEST on Level 32 only (The Subway Stairs): the Underground's cold green look. The light is the
    // fluorescent tubes along the low ceiling (cold green-white, some stuttering, some dead), each with a pool on the floor;
    // between them the frame falls to near black. A green-tinted haze lies in the depth bands, dust motes hang in the tube light,
    // water drips from the pipes, and near-black columns and a drooping conduit stand in front of Rivet. Reads nothing from the
    // sim. Applied across the Underground (Levels 32-35) only after Matt approves it from captures.
    public class CityUnderground : MonoBehaviour
    {
        public static bool Enabled(int levelIndex) => levelIndex >= Levels.CityStart + 5 && levelIndex <= Levels.CityStart + 8;   // Levels 32-35 (indices 31-34), rolled out after Matt approved the Level 32 test

        static readonly Color Tube = new(0.55f, 1f, 0.72f);
        class Fixture { public Light light; public Material mat; public float seed, baseI; public bool dead; }
        readonly List<Fixture> fixtures = new();
        Transform dustRoot; Camera cam;

        public static CityUnderground Build(LevelDef def, Transform parent)
        {
            var go = new GameObject("City Underground");
            go.transform.SetParent(parent, false);
            var u = go.AddComponent<CityUnderground>();
            u.cam = Camera.main;
            u.Tubes(def); u.Dust(); u.Drips(def); u.Haze(def); u.Foreground(def); u.Kit(def);
            return u;
        }

        // ---------------- fluorescent tubes ----------------
        void Tubes(LevelDef def)
        {
            var rng = new System.Random(77 + (int)def.xMax);
            int n = 0;
            for (float x = 260; x < def.xMax - 200; x += 520 + (float)rng.NextDouble() * 140, n++)
            {
                var f = new Fixture { seed = (float)rng.NextDouble() * 50, dead = n % 5 == 3, baseI = 3.4f };
                var q = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(q.GetComponent<Collider>());
                q.name = "Tube Fixture"; q.transform.SetParent(transform, false);
                q.transform.localPosition = RivetSpace.ToWorld(x, 118, -0.7f);
                q.transform.localScale = new Vector3(1.25f, 0.07f, 0.1f);
                f.mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.1f, 0.14f, 0.12f) };
                f.mat.EnableKeyword("_EMISSION");
                var r = q.GetComponent<Renderer>(); r.sharedMaterial = f.mat; r.shadowCastingMode = ShadowCastingMode.Off;
                var lg = new GameObject("Tube Light"); lg.transform.SetParent(transform, false);
                lg.transform.localPosition = RivetSpace.ToWorld(x, 124, -1.6f);
                lg.transform.localRotation = Quaternion.Euler(90, 0, 0);
                f.light = lg.AddComponent<Light>(); f.light.type = LightType.Spot; f.light.spotAngle = 118; f.light.innerSpotAngle = 60;
                f.light.range = 7.5f; f.light.color = Tube; f.light.shadows = LightShadows.None; f.light.intensity = f.baseI;
                fixtures.Add(f);
            }
        }

        // ---------------- dust in the light, drips ----------------
        void Dust()
        {
            var mat = LevelEffects.Additive(); mat.SetTexture("_BaseMap", CityAtmosphere.SoftDot());
            dustRoot = new GameObject("Dust Field").transform; dustRoot.SetParent(transform, false);
            var ps = LevelEffects.Particles("Dust Motes", dustRoot, mat, 260, worldSpace: true);
            var m = ps.main; m.startLifetime = new ParticleSystem.MinMaxCurve(8f, 13f); m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.5f, 1f, 0.7f, 0.5f), new Color(0.3f, 0.7f, 0.5f, 0.3f)); m.startSpeed = 0;
            var e = ps.emission; e.rateOverTime = 22;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(24f, 6f, 8f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f); vel.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.1f); vel.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.3f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = LevelEffects.Fade();
            ps.Simulate(10f, true, true); ps.Play();
        }

        void Drips(LevelDef def)
        {
            var mat = LevelEffects.AlphaBlend(); mat.SetTexture("_BaseMap", CityAtmosphere.SoftDot());
            var rng = new System.Random(321);
            for (float x = 500; x < def.xMax - 300; x += 700 + (float)rng.NextDouble() * 600)
            {
                var ps = LevelEffects.Particles("Drip", transform, mat, 12, worldSpace: false);
                ps.transform.localPosition = RivetSpace.ToWorld(x, 100, -0.4f);
                var m = ps.main; m.startLifetime = 0.9f; m.startSize = 0.045f; m.startSpeed = 0; m.gravityModifier = 1.1f;
                m.startColor = new Color(0.6f, 1f, 0.8f, 0.7f);
                var e = ps.emission; e.rateOverTime = 0.5f + (float)rng.NextDouble() * 0.5f;
                var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.05f, 0.01f, 0.05f);
                ps.Play();
            }
        }

        // ---------------- green haze ----------------
        void Haze(LevelDef def)
        {
            var mat = LevelEffects.AlphaBlend(); mat.SetTexture("_BaseMap", CityAtmosphere.HazeGradient());
            float[] z = { 9f, 19f, 36f };
            Color[] c = { new Color(0.2f, 0.5f, 0.4f, 0.1f), new Color(0.15f, 0.42f, 0.34f, 0.15f), new Color(0.1f, 0.34f, 0.28f, 0.22f) };
            for (int i = 0; i < z.Length; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
                q.name = "Green Haze " + i; q.transform.SetParent(transform, false);
                float w = (def.xMax + 3000) / RivetSpace.PxPerUnit;
                q.transform.localScale = new Vector3(w, 9f + z[i] * 0.25f, 1);
                q.transform.localPosition = new Vector3(def.xMax / 2f / RivetSpace.PxPerUnit, -3.4f, z[i]);
                var r = q.GetComponent<Renderer>(); r.sharedMaterial = new Material(mat); r.sharedMaterial.SetColor("_BaseColor", c[i]);
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.renderingLayerMask = CityVisuals.BackLayer;
            }
        }

        // ---------------- the subway kit (Tools/Blender/build_underground_kit.py): station furniture behind the play strip ----------------
        // Pillars every 6.5 m, benches, a turnstile row and ticket machines near the start, a stair run and an escalator, pipe and cable
        // runs along the ceiling, and bits of tile-and-concrete rubble where the brown city rubble used to be. All behind the strip
        // (z > 0.8), so nothing changes in play.
        void Kit(LevelDef def)
        {
            var model = Resources.Load<GameObject>("RivetCity/UndergroundKit");
            if (!model) return;
            var kit = new PropKit(model);
            var root = new GameObject("Subway Kit").transform; root.SetParent(transform, false);
            float floor = -4.6f, w = def.xMax / 100f;
            var rng = new System.Random(2026);
            void Put(string n, float x, float z, float y = 0, float yaw = 0) => kit.Spawn(n, root, new Vector3(x, floor + y, z), rot: Quaternion.Euler(0, yaw, 0));
            for (float x = 4f; x < w - 3; x += 6.5f) if (rng.NextDouble() < 0.85) Put("Stn_Pillar", x + (float)rng.NextDouble() * 1.5f, 1.7f);
            for (float x = 12f; x < w - 5; x += 13f) Put("Stn_Bench", x, 1.0f);
            for (int i = 0; i < 3; i++) Put("Stn_Turnstile", 5.5f + i * 1.1f, 0.95f, 0, 90);
            Put("Stn_TicketMachine", 9.6f, 1.3f); Put("Stn_TicketMachine", 10.8f, 1.3f);
            Put("Stn_Stairs", w * 0.45f, 2.3f); Put("Stn_Escalator", w * 0.72f, 2.6f);
            for (float x = 2f; x < w; x += 4f) { Put("Ug_PipeRun", x, 2.0f, 3.1f); if (((int)(x / 4)) % 2 == 0) Put("Ug_CableRun", x, 1.6f, 3.35f); }
            for (float x = 7f; x < w - 3; x += 7f + (float)rng.NextDouble() * 5f) Put(rng.NextDouble() < 0.5 ? "Ug_Rubble1" : "Ug_Rubble2", x, 1.1f);
            for (float x = 16f; x < w - 5; x += 19f) Put("Stn_TilePanelBroken", x, 2.6f);
        }

        // ---------------- foreground: columns and conduit ----------------
        void Foreground(LevelDef def)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.01f, 0.014f, 0.013f) };
            mat.SetFloat("_Smoothness", 0f); mat.SetFloat("_Metallic", 0f);
            var rng = new System.Random(55 + (int)def.xMax);
            for (float x = 1100; x < def.xMax - 400; x += 900 + (float)rng.NextDouble() * 900)
            {
                if (rng.NextDouble() < 0.6)   // a steel column with a base plate, floor to above the frame
                    Poly("Column", new[] { new Vector2(x - 17, 640), new Vector2(x - 17, -200), new Vector2(x + 17, -200), new Vector2(x + 17, 640) }, mat);
                else    // conduit drooping across the top
                {
                    var top = new List<Vector2>(); var bot = new List<Vector2>(); float span = 800, sag = 60 + (float)rng.NextDouble() * 50;
                    for (int i = 0; i <= 12; i++) { float u = i / 12f; top.Add(new Vector2(x + span * u, 30 + 4 * sag * u * (1 - u))); bot.Add(new Vector2(x + span * u, 38 + 4 * sag * u * (1 - u))); }
                    bot.Reverse(); top.AddRange(bot);
                    Poly("Conduit", top.ToArray(), mat);
                }
            }
        }

        void Poly(string name, Vector2[] pts, Material mat)
        {
            var go = LevelBuilder.Extrude(name, pts, mat, transform, 0.02f);
            go.transform.localPosition = new Vector3(0, 0, CityAtmosphere.ForegroundZ);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        }

        void LateUpdate()
        {
            if (!cam) cam = Camera.main;
            if (cam && dustRoot) { var p = cam.transform.position; dustRoot.position = new Vector3(p.x, p.y + 0.3f, 3f); }
            float t = Time.time;
            foreach (var f in fixtures)
            {
                // steady, with an occasional stutter; every fifth tube is dead and only ghosts on
                float flick = f.dead ? (Mathf.PerlinNoise(t * 2.2f, f.seed) > 0.8f ? 0.5f : 0.03f)
                    : Mathf.PerlinNoise(t * 9f, f.seed) > 0.15f ? 1f : (Mathf.PerlinNoise(t * 30f, f.seed) > 0.5f ? 0.55f : 0.12f);
                f.light.intensity = f.baseI * flick;
                f.mat.SetColor("_EmissionColor", Tube * 3.2f * flick);
            }
        }
    }
}
