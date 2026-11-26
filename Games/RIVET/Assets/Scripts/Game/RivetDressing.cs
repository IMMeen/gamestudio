using Rivet.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Rivet.Game
{
    // How Rivet reads against the dark (art review items 1 and 8):
    //  - a cool rim light from upper back-left that lights only Rivet (rendering layer 2), for a crisp silhouette edge;
    //  - a small reflection probe with a soft warm/cool cubemap, so the brushed steel has something to reflect;
    //  - a soft contact shadow on whatever is under him, fading and shrinking as he rises.
    public static class RivetDressing
    {
        public const uint RivetLayer = 1u << 1;   // rendering layer for Rivet-only lights

        public static void Apply(Transform rivetRoot, LevelDef def, System.Func<RivetSim> sim)
        {
            foreach (var r in rivetRoot.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask |= RivetLayer;

            // rim: a spot from behind and above-left, aimed back at the camera side of the ball
            var rim = new GameObject("Rim Light").AddComponent<Light>();
            rim.transform.SetParent(rivetRoot, false);
            rim.transform.localPosition = new Vector3(-0.55f, 0.6f, 0.7f);
            rim.transform.localRotation = Quaternion.LookRotation(-rim.transform.localPosition);
            rim.type = LightType.Spot; rim.spotAngle = 60; rim.innerSpotAngle = 30; rim.range = 2.5f;
            rim.color = new Color(0.7f, 0.85f, 1f); rim.intensity = 2.2f; rim.shadows = LightShadows.None;
            var data = rim.gameObject.AddComponent<UniversalAdditionalLightData>();
            data.renderingLayers = RivetLayer;

            var probe = new GameObject("Steel Reflections").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(rivetRoot, false);
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = EnvCube();
            probe.size = Vector3.one * 1.2f; probe.importance = 10; probe.intensity = 0.9f;
            probe.blendDistance = 0.1f;

            var shadow = new GameObject("Contact Shadow").AddComponent<ContactShadow>();
            shadow.transform.SetParent(rivetRoot.parent, false);
            shadow.Init(def, sim);
        }

        // A dim warehouse in a cubemap: dark below, cool grey-green above, a warm amber smear on one side (the lamps)
        // and a pale window band, all soft. Enough for the steel to show form as it rolls.
        static Cubemap env;
        static Cubemap EnvCube()
        {
            if (env) return env;
            const int n = 32;
            env = new Cubemap(n, TextureFormat.RGBA32, false) { name = "Rivet Env" };
            var faces = new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ };
            foreach (var f in faces)
            {
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1;
                        var d = f switch
                        {
                            CubemapFace.PositiveX => new Vector3(1, -v, -u), CubemapFace.NegativeX => new Vector3(-1, -v, u),
                            CubemapFace.PositiveY => new Vector3(u, 1, v), CubemapFace.NegativeY => new Vector3(u, -1, -v),
                            CubemapFace.PositiveZ => new Vector3(u, -v, 1), _ => new Vector3(-u, -v, -1),
                        };
                        d.Normalize();
                        var c = Color.Lerp(new Color(0.02f, 0.02f, 0.022f), new Color(0.16f, 0.2f, 0.19f), Mathf.Clamp01(d.y * 0.5f + 0.5f));
                        c += new Color(0.55f, 0.35f, 0.15f) * Mathf.Pow(Mathf.Clamp01(Vector3.Dot(d, new Vector3(0.8f, 0.3f, 0.5f).normalized)), 6);
                        c += new Color(0.4f, 0.48f, 0.45f) * Mathf.Pow(Mathf.Clamp01(Vector3.Dot(d, new Vector3(-0.5f, 0.75f, 0.4f).normalized)), 10);
                        c.a = 1;
                        px[y * n + x] = c;
                    }
                env.SetPixels(px, f);
            }
            env.Apply();
            return env;
        }
    }

    // A soft dark ellipse on the surface under Rivet: terrain tops, ramps, crates, catwalks and lifts (game px, y down).
    public class ContactShadow : MonoBehaviour
    {
        LevelDef def; System.Func<RivetSim> sim;
        Material mat; Transform quad;

        public void Init(LevelDef d, System.Func<RivetSim> s)
        {
            def = d; sim = s;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.name = "Blob"; go.transform.SetParent(transform, false);
            go.transform.localRotation = Quaternion.Euler(90, 0, 0); // lying on the floor, facing up
            mat = LevelEffects.AlphaBlend(); mat.SetColor("_BaseColor", new Color(0, 0, 0, 0.5f));
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            quad = go.transform;
        }

        void LateUpdate()
        {
            var s = sim?.Invoke(); if (s == null) return;   // never initialised (e.g. a copy saved into a scene): nothing to follow
            float ground = GroundBelow(s, s.x, s.y);
            float h = ground - (s.y + RivetSim.R);
            bool show = !s.gone && ground < float.MaxValue && h < 240;
            quad.gameObject.SetActive(show);
            if (!show) return;
            float k = Mathf.Clamp01(h / 240f);
            quad.localPosition = RivetSpace.ToWorld(s.x, ground, 0) + new Vector3(0, 0.006f, 0);
            quad.localScale = new Vector3(0.56f, 0.5f, 1) * Mathf.Lerp(1f, 0.45f, k);
            mat.SetColor("_BaseColor", new Color(0, 0, 0, 0.55f * (1 - k)));
        }

        // The nearest walkable top at or below y, straight down from x.
        float GroundBelow(RivetSim s, float x, float y)
        {
            float best = float.MaxValue, from = y - 4;
            void Seg(Vector2 a, Vector2 b)
            {
                if (Mathf.Abs(b.x - a.x) < 0.01f || x < Mathf.Min(a.x, b.x) || x > Mathf.Max(a.x, b.x)) return;
                float yy = Mathf.Lerp(a.y, b.y, (x - a.x) / (b.x - a.x));
                if (yy >= from && yy < best) best = yy;
            }
            void Poly(Vector2[] p) { for (int i = 0; i < p.Length; i++) Seg(p[i], p[(i + 1) % p.Length]); }
            foreach (var p in def.polys) Poly(p);
            foreach (var r in def.ramps) Poly(r.Points);
            foreach (var c in def.crates) Seg(new Vector2(c.x, c.y), new Vector2(c.x + c.width, c.y));
            foreach (var c in s.catwalks)
                if (c.state != RivetSim.CatwalkState.Gone && c.state != RivetSim.CatwalkState.Falling) Seg(new Vector2(c.x, c.y + c.dy), new Vector2(c.x + c.w, c.y + c.dy));
            foreach (var l in s.lifts) Seg(new Vector2(l.x, l.y), new Vector2(l.x + l.w, l.y));
            return best;
        }
    }
}
