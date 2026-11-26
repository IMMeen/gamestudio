using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Game
{
    // Warehouse kit v1 (Act Two art pass, Matt 2026-11-05): the Blender kit's pallets, stacks, drums, conveyors, lockers, pipe
    // runs, chains and I-beam columns, laid out behind Rivet's plane (z > 0) along each warehouse level's floor so the hall reads as
    // a workplace. Placement is seeded per level, never in front of the gameplay plane, and skips the first 320 px and the exit.
    public static class WarehouseVisuals
    {
        // Levels the kit is on (0-based story index): every warehouse level (Matt approved the kit on Level 18).
        public static bool Enabled(int levelIndex) => levelIndex >= Levels.WarehouseStart && levelIndex < Levels.CityStart;   // the shaft levels get BuildShaft

        static readonly string[] Floor = { "WhPalletStack", "WhPallet", "WhDrum", "WhDrumBlue", "WhConveyor", "WhLockers", "WhPalletStack", "WhDrum" };

        public static void Build(LevelDef def, Transform parent, PropKit kit, int levelIndex)
        {
            if (kit == null) return;
            var root = new GameObject("Warehouse Kit").transform;
            root.SetParent(parent, false);
            if (def.vertical) { BuildShaft(def, root, kit, levelIndex); return; }
            var rng = new System.Random(levelIndex * 7919 + 13);
            float R() => (float)rng.NextDouble();

            // structural I-beam columns against the back wall, every 7-10 m
            for (float x = 520 + R() * 200; x < def.xMax - 300; x += 700 + R() * 300)
            {
                float top = LevelDressing.TopBelow(def, x, 0);
                if (top == float.MaxValue) continue;
                kit.Spawn("WhColumn", root, new Vector3(x / 100f, -top / 100f, 1.05f));
            }

            // the dead Loader's seat (Levels 17 and 21) is kept clear of drums and pallets; the dice still roll so the rest of the layout holds
            float sx = 0;
            bool seat = (levelIndex == 16 || levelIndex == 20) && Span(def, 500, 300, out sx, out _);

            // floor clutter along the flat floor
            float xc = 360 + R() * 120;
            while (xc < def.xMax - 400)
            {
                float top = LevelDressing.TopBelow(def, xc, 0);
                bool flat = top != float.MaxValue
                    && Mathf.Approximately(top, LevelDressing.TopBelow(def, xc - 50, 0)) && Mathf.Approximately(top, LevelDressing.TopBelow(def, xc + 50, 0));
                if (flat && Mathf.Abs(xc - def.exit.x) > 260)
                {
                    string n = Floor[rng.Next(Floor.Length)];
                    float z = 0.55f + R() * 0.5f;
                    var rot = Quaternion.Euler(0, (R() - 0.5f) * 14f, 0);
                    bool clear = seat && xc > sx - 330 && xc < sx + 520;
                    if (!clear) kit.Spawn(n, root, new Vector3(xc / 100f, -top / 100f, z), null, rot);
                    bool twin = n == "WhDrum" && R() < 0.6f;
                    if (twin && !clear) kit.Spawn("WhDrumBlue", root, new Vector3((xc + 70) / 100f, -top / 100f, z - 0.1f));
                }
                xc += 260 + R() * 260;
            }

            Tableaux(def, root, kit, levelIndex);

            // a pipe run along the wall and a pair of hanging chains in the truss, every so often
            for (float x = 900 + R() * 300; x < def.xMax - 500; x += 1500 + R() * 800)
            {
                kit.Spawn("WhPipeRun", root, new Vector3(x / 100f, -2.05f, 1.15f));
                kit.Spawn("WhChainPair", root, new Vector3((x + 760) / 100f, -0.75f, 0.95f));
            }
        }

        // ---- Warehouse kit for the vertical shafts (Levels 24-26; Matt, 2026-11-06) ----
        // The same kit adapted for climbing: steel columns spliced up the back wall's pilasters, a girder across the shaft every
        // second storey, vertical pipe runs bracketed to the side walls, an edge beam under each sound catwalk, drums and
        // pallets on the ledges, a little floor clutter at the start and rust and soot streaking down from the slab edges.
        // Everything sits behind Rivet's plane (z >= 0.75) and has no collider; terrain, catwalks and lights are untouched.
        static void BuildShaft(LevelDef def, Transform root, PropKit kit, int levelIndex)
        {
            var rng = new System.Random(levelIndex * 7919 + 29);
            float R() => (float)rng.NextDouble();
            float topY = def.roof - 200, botY = 460;

            // steel columns up the pilasters (pivot at the base; 5 m steps overlap the 7 m members into one continuous stack)
            for (float x = 140; x < def.xMax + 100; x += 440)
                for (float y = botY; y > topY - 500; y -= 500)
                    kit.Spawn("WhColumn", root, new Vector3(x / 100f, -y / 100f, 1.04f));

            // the kit's own steel and dark steel (surface-dressed by the PropKit) for the beams built below
            Material steel = null, dark = null;
            var probe = kit.Spawn("WhColumn", root, Vector3.zero);
            if (probe)
            {
                foreach (var r in probe.GetComponentsInChildren<Renderer>())
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m && m.name.StartsWith("Kit_Steel") && !steel) steel = m;
                        if (m && m.name.StartsWith("Kit_DarkSteel") && !dark) dark = m;
                    }
                Object.Destroy(probe);
            }

            // girders across the shaft on every second storey slab (a column laid on its side, stretched across)
            int storey = 0;
            for (float y = botY; y > def.roof - 200; y -= 320, storey++)
            {
                if (storey % 2 == 0) continue;
                Beam(root, steel, dark, -200, def.xMax + 200, y + 40, 1.0f, 40);
            }

            // vertical pipe runs along both side walls, hangers reaching for the wall
            for (float y = botY; y > topY; y -= 300)
            {
                kit.Spawn("WhPipeRun", root, new Vector3(0.35f, -(y - 150) / 100f, 1.12f), null, Quaternion.Euler(0, 0, 90));
                kit.Spawn("WhPipeRun", root, new Vector3((def.xMax - 120) / 100f, -(y - 150) / 100f, 1.12f), null, Quaternion.Euler(0, 0, -90));
            }

            // under each sound catwalk an edge beam; every third one carries a drum or a pallet back on the ledge
            foreach (var c in def.catwalks)
            {
                if (c.rotting) continue;
                Beam(root, steel, dark, c.x, c.x + c.w, c.y + 8, -0.35f, 22);
                if (R() < 0.34f)
                {
                    string n = new[] { "WhDrum", "WhDrumBlue", "WhPallet", "WhDrum" }[rng.Next(4)];
                    float x = c.x + 50 + R() * (c.w - 100);
                    kit.Spawn(n, root, new Vector3(x / 100f, -c.y / 100f, 0.82f + R() * 0.1f), null, Quaternion.Euler(0, (R() - 0.5f) * 20f, 0));
                }
            }

            // the start floor: a stack and a drum pair against the back wall, clear of the sign (x 400), the barrel (x 980) and the first catwalk
            kit.Spawn("WhPalletStack", root, new Vector3(0.86f, -4.6f, 0.9f));
            kit.Spawn("WhDrum", root, new Vector3(7.2f, -4.6f, 0.85f));
            kit.Spawn("WhDrumBlue", root, new Vector3(7.85f, -4.6f, 0.78f));

            // grime: dark and rust streaks running down the wall from the slab edges
            var tex = Streak();
            var soot = LevelEffects.AlphaBlend(); soot.SetTexture("_BaseMap", tex); soot.SetColor("_BaseColor", new Color(0.015f, 0.014f, 0.012f, 0.5f));
            var rust = LevelEffects.AlphaBlend(); rust.SetTexture("_BaseMap", tex); rust.SetColor("_BaseColor", new Color(0.3f, 0.14f, 0.05f, 0.3f));
            for (float y = botY; y > def.roof - 200; y -= 320)
                for (float x = -100 + R() * 120; x < def.xMax + 100; x += 140 + R() * 200)
                {
                    float w = 30 + R() * 60, h = 110 + R() * 160;
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.Destroy(q.GetComponent<Collider>());
                    q.name = "Grime Streak"; q.transform.SetParent(root, false);
                    q.transform.localPosition = RivetSpace.ToWorld(x, y + 26 + h / 2, 1.2f);
                    q.transform.localScale = new Vector3(w / 100f, h / 100f, 1);
                    var r = q.GetComponent<Renderer>(); r.sharedMaterial = R() < 0.35f ? rust : soot;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                }
        }

        // an I-beam seen side-on from x0 to x1 (game px): top and bottom flanges, a web between and a bolted splice plate every 2.8 m.
        // yTop is the top of the upper flange (game px, y down), z the beam's centre depth, h its height in px.
        static void Beam(Transform root, Material steel, Material dark, float x0, float x1, float yTop, float z, float h)
        {
            if (!steel || !dark) return;
            var beam = new GameObject("Girder").transform; beam.SetParent(root, false);
            void Box(string n, float xa, float xb, float ya, float yb, float za, float zb, Material m)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(c.GetComponent<Collider>());
                c.name = n; c.transform.SetParent(beam, false);
                c.transform.localPosition = new Vector3((xa + xb) / 200f, -(ya + yb) / 200f, (za + zb) / 2);
                c.transform.localScale = new Vector3((xb - xa) / 100f, (yb - ya) / 100f, zb - za);
                c.GetComponent<Renderer>().sharedMaterial = m;
            }
            float fl = Mathf.Max(3, h * 0.14f), d = 0.15f;
            Box("Top Flange", x0, x1, yTop, yTop + fl, z - d, z + d, steel);
            Box("Bottom Flange", x0, x1, yTop + h - fl, yTop + h, z - d, z + d, steel);
            Box("Web", x0, x1, yTop + fl, yTop + h - fl, z - 0.02f, z + 0.02f, dark);
            for (float x = x0 + 140; x < x1 - 60; x += 280)
                Box("Splice", x - 22, x + 22, yTop + fl, yTop + h - fl, z - 0.045f, z - 0.02f, steel);
        }

        // a soft vertical streak: opaque under the slab edge, thinning as it runs down, soft at the sides
        static Texture2D streak;
        static Texture2D Streak()
        {
            if (streak) return streak;
            const int w = 16, h = 64;
            streak = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Streak" };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float side = Mathf.Sin((x + 0.5f) / w * Mathf.PI);
                    float down = Mathf.Pow(y / (h - 1f), 1.4f);   // texture row 0 is the quad's bottom
                    streak.SetPixel(x, y, new Color(1, 1, 1, side * down));
                }
            streak.Apply();
            return streak;
        }

        // ---- the corrupted workers' tableaux (Matt, 2026-11-05): a shift that never ended, told in props ----
        // Each level gets at most one staged scene on its first suitable flat span: a frozen loading line (Level 16), a dead
        // Heavy Loader slumped against the wall (Levels 17 and 21) and a sealed office's lockers under a still-lit lamp (Level 18).
        static void Tableaux(LevelDef def, Transform root, PropKit kit, int levelIndex)
        {
            int lv = levelIndex + 1;
            if (lv == 16 && Span(def, 1100, 520, out float xa, out float ta))
            {
                kit.Spawn("WhConveyor", root, new Vector3(xa / 100f, -ta / 100f, 0.6f));
                kit.Spawn("WhPalletStack", root, new Vector3((xa - 40) / 100f, -(ta - 66) / 100f, 0.6f));   // a stack stopped mid-line on the rollers
                kit.Spawn("WhPallet", root, new Vector3((xa + 260) / 100f, -ta / 100f, 0.55f), null, Quaternion.Euler(0, 0, 4));
            }
            else if (lv == 17 || lv == 21)
            {
                if (Span(def, 500, 300, out float xb, out float tb))
                {
                    // sitting on the floor, legs out to the right, its back against a pallet stack on its left: facing right shows its right side to the camera
                    kit.Spawn("WhPalletStack", root, new Vector3((xb - 95) / 100f, -tb / 100f, 0.82f));
                    kit.Spawn("WhColumn", root, new Vector3((xb - 175) / 100f, -tb / 100f, 0.95f));
                    DeadLoader(root, new Vector3(xb / 100f, -tb / 100f, 0.78f));
                }
            }
            else if (lv == 18 && Span(def, 4750, 380, out float xc, out float tc))
            {
                kit.Spawn("WhLockers", root, new Vector3(xc / 100f, -tc / 100f, 0.7f));
                kit.Spawn("Lamp", root, new Vector3((xc + 20) / 100f, -(tc - 260) / 100f, 0.6f));   // still lit over the empty lockers
            }
        }

        // first stretch at or after xFrom that is flat for at least width px; returns its centre and floor y
        static bool Span(LevelDef def, float xFrom, float width, out float cx, out float top)
        {
            for (float x = xFrom; x < def.xMax - width; x += 40)
            {
                float t = LevelDressing.TopBelow(def, x, 0);
                if (t == float.MaxValue) continue;
                bool flat = true;
                for (float k = 0; k <= width && flat; k += 40) flat = Mathf.Approximately(t, LevelDressing.TopBelow(def, x + k, 0));
                if (flat) { cx = x + width / 2; top = t; return true; }
            }
            cx = top = 0; return false;
        }

        // a Heavy Loader that stopped for good: slumped against the back wall, its optic dark, the idle pose frozen
        static void DeadLoader(Transform root, Vector3 at)
        {
            var art = Resources.Load<LoaderArt>(LoaderArt.ResourcePath);
            if (!art || !art.Complete) return;
            var holder = new GameObject("DeadLoader").transform;
            holder.SetParent(root, false); holder.localPosition = at; holder.localRotation = Quaternion.Euler(0, 90, 0);   // facing right: its right side to the camera
            var m = Object.Instantiate(art.model, holder, false);
            m.name = "Model";
            foreach (var r in m.GetComponentsInChildren<Renderer>())
            {
                var mats = r.materials;
                foreach (var mat in mats) if (mat.name.Contains("Sensor")) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", Color.black); }
            }
            art.idle.SampleAnimation(m, 0f);
            // seated: hips dropped to the floor, legs straight out in front, torso upright against the stack, head sunk
            Transform Bone(string n) { foreach (var t in m.GetComponentsInChildren<Transform>()) if (t.name == n) return t; return null; }
            var hips = Bone("Hips"); if (hips) hips.localPosition = new Vector3(0, 0.09f, 0);
            foreach (var side in new[] { "L", "R" })
            {
                var up = Bone("UpperLeg." + side); if (up) up.localRotation = Quaternion.Euler(-90, 0, side == "L" ? -3 : 3);
                var low = Bone("LowerLeg." + side); if (low) low.localRotation = Quaternion.Euler(0, 0, 0);
                var foot = Bone("Foot." + side); if (foot) foot.localRotation = Quaternion.Euler(0, 0, 0);
            }
            foreach (var n in new[] { "Spine", "Chest" }) { var sp = Bone(n); if (sp) sp.localRotation = Quaternion.identity; }   // upright, not the idle lean
            var neck = Bone("Neck"); if (neck) neck.localRotation = Quaternion.Euler(6, 0, 0);
            m.transform.localRotation = Quaternion.identity;
            m.transform.localPosition = Vector3.zero;
        }
    }
}
