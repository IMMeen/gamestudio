using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // Soft additive light cards over the Underground's distant tunnels (Phase 2 test, Level 32): each tunnel's far end glows (green
    // tubes, a lit carriage, or warm sodium), a touch of it flickers, and the bloom does the rest. Cards stand on the far layer's
    // depth, so they slide with it; the green haze in front of them gives the falloff with depth. Cheap: no lights, no shadows.
    public class UndergroundGlow : MonoBehaviour
    {
        class Card { public Renderer r; public Material m; public Color col; public float seed, baseA; }
        readonly List<Card> cards = new();

        public static void Spawn(Transform backdropRoot, float factor, float camDist, List<Vector4> glows, float strength = 1f)
        {
            var go = new GameObject("Underground Glow");
            go.transform.SetParent(backdropRoot, false);
            var g = go.AddComponent<UndergroundGlow>();
            var tex = CityAtmosphere.SoftDot();
            foreach (var v in glows)
            {
                int mood = (int)v.z;
                Color col = mood == 2 ? new Color(1f, 0.62f, 0.25f) : mood == 1 ? new Color(0.55f, 1f, 0.78f) : new Color(0.35f, 1f, 0.6f);
                var world = Backdrop.LayerWorld(factor, camDist, v.x, v.y);
                // a wide soft pool and a tighter bright core
                for (int k = 0; k < 2; k++)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
                    q.name = "Tunnel Glow"; q.transform.SetParent(go.transform, false);
                    q.transform.position = world + new Vector3(0, 0, -0.05f * (k + 1));
                    float size = (k == 0 ? 7.5f : 2.6f) * (factor < 0.15f ? 1.4f : 1f) * (factor < 0.25f ? 0.7f : 1f);
                    q.transform.localScale = new Vector3(size * 1.3f, size, 1);
                    var m = LevelEffects.Additive(); m.SetTexture("_BaseMap", tex);
                    var c = new Card { m = m, col = col, seed = v.w * 3.1f + k, baseA = (k == 0 ? 0.22f : 0.5f) * strength };
                    m.SetColor("_BaseColor", col * c.baseA);
                    var r = q.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                    c.r = r; g.cards.Add(c);
                }
            }
        }

        void Update()
        {
            float t = Time.time;
            foreach (var c in cards)
            {
                float f = 0.88f + 0.12f * Mathf.PerlinNoise(t * 1.3f, c.seed);
                if (Mathf.PerlinNoise(t * 11f, c.seed + 9f) > 0.93f) f *= 0.55f;   // the odd stutter
                c.m.SetColor("_BaseColor", c.col * (c.baseA * f));
            }
        }

        void OnDestroy() { foreach (var c in cards) if (c.m) Destroy(c.m); }
    }
}
