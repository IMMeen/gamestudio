using System.Collections.Generic;
using Rivet.Sim;
using TMPro;
using UnityEngine;

namespace Rivet.Game
{
    // The ghost of the best run (spec section 9): a translucent pale-blue Rivet labelled BEST, replayed against the
    // timer from a 30 Hz recording of position, spin and current chain. It casts no light and never interacts.
    // On a chain a faint dashed line ties it to the chain; falls replay as a jump straight back to the checkpoint;
    // when its time runs out it fades into the portal.
    public class GhostRunner : MonoBehaviour
    {
        static readonly Color Pale = new(0.55f, 0.75f, 1f);

        ChallengeRecords.Ghost ghost;
        IReadOnlyList<RivetSim.Chain> chains;
        Transform body;
        Material mat;
        LineRenderer tether;
        TextMeshPro label;

        // Recording, sampled the same way the prototype does.
        public static void Record(List<float> samples, RivetSim sim)
        {
            float ang = Mathf.Repeat(sim.angle, Mathf.PI * 2);
            samples.Add(Mathf.Round(sim.x)); samples.Add(Mathf.Round(sim.y)); samples.Add(Mathf.Round(ang * 100));
            samples.Add(sim.chain != null ? sim.chains.IndexOf(sim.chain) : -1);
        }

        public static GhostRunner Create(Transform parent, ChallengeRecords.Ghost ghost, IReadOnlyList<RivetSim.Chain> chains, GameObject rivetModel)
        {
            var go = new GameObject("Ghost");
            go.transform.SetParent(parent, false);
            var g = go.AddComponent<GhostRunner>();
            g.ghost = ghost; g.chains = chains;
            g.Build(rivetModel);
            return g;
        }

        void Build(GameObject rivetModel)
        {
            // additive, unlit: drawn over the darkness so it's always visible, and lights nothing
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            LevelLighting.SetAdditive(mat);
            mat.SetColor("_BaseColor", new Color(Pale.r, Pale.g, Pale.b, 0.45f));

            body = new GameObject("Body").transform; body.SetParent(transform, false);
            if (rivetModel)
            {
                var m = Instantiate(rivetModel, body, false);
                foreach (var r in m.GetComponentsInChildren<Renderer>())
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(s.GetComponent<Collider>());
                s.transform.SetParent(body, false); s.transform.localScale = Vector3.one * 0.36f;
                s.GetComponent<Renderer>().sharedMaterial = mat;
            }

            var lgo = new GameObject("BEST");
            lgo.transform.SetParent(transform, false); lgo.transform.localPosition = new Vector3(0, 0.3f, -0.3f);
            label = lgo.AddComponent<TextMeshPro>();
            if (RivetUI.BodyFont) label.font = RivetUI.BodyFont;
            label.text = "BEST"; label.fontSize = 1.1f; label.alignment = TextAlignmentOptions.Center; label.color = Pale;
            lgo.SetActive(!RivetUI.NoText);
            label.rectTransform.sizeDelta = new Vector2(1, 0.3f);

            tether = new GameObject("Tether").AddComponent<LineRenderer>();
            tether.transform.SetParent(transform.parent, false);
            tether.positionCount = 2; tether.widthMultiplier = 0.015f; tether.useWorldSpace = true;
            var tmat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(tmat);
            tmat.SetTexture("_BaseMap", DashTexture());
            tmat.SetColor("_BaseColor", new Color(Pale.r, Pale.g, Pale.b, 0.35f));
            tether.sharedMaterial = tmat; tether.textureMode = LineTextureMode.Tile;
            tether.enabled = false;
        }

        void OnDestroy() { if (tether) Destroy(tether.gameObject); }

        static Texture2D dash;
        static Texture2D DashTexture()
        {
            if (dash) return dash;
            dash = new Texture2D(8, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            for (int i = 0; i < 8; i++) dash.SetPixel(i, 0, new Color(1, 1, 1, i < 3 ? 1 : 0));
            dash.Apply();
            return dash;
        }

        // t = the run's clock (runTime). Before "Go!" it is 0, so the ghost waits at the start with Rivet.
        public void Show(float t)
        {
            var s = ghost.s; int n = s.Count / 4;
            if (n < 2 || t > ghost.t + 0.25f) { gameObject.SetActive(false); tether.enabled = false; return; }
            gameObject.SetActive(true);
            float f = Mathf.Min(n - 1.001f, t * ChallengeRecords.GhostHz);
            int i = Mathf.FloorToInt(f); float u = f - i;
            int a = i * 4, b = Mathf.Min(n - 1, i + 1) * 4;
            bool jump = Mathf.Sqrt((s[b] - s[a]) * (s[b] - s[a]) + (s[b + 1] - s[a + 1]) * (s[b + 1] - s[a + 1])) > 150; // a respawn: don't slide
            float x = jump ? s[a] : Mathf.Lerp(s[a], s[b], u), y = jump ? s[a + 1] : Mathf.Lerp(s[a + 1], s[b + 1], u);
            float da = (s[b + 2] - s[a + 2]) / 100f;
            if (da > Mathf.PI) da -= Mathf.PI * 2; if (da < -Mathf.PI) da += Mathf.PI * 2;
            float ang = s[a + 2] / 100f + da * u;
            int ci = (int)s[a + 3];

            transform.localPosition = RivetSpace.ToWorld(x, y, -0.05f);
            body.localRotation = Quaternion.Euler(0, 0, -ang * Mathf.Rad2Deg);
            float fade = t > ghost.t ? Mathf.Max(0, 1 - (t - ghost.t) / 0.25f) : 1;
            mat.SetColor("_BaseColor", new Color(Pale.r, Pale.g, Pale.b, 0.45f * fade));
            label.alpha = 0.75f * fade;

            if (ci >= 0 && ci < chains.Count)
            {
                var ch = chains[ci];
                var anchor = transform.parent.TransformPoint(RivetSpace.ToWorld(ch.x, ch.ay, -0.05f));
                tether.enabled = true;
                tether.SetPosition(0, anchor); tether.SetPosition(1, transform.position);
            }
            else tether.enabled = false;
        }
    }
}
