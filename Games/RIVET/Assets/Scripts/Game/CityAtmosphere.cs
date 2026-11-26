using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // City art pass, Phase 1 prototype (Matt's city critique, 2026-11-09): the layers that sit between the player and the
    // street and between the street and the sky. Built on ONE test level (Level 28) until Matt approves it.
    //   - Ash and embers drifting across the whole frame (not only near fires), following the camera.
    //   - Foreground silhouettes at z in front of Rivet: lamp posts, drooping cables, rebar tufts, in near-black, so the
    //     street has a front as well as a back (the warehouse plan did the same with its pylons).
    //   - Haze sheets between the depth bands so the far blocks step back instead of stacking flat.
    // Reads nothing from the sim, changes nothing in it.
    public class CityAtmosphere : MonoBehaviour
    {
        // Which built-in levels carry the Phase 1 look: Matt approved it on Level 28 (2026-11-09) and it rolls out across the Streets
        // stratum: Levels 27 to 31 (indices 26-30). The Underground and Rooftops get their own looks (Phase 2).
        public static bool Enabled(int levelIndex) => levelIndex >= Levels.CityStart && levelIndex <= Levels.CityStart + 4;

        public const float ForegroundZ = -3.1f;
        Transform ashRoot;
        ParticleSystem ash, embers;
        Camera cam;

        public static CityAtmosphere Build(LevelDef def, Transform parent)
        {
            var go = new GameObject("City Atmosphere");
            go.transform.SetParent(parent, false);
            var a = go.AddComponent<CityAtmosphere>();
            a.cam = Camera.main;
            a.Ash();
            a.Foreground(def);
            a.Haze(def);
            return a;
        }

        // The street's front face: the pack's cracked dirt-and-asphalt ground is brown-orange, which warmed the whole strip of foreground
        // against the cold look. A desaturated, cooled, slightly darkened copy of it (once, 1024 px) keeps the cracks and the grain.
        static Texture2D coolStreet; static Texture2D coolSource;
        public static Texture2D CoolStreet(Texture2D src)
        {
            if (!src) return null;
            if (coolStreet && coolSource == src) return coolStreet;
            var rt = RenderTexture.GetTemporary(1024, 1024, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(1024, 1024, TextureFormat.RGBA32, true, false) { name = "CoolStreet", wrapMode = TextureWrapMode.Repeat };
            t.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0);
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            var px = t.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                float r = px[i].r / 255f, g = px[i].g / 255f, b = px[i].b / 255f;
                float l = 0.299f * r + 0.587f * g + 0.114f * b;
                r = Mathf.Lerp(r, l, 0.82f) * 0.80f; g = Mathf.Lerp(g, l, 0.82f) * 0.88f; b = Mathf.Lerp(b, l, 0.82f) * 1.02f;
                px[i] = new Color32((byte)Mathf.Clamp(r * 255, 0, 255), (byte)Mathf.Clamp(g * 255, 0, 255), (byte)Mathf.Clamp(b * 255, 0, 255), 255);
            }
            t.SetPixels32(px); t.Apply(true);
            coolStreet = t; coolSource = src;
            return t;
        }

        // ---------------- ash and embers ----------------
        void Ash()
        {
            var ashMat = LevelEffects.AlphaBlend(); ashMat.SetTexture("_BaseMap", SoftDot());
            var emberMat = LevelEffects.Additive(); emberMat.SetTexture("_BaseMap", SoftDot());
            ashRoot = new GameObject("Ash Field").transform; ashRoot.SetParent(transform, false);

            ash = LevelEffects.Particles("Ash", ashRoot, ashMat, 420, worldSpace: true);
            var m = ash.main; m.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f); m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.8f, 0.76f, 0.72f, 0.7f), new Color(0.55f, 0.5f, 0.48f, 0.5f));
            m.startSpeed = 0; m.gravityModifier = 0.0f;
            var e = ash.emission; e.rateOverTime = 34;
            var sh = ash.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(26f, 9f, 9f);   // a slab round the camera, front to back
            var vel = ash.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.35f, 0.9f); vel.y = new ParticleSystem.MinMaxCurve(-0.38f, -0.12f); vel.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            var noise = ash.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.35f; noise.scrollSpeed = 0.2f;
            var col = ash.colorOverLifetime; col.enabled = true; col.color = LevelEffects.Fade();
            ash.Simulate(10f, true, true); ash.Play();

            embers = LevelEffects.Particles("Drifting Embers", ashRoot, emberMat, 120, worldSpace: true);
            m = embers.main; m.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f); m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.2f, 0.9f), new Color(1f, 0.35f, 0.1f, 0.6f));
            m.startSpeed = 0;
            e = embers.emission; e.rateOverTime = 7;
            sh = embers.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(24f, 3f, 6f);
            vel = embers.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.5f, 1.1f); vel.y = new ParticleSystem.MinMaxCurve(0.05f, 0.3f); vel.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            noise = embers.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.5f;
            col = embers.colorOverLifetime; col.enabled = true; col.color = LevelEffects.Fade();
            embers.Simulate(8f, true, true); embers.Play();
        }

        void LateUpdate()
        {
            if (!cam) cam = Camera.main;
            if (!cam || !ashRoot) return;
            var p = cam.transform.position;
            ashRoot.position = new Vector3(p.x, p.y + 0.5f, 3.5f);   // the slab spans z -1 to 8: in front of the street and out over the ruins
        }

        // ---------------- foreground silhouettes ----------------
        // Near-black shapes at ForegroundZ, between the camera and Rivet. Sparse, thin, and tall or high up, so they frame the
        // street without ever hiding the play strip: a lamp post leaning on a ground lip, a cable drooping across the top
        // of the frame, a tuft of rebar breaking the bottom corner.
        void Foreground(LevelDef def)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.012f, 0.012f, 0.014f) };
            mat.SetFloat("_Smoothness", 0f); mat.SetFloat("_Metallic", 0f);
            var rng = new System.Random(901 + (int)def.xMax);
            float groundY = 460;
            int placed = 0;
            for (float x = 1300; x < def.xMax - 400;)
            {
                int kind = placed < 3 ? placed : rng.Next(3);   // the first three are a lamp, a cable and a rebar tuft, so the test captures always show each
                placed++;
                float w;
                if (kind == 0) { Lamp(mat, x, groundY, rng); w = 260; }
                else if (kind == 1) { Cable(mat, x, rng); w = 900; }
                else { Rebar(mat, x, groundY, rng); w = 200; }
                x += w + 800 + (float)rng.NextDouble() * 1100;
            }
        }

        GameObject Poly(string name, Vector2[] pts, Material mat)
        {
            var go = LevelBuilder.Extrude(name, pts, mat, transform, 0.02f);
            go.transform.localPosition = new Vector3(0, 0, ForegroundZ);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            return go;
        }

        void Lamp(Material mat, float x, float groundY, System.Random rng)
        {
            float lean = ((float)rng.NextDouble() - 0.5f) * 40, h = 560 + (float)rng.NextDouble() * 120;
            float top = groundY + 30 - h;
            // post (a slim tapering shaft, slightly out of true), then a bent arm and the lamp head hanging off it
            Poly("Lamp Post", new[] { new Vector2(x - 9, groundY + 140), new Vector2(x - 5 + lean, top), new Vector2(x + 5 + lean, top), new Vector2(x + 9, groundY + 140) }, mat);
            float dir = rng.NextDouble() < 0.5 ? -1 : 1, ax = x + lean;
            Poly("Lamp Arm", new[] { new Vector2(ax - 5, top + 6), new Vector2(ax + dir * 70, top - 22), new Vector2(ax + dir * 110, top - 6), new Vector2(ax + dir * 76, top - 8), new Vector2(ax + 5, top + 18) }, mat);
            float hx = ax + dir * 108;
            Poly("Lamp Head", new[] { new Vector2(hx - 26, top - 6), new Vector2(hx + 26, top - 6), new Vector2(hx + 18, top + 16), new Vector2(hx - 18, top + 16) }, mat);
            // the head hangs by a thread of wire: a broken fixture
            Poly("Lamp Wire", new[] { new Vector2(hx - 1.5f, top + 14), new Vector2(hx + 1.5f, top + 14), new Vector2(hx + 4, top + 70), new Vector2(hx + 1, top + 72) }, mat);
        }

        void Cable(Material mat, float x, System.Random rng)
        {
            // a power cable drooping across the top of the frame between two pole stubs, with a tail trailing off one end
            float sag = 70 + (float)rng.NextDouble() * 60, span = 700 + (float)rng.NextDouble() * 400, y0 = 10 + (float)rng.NextDouble() * 50;
            const int N = 14;
            var top = new List<Vector2>(); var bot = new List<Vector2>();
            for (int i = 0; i <= N; i++)
            {
                float u = i / (float)N, px = x + span * u, py = y0 + 4 * sag * u * (1 - u);
                top.Add(new Vector2(px, py)); bot.Add(new Vector2(px, py + 5));
            }
            bot.Reverse(); top.AddRange(bot);
            Poly("Cable", top.ToArray(), mat);
            // a pole stub at the left end, cut off by the top of the frame
            Poly("Pole Stub", new[] { new Vector2(x - 10, y0 - 300), new Vector2(x + 10, y0 - 300), new Vector2(x + 7, y0 + 140), new Vector2(x - 7, y0 + 140) }, mat);
            // the cross-arm and a dangling severed line
            Poly("Cross Arm", new[] { new Vector2(x - 60, y0 - 12), new Vector2(x + 60, y0 - 12), new Vector2(x + 60, y0 - 2), new Vector2(x - 60, y0 - 2) }, mat);
            float tx = x + span;
            Poly("Cable Tail", new[] { new Vector2(tx - 2.5f, y0), new Vector2(tx + 2.5f, y0), new Vector2(tx + 40, y0 + 240 + (float)rng.NextDouble() * 80), new Vector2(tx + 34, y0 + 244 + (float)rng.NextDouble() * 80) }, mat);
        }

        void Rebar(Material mat, float x, float groundY, System.Random rng)
        {
            // a broken slab corner with rebar spikes, low in the frame, so the bottom edge isn't a clean line
            var pts = new List<Vector2> { new(x - 70, groundY + 180), new(x - 50, groundY + 70), new(x + 20, groundY + 58), new(x + 90, groundY + 90), new(x + 120, groundY + 180) };
            Poly("Slab Corner", pts.ToArray(), mat);
            for (int i = 0; i < 5; i++)
            {
                float bx = x - 50 + i * 26 + (float)rng.NextDouble() * 12, len = 90 + (float)rng.NextDouble() * 120, bend = ((float)rng.NextDouble() - 0.5f) * 60;
                Poly("Rebar", new[] { new Vector2(bx - 2f, groundY + 70), new Vector2(bx + 2f, groundY + 70), new Vector2(bx + bend + 1.5f, groundY + 70 - len), new Vector2(bx + bend - 1.5f, groundY + 70 - len) }, mat);
            }
        }

        // ---------------- haze sheets ----------------
        // Soft vertical-gradient quads standing between the depth bands: the far street's blocks and the towers behind them
        // each lose contrast to the one in front, which is what makes a flat silhouette stack read as distance.
        void Haze(LevelDef def)
        {
            var mat = LevelEffects.AlphaBlend();
            mat.SetTexture("_BaseMap", HazeGradient());
            float[] z = { 9f, 19f, 36f };
            Color[] c = { new Color(0.34f, 0.35f, 0.4f, 0.10f), new Color(0.42f, 0.34f, 0.32f, 0.14f), new Color(0.5f, 0.32f, 0.24f, 0.2f) };
            for (int i = 0; i < z.Length; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
                q.name = "Haze " + i; q.transform.SetParent(transform, false);
                float w = (def.xMax + 3000) / RivetSpace.PxPerUnit;
                q.transform.localScale = new Vector3(w, 9f + z[i] * 0.25f, 1);
                q.transform.localPosition = new Vector3(def.xMax / 2f / RivetSpace.PxPerUnit, -3.4f, z[i]);
                var r = q.GetComponent<Renderer>(); r.sharedMaterial = new Material(mat); r.sharedMaterial.SetColor("_BaseColor", c[i]);
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.renderingLayerMask = CityVisuals.BackLayer;
            }
        }

        static Texture2D hazeTex, dotTex;
        internal static Texture2D HazeGradient()
        {
            if (hazeTex) return hazeTex;
            const int H = 64;
            hazeTex = new Texture2D(1, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < H; y++)
            {
                float u = y / (H - 1f);                       // 0 = bottom: the street fog is thickest at the ground and thins upward
                float a = Mathf.Pow(1 - u, 1.6f);
                hazeTex.SetPixel(0, y, new Color(1, 1, 1, a));
            }
            hazeTex.Apply();
            return hazeTex;
        }

        internal static Texture2D SoftDot()
        {
            if (dotTex) return dotTex;
            const int N = 32;
            dotTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(N / 2f - 0.5f, N / 2f - 0.5f)) / (N / 2f);
                dotTex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1 - d) * Mathf.Clamp01(1 - d)));
            }
            dotTex.Apply();
            return dotTex;
        }
    }
}
