using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Game
{
    // Builds greybox 3D geometry for a level by extruding its 2D polygons along Z.
    // Placeholder until the Blender models replace it; collision never comes from here (RivetSim owns it).
    public static class LevelBuilder
    {
        public const float Depth = 1.6f; // world units of extrusion, centred on z = 0

        public static GameObject Build(LevelDef def, Transform parent, Material concrete, Material panel, Material crate)
        {
            var root = new GameObject(def.name);
            root.transform.SetParent(parent, false);
            int n = 0;
            foreach (var poly in def.polys) Extrude($"Terrain {n++}", poly, concrete, root.transform);
            n = 0;
            foreach (var r in def.ramps) Extrude($"Ramp {n++}", r.Points, panel, root.transform, 0.9f);
            n = 0;
            foreach (var c in def.crates)
                Extrude($"Crate {n++}", new[] { new Vector2(c.x, c.y + c.height), new Vector2(c.x, c.y), new Vector2(c.x + c.width, c.y), new Vector2(c.x + c.width, c.y + c.height) }, crate, root.transform, 0.8f);
            return root;
        }

        public static GameObject Extrude(string name, Vector2[] pxPoly, Material mat, Transform parent, float depthScale = 1f)
        {
            var pts = new List<Vector2>(pxPoly.Length);
            foreach (var p in pxPoly) pts.Add(new Vector2(p.x / RivetSpace.PxPerUnit, -p.y / RivetSpace.PxPerUnit));
            if (SignedArea(pts) < 0) pts.Reverse(); // counter-clockwise in world space

            float zf = -Depth * 0.5f * depthScale, zb = Depth * 0.5f * depthScale;
            var verts = new List<Vector3>(); var tris = new List<int>();

            // front cap (faces -Z, toward the camera)
            var cap = Triangulate(pts);
            int f0 = verts.Count;
            foreach (var p in pts) verts.Add(new Vector3(p.x, p.y, zf));
            for (int i = 0; i < cap.Count; i += 3) { tris.Add(f0 + cap[i]); tris.Add(f0 + cap[i + 1]); tris.Add(f0 + cap[i + 2]); }

            // side walls, with their own vertices so normals stay hard
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i]; var b = pts[(i + 1) % pts.Count];
                int s = verts.Count;
                verts.Add(new Vector3(a.x, a.y, zf)); verts.Add(new Vector3(b.x, b.y, zf));
                verts.Add(new Vector3(b.x, b.y, zb)); verts.Add(new Vector3(a.x, a.y, zb));
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
            }

            var mesh = new Mesh { name = name };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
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
