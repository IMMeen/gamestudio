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
            public float CamDist { get; }

            public Layer(float factor, float camDist)
            {
                f = factor; k = 1f / factor; this.camDist = camDist;
                CamDist = camDist;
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

            public Vector3 World(float x, float y) => P(x, y);

            // Build with the mesh centred on a layer point, so the object can spin about it.
            public GameObject BuildAround(string name, Transform parent, Material m, float cx, float cy)
            {
                var c = P(cx, cy);
                for (int i = 0; i < v.Count; i++) v[i] -= c;
                var go = Build(name, parent, m);
                go.transform.localPosition = c;
                return go;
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
            if (bd == "city") { BuildSky(root.transform, cam, Hex("#3a2a24"), Hex("#7a4a2c")); City(def, levelIndex, root.transform, camDist); return root; }
            if (bd == "vault") { BuildSky(root.transform, cam, Hex("#0c0e12"), Hex("#050608")); return root; }   // Deep Storage: buried, nothing beyond its walls
            BuildSky(root.transform, cam);
            if (bd == "tower") Tower(def, levelIndex, root.transform, camDist);
            else Warehouse(def, levelIndex, root.transform, camDist, bd == "vats");
            return root;
        }

        // the prototype's fixed background gradient, as a far quad that stays with the camera
        static void BuildSky(Transform parent, Camera cam) => BuildSky(parent, cam, Hex("#1a1f24"), Hex("#0b0c0e"));

        static void BuildSky(Transform parent, Camera cam, Color skyTop, Color skyBottom)
        {
            var go = new GameObject("Sky Gradient");
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0, 0, 95);
            float h = 2 * 95 * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.2f, w = h * 2;
            var mesh = new Mesh { name = "Sky" };
            mesh.vertices = new[] { new Vector3(-w / 2, h / 2, 0), new Vector3(w / 2, h / 2, 0), new Vector3(w / 2, -h / 2, 0), new Vector3(-w / 2, -h / 2, 0) };
            Color top = Paint(skyTop), bottom = Paint(skyBottom);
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
            var fans = new List<(Layer, float, float)>();
            Color rack = Hex("#0f1114"), boxA = Hex("#141619"), boxB = Hex("#17191c"), chain = Hex("#15181c"), truss = Hex("#121418");
            int m0 = Mathf.FloorToInt((camMinX * 0.6f - 600) / 520), m1 = Mathf.CeilToInt((camMaxX * 0.6f + W + 600) / 520);
            for (int i = m0; i <= m1; i++)
            {
                float x = i * 520 + 120; var r = Rng(i * 57 + 3 + li * 13);
                // rack heights vary (art review item 12): some racks lose their top shelf
                float rackTop = 170 + (((i * 7 + li * 3) % 3 + 3) % 3) * 40;
                mid.Rect(x, rackTop + midOff, 8, 550 - rackTop, rack); mid.Rect(x + 190, rackTop + midOff, 8, 550 - rackTop, rack);
                r(); // the prototype spends one draw on the rack's tilt
                foreach (float sy in new[] { 230f, 310f, 390f })
                {
                    if (sy < rackTop + 20) { r(); continue; }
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
                // a silhouette breaker in the upper half every bay: crane, fan, hook cluster or fallen beam
                Breaker(mid, x, midOff, ((i * 5 + li * 11) % 4 + 4) % 4, chain, truss, root, fans);
            }
            // roof trusses: two chords and a zigzag web
            float t0 = Mathf.Floor((camMinX * 0.6f - 400) / 120) * 120, t1 = camMaxX * 0.6f + W * 2;
            mid.Line(t0, 60 + midOff, t1, 60 + midOff, 4, truss);
            mid.Line(t0, 110 + midOff, t1, 110 + midOff, 4, truss);
            for (float x = t0; x < t1; x += 120) { mid.Line(x, 60 + midOff, x + 60, 110 + midOff, 2, truss); mid.Line(x + 60, 110 + midOff, x + 120, 60 + midOff, 2, truss); }
            mid.Build("Racks and Trusses", root, Mat());
            foreach (var f in fans) f.Item1.BuildAround("Vent Fan", root, Mat(), f.Item2, f.Item3).AddComponent<Spin>().degreesPerSecond = 22;
        }

        static void Breaker(Layer mid, float x, float off, int kind, Color chain, Color steel, Transform root, List<(Layer, float, float)> fans)
        {
            Color dark = Hex("#101215");
            switch (kind)
            {
                case 0: // gantry crane: a girder across the bay with a trolley and a hook block on cables
                    mid.Rect(x - 40, 130 + off, 360, 14, dark);
                    for (float gx = x - 40; gx < x + 320; gx += 30) mid.Line(gx, 130 + off, gx + 15, 144 + off, 2, dark);
                    mid.Rect(x + 140, 144 + off, 34, 12, dark);
                    mid.Line(x + 150, 156 + off, x + 150, 210 + off, 1.5f, chain); mid.Line(x + 164, 156 + off, x + 164, 210 + off, 1.5f, chain);
                    mid.Rect(x + 144, 210 + off, 26, 18, dark);
                    break;
                case 1: // a big wall vent fan, turning slowly
                {
                    float cx = x + 260, cy = 150 + off;
                    mid.Ellipse(cx, cy, 52, 52, dark, 28);
                    var blades = new Layer(0.6f, mid.CamDist);
                    for (int b = 0; b < 5; b++)
                    {
                        float a = b * Mathf.PI * 2 / 5;
                        blades.Line(cx, cy, cx + Mathf.Cos(a) * 44, cy + Mathf.Sin(a) * 44, 14, Hex("#181b1f"));
                    }
                    blades.Ellipse(cx, cy, 8, 8, Hex("#1c2024"), 12);
                    fans.Add((blades, cx, cy));
                    break;
                }
                case 2: // a cluster of meat hooks on chains at different heights
                    for (int h = 0; h < 3; h++)
                    {
                        float hx = x + 230 + h * 26, hl = 60 + h * 28 + (h == 1 ? 30 : 0);
                        for (float y = 40; y < 40 + hl; y += 7) mid.Line(hx, y + off, hx, Mathf.Min(y + 4, 40 + hl) + off, 2, chain);
                        mid.Line(hx, 40 + hl + off, hx + 6, 52 + hl + off, 3, dark); mid.Line(hx + 6, 52 + hl + off, hx - 2, 58 + hl + off, 3, dark);
                    }
                    break;
                case 3: // a fallen roof beam leaning across the bay
                    mid.Line(x + 210, 60 + off, x + 380, 260 + off, 12, dark);
                    mid.Line(x + 214, 60 + off, x + 384, 260 + off, 2, steel);
                    break;
            }
        }

        // Act Two: the ruined city under a smoke-choked dusk. Far (0.3): a skyline of gutted towers with jagged tops,
        // empty window grids (a few still burning) and rebar spiking from broken floors, over a low orange glow of
        // distant fires. Mid (0.6): nearer skeletal frames (columns, slabs, hanging rebar) and leaning wreckage.
        static void City(LevelDef def, int li, Transform root, float camDist)
        {
            float camMinX = -140, camMaxX = Mathf.Max(camMinX, def.xMax - W);
            Color tower = Hex("#2a2422"), towerDark = Hex("#211c1b"), hole = Hex("#140f0e"), burn = Over(tower, new Color(1f, 0.5f, 0.2f), 0.55f);
            Color glow = Hex("#8a4a26"), rebar = Hex("#1a1514");

            var far = new Layer(0.3f, camDist);
            // a band of fire-glow along the horizon behind everything
            far.Rect(camMinX * 0.3f - 600, 330, (camMaxX - camMinX) * 0.3f + W + 1200, 80, Over(Hex("#7a4a2c"), glow, 0.6f));
            int s0 = Mathf.FloorToInt((camMinX * 0.3f - 300) / 150), s1 = Mathf.CeilToInt((camMaxX * 0.3f + W + 300) / 150);
            for (int i = s0; i <= s1; i++)
            {
                var r = Rng(i * 41 + 5 + li * 9);
                float w = 90 + r() * 70, x = i * 150 + r() * 40, top = 60 + r() * 190;
                var col = r() < 0.5f ? tower : towerDark;
                far.Rect(x, top + 30, w, 600, col);
                // jagged broken top: a few uneven teeth
                for (float tx = x; tx < x + w - 8; tx += 14 + r() * 12) far.Rect(tx, top + r() * 26, 10 + r() * 10, 40, col);
                // window grid: mostly empty holes, a few still burning, some floors blown out
                for (float wy = top + 46; wy < 420; wy += 22)
                {
                    if (r() < 0.12f) { far.Rect(x + 4, wy - 4, w - 8, 14, hole); continue; }
                    for (float wx = x + 8; wx < x + w - 12; wx += 16)
                    {
                        float k = r();
                        if (k < 0.55f) far.Rect(wx, wy, 8, 11, k < 0.03f ? burn : hole);
                    }
                }
                // rebar spiking up from the broken top
                for (int b = 0; b < 3; b++) { float bx = x + r() * w; far.Line(bx, top + 10, bx + (r() - 0.5f) * 16, top - 14 - r() * 18, 1.4f, rebar); }
            }
            far.Build("Far Skyline", root, Mat());

            // with the Destroyed Buildings and Debris Pack, real ruined blocks stand where the mid frames would be
            if (CityVisuals.PackArt) return;
            var mid = new Layer(0.6f, camDist);
            Color frame = Hex("#1d1817"), slab = Hex("#231d1b");
            int m0 = Mathf.FloorToInt((camMinX * 0.6f - 600) / 380), m1 = Mathf.CeilToInt((camMaxX * 0.6f + W + 600) / 380);
            for (int i = m0; i <= m1; i++)
            {
                var r = Rng(i * 59 + 11 + li * 17);
                float x = i * 380 + r() * 80, w = 160 + r() * 120, top = 120 + r() * 150;
                // a skeletal frame: columns, floor slabs, some snapped short
                const int cols = 3;
                for (int c = 0; c < cols; c++)
                {
                    float cx = x + c * w / (cols - 1), ct = top + (c == 1 ? r() * 60 : r() * 120);
                    mid.Rect(cx - 6, ct, 12, 560 - ct, frame);
                    mid.Line(cx - 3, ct, cx - 8 + r() * 4, ct - 20 - r() * 18, 1.6f, rebar);
                    mid.Line(cx + 3, ct, cx + 6 + r() * 6, ct - 14 - r() * 20, 1.6f, rebar);
                }
                for (float sy = top + 40; sy < 520; sy += 85)
                {
                    float sx0 = x - 10 + r() * 30, sx1 = x + w + 10 - r() * 60;
                    if (r() < 0.25f) { mid.Line(sx0, sy, sx1, sy + 40 + r() * 40, 9, slab); continue; }   // a slab hanging down
                    mid.Rect(sx0, sy, sx1 - sx0, 9, slab);
                    for (float hx = sx0; hx < sx1; hx += 30) if (r() < 0.3f) mid.Line(hx, sy + 9, hx + 2, sy + 22 + r() * 18, 1.2f, rebar);
                }
                // wreckage leaning against the next frame
                if (r() < 0.5f) mid.Line(x + w + 40, 520, x + w + 140, 330 + r() * 80, 10, slab);
            }
            mid.Build("Ruined Frames", root, Mat());
        }

        static void Tower(LevelDef def, int li, Transform root, float camDist)
        {
            Color pillar = Hex("#161a1e"), frame = Hex("#1d2227"), dark = Hex("#12151a"), slab = Hex("#13161a");
            Color bright = Over(frame, new Color(120 / 255f, 140 / 255f, 130 / 255f), 0.26f), dimPane = Over(frame, new Color(80 / 255f, 95 / 255f, 95 / 255f), 0.13f);
            Color lit = Over(frame, new Color(1f, 0.75f, 0.4f), 0.4f), boarded = Hex("#1a1612"), plank = Hex("#241d16");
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
                            // some panes boarded over, a few still lit somewhere far off (art review item 12)
                            float px = x + 84 + gx * 37, py = y + 54 + gy * 49;
                            if (k > 0.9f) { far.Rect(px, py, 33, 45, boarded); far.Rect(px, py + 12, 33, 3, plank); far.Rect(px, py + 28, 33, 3, plank); }
                            else far.Rect(px, py, 33, 45, k < 0.05f ? lit : k < 0.18f ? bright : k < 0.3f ? dark : dimPane);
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

    public class Spin : MonoBehaviour
    {
        public float degreesPerSecond;
        void Update() => transform.Rotate(0, 0, degreesPerSecond * Time.deltaTime);
    }

    // Removes a helper object (like the camera-attached sky) when the level that made it goes away.
    public class DestroyWith : MonoBehaviour
    {
        public GameObject owner;
        void Update() { if (!owner) Destroy(gameObject); }
    }
}
