using System;
using UnityEngine;

namespace Rivet.Game
{
    // The broken cable as a rope (intro production review): a Verlet chain of 24 points with 3 constraint passes,
    // stepped at a fixed 120 Hz so it plays the same at any frame rate, drawn as one swept tube (8 sides) with the
    // sheathing peeled back 4 cm from the tip and 5 copper strands splayed out of it. Used by the intro and by
    // Level 1, so the cable he rolls under is the same one.
    // Links only pull (a slack rope can bunch up), so a coil dropped from the ceiling pays out and snaps taut.
    public class RopeSim
    {
        public const int Count = 24, Passes = 3;
        public const float Step = 1f / 120f;
        public readonly Vector3[] p = new Vector3[Count], prev = new Vector3[Count];
        public float segLen;
        public Vector3 anchor, gravity = new(0, -9.8f, 0);
        public float damping = 0.012f;
        public Func<int, Vector3> force;                 // extra acceleration per point (wind, the choreographed whip)
        public Func<Vector3, Vector3> collide;           // pushes a point out of whatever it's inside
        float acc;

        public RopeSim(Vector3 anchor, float length)
        {
            this.anchor = anchor; segLen = length / (Count - 1);
            for (int i = 0; i < Count; i++) p[i] = prev[i] = anchor + Vector3.down * segLen * i;
        }

        public Vector3 Tip => p[Count - 1];
        public Vector3 Velocity(int i) => (p[i] - prev[i]) / Step;
        public float Length => segLen * (Count - 1);

        // everything bunched at the anchor (coiled in the duct), moving at v
        public void Coil(Vector3 v, float jitter = 0.03f)
        {
            var r = new System.Random(5);
            for (int i = 0; i < Count; i++)
            {
                p[i] = anchor + new Vector3((float)r.NextDouble() - 0.5f, -(float)r.NextDouble(), (float)r.NextDouble() - 0.5f) * jitter;
                prev[i] = p[i] - v * Step;
            }
        }

        public void Advance(float dt)
        {
            acc += Mathf.Min(dt, 0.1f);
            while (acc >= Step) { Tick(); acc -= Step; }
        }

        void Tick()
        {
            float k = 1 - damping;
            for (int i = 1; i < Count; i++)
            {
                var a = gravity + (force != null ? force(i) : Vector3.zero);
                var cur = p[i];
                p[i] += (p[i] - prev[i]) * k + a * (Step * Step);
                prev[i] = cur;
            }
            p[0] = prev[0] = anchor;
            for (int pass = 0; pass < Passes; pass++)
            {
                // alternate the sweep direction each pass, so the stretch doesn't pile up at the tip
                for (int j = 0; j < Count - 1; j++)
                {
                    int i = pass % 2 == 0 ? j : Count - 2 - j;
                    var d = p[i + 1] - p[i];
                    float len = d.magnitude;
                    if (len <= segLen || len < 1e-6f) continue;          // slack: links only pull
                    var corr = d * ((len - segLen) / len);
                    if (i == 0) p[1] -= corr;
                    else { p[i] += corr * 0.5f; p[i + 1] -= corr * 0.5f; }
                }
                if (collide != null) for (int i = 1; i < Count; i++) p[i] = collide(p[i]);
            }
            // three passes leave it a few percent long under gravity: a last sweep down from the anchor takes up the stretch
            for (int i = 0; i < Count - 1; i++)
            {
                var d = p[i + 1] - p[i];
                float len = d.magnitude;
                if (len <= segLen) continue;
                var fix = d * (segLen / len - 1);
                p[i + 1] += fix; prev[i + 1] += fix;   // moved with its history, so taking up the stretch adds no speed
            }
        }
    }

    public class RopeCable : MonoBehaviour
    {
        public RopeSim sim;
        public float radius = 0.022f;
        const int Sides = 8;
        Mesh mesh;
        Vector3[] verts; Vector3[] normals; Vector2[] uvs;

        public static RopeCable Create(Transform parent, Vector3 anchor, float length, Material sheath, Material copper, string name = "Broken Cable")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rc = go.AddComponent<RopeCable>();
            rc.sim = new RopeSim(anchor, length);
            rc.mesh = new Mesh { name = "Rope" };
            rc.mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = rc.mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { sheath, copper };
            rc.BuildTopology();
            rc.Rebuild();
            return rc;
        }

        // the sheath: a ring per rope point; the frayed tip: an inner core 4 cm long where the sheath is peeled back,
        // three curled-back sheath flaps, and five copper strands splaying out of the core
        const int Strands = 5, StrandSeg = 4, StrandSides = 4, Flaps = 3, FlapSeg = 3;
        int sheathVerts, coreStart, flapStart, strandStart;

