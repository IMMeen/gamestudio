using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // Act Two, The Devastation: how the ruined city streets look. Wrecked vehicles and skeletal ruins from the city prop
    // kit (Resources/RivetCity/CityProps.fbx, Tools/Blender/build_city_props.py; extruded stand-ins if it's missing),
    // long-burning fires with smoke columns and embers, dusk firelight, and the tremor debris: each chunk hangs and
    // trickles grit over a shadow on the street where it will land, then falls and smashes. Reads the sim; never changes it.
    public class CityVisuals : MonoBehaviour
    {
        public const string KitPath = "RivetCity/CityProps";
        static readonly Color Fire = new(1f, 0.52f, 0.2f), Smoke = new(0.17f, 0.15f, 0.14f), Ember = new(1f, 0.6f, 0.25f);

        System.Func<RivetSim> sim;
        LevelEffects fx;
        PropKit kit;
        Material rustMat, ruinMat, chunkMat, shadowMat;
        readonly List<(Light light, float seed, float baseI)> fires = new();
        readonly Dictionary<RivetSim.Chunk, (Transform t, Transform shadow)> chunkViews = new();
        readonly List<RivetSim.Chunk> seen = new();

        public static CityVisuals Build(LevelDef def, Transform parent, System.Func<RivetSim> sim, LevelEffects fx, Material ground = null)
        {
            var go = new GameObject("City");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<CityVisuals>();
            v.sim = sim; v.fx = fx;
            v.kit = new PropKit(Resources.Load<GameObject>(KitPath));
            v.MakeMaterials();
            v.Vehicles(def);
            v.Ground(def, ground);
            v.Ruins(def);
            v.Fires(def);
            v.Light(def);
            return v;
        }

        static Material Lit(Color c, float smooth = 0.1f, float metal = 0)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            return m;
        }

        void MakeMaterials()
        {
            rustMat = Lit(new Color(0.22f, 0.12f, 0.07f), 0.15f, 0.3f);
            ruinMat = Lit(new Color(0.2f, 0.19f, 0.18f), 0.05f);
            chunkMat = Lit(new Color(0.36f, 0.34f, 0.31f), 0.05f);
            shadowMat = LevelEffects.AlphaBlend();
            shadowMat.SetTexture("_BaseMap", SoftDot());
            shadowMat.SetColor("_BaseColor", new Color(0, 0, 0, 0));
        }

        // ---------------- wrecked vehicles ----------------
        void Vehicles(LevelDef def)
        {
            foreach (var v in def.vehicles)
            {
                string name = v.kind switch { "van" => "Wreck_Van", "bus" => "Wreck_Bus", _ => "Wreck_Car" };
                float L = v.Length;
                // pivot at the rear, bottom; a flipped wreck faces left, so it's mirrored about its own length
                var at = RivetSpace.ToWorld(v.flip ? v.x + L : v.x, v.y, 0);
                var go = kit.Spawn(name, transform, at, new Vector3(v.flip ? -1 : 1, 1, 1));
                if (!go)
                {
                    go = LevelBuilder.Extrude(name, v.Points, rustMat, transform, 1.15f);
                    go.transform.localPosition = new Vector3(0, 0, 0);
                }
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
            }
        }

        // ---------------- the street running back behind the play strip ----------------
        // The terrain is only 1.6 u deep, so the ruins behind it had nothing under them (Matt: decoration floating in
        // midair). Each street block carries on back to z 5.6, so ruins stand on ground and cracks and pits run back too.
        void Ground(LevelDef def, Material mat)
        {
            if (!mat) mat = ruinMat;
            int n = 0;
            foreach (var poly in def.polys)
            {
                var go = LevelBuilder.Extrude($"Back Street {n++}", poly, mat, transform, 3f);
                go.transform.localPosition = new Vector3(0, -0.004f, LevelBuilder.Depth * 0.5f + LevelBuilder.Depth * 1.5f - 0.01f);
            }
        }

        // ---------------- skeletal ruins behind the street ----------------
        void Ruins(LevelDef def)
        {
            var rng = new System.Random(31 + (int)def.xMax);
            string[] pieces = { "Ruin_Facade", "Ruin_Facade2", "Ruin_Column", "Ruin_Facade", "Street_Lamp" };
            for (float x = -200; x < def.xMax + 300; x += 380 + (float)rng.NextDouble() * 360)
            {
                string p = pieces[rng.Next(pieces.Length)];
                float z = p == "Street_Lamp" || p == "Ruin_Column" ? 1.2f + (float)rng.NextDouble() * 0.4f : 1.9f + (float)rng.NextDouble() * 1.6f;
                bool flip = rng.NextDouble() < 0.5;
                float w = p.StartsWith("Ruin_Facade") ? 410 : 60, x0 = flip ? x - w : x, x1 = flip ? x : x + w;
                // only on level street: the whole footprint must stand on the same ground, never over a crack or pit
                float baseY = LevelDressing.TopBelow(def, x0, 300);
                bool flat = baseY < 700;
                for (float sx = x0; sx <= x1 && flat; sx += 40) flat = Mathf.Abs(LevelDressing.TopBelow(def, sx, 300) - baseY) < 3;
                if (!flat) continue;
                var at = RivetSpace.ToWorld(x, baseY + 2, z);
                var go = kit.Spawn(p, transform, at, new Vector3(flip ? -1 : 1, 1, 1));
                if (!go) go = RuinStandIn(x, baseY, z, rng);
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // a jagged broken wall with window holes, if the kit is missing
        GameObject RuinStandIn(float x, float baseY, float z, System.Random rng)
        {
            float w = 300 + (float)rng.NextDouble() * 200, h = 380 + (float)rng.NextDouble() * 320;
            var pts = new List<Vector2> { new(x, baseY + 20), new(x, baseY - h * 0.7f) };
            for (float t = 0; t <= 1.001f; t += 0.125f) pts.Add(new Vector2(x + w * t, baseY - h + (float)rng.NextDouble() * h * 0.35f));
            pts.Add(new Vector2(x + w, baseY + 20));
            var go = LevelBuilder.Extrude("Ruin", pts.ToArray(), ruinMat, transform, 0.3f);
            go.transform.localPosition = new Vector3(0, 0, z);
            return go;
        }

        // ---------------- long-burning fires ----------------
        void Fires(LevelDef def)
        {
            var smokeMat = LevelEffects.AlphaBlend(); smokeMat.SetTexture("_BaseMap", SoftDot());
            var emberMat = LevelEffects.Additive(); emberMat.SetTexture("_BaseMap", SoftDot());
            int n = 0;
            foreach (var f in def.fires)
            {
                var root = new GameObject("Fire").transform;
                root.SetParent(transform, false);
                root.localPosition = RivetSpace.ToWorld(f.x, f.y, 0.5f);

                var smoke = LevelEffects.Particles("Smoke", root, smokeMat, 140, worldSpace: true);
                var m = smoke.main; m.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6.5f); m.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
                m.startColor = new Color(Smoke.r, Smoke.g, Smoke.b, 0.55f); m.gravityModifier = -0.03f;
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
                var e = smoke.emission; e.rateOverTime = 9;
                var sh = smoke.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8; sh.radius = 0.15f;
                sh.rotation = new Vector3(-90, 0, 0);
                var sol = smoke.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.6f, 1, 3.2f));
                var col = smoke.colorOverLifetime; col.enabled = true; col.color = LevelEffects.Fade();
                var vel = smoke.velocityOverLifetime; vel.enabled = true; vel.x = new ParticleSystem.MinMaxCurve(0.12f, 0.3f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0f); vel.z = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
                var rot = smoke.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
                smoke.Simulate(6f, true, true); smoke.Play();   // already billowing when the level starts

                var embers = LevelEffects.Particles("Embers", root, emberMat, 60, worldSpace: true);
                m = embers.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f); m.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
                m.startColor = Ember; m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.0f); m.gravityModifier = -0.04f;
                e = embers.emission; e.rateOverTime = 7;
                sh = embers.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 25; sh.radius = 0.2f; sh.rotation = new Vector3(-90, 0, 0);
                var noise = embers.noise; noise.enabled = true; noise.strength = 0.5f; noise.frequency = 0.8f;
                col = embers.colorOverLifetime; col.enabled = true; col.color = LevelEffects.Fade();

                // the flames themselves: a low flickering core of additive flecks
                var flames = LevelEffects.Particles("Flames", root, emberMat, 80, worldSpace: false);
                m = flames.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f); m.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
                m.startColor = new Color(1f, 0.45f, 0.15f, 0.8f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
                e = flames.emission; e.rateOverTime = 40;
                sh = flames.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.4f, 0.02f, 0.2f);
                var vo = flames.velocityOverLifetime; vo.enabled = true; vo.space = ParticleSystemSimulationSpace.Local; vo.x = new ParticleSystem.MinMaxCurve(0f, 0f); vo.y = new ParticleSystem.MinMaxCurve(0.3f, 0.6f); vo.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                sol = flames.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0.2f));
                col = flames.colorOverLifetime; col.enabled = true; col.color = LevelEffects.Fade();

                var l = new GameObject("Firelight").AddComponent<Light>();
                l.transform.SetParent(root, false); l.transform.localPosition = new Vector3(0, 0.45f, -1.5f);
                l.type = LightType.Point; l.color = Fire; l.range = 4.5f; l.intensity = 3.2f; l.shadows = n++ < 2 ? LightShadows.Soft : LightShadows.None;
                fires.Add((l, f.x * 0.013f, l.intensity));
            }
        }

        // Dusk over the ruins: a warm smoky ambient and a dim low sun through the smoke, so the street reads without lamps.
        void Light(LevelDef def)
        {
            LevelLighting.SetAmbient(new Color(0.34f, 0.27f, 0.23f));
            var sun = new GameObject("Smoky Sun").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.type = LightType.Directional; sun.color = new Color(1f, 0.66f, 0.45f); sun.intensity = 1.7f;
            sun.transform.localRotation = Quaternion.Euler(35, 28, 0);
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.6f;
        }

        void Update()
        {
            float t = Time.time;
            foreach (var (l, seed, baseI) in fires)
            {
                float n = Mathf.PerlinNoise(t * 6f, seed) * 0.6f + Mathf.PerlinNoise(t * 17f, seed + 3) * 0.4f;
                l.intensity = baseI * (0.65f + 0.6f * n);
            }
        }

        // ---------------- tremor debris ----------------
        void LateUpdate()
        {
            var s = sim(); if (s == null) return;
            seen.Clear();
            foreach (var c in s.chunks)
            {
                seen.Add(c);
                if (!chunkViews.TryGetValue(c, out var v))
                {
                    var t = kit.Spawn(c.kind == 0 ? "Debris_ChunkA" : "Debris_ChunkB", transform, Vector3.zero)?.transform;
                    if (!t)
                    {
                        t = GameObject.CreatePrimitive(PrimitiveType.Cube).transform; Destroy(t.GetComponent<Collider>());
                        t.SetParent(transform, false); t.localScale = new Vector3(0.5f, 0.36f, 0.4f);
                        t.GetComponent<Renderer>().sharedMaterial = chunkMat;
                    }
                    var sh = GameObject.CreatePrimitive(PrimitiveType.Quad).transform; Destroy(sh.GetComponent<Collider>());
                    sh.SetParent(transform, false); sh.GetComponent<Renderer>().sharedMaterial = new Material(shadowMat);
                    sh.localRotation = Quaternion.Euler(80, 0, 0);
                    chunkViews[c] = v = (t, sh);
                }
                float k = c.warn > 0 ? 1 - c.warn / RivetSim.DEBRIS_WARN : 1;
                v.t.localPosition = RivetSpace.ToWorld(c.x + (c.warn > 0 ? Mathf.Sin(Time.time * 60) * 2 : 0), c.y, -0.1f);
                v.t.localRotation = Quaternion.Euler(c.spin * 20, c.spin * 40, c.spin * (c.warn > 0 ? 8 : Time.time * 300));
                // the shadow on the street darkens and tightens as the chunk comes down
                float drop = c.floor - c.y;
                v.shadow.localPosition = RivetSpace.ToWorld(c.x, c.floor - 1, -0.05f);
                float size = Mathf.Lerp(0.9f, 0.5f, Mathf.Clamp01(1 - drop / 400f));
                v.shadow.localScale = new Vector3(size, size * 0.5f, 1);
                v.shadow.GetComponent<Renderer>().sharedMaterial.SetColor("_BaseColor", new Color(0, 0, 0, Mathf.Lerp(0.15f, 0.6f, Mathf.Max(k * 0.5f, 1 - drop / 500f))));
                if (c.warn > 0 && fx && Random.value < Time.deltaTime * 14) fx.Trickle(RivetSpace.ToWorld(c.x, c.y + 18, -0.1f));
                if (c.landed && fx && v.t.gameObject.activeSelf) { fx.Crash(RivetSpace.ToWorld(c.x, c.floor, -0.1f)); v.t.gameObject.SetActive(false); v.shadow.gameObject.SetActive(false); }
            }
            // chunks the sim dropped (landed last step, or a respawn cleared them)
            if (chunkViews.Count != seen.Count)
            {
                var gone = new List<RivetSim.Chunk>();
                foreach (var kv in chunkViews) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
                foreach (var c in gone)
                {
                    var v = chunkViews[c];
                    if (v.t.gameObject.activeSelf && c.landed && fx) fx.Crash(RivetSpace.ToWorld(c.x, c.floor, -0.1f));
                    Destroy(v.t.gameObject); Destroy(v.shadow.gameObject);
                    chunkViews.Remove(c);
                }
            }
        }

        static Texture2D softDot;
        static Texture2D SoftDot()
        {
            if (softDot) return softDot;
            const int N = 64;
            softDot = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Soft Dot" };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                    float a = Mathf.Clamp01(1 - d); a *= a;
                    softDot.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            softDot.Apply();
            return softDot;
        }
    }
}
