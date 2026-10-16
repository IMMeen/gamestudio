using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // An enemy hit by Rivet's Static Burst: it locks rigid for a moment with lightning crackling round its outline,
    // then drops into its disabled pose and spits sparks (and the odd small zap) for a couple of seconds. The outline
    // is the convex hull of the enemy's mesh as the camera sees it, taken once at the hit, since it holds still while
    // rigid. The owner's visuals hold the pose while Rigid is true; this draws the lightning and sparks. Visual only.
    public class ShockOutline : MonoBehaviour
    {
        public const float RigidTime = 0.55f, SparkTime = 2f;
        const int Loop = 65, Crawl = 9;   // 2^n + 1 points, for midpoint displacement
        const float Restrike = 1 / 30f;
        static readonly Color Core = new(2.4f, 2.8f, 3.4f), Glow = new(0.3f, 0.6f, 1.5f), Spark = new(0.75f, 0.9f, 1f);

        LevelEffects fx;
        LineRenderer core, glow, crawl, crawlGlow;
        Light flash;
        readonly List<Vector2> hull = new();
        readonly List<float> along = new();   // running perimeter length at each hull corner
        Vector2 centre;
        float z, age = 99, restrikeT, flick = 1, zapT, sparkDue;
        readonly float[] loopJag = new float[Loop], crawlJag = new float[Crawl];
        readonly Vector3[] loopPts = new Vector3[Loop], crawlPts = new Vector3[Crawl];
        Vector2 crawlA, crawlB;

        static Mesh baked;
        static readonly List<Vector3> verts = new();
        static readonly List<Vector2> cloud = new();

        public bool Rigid => age < RigidTime;

        public static ShockOutline Make(Transform parent, LevelEffects fx)
        {
            var go = new GameObject("Shock");
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<ShockOutline>();
            s.fx = fx;
            s.glow = Lightning.Line(go.transform, "Shock Glow", Loop, 0.15f);
            s.core = Lightning.Line(go.transform, "Shock Outline", Loop, 0.032f);
            s.crawlGlow = Lightning.Line(go.transform, "Shock Zap Glow", Crawl, 0.08f);
            s.crawl = Lightning.Line(go.transform, "Shock Zap", Crawl, 0.018f);
            s.flash = new GameObject("Shock Light").AddComponent<Light>();
            s.flash.transform.SetParent(go.transform, false);
            s.flash.type = LightType.Point; s.flash.color = new Color(0.6f, 0.8f, 1f); s.flash.range = 2.2f;
            s.flash.shadows = LightShadows.None; s.flash.enabled = false;
            return s;
        }

        // The hit: trace the outline of everything rendered under body and start the shock.
        public void Strike(Transform body)
        {
            Trace(body);
            if (hull.Count < 3) return;
            age = 0; restrikeT = 0; zapT = 0; sparkDue = 0;
        }

        // The enemy came back early (Rivet respawned): drop whatever's left of the shock.
        public void Stop() { age = 99; core.enabled = glow.enabled = crawl.enabled = crawlGlow.enabled = flash.enabled = false; }

        void Trace(Transform body)
        {
            cloud.Clear(); z = float.MaxValue;
            foreach (var r in body.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                Mesh m = null; Matrix4x4 to = r.localToWorldMatrix;
                if (r is SkinnedMeshRenderer smr)
                {
                    if (!baked) baked = new Mesh();   // static: check it survived the last play session
                    smr.BakeMesh(baked, true); m = baked;
                    to = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                }
                else if (r.TryGetComponent<MeshFilter>(out var mf)) m = mf.sharedMesh;
                if (m && m.isReadable)
                {
                    m.GetVertices(verts);
                    int step = Mathf.Max(1, verts.Count / 1500);
                    for (int i = 0; i < verts.Count; i += step) Add(to.MultiplyPoint3x4(verts[i]));
                }
                else   // no readable mesh: its bounds will do
                {
                    var b = r.bounds;
                    for (int i = 0; i < 8; i++) Add(new Vector3(i % 2 == 0 ? b.min.x : b.max.x, (i / 2) % 2 == 0 ? b.min.y : b.max.y, i < 4 ? b.min.z : b.max.z));
                }
            }
            z -= 0.05f;   // just in front of its nearest face
            ConvexHull(cloud, hull);
            along.Clear(); centre = Vector2.zero; float run = 0;
            for (int i = 0; i < hull.Count; i++)
            {
                along.Add(run); centre += hull[i];
                run += Vector2.Distance(hull[i], hull[(i + 1) % hull.Count]);
            }
            along.Add(run);
            if (hull.Count > 0) centre /= hull.Count;
        }

        void Add(Vector3 w) { cloud.Add(w); z = Mathf.Min(z, w.z); }

        // Andrew's monotone chain; out is counter-clockwise with no repeated end point.
        static void ConvexHull(List<Vector2> p, List<Vector2> h)
        {
            h.Clear();
            if (p.Count < 3) return;
            p.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
            for (int pass = 0; pass < 2; pass++)
            {
                int start = h.Count;
                for (int k = 0; k < p.Count; k++)
                {
                    var q = p[pass == 0 ? k : p.Count - 1 - k];
                    while (h.Count >= start + 2 && Cross(h[h.Count - 2], h[h.Count - 1], q) <= 0) h.RemoveAt(h.Count - 1);
                    h.Add(q);
                }
                h.RemoveAt(h.Count - 1);
            }
        }

        // The point a fraction u of the way round the outline, and the way out from it.
        Vector2 OnOutline(float u, out Vector2 outward)
        {
            float d = Mathf.Repeat(u, 1) * along[hull.Count];
            int i = 0; while (i < hull.Count - 1 && along[i + 1] < d) i++;
            var a = hull[i]; var b = hull[(i + 1) % hull.Count];
            float seg = along[i + 1] - along[i];
            var p = seg > 0 ? Vector2.Lerp(a, b, (d - along[i]) / seg) : a;
            outward = (p - centre).normalized;
            return p;
        }

        void LateUpdate()
        {
            if (age > RigidTime + SparkTime) return;
            float dt = Time.deltaTime;
            age += dt;
            restrikeT -= dt;
            bool restrike = restrikeT <= 0;
            if (restrike) { restrikeT = Restrike; flick = Random.Range(0.6f, 1.15f); }

            // rigid: the whole outline crackles, with a zap jumping across the body
            bool rigid = Rigid;
            core.enabled = glow.enabled = rigid;
            if (rigid)
            {
                float b = flick * Mathf.Clamp01((RigidTime - age) / 0.15f);
                if (restrike)
                {
                    Lightning.Jag(loopJag, 0.05f);
                    float spin = Random.value;   // so the seam isn't always in the same place
                    for (int i = 0; i < Loop; i++)
                    {
                        var p = OnOutline(spin + i / (Loop - 1f), out var o);
                        p += o * (0.03f + loopJag[i] + Random.Range(-0.012f, 0.012f));
                        loopPts[i] = new Vector3(p.x, p.y, z);
                    }
                    loopPts[Loop - 1] = loopPts[0];
                    core.SetPositions(loopPts); glow.SetPositions(loopPts);
                    crawlA = OnOutline(Random.value, out _); crawlB = OnOutline(Random.value, out _);
                }
                Lightning.Tint(core, glow, Core, Glow, b);
                Zap(restrike && Random.value < 0.7f, b);
                flash.enabled = true;
                flash.transform.position = new Vector3(centre.x, centre.y, -1.1f);   // in front of the walls
                flash.intensity = 3 * b;
                return;
            }

            // inactive: sparks off its body, tailing away, and now and then a small zap between two nearby points
            float u = Mathf.Clamp01((age - RigidTime) / SparkTime), rate = 30 * (1 - u) * (1 - u);   // spurts a second
            for (sparkDue += rate * dt; sparkDue >= 1; sparkDue--)
            {
                if (!fx) continue;
                var p = OnOutline(Random.value, out var o);
                fx.Sparks(new Vector3(p.x, p.y, z) - new Vector3(o.x, o.y, 0) * 0.04f, Random.Range(3, 7), Spark);
            }
            if (restrike)
            {
                zapT = Random.value < 0.25f * (1 - u) ? Random.Range(0.04f, 0.1f) : zapT;
                if (zapT > 0) { float at = Random.value; crawlA = OnOutline(at, out _); crawlB = OnOutline(at + Random.Range(0.06f, 0.15f), out _); }
            }
            zapT -= dt;
            Zap(restrike && zapT > 0, flick * (1 - u) * 0.8f);
            if (zapT <= 0) crawl.enabled = crawlGlow.enabled = false;
            flash.enabled = zapT > 0;
            flash.intensity = 1.5f * flick * (1 - u);
            if (age > RigidTime + SparkTime) Stop();
        }

        // A short arc from crawlA to crawlB, re-shaped on a re-strike.
        void Zap(bool reshape, float b)
        {
            if (reshape)
            {
                Lightning.Jag(crawlJag, Vector2.Distance(crawlA, crawlB) * 0.2f);
                var d = crawlB - crawlA; var side = new Vector2(-d.y, d.x).normalized;
                for (int i = 0; i < Crawl; i++)
                {
                    var p = Vector2.Lerp(crawlA, crawlB, i / (Crawl - 1f)) + side * crawlJag[i];
                    crawlPts[i] = new Vector3(p.x, p.y, z);
                }
                crawl.SetPositions(crawlPts); crawlGlow.SetPositions(crawlPts);
                crawl.enabled = crawlGlow.enabled = true;
            }
            Lightning.Tint(crawl, crawlGlow, Core, Glow, b * 0.8f);
        }
    }

    // Shared bits for drawing lightning with LineRenderers.
    public static class Lightning
    {
        // A stroke: additive, with the soft dot sampled down its middle column only, so the line is soft across its
        // width but doesn't fade towards its ends.
        public static LineRenderer Line(Transform parent, string name, int points, float width)
        {
            var lr = new GameObject(name).AddComponent<LineRenderer>();
            lr.transform.SetParent(parent, false);
            lr.useWorldSpace = true; lr.positionCount = points; lr.widthMultiplier = width;
            lr.sharedMaterial = LevelEffects.Additive();
            lr.textureMode = LineTextureMode.Stretch;
            lr.sharedMaterial.SetTextureScale("_BaseMap", new Vector2(0, 1));
            lr.sharedMaterial.SetTextureOffset("_BaseMap", new Vector2(0.5f, 0));
            lr.numCapVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off; lr.enabled = false;
            return lr;
        }

        // Midpoint displacement: o[0] and o[^1] stay 0; each halving of the step adds a smaller random kink.
        public static void Jag(float[] o, float amp)
        {
            int n = o.Length; o[0] = o[n - 1] = 0;
            for (int step = n - 1; step > 1; step /= 2, amp *= 0.55f)
                for (int i = step / 2; i < n - 1; i += step)
                    o[i] = (o[i - step / 2] + o[i + step / 2]) / 2 + Random.Range(-amp, amp);
        }

        public static void Tint(LineRenderer core, LineRenderer glow, Color coreC, Color glowC, float b)
        {
            core.sharedMaterial.SetColor("_BaseColor", coreC * b);
            glow.sharedMaterial.SetColor("_BaseColor", glowC * b);
        }
    }
}