        void BuildTopology()
        {
            int n = RopeSim.Count;
            sheathVerts = n * (Sides + 1);
            coreStart = sheathVerts;
            int coreVerts = 2 * (Sides + 1);
            flapStart = coreStart + coreVerts;
            int flapVerts = Flaps * (FlapSeg + 1) * 2;
            strandStart = flapStart + flapVerts;
            int strandVerts = Strands * (StrandSeg + 1) * (StrandSides + 1);
            int total = strandStart + strandVerts;
            verts = new Vector3[total]; normals = new Vector3[total]; uvs = new Vector2[total];
            var sheathTris = new System.Collections.Generic.List<int>();
            var copperTris = new System.Collections.Generic.List<int>();
            void Tube(System.Collections.Generic.List<int> tris, int start, int rings, int sides)
            {
                for (int r = 0; r < rings - 1; r++)
                    for (int s = 0; s < sides; s++)
                    {
                        int a = start + r * (sides + 1) + s, b = a + sides + 1;
                        tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                    }
            }
            Tube(sheathTris, 0, n, Sides);
            Tube(sheathTris, coreStart, 2, Sides);            // the inner insulation (dark) is drawn with the sheath material
            for (int f = 0; f < Flaps; f++)
                for (int s = 0; s < FlapSeg; s++)
                {
                    int a = flapStart + f * (FlapSeg + 1) * 2 + s * 2;
                    sheathTris.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3, a, a + 1, a + 2, a + 1, a + 3, a + 2 });   // both faces
                }
            for (int k = 0; k < Strands; k++) Tube(copperTris, strandStart + k * (StrandSeg + 1) * (StrandSides + 1), StrandSeg + 1, StrandSides);
            mesh.vertices = verts;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(sheathTris, 0);
            mesh.SetTriangles(copperTris, 1);
        }

        void LateUpdate() => Rebuild();

        public void Rebuild()
        {
            if (sim == null) return;
            var pts = sim.p;
            int n = RopeSim.Count;
            // parallel-transport frames down the rope, so the tube never twists
            var t0 = Dir(0);
            var nrm = Vector3.Cross(t0, Mathf.Abs(t0.x) < 0.9f ? Vector3.right : Vector3.forward).normalized;
            float v = 0;
            for (int i = 0; i < n; i++)
            {
                var tan = Dir(i);
                nrm = Vector3.Cross(tan, Vector3.Cross(nrm, tan)).normalized;
                if (nrm.sqrMagnitude < 0.5f) nrm = Vector3.Cross(tan, Vector3.right).normalized;
                var bin = Vector3.Cross(tan, nrm);
                if (i > 0) v += (pts[i] - pts[i - 1]).magnitude;
                Ring(i * (Sides + 1), pts[i], nrm, bin, radius, Sides, v * 4);
            }
            // peeled back 4 cm: the dark inner insulation, a little thinner, carries on 4 cm past the sheath's end
            var tip = pts[n - 1]; var td = Dir(n - 1);
            var tn = Vector3.Cross(td, Mathf.Abs(td.x) < 0.9f ? Vector3.right : Vector3.forward).normalized; var tb = Vector3.Cross(td, tn);
            Ring(coreStart, tip, tn, tb, radius * 0.62f, Sides, 0);
            Ring(coreStart + Sides + 1, tip + td * 0.04f, tn, tb, radius * 0.55f, Sides, 1);
            // the sheath flaps curl back along the cable from its torn end
            for (int f = 0; f < Flaps; f++)
            {
                float a = f * Mathf.PI * 2 / Flaps + 0.4f;
                var outDir = tn * Mathf.Cos(a) + tb * Mathf.Sin(a);
                var side = Vector3.Cross(td, outDir);
                for (int s = 0; s <= FlapSeg; s++)
                {
                    float u = s / (float)FlapSeg;
                    var c = tip + outDir * (radius + 0.012f * u) - td * (0.03f * u * u) + td * 0.004f;
                    int idx = flapStart + f * (FlapSeg + 1) * 2 + s * 2;
                    float w = radius * 0.9f * (1 - 0.6f * u);
                    verts[idx] = c - side * w; verts[idx + 1] = c + side * w;
                    normals[idx] = normals[idx + 1] = outDir;
                    uvs[idx] = new Vector2(0, u); uvs[idx + 1] = new Vector2(1, u);
                }
            }
            // five copper strands out of the core, splaying and curling a little
            for (int k = 0; k < Strands; k++)
            {
                float a = k * Mathf.PI * 2 / Strands;
                var spread = tn * Mathf.Cos(a) + tb * Mathf.Sin(a);
                int start = strandStart + k * (StrandSeg + 1) * (StrandSides + 1);
                for (int s = 0; s <= StrandSeg; s++)
                {
                    float u = s / (float)StrandSeg;
                    var c = tip + td * (0.035f + 0.035f * u) + spread * (radius * 0.35f + 0.012f * u * u * (0.7f + 0.15f * k));
                    var dirS = (td + spread * 0.5f * u).normalized;
                    var sn = Vector3.Cross(dirS, spread).normalized; var sb = Vector3.Cross(dirS, sn);
                    Ring(start + s * (StrandSides + 1), c, sn, sb, 0.0028f * (1 - 0.35f * u), StrandSides, u);
                }
            }
            mesh.vertices = verts; mesh.normals = normals; mesh.uv = uvs;
            mesh.RecalculateBounds();
        }

        Vector3 Dir(int i)
        {
            var pts = sim.p; int n = RopeSim.Count;
            var d = i == 0 ? pts[1] - pts[0] : i == n - 1 ? pts[n - 1] - pts[n - 2] : pts[i + 1] - pts[i - 1];
            return d.sqrMagnitude > 1e-10f ? d.normalized : Vector3.down;
        }

        void Ring(int start, Vector3 c, Vector3 n, Vector3 b, float r, int sides, float v)
        {
            for (int s = 0; s <= sides; s++)
            {
                float a = s * Mathf.PI * 2 / sides;
                var dir = n * Mathf.Cos(a) + b * Mathf.Sin(a);
                verts[start + s] = c + dir * r; normals[start + s] = dir; uvs[start + s] = new Vector2(s / (float)sides, v);
            }
        }
    }
}
