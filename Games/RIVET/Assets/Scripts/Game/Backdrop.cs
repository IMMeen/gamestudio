using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Game
{
    // The level backdrops (spec section 10), ported from the prototype's drawBackdrop / drawBackdropTower:
    //  warehouse: a far wall of tall broken windows and pillars, mid-distance storage racks, roof trusses and
    //             hanging chains;  vats: the same with big chemical tanks in the distance;
    //  tower:     stacked floors of windows and cross-braced steel framing for the shafts.
    // The prototype scrolls the far layer at 0.3 and the mid layer at 0.6 of the camera. Here each layer is real
    // geometry placed at the depth that gives exactly that parallax through the perspective camera, and scaled so
    // it appears at the prototype's size. Colours are the prototype's, dimmed to sit under the darkness.
    public static class Backdrop
    {
        const float W = 960, H = 540;
        const float Dim = 0.6f; // the prototype's darkness layer also covers its backdrop

        // One parallax layer: geometry authored in the prototype's layer pixels, placed at the matching depth.
        class Layer
        {
            readonly float f, k, z, camDist;
            readonly List<Vector3> v = new(); readonly List<Color> c = new(); readonly List<int> t = new();

            public Layer(float factor, float camDist)
            {
                f = factor; k = 1f / factor; this.camDist = camDist;
                z = camDist * (k - 1); // depth behind the play plane that scrolls at `factor` of the camera
            }

            Vector3 P(float x, float y) => new((x - W / 2 * (1 - f)) * k / 100f, -(y - H / 2 * (1 - f)) * k / 100f, z);

            public void Rect(float x, float y, float w, float h, Color col)
            {
                int i = v.Count;
                v.Add(P(x, y)); v.Add(P(x + w, y)); v.Add(P(x + w, y + h)); v.Add(P(x, y + h));
                col = Paint(col);
                for (int n = 0; n < 4; n++) c.Add(col);
                // clockwise as seen from the camera (-Z)
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }

            // A straight stroke of the given width between two layer points.
            public void Line(float x0, float y0, float x1, float y1, float width, Color col)
            {
                var d = new Vector2(x1 - x0, y1 - y0); float len = d.magnitude; if (len < 0.01f) return;
                var n = new Vector2(-d.y, d.x) / len * width / 2;
                int i = v.Count;
                v.Add(P(x0 + n.x, y0 + n.y)); v.Add(P(x1 + n.x, y1 + n.y)); v.Add(P(x1 - n.x, y1 - n.y)); v.Add(P(x0 - n.x, y0 - n.y));
                col = Paint(col);
                for (int m = 0; m < 4; m++) c.Add(col);
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
                t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); // either winding, so it never culls
            }

            public void Ellipse(float cx, float cy, float rx, float ry, Color col, int segs = 20)
            {
                int i = v.Count;
                v.Add(P(cx, cy));
                col = Paint(col); c.Add(col);
                for (int s = 0; s <= segs; s++) { float a = s * Mathf.PI * 2 / segs; v.Add(P(cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry)); c.Add(col); }
                for (int s = 0; s < segs; s++) { t.Add(i); t.Add(i + 1 + s); t.Add(i + 2 + s); t.Add(i); t.Add(i + 2 + s); t.Add(i + 1 + s); }
            }

            public GameObject Build(string name, Transform parent, Material m)
            {
                var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(v); mesh.SetColors(c); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                return go;
            }
        }

        // Prototype colours are sRGB; vertex colours are used as-is in linear rendering, so convert them.
        static Color Paint(Color c) { c = (c * Dim).linear; c.a = 1; return c; }

        static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        static Color Over(Color under, Color over, float a) => Color.Lerp(under, over, a);

        // The prototype's seeded generator (rng), so windows and racks match it.
        static System.Func<float> Rng(int seed)
        {
            uint s = (uint)seed;
            return () =>
            {
                s += 0x6D2B79F5;
                uint t = s;
                t = unchecked((t ^ (t >> 15)) * (t | 1));
                t ^= t + unchecked((t ^ (t >> 7)) * (t | 61));
                return ((t ^ (t >> 14)) >> 0) / 4294967296f;
            };
        }

        static Material material;
        static Material Mat()
        {
            if (material) return material;
            // unlit with vertex colours: the backdrop keeps its painted tones whatever the lights do
            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Backdrop" };
            return material;
        }

        public static GameObject Build(LevelDef def, int levelIndex, Transform parent, Camera cam)
        {
            var root = new GameObject("Backdrop");
            root.transform.SetParent(parent, false);
            float camDist = (H / 2 / 100f) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            string bd = string.IsNullOrEmpty(def.backdrop) ? (def.vertical ? "tower" : "warehouse") : def.backdrop;
            BuildSky(root.transform, cam);
            if (bd == "tower") Tower(def, levelIndex, root.transform, camDist);
            else Warehouse(def, levelIndex, root.transform, camDist, bd == "vats");
            return root;
        }

        // the prototype's fixed background gradient, as a far quad that stays with the camera
        static void BuildSky(Transform parent, Camera cam)
        {
            var go = new GameObject("Sky Gradient");
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0, 0, 95);
            float h = 2 * 95 * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.2f, w = h * 2;
            var mesh = new Mesh { name = "Sky" };
            mesh.vertices = new[] { new Vector3(-w / 2, h / 2, 0), new Vector3(w / 2, h / 2, 0), new Vector3(w / 2, -h / 2, 0), new Vector3(-w / 2, -h / 2, 0) };
            Color top = Paint(Hex("#1a1f24")), bottom = Paint(Hex("#0b0c0e"));
            mesh.colors = new[] { top, top, bottom, bottom };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Mat();
            // owned by the level: removed with it
            go.AddComponent<DestroyWith>().owner = parent.gameObject;
        }

        static void Warehouse(LevelDef def, int li, Transform root, float camDist, bool vats)
        {
            Color pillar = Hex("#161a1e"), frame = Hex("#1d2227"), dark = Hex("#12151a"), ledge = Hex("#13161a");
            Color bright = Over(frame, new Color(120 / 255f, 140 / 255f, 130 / 255f), 0.28f), dimPane = Over(frame, new Color(80 / 255f, 95 / 255f, 95 / 255f), 0.14f);
            float camMinX = -140, camMaxX = Mathf.Max(camMinX, def.xMax - W);

            // ---- far layer (0.3): broken windows and pillars, tanks for the Chemical Vats ----
            var far = new Layer(0.3f, camDist);
            const float yOff = 10; // the prototype shifts this layer down 10 px
            int s0 = Mathf.FloorToInt((camMinX * 0.3f - 300) / 260), s1 = Mathf.CeilToInt((camMaxX * 0.3f + W + 300) / 260);
            for (int i = s0; i <= s1; i++)
            {
                float x = i * 260; var r = Rng(i * 31 + 9 + li * 7);
                far.Rect(x, -200 + yOff, 44, 1200, pillar);
                far.Rect(x + 80, 60 + yOff, 150, 220, frame);
                for (int gy = 0; gy < 5; gy++)
                    for (int gx = 0; gx < 4; gx++)
                    {
                        float k = r();
                        far.Rect(x + 84 + gx * 37, 64 + gy * 43 + yOff, 33, 39, k < 0.18f ? bright : k < 0.3f ? dark : dimPane);
                    }
                far.Rect(x - 20, 300 + yOff, 300, 14, ledge);
                if (vats && i % 2 == 0)
                {
                    // big chemical tanks in the distance, with a faint band of acid glow
                    var tank = Hex("#14181a");
                    far.Rect(x + 60, 200 + yOff, 170, 400, tank);
                    far.Ellipse(x + 145, 200 + yOff, 85, 22, tank);
                    far.Rect(x + 60, 330 + yOff, 170, 6, Over(tank, new Color(120 / 255f, 1f, 70 / 255f), 0.25f));
                }
            }
            far.Build("Far Wall", root, Mat());

            // ---- mid layer (0.6): storage racks, hanging chains, roof trusses ----
            var mid = new Layer(0.6f, camDist);
            const float midOff = 20;
            Color rack = Hex("#0f1114"), boxA = Hex("#141619"), boxB = Hex("#17191c"), chain = Hex("#15181c"), truss = Hex("#121418");
            int m0 = Mathf.FloorToInt((camMinX * 0.6f - 600) / 520), m1 = Mathf.CeilToInt((camMaxX * 0.6f + W + 600) / 520);
            for (int i = m0; i <= m1; i++)
            {
                float x = i * 520 + 120; var r = Rng(i * 57 + 3 + li * 13);
                mid.Rect(x, 170 + midOff, 8, 380, rack); mid.Rect(x + 190, 170 + midOff, 8, 380, rack);
                r(); // the prototype spends one draw on the rack's tilt
                foreach (float sy in new[] { 230f, 310f, 390f })
                {
                    mid.Rect(x, sy + midOff, 198, 6, rack);
                    float bx = x + 8;
                    while (bx < x + 180)
                    {
                        float bw = 20 + r() * 34, bh = 18 + r() * 40;
                        if (r() < 0.75f) mid.Rect(bx, sy - bh + midOff, bw, bh, r() < 0.5f ? boxA : boxB);
                        bx += bw + 4;
                    }
                }
                // a hanging chain, drawn as a dashed line like the prototype
                float cx = x + 320, len = 120 + r() * 80;
                for (float y = 40; y < 40 + len; y += 7) mid.Line(cx, y + midOff, cx, Mathf.Min(y + 4, 40 + len) + midOff, 2, chain);
            }
            // roof trusses: two chords and a zigzag web
            float t0 = Mathf.Floor((camMinX * 0.6f - 400) / 120) * 120, t1 = camMaxX * 0.6f + W * 2;
            mid.Line(t0, 60 + midOff, t1, 60 + midOff, 4, truss);
            mid.Line(t0, 110 + midOff, t1, 110 + midOff, 4, truss);
            for (float x = t0; x < t1; x += 120) { mid.Line(x, 60 + midOff, x + 60, 110 + midOff, 2, truss); mid.Line(x + 60, 110 + midOff, x + 120, 60 + midOff, 2, truss); }
            mid.Build("Racks and Trusses", root, Mat());
        }

        static void Tower(LevelDef def, int li, Transform root, float camDist)
        {
            Color pillar = Hex("#161a1e"), frame = Hex("#1d2227"), dark = Hex("#12151a"), slab = Hex("#13161a");
            Color bright = Over(frame, new Color(120 / 255f, 140 / 255f, 130 / 255f), 0.26f), dimPane = Over(frame, new Color(80 / 255f, 95 / 255f, 95 / 255f), 0.13f);
            float camMinY = def.roof - 60, camMaxY = 40;

            // ---- far layer (0.3): floors of broken windows stacked up the shaft ----
            var far = new Layer(0.3f, camDist);
            int j0 = Mathf.FloorToInt((camMinY * 0.3f - 40) / 320) - 1, j1 = Mathf.CeilToInt((camMaxY * 0.3f + H) / 320) + 1;
            for (int j = j0; j <= j1; j++)
            {
                float y = j * 320;
                for (int i = -1; i < 5; i++)
                {
                    float x = i * 260; var r = Rng(i * 31 + j * 97 + li * 7);
                    far.Rect(x, y, 44, 320, pillar);
                    far.Rect(x + 80, y + 50, 150, 200, frame);
                    for (int gy = 0; gy < 4; gy++)
                        for (int gx = 0; gx < 4; gx++)
                        {
                            float k = r();
                            far.Rect(x + 84 + gx * 37, y + 54 + gy * 49, 33, 45, k < 0.18f ? bright : k < 0.3f ? dark : dimPane);
                        }
                }
                far.Rect(-400, y + 290, 2200, 12, slab);
            }
            far.Build("Far Wall", root, Mat());

            // ---- mid layer (0.6): cross-braced steel frame and a few hanging chains ----
            var mid = new Layer(0.6f, camDist);
            Color steel = Hex("#121418"), chain = Hex("#15181c");
            float yTop = camMinY * 0.6f - 300, yBot = camMaxY * 0.6f + H + 600;
            mid.Line(140, yTop, 140, yBot, 6, steel);
            mid.Line(860, yTop, 860, yBot, 6, steel);
            int k0 = Mathf.FloorToInt(yTop / 240), k1 = Mathf.CeilToInt(yBot / 240);
            for (int k = k0; k <= k1; k++)
            {
                float y = k * 240;
                mid.Line(140, y, 860, y, 2.5f, steel);
                mid.Line(140, y, 860, y + 240, 2.5f, steel);
                mid.Line(860, y, 140, y + 240, 2.5f, steel);
                float cx = 500 + ((k * 137) % 200 + 200) % 200 - 100, cy = y + 20, len = 110 + ((k * 53) % 60 + 60) % 60;
                for (float d = 0; d < len; d += 7) mid.Line(cx, cy + d, cx, cy + Mathf.Min(d + 4, len), 2, chain);
            }
            mid.Build("Steel Frame", root, Mat());
        }
    }

    // Removes a helper object (like the camera-attached sky) when the level that made it goes away.
    public class DestroyWith : MonoBehaviour
    {
        public GameObject owner;
        void Update() { if (!owner) Destroy(gameObject); }
    }
}
