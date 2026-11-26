using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Game
{
    // The Blender prop kit (Assets/Art/Models/Props.fbx, built by Tools/Blender/build_props.py):
    // one child per prop, spawned by name. Missing props return null so callers can fall back to primitives.
    // Surface pass (art review item 9): the kit has no UVs, so spawned meshes get box-projected UVs (cached per mesh)
    // and the steel, rust and crate materials are swapped for copies carrying a tiling rust mask or wood grain from
    // Resources/RivetTextures. The FBX and its material assets are left untouched.
    public class PropKit
    {
        readonly Dictionary<string, GameObject> parts = new();
        static readonly Dictionary<Mesh, Mesh> uvMeshes = new();
        static readonly Dictionary<Material, Material> dressed = new();

        public PropKit(GameObject model)
        {
            if (!model) return;
            foreach (Transform t in model.transform) parts[t.name] = t.gameObject;
        }

        public bool Has(string name) => parts.ContainsKey(name);
        public GameObject Get(string name) => parts.TryGetValue(name, out var go) ? go : null;

        public GameObject Spawn(string name, Transform parent, Vector3 localPos, Vector3? scale = null, Quaternion? rot = null)
        {
            var src = Get(name);
            if (!src) return null;
            var go = Object.Instantiate(src, parent, false);
            go.name = name;
            Dress(go);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale ?? Vector3.one;
            return go;
        }

        static void Dress(GameObject go)
        {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var m = mf.sharedMesh; if (!m || !m.isReadable) continue; // Props.fbx imports with Read/Write on
                if (!uvMeshes.TryGetValue(m, out var uv) || !uv) uvMeshes[m] = uv = BoxUV(m); // cached objects can be destroyed between play sessions
                mf.sharedMesh = uv;
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i]) mats[i] = DressedMaterial(mats[i]);
                r.sharedMaterials = mats;
            }
        }

        static Material DressedMaterial(Material m)
        {
            if (dressed.TryGetValue(m, out var d) && d) return d;
            string n = m.name;
            Texture2D tex = null; float scale = 1;
            if (n.StartsWith("Kit_Rust") || n.StartsWith("Kit_Steel")) { tex = Resources.Load<Texture2D>("RivetTextures/RustMask"); scale = n.StartsWith("Kit_Steel") ? 0.8f : 1.6f; }
            else if (n.StartsWith("Crate_Wood")) tex = Resources.Load<Texture2D>("RivetTextures/WoodGrain");
            else if (n.StartsWith("Wh_")) { tex = Resources.Load<Texture2D>("RivetTextures/Grime"); scale = 1.4f; }   // warehouse kit: grime, wear and dirt (Matt, 2026-11-05)
            else if (n.StartsWith("Kit_DarkSteel")) { tex = Resources.Load<Texture2D>("RivetTextures/Grime"); scale = 2f; }
            if (!tex) return dressed[m] = m;
            d = new Material(m) { name = n };
            d.SetTexture("_BaseMap", tex);
            d.SetTextureScale("_BaseMap", new Vector2(scale, scale));
            // clean steel keeps most of its shine; rust patches don't have any
            if (n.StartsWith("Kit_Steel")) d.color = Color.Lerp(m.color, Color.white, 0.15f);
            return dressed[m] = d;
        }

        // Box projection: each triangle's vertices take the two coordinates across its dominant normal axis
        // (2 texture repeats per unit). Vertices are split per projection so seams stay clean.
        static Mesh BoxUV(Mesh src)
        {
            var v = src.vertices; var n = src.normals;
            var outV = new List<Vector3>(); var outN = new List<Vector3>(); var outUV = new List<Vector2>();
            var mesh = new Mesh { name = src.name + " (uv)" };
            var subs = new List<int[]>();
            var map = new Dictionary<(int, int), int>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tris = src.GetTriangles(s); var outT = new int[tris.Length];
                for (int t = 0; t < tris.Length; t += 3)
                {
                    var fn = Vector3.Cross(v[tris[t + 1]] - v[tris[t]], v[tris[t + 2]] - v[tris[t]]);
                    var a = new Vector3(Mathf.Abs(fn.x), Mathf.Abs(fn.y), Mathf.Abs(fn.z));
                    int axis = a.x >= a.y && a.x >= a.z ? 0 : a.y >= a.z ? 1 : 2;
                    for (int k = 0; k < 3; k++)
                    {
                        int vi = tris[t + k];
                        if (!map.TryGetValue((vi, axis), out int ni))
                        {
                            ni = outV.Count; map[(vi, axis)] = ni;
                            var p = v[vi];
                            outV.Add(p); outN.Add(n.Length > vi ? n[vi] : fn.normalized);
                            outUV.Add((axis == 0 ? new Vector2(p.z, p.y) : axis == 1 ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y)) * 2f);
                        }
                        outT[t + k] = ni;
                    }
                }
                subs.Add(outT);
            }
            if (outV.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(outV); mesh.SetNormals(outN); mesh.SetUVs(0, outUV);
            mesh.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateBounds();
            return mesh;
        }

        // Swap one named material on a renderer for a per-instance copy, so it can be tinted on its own.
        public static Material InstanceMaterial(GameObject go, string materialName)
        {
            if (!go) return null;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] && mats[i].name.StartsWith(materialName))
                    {
                        mats[i] = new Material(mats[i]);
                        r.sharedMaterials = mats;
                        return mats[i];
                    }
            }
            return null;
        }
    }
}
