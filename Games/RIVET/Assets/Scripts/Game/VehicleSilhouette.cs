using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Game
{
    // The side silhouette of a vehicle model as the camera sees it (x along the vehicle, y up, both in level px at the
    // model's own scale, from its pivot): for each column of Bin px, the lowest and highest point of the mesh. Used to fit
    // VehicleDef's collision profiles to the visible surfaces and to test them against the models (v0.13.3).
    public static class VehicleSilhouette
    {
        public const float Bin = 4;

        public class Result
        {
            public float x0; public float[] lo, hi;   // per column from x0; NaN = nothing there
            public float Hi(float x) { int i = Mathf.FloorToInt((x - x0) / Bin); return i < 0 || i >= hi.Length ? float.NaN : hi[i]; }
            public float Lo(float x) { int i = Mathf.FloorToInt((x - x0) / Bin); return i < 0 || i >= lo.Length ? float.NaN : lo[i]; }
        }

        // root is an instantiated model at identity pose under any parent
        public static Result Measure(GameObject root)
        {
            var tris = new List<Vector2[]>();
            var inv = root.transform.worldToLocalMatrix;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh; if (!m) continue;
                var toRoot = inv * mf.transform.localToWorldMatrix;
                // MeshData reads the mesh even when it is not marked Read/Write (in the Editor), so the game's import settings stay as they are
                var arr = Mesh.AcquireReadOnlyMeshData(m);
                var d = arr[0];
                var v = new Vector3[d.vertexCount]; var va = new Unity.Collections.NativeArray<Vector3>(d.vertexCount, Unity.Collections.Allocator.Temp);
                d.GetVertices(va); va.CopyTo(v); va.Dispose();
                for (int sm = 0; sm < d.subMeshCount; sm++)
                {
                    var ia = new Unity.Collections.NativeArray<int>((int)d.GetSubMesh(sm).indexCount, Unity.Collections.Allocator.Temp);
                    d.GetIndices(ia, sm);
                    for (int i = 0; i + 2 < ia.Length; i += 3)
                    {
                        var a = toRoot.MultiplyPoint3x4(v[ia[i]]); var b = toRoot.MultiplyPoint3x4(v[ia[i + 1]]); var c = toRoot.MultiplyPoint3x4(v[ia[i + 2]]);
                        tris.Add(new[] { new Vector2(a.x, a.y) * 100, new Vector2(b.x, b.y) * 100, new Vector2(c.x, c.y) * 100 });
                    }
                    ia.Dispose();
                }
                arr.Dispose();
            }
            float minX = float.MaxValue, maxX = float.MinValue;
            foreach (var t in tris) foreach (var p in t) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); }
            int n = Mathf.CeilToInt((maxX - minX) / Bin) + 1;
            var r = new Result { x0 = minX, lo = new float[n], hi = new float[n] };
            for (int i = 0; i < n; i++) { r.lo[i] = float.NaN; r.hi[i] = float.NaN; }
            void Put(Vector2 p)
            {
                int i = Mathf.Clamp(Mathf.FloorToInt((p.x - minX) / Bin), 0, n - 1);
                r.lo[i] = float.IsNaN(r.lo[i]) ? p.y : Mathf.Min(r.lo[i], p.y);
                r.hi[i] = float.IsNaN(r.hi[i]) ? p.y : Mathf.Max(r.hi[i], p.y);
            }
            foreach (var t in tris)
                for (int e = 0; e < 3; e++)
                {
                    var a = t[e]; var b = t[(e + 1) % 3];
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 1.5f));
                    for (int s = 0; s <= steps; s++) Put(Vector2.Lerp(a, b, s / (float)steps));
                }
            return r;
        }
    }
}
