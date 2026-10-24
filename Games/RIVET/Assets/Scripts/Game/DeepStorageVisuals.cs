using System;
using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // Deep Storage's look (spec v1.13 section 21, "Lighting"): darker and colder than the warehouse, every light with a
    // source. A back wall of hexagonal vault panels with ribbed bulkheads; cold white ceiling strip lights (many
    // stuttering or dead); steady red-orange emergency lamps, the only warm light; cable trenches in the pits; the dead
    // stasis cradle where Rivet wakes (Level 1); the hatches only a Slam breaks; and The Watcher's teleporter pad,
    // dark until the fight is won. Built in place of the warehouse wall (LevelDressing) for backdrop "vault".
    public class DeepStorageVisuals : MonoBehaviour
    {
        public static readonly Color StripWhite = new(0.78f, 0.88f, 1f), Emergency = new(1f, 0.32f, 0.1f), Magenta = new(1f, 0.16f, 0.62f);
        const float WallZ = LevelDressing.WallZ;

        Func<RivetSim> sim;
        LevelEffects fx;
        class Strip { public Light light; public Material mat; public int state; public float seed; }
        readonly List<Strip> strips = new();
        readonly List<(GameObject plate, RivetSim.Hatch hatch)> hatchViews = new();
        Material padMat; Light padLight; float padOnT = -1;

        static Material plain, dusty, graphite, ceramic, rib, cable, hazardYellow, hazardBlack, darkFixture;

        public static DeepStorageVisuals Build(LevelDef def, Transform parent, Func<RivetSim> sim, LevelEffects fx, int levelIndex)
        {
            var go = new GameObject("Deep Storage");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<DeepStorageVisuals>();
            v.sim = sim; v.fx = fx;
            MakeMaterials();
            LevelLighting.SetAmbient(new Color(0.045f, 0.05f, 0.062f));   // a little cold fill, so the dark reads as vault, not void
            v.BackWall(def, levelIndex);
            v.Bulkheads(def);
            v.StripLights(def);
            v.EmergencyLamps(def);
            v.Trenches(def);
            if (levelIndex == 0) v.Cradle(def);
            v.Hatches();
            if (def.requires == "watcher") v.TeleporterPad(def);
            return v;
        }

        static Material Lit(string name, Color c, float metal, float smooth, Color? emit = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = c };
            m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
            if (emit.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit.Value); }
            return m;
        }

        static void MakeMaterials()
        {
            if (plain) return;   // play mode keeps statics between runs; materials survive with the domain
            plain = Lit("Vault Panel", new Color(0.2f, 0.215f, 0.24f), 0.45f, 0.3f);
            dusty = Lit("Vault Panel Dusty", new Color(0.27f, 0.27f, 0.28f), 0.2f, 0.12f);
            graphite = Lit("Vault Graphite", new Color(0.09f, 0.095f, 0.11f), 0.5f, 0.35f);
            ceramic = Lit("Vault Ceramic", new Color(0.62f, 0.63f, 0.64f), 0.1f, 0.35f);
            rib = Lit("Vault Rib", new Color(0.17f, 0.18f, 0.2f), 0.6f, 0.4f);
            cable = Lit("Vault Cable", new Color(0.05f, 0.05f, 0.055f), 0.2f, 0.3f);
            hazardYellow = Lit("Hazard Yellow", new Color(0.72f, 0.54f, 0.08f), 0, 0.25f);
            hazardBlack = Lit("Hazard Black", new Color(0.03f, 0.03f, 0.03f), 0, 0.2f);
            darkFixture = Lit("Dead Strip", new Color(0.14f, 0.15f, 0.16f), 0.3f, 0.6f);
            foreach (var m in new[] { plain, dusty }) m.SetFloat("_Cull", 0);
        }

        // ---------------- the back wall: hexagonal vault panels ----------------
        void BackWall(LevelDef def, int seed)
        {
            float x0 = -400, x1 = def.xMax + 400, top = def.vertical ? def.roof - 300 : -300, bottom = 1000;
            var baseWall = new Boxes();
            baseWall.Box(new Vector3((x0 + x1) / 200f, -(top + bottom) / 200f, WallZ + 0.05f), new Vector3((x1 - x0) / 100f, (bottom - top) / 100f, 0.1f));
            baseWall.Build("Vault Wall", transform, graphite);

            var a = new HexBatch(); var b = new HexBatch();
            var rng = new System.Random(1000 + seed);
            const float r = 0.32f, w = r * 1.732f;
            int cols = Mathf.CeilToInt((x1 - x0) / 100f / w), rows = Mathf.CeilToInt((bottom - top) / 100f / (r * 1.5f));
            for (int row = 0; row < rows; row++)
                for (int col = 0; col < cols; col++)
                {
                    if (rng.NextDouble() < 0.035) continue;   // a panel shaken out by the tremors
                    var c = new Vector3(x0 / 100f + col * w + (row % 2) * w / 2, -top / 100f - row * r * 1.5f, WallZ - 0.02f);
                    float inset = 0.9f + (float)rng.NextDouble() * 0.04f, depth = 0.05f + (float)rng.NextDouble() * 0.04f;
                    (rng.NextDouble() < 0.3 ? b : a).Add(c, r * inset, depth, (float)rng.NextDouble() * 2 - 1);
                }
            a.Build("Vault Panels", transform, plain);
            b.Build("Vault Panels (dusty)", transform, dusty);
        }

        // ribbed bulkheads every 700 px, floor to roof, standing just off the wall
        void Bulkheads(LevelDef def)
        {
            var boxes = new Boxes(); var ribs = new Boxes();
            float top = def.vertical ? def.roof - 300 : -300, bottom = 900;
            float h = (bottom - top) / 100f, cy = -(top + bottom) / 200f;
            for (float x = def.vertical ? 140 : 320; x < def.xMax + 300; x += def.vertical ? 440 : 700)
            {
                boxes.Box(new Vector3(x / 100f, cy, WallZ - 0.2f), new Vector3(0.5f, h, 0.3f));
                for (float y = top; y < bottom; y += 28) ribs.Box(new Vector3(x / 100f, -y / 100f, WallZ - 0.37f), new Vector3(0.56f, 0.07f, 0.06f));
            }
            boxes.Build("Bulkheads", transform, graphite);
            ribs.Build("Bulkhead Ribs", transform, rib);
        }

        // ---------------- lights ----------------
        void StripLights(LevelDef def)
        {
            int shadowed = 0;
            for (int k = 0; k < def.strips.Count; k++)
            {
                var s = def.strips[k];
                int state = (int)s.z;
                var fixture = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(fixture.GetComponent<Collider>());
                fixture.name = state == 2 ? "Strip Light (dead)" : "Strip Light";
                fixture.transform.SetParent(transform, false);
                fixture.transform.localPosition = RivetSpace.ToWorld(s.x, s.y + 6, 0.2f);
                fixture.transform.localScale = new Vector3(1.4f, 0.05f, 0.14f);
                var m = state == 2 ? darkFixture : Lit("Strip", Color.black, 0, 0.1f, StripWhite * 2.2f);   // matte already, so SurfaceMatte keeps this instance
                fixture.GetComponent<Renderer>().sharedMaterial = m;
                if (state == 2) continue;
                var l = new GameObject("Strip Spot").AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.transform.localPosition = RivetSpace.ToWorld(s.x, s.y + 14, -1.1f);
                l.transform.localRotation = Quaternion.LookRotation(new Vector3(0, -1, 0.25f));
                l.type = LightType.Spot; l.color = StripWhite; l.range = 8f; l.intensity = 14; l.spotAngle = 100; l.innerSpotAngle = 40;
                if (shadowed++ < 3) { l.shadows = LightShadows.Soft; l.shadowStrength = 0.75f; }
                strips.Add(new Strip { light = l, mat = m, state = state, seed = k * 1.7f + 0.3f });
            }
        }

        void EmergencyLamps(LevelDef def)
        {
            var housings = new Boxes();
            var glow = Lit("Emergency Lamp", Color.black, 0, 0.5f, Emergency * 3.2f);
            var lens = new Boxes();
            foreach (var p in def.emergency)
            {
                housings.Box(RivetSpace.ToWorld(p.x, p.y, WallZ - 0.08f), new Vector3(0.16f, 0.22f, 0.12f));
                lens.Box(RivetSpace.ToWorld(p.x, p.y + 2, WallZ - 0.15f), new Vector3(0.1f, 0.14f, 0.04f));
                var l = new GameObject("Emergency Glow").AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.transform.localPosition = RivetSpace.ToWorld(p.x, p.y + 20, -1.0f);
                l.type = LightType.Point; l.color = Emergency; l.range = 4.2f; l.intensity = 3.2f;
            }
            housings.Build("Emergency Lamp Housings", transform, graphite);
            lens.Build("Emergency Lamps", transform, glow);
        }

        void Update()
        {
            var s = sim?.Invoke();
            float t = Time.time;
            foreach (var st in strips)
            {
                float k = 1;
                if (st.state == 1)
                {
                    // a failing tube: long dark gaps, weak flickers, the odd full-on moment
                    float n = Mathf.PerlinNoise(t * 3.1f + st.seed, st.seed * 2);
                    k = n > 0.55f ? 1 : n > 0.45f ? (Mathf.PerlinNoise(t * 40, st.seed) > 0.5f ? 0.6f : 0.05f) : 0.04f;
                }
                else k = 0.94f + 0.06f * Mathf.PerlinNoise(t * 9 + st.seed, 0);
                st.light.intensity = 14 * k;
                st.mat.SetColor("_EmissionColor", StripWhite * 2.2f * k);
            }
            if (s == null) return;
            foreach (var (plate, h) in hatchViews)
                if (plate.activeSelf == h.broken)
                {
                    plate.SetActive(!h.broken);
                    if (h.broken && fx)
                    {
                        var at = RivetSpace.ToWorld(h.r.center.x, h.r.y, -0.2f);
                        fx.Spray(at, 30, new Color(0.3f, 0.31f, 0.34f), 0.8f, 3f, 1.4f);
                        fx.Sparks(at, 24, new Color(1f, 0.6f, 0.3f));
                    }
                }
            if (padMat)
            {
                bool on = s.WatcherDead;
                if (on && padOnT < 0) padOnT = 0;
                if (!on) padOnT = -1; else padOnT += Time.deltaTime;
                // the dead pad stutters awake, then hums green
                float k = !on ? 0.02f : padOnT < 1.4f ? (Mathf.PerlinNoise(padOnT * 18, 0) > 0.5f ? 0.8f : 0.1f) : 0.85f + 0.15f * Mathf.Sin(t * 4);
                padMat.SetColor("_EmissionColor", new Color(0.35f, 1f, 0.5f) * 3f * k);
                padLight.intensity = 5 * k;
            }
        }

        // ---------------- trenches, the cradle, hatches, the pad ----------------
        // cable trenches: bundles of cable sagging across each pit, below the floor
        void Trenches(LevelDef def)
        {
            var cables = new Boxes();
            foreach (var p in def.pits)
                for (int k = 0; k < 4; k++)
                {
                    float z = -0.55f + k * 0.36f, depth = 18 + k * 12;
                    int n = 10;
                    for (int i = 0; i < n; i++)
                    {
                        float u0 = i / (float)n, u1 = (i + 1) / (float)n;
                        float ya = p.z + depth + 28 * Mathf.Sin(u0 * Mathf.PI), yb = p.z + depth + 28 * Mathf.Sin(u1 * Mathf.PI);
                        var a = RivetSpace.ToWorld(Mathf.Lerp(p.x, p.y, u0), ya, z); var b = RivetSpace.ToWorld(Mathf.Lerp(p.x, p.y, u1), yb, z);
                        cables.Beam(a, b, 0.05f);
                    }
                }
            cables.Build("Trench Cables", transform, cable);
        }

        // Level 1: the dead stasis cradle Rivet dropped out of, behind his start
        void Cradle(LevelDef def)
        {
            var root = new GameObject("Stasis Cradle").transform;
            root.SetParent(transform, false);
            root.localPosition = RivetSpace.ToWorld(210, 460, 0.55f);
            var boxes = new Boxes();
            boxes.Box(new Vector3(0, 0.06f, 0), new Vector3(1.7f, 0.12f, 1.0f));                 // the dais
            boxes.Box(new Vector3(0, 2.75f, 0), new Vector3(1.25f, 1.1f, 0.9f));                 // the upper housing
            boxes.Box(new Vector3(0, 2.25f, 0), new Vector3(1.5f, 0.14f, 1.0f));
            foreach (float sx in new[] { -0.55f, 0.55f }) boxes.Box(new Vector3(sx, 3.8f, 0), new Vector3(0.12f, 1.2f, 0.12f));   // hangers to the roof
            boxes.Build("Cradle", root, graphite);
            var metal = Lit("Cradle Ring", new Color(0.4f, 0.42f, 0.45f), 0.85f, 0.5f); metal.SetFloat("_Cull", 0);
            var dead = Lit("Cradle Glow (dead)", new Color(0.1f, 0.12f, 0.14f), 0, 0.5f, new Color(0.3f, 0.45f, 0.55f) * 0.08f); dead.SetFloat("_Cull", 0);
            foreach (float y in new[] { 0.17f, 2.05f })
            {
                Mesh(root, "Emitter Ring", Cutscenes.Torus(0.5f, 0.045f), new Vector3(0, y, 0), metal);
                Mesh(root, "Emitter Glow", Cutscenes.Torus(0.44f, 0.016f), new Vector3(0, y, 0), dead);
            }
        }

        void Hatches()
        {
            var s = sim();
            foreach (var h in s.hatches)
            {
                var plate = new GameObject("Hatch");
                plate.transform.SetParent(transform, false);
                var boxes = new Boxes(); var stripes = new Boxes();
                var c = RivetSpace.ToWorld(h.r.center.x, h.r.center.y);
                boxes.Box(c, new Vector3(h.r.width / 100f, h.r.height / 100f, LevelBuilder.Depth * 0.9f));
                for (float x = h.r.x + 8; x < h.r.xMax - 4; x += 24)
                    stripes.Box(RivetSpace.ToWorld(x + 6, h.r.center.y, -LevelBuilder.Depth * 0.45f - 0.01f), new Vector3(0.1f, h.r.height / 100f * 0.8f, 0.02f), Quaternion.Euler(0, 0, 35));
                boxes.Build("Hatch Plate", plate.transform, rib);
                stripes.Build("Hatch Stripes", plate.transform, hazardYellow);
                hatchViews.Add((plate, h));
            }
        }

        // Level 5: the teleporter to the surface, a pad between the exit's pylons, dark until The Watcher is destroyed
        void TeleporterPad(LevelDef def)
        {
            float cx = def.exit.x + RivetSim.EXIT_W / 2;
            var root = new GameObject("Teleporter Pad").transform;
            root.SetParent(transform, false);
            root.localPosition = RivetSpace.ToWorld(cx, def.exit.y, RivetGame.ExitZ - 0.2f);
            padMat = Lit("Teleporter Pad", new Color(0.08f, 0.12f, 0.1f), 0.2f, 0.1f, Color.black); padMat.SetFloat("_Cull", 0);
            var metal = Lit("Pad Rim", new Color(0.3f, 0.32f, 0.34f), 0.85f, 0.5f); metal.SetFloat("_Cull", 0);
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(root, false); disc.transform.localPosition = new Vector3(0, 0.02f, 0); disc.transform.localScale = new Vector3(0.62f, 0.02f, 0.62f);
            disc.GetComponent<Renderer>().sharedMaterial = padMat;
            Mesh(root, "Pad Ring", Cutscenes.Torus(0.36f, 0.035f), new Vector3(0, 0.04f, 0), metal);
            padLight = new GameObject("Pad Light").AddComponent<Light>();
            padLight.transform.SetParent(root, false); padLight.transform.localPosition = new Vector3(0, 0.4f, -1.3f);
            padLight.type = LightType.Point; padLight.color = new Color(0.4f, 1f, 0.55f); padLight.range = 3.5f; padLight.intensity = 0;
        }

        static void Mesh(Transform parent, string name, Mesh mesh, Vector3 pos, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false); go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
        }

        // ---------------- mesh batching ----------------
        // Boxes (and thin beams between two points) gathered into one mesh with hard normals.
        internal class Boxes
        {
            readonly List<Vector3> v = new(); readonly List<Vector3> n = new(); readonly List<Vector2> uv = new(); readonly List<int> t = new();
            static readonly Vector3[] Normals = { Vector3.back, Vector3.forward, Vector3.left, Vector3.right, Vector3.up, Vector3.down };

            public void Box(Vector3 c, Vector3 size, Quaternion? rot = null)
            {
                var q = rot ?? Quaternion.identity; var h = size / 2;
                foreach (var nn in Normals)
                {
                    // two axes spanning the face
                    Vector3 u = Mathf.Abs(nn.y) > 0.5f ? Vector3.right : Vector3.up, w = Vector3.Cross(nn, u);
                    var fc = Vector3.Scale(nn, h);
                    var du = Vector3.Scale(u, h); var dw = Vector3.Scale(w, h);
                    int i = v.Count;
                    v.Add(c + q * (fc - du - dw)); v.Add(c + q * (fc + du - dw)); v.Add(c + q * (fc + du + dw)); v.Add(c + q * (fc - du + dw));
                    for (int k = 0; k < 4; k++) { n.Add(q * nn); uv.Add(Vector2.zero); }
                    var face = Vector3.Cross(v[i + 1] - v[i], v[i + 2] - v[i]);
                    if (Vector3.Dot(face, q * nn) > 0) { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
                    else { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
                }
            }

            // a square-section beam from a to b
            public void Beam(Vector3 a, Vector3 b, float thick)
            {
                var d = b - a;
                Box((a + b) / 2, new Vector3(thick, d.magnitude + thick * 0.5f, thick), Quaternion.FromToRotation(Vector3.up, d));
            }

            public GameObject Build(string name, Transform parent, Material m)
            {
                if (v.Count == 0) return null;
                var mesh = new UnityEngine.Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = m;
                return go;
            }
        }

        // Pointy-topped hexagonal plates (front face and sides) gathered into one mesh.
        class HexBatch
        {
            readonly List<Vector3> v = new(); readonly List<Vector3> n = new(); readonly List<int> t = new();

            public void Add(Vector3 c, float r, float depth, float spinDeg)
            {
                var p = new Vector3[6];
                for (int i = 0; i < 6; i++) { float a = (90 + i * 60 + spinDeg) * Mathf.Deg2Rad; p[i] = c + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, -depth); }
                int f = v.Count;
                v.Add(c + new Vector3(0, 0, -depth)); n.Add(Vector3.back);
                for (int i = 0; i < 6; i++) { v.Add(p[i]); n.Add(Vector3.back); }
                for (int i = 0; i < 6; i++) { t.Add(f); t.Add(f + 1 + (i + 1) % 6); t.Add(f + 1 + i); }
                for (int i = 0; i < 6; i++)
                {
                    var a = p[i]; var b = p[(i + 1) % 6]; var nn = ((a + b) / 2 - new Vector3(c.x, c.y, a.z)).normalized;
                    int k = v.Count;
                    v.Add(a); v.Add(b); v.Add(b + new Vector3(0, 0, depth)); v.Add(a + new Vector3(0, 0, depth));
                    for (int j = 0; j < 4; j++) n.Add(nn);
                    t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                }
            }

            public void Build(string name, Transform parent, Material m)
            {
                if (v.Count == 0) return;
                var mesh = new UnityEngine.Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = m;
            }
        }
    }
}
