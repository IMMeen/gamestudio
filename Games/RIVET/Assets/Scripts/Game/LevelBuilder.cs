using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Game
{
    // Builds the concrete terrain by extruding each level's 2D polygons along Z, with world-space UVs for the
    // tiling concrete texture and a worn lip of faded yellow safety paint along every top edge (spec section 6).
    // Collision never comes from here (RivetSim owns it).
    public static class LevelBuilder
    {
        public const float Depth = 1.6f;    // world units of extrusion, centred on z = 0
        const float UvScale = 0.5f;         // texture repeats every 2 units
        const float PaintHeight = 0.045f, LipHeight = 0.03f;

        public static GameObject Build(LevelDef def, Transform parent, Material concrete, Material rubble, Material crate, Material paint, bool buildCrates)
        {
            var root = new GameObject(def.name);
            root.transform.SetParent(parent, false);
            int n = 0;
            foreach (var poly in def.polys) Extrude($"Terrain {n++}", poly, concrete, root.transform, 1f, paint);
            n = 0;
            // fallen-panel ramps: the triangle is rubble; RivetGame lays a steel panel along its slope
            foreach (var r in def.ramps) Extrude($"Ramp Rubble {n++}", r.Points, rubble, root.transform, 0.85f);
            if (buildCrates)
            {
                n = 0;
                foreach (var c in def.crates)
                {
                    // the Watcher's blast doors are built at their full height, floor to ceiling; WatcherVisuals slides
                    // them up and down out of their floor slots (the floor in front hides what's below it)
                    if (RivetSim.IsGateSlot(def, c))
                    {
                        Extrude(BlastDoorName(c), new[] { new Vector2(c.x, c.yMax), new Vector2(c.x, RivetSim.GATE_CEILING), new Vector2(c.xMax, RivetSim.GATE_CEILING), new Vector2(c.xMax, c.yMax) }, crate, root.transform, 0.8f);
                        continue;
                    }
                    Extrude($"Crate {n++}", new[] { new Vector2(c.x, c.y + c.height), new Vector2(c.x, c.y), new Vector2(c.x + c.width, c.y), new Vector2(c.x + c.width, c.y + c.height) }, crate, root.transform, 0.8f);
                }
            }
            return root;
        }

        public static string BlastDoorName(Rect slot) => $"Blast Door {slot.x:0}";

        public static GameObject Extrude(string name, Vector2[] pxPoly, Material mat, Transform parent, float depthScale = 1f, Material paint = null)
        {
            var pts = new List<Vector2>(pxPoly.Length);
            foreach (var p in pxPoly) pts.Add(new Vector2(p.x / RivetSpace.PxPerUnit, -p.y / RivetSpace.PxPerUnit));
            if (SignedArea(pts) < 0) pts.Reverse(); // counter-clockwise in world space

            float zf = -Depth * 0.5f * depthScale, zb = Depth * 0.5f * depthScale;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();

            // front cap (faces -Z, toward the camera)
            var cap = Triangulate(pts);
            int f0 = verts.Count;
            foreach (var p in pts) { verts.Add(new Vector3(p.x, p.y, zf)); uvs.Add(p * UvScale); }
            for (int i = 0; i < cap.Count; i += 3) { tris.Add(f0 + cap[i]); tris.Add(f0 + cap[i + 1]); tris.Add(f0 + cap[i + 2]); }

            // side walls, with their own vertices so normals stay hard
            float run = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i]; var b = pts[(i + 1) % pts.Count];
                float len = Vector2.Distance(a, b);
                int s = verts.Count;
                verts.Add(new Vector3(a.x, a.y, zf)); verts.Add(new Vector3(b.x, b.y, zf));
                verts.Add(new Vector3(b.x, b.y, zb)); verts.Add(new Vector3(a.x, a.y, zb));
                uvs.Add(new Vector2(run, zf) * UvScale); uvs.Add(new Vector2(run + len, zf) * UvScale);
                uvs.Add(new Vector2(run + len, zb) * UvScale); uvs.Add(new Vector2(run, zb) * UvScale);
                run += len;
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
            }

            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;

            if (paint) AddSafetyPaint(go.transform, pts, zf, zb, paint);
            return go;
        }

        // Faded yellow paint on the front of every walkable top edge, plus a thin strip on the top face where the lip
        // is worn. The paint is broken into worn runs with gaps and varying height rather than one continuous stripe.
        // Under each lip, a grime strip: drip stains and a darkening toward the bottom of the face (art review item 9).
        // Edges at the off-screen floor bottom are skipped.
        const float GrimeDepth = 2.6f;
        static Material grimeMat;

        static void AddSafetyPaint(Transform parent, List<Vector2> pts, float zf, float zb, Material paint)
        {
            var verts = new List<Vector3>(); var tris = new List<int>();
            var gv = new List<Vector3>(); var guv = new List<Vector2>(); var gt = new List<int>();
            float bottomY = -Levels.FB / RivetSpace.PxPerUnit + 0.01f;
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i]; var b = pts[(i + 1) % pts.Count];
                var d = b - a; float len = d.magnitude; if (len < 0.05f) continue;
                var nrm = new Vector2(d.y, -d.x) / len; // outward for a counter-clockwise polygon
                if (nrm.y < 0.6f || a.y <= bottomY || b.y <= bottomY) continue;

                // worn runs: 0.6-2 units of paint, then (usually) a 0.08-0.35 unit gap; deterministic per edge
                var rng = new System.Random(Mathf.RoundToInt(a.x * 1000 + a.y * 7919));
                float t = 0;
                while (t < len)
                {
                    float run = Mathf.Min(len - t, 0.6f + (float)rng.NextDouble() * 1.4f);
                    float h = PaintHeight * (0.65f + 0.35f * (float)rng.NextDouble());
                    var p0 = a + d * (t / len); var p1 = a + d * ((t + run) / len);
                    // band on the front face, just below the edge (follows slopes)
                    float z = zf - 0.004f;
                    int s = verts.Count;
                    verts.Add(new Vector3(p0.x, p0.y - 0.008f, z)); verts.Add(new Vector3(p1.x, p1.y - 0.008f, z));
                    verts.Add(new Vector3(p1.x, p1.y - h, z)); verts.Add(new Vector3(p0.x, p0.y - h, z));
                    // top edges of a counter-clockwise polygon run right to left, so wind these to face -Z
                    tris.Add(s); tris.Add(s + 2); tris.Add(s + 1); tris.Add(s); tris.Add(s + 3); tris.Add(s + 2);
                    // strip on the top face along the front lip
                    float y0 = 0.003f;
                    s = verts.Count;
                    verts.Add(new Vector3(p0.x, p0.y + y0, zf)); verts.Add(new Vector3(p0.x, p0.y + y0, zf + LipHeight * 3));
                    verts.Add(new Vector3(p1.x, p1.y + y0, zf + LipHeight * 3)); verts.Add(new Vector3(p1.x, p1.y + y0, zf));
                    tris.Add(s); tris.Add(s + 2); tris.Add(s + 1); tris.Add(s); tris.Add(s + 3); tris.Add(s + 2);
                    t += run;
                    if (rng.NextDouble() < 0.7) t += 0.08f + (float)rng.NextDouble() * 0.27f;
                }

                // grime under the lip, clipped to the polygon's own face below
                float da = Mathf.Max(0, FaceBelow(pts, a.x + (b.x - a.x) * 0.02f, a.y) - PaintHeight);
                float db = Mathf.Max(0, FaceBelow(pts, b.x - (b.x - a.x) * 0.02f, b.y) - PaintHeight);
                if (da < 0.05f && db < 0.05f) continue;
                float gz = zf - 0.003f, ua = 0, ub = -len; // u runs along the edge, 1 repeat per unit
                float sa = Mathf.Min(da, GrimeDepth), sb = Mathf.Min(db, GrimeDepth);
                int g = gv.Count;
                gv.Add(new Vector3(a.x, a.y - PaintHeight, gz)); gv.Add(new Vector3(b.x, b.y - PaintHeight, gz));
                gv.Add(new Vector3(b.x, b.y - PaintHeight - sb, gz)); gv.Add(new Vector3(a.x, a.y - PaintHeight - sa, gz));
                guv.Add(new Vector2(ua, 1)); guv.Add(new Vector2(ub, 1)); guv.Add(new Vector2(ub, 1 - sb / GrimeDepth)); guv.Add(new Vector2(ua, 1 - sa / GrimeDepth));
                gt.Add(g); gt.Add(g + 2); gt.Add(g + 1); gt.Add(g); gt.Add(g + 3); gt.Add(g + 2);
                if (da > GrimeDepth || db > GrimeDepth)
                {
                    // the face carries on down: keep the flat darkening going to its bottom
                    float ea = Mathf.Max(da, GrimeDepth), eb = Mathf.Max(db, GrimeDepth);
                    g = gv.Count;
                    gv.Add(new Vector3(a.x, a.y - PaintHeight - sa, gz)); gv.Add(new Vector3(b.x, b.y - PaintHeight - sb, gz));
                    gv.Add(new Vector3(b.x, b.y - PaintHeight - eb, gz)); gv.Add(new Vector3(a.x, a.y - PaintHeight - ea, gz));
                    for (int k = 0; k < 4; k++) guv.Add(new Vector2(k == 0 || k == 3 ? ua : ub, 0));
                    gt.Add(g); gt.Add(g + 2); gt.Add(g + 1); gt.Add(g); gt.Add(g + 3); gt.Add(g + 2);
                }
            }
            if (gv.Count > 0)
            {
                var gm = new Mesh { name = "Grime", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                gm.SetVertices(gv); gm.SetUVs(0, guv); gm.SetTriangles(gt, 0); gm.RecalculateBounds();
                var ggo = new GameObject("Grime");
                ggo.transform.SetParent(parent, false);
                ggo.AddComponent<MeshFilter>().sharedMesh = gm;
                var gr = ggo.AddComponent<MeshRenderer>(); gr.sharedMaterial = GrimeMat();
                gr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; gr.receiveShadows = false;
            }
            if (verts.Count == 0) return;
            var mesh = new Mesh { name = "Safety Paint" };
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Safety Paint");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = paint;
        }

        // How far the polygon's face runs down below the point (x, y) on its top edge, to the next edge beneath.
        static float FaceBelow(List<Vector2> pts, float x, float y)
        {
            float best = float.MaxValue;
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i]; var b = pts[(i + 1) % pts.Count];
                if (Mathf.Abs(b.x - a.x) < 0.001f || x < Mathf.Min(a.x, b.x) || x > Mathf.Max(a.x, b.x)) continue;
                float yy = Mathf.Lerp(a.y, b.y, (x - a.x) / (b.x - a.x));
                if (yy < y - 0.02f && y - yy < best) best = y - yy;
            }
            return best == float.MaxValue ? 0 : best;
        }

        static Material GrimeMat()
        {
            if (grimeMat) return grimeMat;
            grimeMat = LevelEffects.AlphaBlend();
            grimeMat.name = "Grime";
            var tex = Resources.Load<Texture2D>("RivetTextures/Grime");
            if (tex) grimeMat.SetTexture("_BaseMap", tex);
            grimeMat.SetColor("_BaseColor", new Color(0.03f, 0.025f, 0.02f, tex ? 0.7f : 0f));
            return grimeMat;
        }

        static float SignedArea(List<Vector2> p)
        {
            float a = 0;
            for (int i = 0; i < p.Count; i++) { var u = p[i]; var v = p[(i + 1) % p.Count]; a += u.x * v.y - v.x * u.y; }
            return a * 0.5f;
        }

        // Ear clipping for a simple counter-clockwise polygon. Returns triangle indices wound clockwise
        // as seen from -Z, which is front-facing for Unity's camera looking down +Z.
        static List<int> Triangulate(List<Vector2> p)
        {
            var result = new List<int>();
            var idx = new List<int>(); for (int i = 0; i < p.Count; i++) idx.Add(i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int ia = idx[(i + idx.Count - 1) % idx.Count], ib = idx[i], ic = idx[(i + 1) % idx.Count];
                    Vector2 a = p[ia], b = p[ib], c = p[ic];
                    if (Cross(b - a, c - b) <= 0) continue; // reflex
                    bool inside = false;
                    foreach (int j in idx)
                    {
                        if (j == ia || j == ib || j == ic) continue;
                        if (InTri(p[j], a, b, c)) { inside = true; break; }
                    }
                    if (inside) continue;
                    result.Add(ia); result.Add(ic); result.Add(ib);
                    idx.RemoveAt(i); clipped = true; break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3) { result.Add(idx[0]); result.Add(idx[2]); result.Add(idx[1]); }
            return result;
        }

        static float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;

        static bool InTri(Vector2 q, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(b - a, q - a), d2 = Cross(c - b, q - b), d3 = Cross(a - c, q - c);
            return d1 >= 0 && d2 >= 0 && d3 >= 0;
        }
    }
}
