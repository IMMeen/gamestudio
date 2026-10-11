using System.Collections.Generic;
using Rivet.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // Set dressing between the play plane and the painted parallax backdrop (art review items 2 and 6):
    //  - a LIT back wall just behind the terrain (z 1.3), so lamps and skylights have something to pool and cast
    //    shadows on. In the long halls it's a lower wall with a ledge, pilasters up to the roof, roller-door bays with
    //    stencilled bay numbers and a pipe run; the upper half stays open onto the far windows. In the shafts it's a
    //    concrete slab band and lower wall every storey (320 px).
    //  - atmospheric depth: a cold green-grey haze between the mid and far backdrop layers, and in the acid levels a
    //    low green ground haze that brightens over the acid.
    public static class LevelDressing
    {
        public const float WallZ = 1.3f;
        const float HazeZ = 12f;   // between the mid (z 6.7) and far (z 23.5) parallax layers

        static Material wallMat, trimMat, doorMat, pipeMat;

        public static void Build(LevelDef def, Transform parent, Texture2D concrete, Texture2D concreteNormal)
        {
            var root = new GameObject("Dressing").transform;
            root.SetParent(parent, false);
            var wall = new Quads();
            var trim = new Quads();
            var doors = new Quads();
            if (def.vertical) ShaftWall(def, root, wall, trim);
            else HallWall(def, root, wall, trim, doors);
            wall.Build("Back Wall", root, WallMat(concrete, concreteNormal));
            trim.Build("Wall Trim", root, TrimMat());
            doors.Build("Roller Doors", root, DoorMat());
            Haze(def, root);
        }

        // The nearest terrain top (polygons, ramps, crates) at or below y, straight down from x (game px; MaxValue if none).
        public static float TopBelow(LevelDef def, float x, float y)
        {
            float best = float.MaxValue;
            void Seg(Vector2 a, Vector2 b)
            {
                if (Mathf.Abs(b.x - a.x) < 0.01f || x < Mathf.Min(a.x, b.x) || x > Mathf.Max(a.x, b.x)) return;
                float yy = Mathf.Lerp(a.y, b.y, (x - a.x) / (b.x - a.x));
                if (yy >= y && yy < best) best = yy;
            }
            foreach (var p in def.polys) for (int i = 0; i < p.Length; i++) Seg(p[i], p[(i + 1) % p.Length]);
            foreach (var r in def.ramps) { var p = r.Points; for (int i = 0; i < p.Length; i++) Seg(p[i], p[(i + 1) % p.Length]); }
            foreach (var c in def.crates) Seg(new Vector2(c.x, c.y), new Vector2(c.x + c.width, c.y));
            return best;
        }

        // ---------------- back wall ----------------
        static void HallWall(LevelDef def, Transform root, Quads wall, Quads trim, Quads doors)
        {
            float x0 = -400, x1 = def.xMax + 400, top = 228;
            wall.Rect(x0, top, x1 - x0, 900 - top, WallZ);
            trim.Rect(x0, top - 10, x1 - x0, 12, WallZ - 0.06f);           // ledge
            trim.Box(x0, top - 10, x1 - x0, 12, WallZ - 0.06f, 0.12f);
            // pilasters every 640 px, roof to floor
            for (float x = 180; x < x1; x += 640)
            {
                wall.Rect(x - 28, def.roof, 56, 900 - def.roof, WallZ - 0.12f);
                wall.Box(x - 28, def.roof, 56, 900 - def.roof, WallZ - 0.12f, 0.12f);
            }
            // roller-door bays every ~1900 px, each with a stencilled bay number
            int bay = 1;
            for (float x = 560; x < def.xMax - 200; x += 1900, bay++)
            {
                doors.Rect(x, 268, 240, 300, WallZ - 0.02f, slats: true);
                trim.Rect(x - 12, 256, 264, 12, WallZ - 0.05f);
                trim.Rect(x - 12, 256, 12, 312, WallZ - 0.05f);
                trim.Rect(x + 240, 256, 12, 312, WallZ - 0.05f);
                Stencil(root, $"BAY {bay:00}", new Vector3((x + 120) / 100f, -238 / 100f, WallZ - 0.07f));
            }
            // a pipe run along the wall with brackets
            var pipe = new GameObject("Pipe Run");
            pipe.transform.SetParent(root, false);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(pipe.transform, false);
            go.transform.localPosition = RivetSpace.ToWorld((x0 + x1) / 2, 248, WallZ - 0.18f);
            go.transform.localRotation = Quaternion.Euler(0, 0, 90);
            go.transform.localScale = new Vector3(0.09f, (x1 - x0) / 200f, 0.09f);
            go.GetComponent<Renderer>().sharedMaterial = PipeMat();
            for (float x = 100; x < x1; x += 320) trim.Box(x, 240, 10, 18, WallZ - 0.2f, 0.2f);
        }

        static void ShaftWall(LevelDef def, Transform root, Quads wall, Quads trim)
        {
            float x0 = -200, x1 = def.xMax + 200;
            for (float y = 460; y > def.roof - 200; y -= 320)
            {
                wall.Rect(x0, y - 120, x1 - x0, 120, WallZ);                 // lower wall of the storey
                trim.Rect(x0, y - 124, x1 - x0, 10, WallZ - 0.06f);           // its ledge
                wall.Rect(x0, y, x1 - x0, 26, WallZ - 0.05f);                 // floor slab edge
                wall.Box(x0, y, x1 - x0, 26, WallZ - 0.05f, 0.1f);
            }
            for (float x = 140; x < x1; x += 440)
            {
                wall.Rect(x - 26, def.roof - 200, 52, 660 - def.roof + 200, WallZ - 0.12f);
                wall.Box(x - 26, def.roof - 200, 52, 660 - def.roof + 200, WallZ - 0.12f, 0.12f);
            }
        }

        static void Stencil(Transform parent, string text, Vector3 pos)
        {
            // TMP SDF is unlit, so the paint is kept faint enough to sit in the dark
            var tm = SignPlates.Text(parent, text, pos, 0.11f, new Color(0.5f, 0.48f, 0.42f, 0.3f));
            tm.name = "Bay Number";
        }

        // ---------------- haze ----------------
        static void Haze(LevelDef def, Transform root)
        {
            // far haze: the far wall sits behind air
            float camDist = 10.08f, k = (camDist + HazeZ) / camDist;
            float xa = -200 * k, xb = (def.xMax + 1200) * k;
            float ya = def.vertical ? def.roof - 800 : -800, yb = 1300;
            var far = Quad("Far Haze", root, new Vector3((xa + xb) / 200f, -(ya + yb) / 200f, HazeZ), new Vector2((xb - xa) / 100f, (yb - ya) / 100f));
            var m = LevelEffects.AlphaBlend();
            m.SetTexture("_BaseMap", Texture2D.whiteTexture);
            m.SetColor("_BaseColor", new Color(0.114f, 0.149f, 0.141f, 0.35f)); // #1D2624
            far.GetComponent<Renderer>().sharedMaterial = m;

            // acid levels: a low green band behind the play plane, brighter over each pit
            if (def.toxic.Count == 0) return;
            var band = Quad("Ground Haze", root, RivetSpace.ToWorld(def.xMax / 2, RivetSim.TOX - 60, WallZ - 0.3f), new Vector2(def.xMax / 100f + 8, 1.6f));
            var bm = LevelEffects.AlphaBlend(); bm.SetTexture("_BaseMap", RiseGradient());
            bm.SetColor("_BaseColor", new Color(0.35f, 0.75f, 0.3f, 0.15f));
            band.GetComponent<Renderer>().sharedMaterial = bm;
            foreach (var a in def.toxic)
            {
                var glow = Quad("Acid Haze", root, RivetSpace.ToWorld((a.x + a.y) / 2, a.z - 70, 0.4f), new Vector2((a.y - a.x) / 100f, 1.6f));
                var gm = LevelEffects.Additive(); gm.SetTexture("_BaseMap", RiseGradient());
                gm.SetColor("_BaseColor", new Color(0.45f, 1f, 0.3f, 0.12f));
                glow.GetComponent<Renderer>().sharedMaterial = gm;
            }
        }

        static GameObject Quad(string name, Transform parent, Vector3 pos, Vector2 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = new Vector3(size.x, size.y, 1);
            var r = go.GetComponent<Renderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return go;
        }

        // opaque at the bottom, fading out upward
        static Texture2D rise;
        static Texture2D RiseGradient()
        {
            if (rise) return rise;
            const int h = 64;
            rise = new Texture2D(4, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Rise" };
            for (int y = 0; y < h; y++) for (int x = 0; x < 4; x++) rise.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(1 - y / (h - 1f), 1.6f)));
            rise.Apply();
            return rise;
        }

        // ---------------- materials ----------------
        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

        static Material WallMat(Texture2D concrete, Texture2D normal)
        {
            if (wallMat) return wallMat;
            wallMat = new Material(Lit) { name = "Back Wall", color = new Color(0.42f, 0.42f, 0.41f) };
            if (concrete) wallMat.SetTexture("_BaseMap", concrete);
            if (normal) { wallMat.SetTexture("_BumpMap", normal); wallMat.EnableKeyword("_NORMALMAP"); wallMat.SetFloat("_BumpScale", 1f); }
            wallMat.SetFloat("_Smoothness", 0.1f);
            return wallMat;
        }

        static Material TrimMat()
        {
            if (trimMat) return trimMat;
            trimMat = new Material(Lit) { name = "Wall Trim", color = new Color(0.16f, 0.15f, 0.14f) };
            trimMat.SetFloat("_Metallic", 0.6f); trimMat.SetFloat("_Smoothness", 0.3f);
            return trimMat;
        }

        static Material DoorMat()
        {
            if (doorMat) return doorMat;
            doorMat = new Material(Lit) { name = "Roller Door", color = new Color(0.3f, 0.2f, 0.14f) };
            doorMat.SetFloat("_Metallic", 0.7f); doorMat.SetFloat("_Smoothness", 0.25f);
            doorMat.SetTexture("_BaseMap", Slats());
            return doorMat;
        }

        static Material PipeMat()
        {
            if (pipeMat) return pipeMat;
            pipeMat = new Material(Lit) { name = "Pipe", color = new Color(0.32f, 0.2f, 0.13f) };
            pipeMat.SetFloat("_Metallic", 0.7f); pipeMat.SetFloat("_Smoothness", 0.35f);
            return pipeMat;
        }

        // horizontal corrugations for the roller doors (uv v runs along the door's height)
        static Texture2D slats;
        static Texture2D Slats()
        {
            if (slats) return slats;
            const int h = 64;
            slats = new Texture2D(4, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "Slats" };
            for (int y = 0; y < h; y++)
            {
                float v = 0.75f + 0.25f * Mathf.Sin(y / (float)h * Mathf.PI * 2);
                if (y % 16 == 0) v = 0.35f;
                for (int x = 0; x < 4; x++) slats.SetPixel(x, y, new Color(v, v, v, 1));
            }
            slats.Apply();
            return slats;
        }

        // Rectangles in game px (y down) at a depth, gathered into one mesh. World-space UVs (2 units per tile) so the
        // concrete texture runs continuously across every piece.
        class Quads
        {
            readonly List<Vector3> v = new(); readonly List<Vector2> uv = new(); readonly List<Vector3> n = new(); readonly List<Vector4> tg = new();
            readonly List<int> t = new();

            public void Rect(float x, float y, float w, float h, float z, bool slats = false)
            {
                var a = RivetSpace.ToWorld(x, y, z); var b = RivetSpace.ToWorld(x + w, y + h, z);
                int i = v.Count;
                v.Add(new Vector3(a.x, a.y, z)); v.Add(new Vector3(b.x, a.y, z)); v.Add(new Vector3(b.x, b.y, z)); v.Add(new Vector3(a.x, b.y, z));
                if (slats) { float r = h / 40f; uv.Add(new Vector2(0, r)); uv.Add(new Vector2(1, r)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(0, 0)); }
                else foreach (var p in new[] { v[i], v[i + 1], v[i + 2], v[i + 3] }) uv.Add(new Vector2(p.x, p.y) * 0.5f);
                for (int k = 0; k < 4; k++) { n.Add(Vector3.back); tg.Add(new Vector4(1, 0, 0, -1)); }
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }

            // the four side faces of a slab of depth d in front of a Rect at z (so pieces stand out and catch light)
            public void Box(float x, float y, float w, float h, float z, float d)
            {
                var a = RivetSpace.ToWorld(x, y); var b = RivetSpace.ToWorld(x + w, y + h);
                float zf = z, zb = z + d;
                Side(new Vector3(a.x, a.y, zf), new Vector3(b.x, a.y, zf), new Vector3(b.x, a.y, zb), new Vector3(a.x, a.y, zb), Vector3.up);
                Side(new Vector3(b.x, b.y, zf), new Vector3(a.x, b.y, zf), new Vector3(a.x, b.y, zb), new Vector3(b.x, b.y, zb), Vector3.down);
                Side(new Vector3(a.x, b.y, zf), new Vector3(a.x, a.y, zf), new Vector3(a.x, a.y, zb), new Vector3(a.x, b.y, zb), Vector3.left);
                Side(new Vector3(b.x, a.y, zf), new Vector3(b.x, b.y, zf), new Vector3(b.x, b.y, zb), new Vector3(b.x, a.y, zb), Vector3.right);
            }

            void Side(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal)
            {
                int i = v.Count;
                v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
                foreach (var p in new[] { p0, p1, p2, p3 }) { uv.Add(new Vector2(p.x + p.z, p.y + p.z) * 0.5f); n.Add(normal); tg.Add(new Vector4(1, 0, 0, -1)); }
                // wound to face along `normal` (checked against the face's own winding)
                var face = Vector3.Cross(p1 - p0, p2 - p0);
                if (Vector3.Dot(face, normal) > 0) { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
                else { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
            }

            public void Build(string name, Transform parent, Material m)
            {
                if (v.Count == 0) return;
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetNormals(n); mesh.SetTangents(tg); mesh.SetTriangles(t, 0);
                mesh.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.On; r.receiveShadows = true;
            }
        }
    }
}
