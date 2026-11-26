using System;
using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // Deep Storage's look (spec v1.13 section 21, "Lighting"; Matt's v0.8.0 notes; Docs/Reviews/ArtPass_v0.8.0_Review_v1.md):
    // colder than the warehouse, every light with a source, and brighter than v0.8.0 except in The Watcher's Well, the
    // dark one. A back wall of hexagonal vault panels (no bulkheads: Matt found them incongruous) under a graphite
    // ceiling band; cold white strip lights with soft light cones (many stuttering or dead); red emergency lamps with a
    // halo, the only warm light; black-and-yellow hazard edges on every walkable top; cable trenches in the pits; wall
    // monitors through Levels 1-4 showing the Watcher's eye, its gaze following Rivet; the dead stasis cradle where
    // Rivet wakes (Level 1); the hatches only a Slam breaks; and the teleporter pad, dark until the fight is won.
    // Built in place of the warehouse wall (LevelDressing) for backdrop "vault".
    public class DeepStorageVisuals : MonoBehaviour
    {
        public static readonly Color StripWhite = new(0.78f, 0.88f, 1f), Emergency = new(1f, 0.2f, 0.05f), Magenta = new(1f, 0.16f, 0.62f);
        const float WallZ = LevelDressing.WallZ;

        Func<RivetSim> sim;
        LevelEffects fx;
        class Strip { public Light light; public Material mat, cone, pool; public int state; public float seed, x; public bool volume; }
        bool lightPlan, beacons, hatchShaft, magentaKey;
        readonly List<(Light light, Material halo, float x)> lamps = new();
        // The emergency lamps turn the Watcher's colour as Rivet climbs (Matt approved 2026-11-04): from Level 6 a
        // few stutter between red and magenta, more each level, and from Level 12 they all burn steady magenta
        // Matt approved 2026-11-04: every vault level from 6 on
        public static float LampMagenta(int levelIndex) =>
            levelIndex < 5 || levelIndex >= Levels.WarehouseStart ? 0 : levelIndex >= 11 ? 1 : 0.25f + 0.1f * (levelIndex - 5);
        readonly List<float> lampMag = new(); float lampMagenta; bool lampSteady;
        float arenaK = 1;   // the Well's arena lights: 1 on, 0 out while the Watcher fights
        Light shaftSpot; Material shaftCone; RivetSim.Hatch shaftHatch;
        const float StripInShaft = 0.4f;
        class Beacon { public Light spot; public Material halo; public float phase; }
        readonly List<Beacon> beaconViews = new();
        const float BeaconRevPerSec = 0.4f, StripUnderBeacons = 0.6f;
        class Monitor { public Transform pupil, iris, pivot; public Material screen, pupilMat; public Vector3 centre, irisFlat; public float seed, blink, yaw, wakeT = -1; public bool asleep; public Light glow; }

        // Level 1's first monitor is off until Rivet comes near; then it powers on (static flickering up, MonitorPowerOn s)
        // and the Watcher's eye opens on him: RIVET's first sight of it (RivetGame.ArmEyeReaction; Matt, 2026-11-04)
        public const float MonitorPowerOn = 0.65f, MonitorEyeOpen = 0.35f;
        // Since v0.10.3 (Matt) the monitors are openings the Watcher watches him through: Level 1's first one stays empty
        // until RIVET reaches it, then the Watcher arrives in it as fast as the old monitor powered on
        public void SleepMonitor(int i) { if (i < watchViews.Count) watchViews[i].held = true; }
        public void WakeMonitor(int i) { if (i < watchViews.Count) { watchViews[i].held = false; watchViews[i].fast = true; } }
        readonly List<Monitor> monitors = new();
        // Level 1: the broken cable that fell from the ceiling in the intro, still hanging and sparking over the start
        Vector3 cableTop; float cableSparkT; Light cableLight;
        public const float CableX = 370, CableTipY = 352;   // game px: 1.6 u right of the cradle, as in the intro; Rivet (top at y 424) rolls under it
        bool showeredRivet; Material brokenCable;
        readonly List<Strip> strips = new();
        readonly List<(GameObject plate, RivetSim.Hatch hatch)> hatchViews = new();
        Material padMat; Light padLight; float padOnT = -1;

        static Material plain, dusty, graphite, ceramic, rib, cable, hazardYellow, hazardBlack, darkFixture;

        public static DeepStorageVisuals Build(LevelDef def, Transform parent, Func<RivetSim> sim, LevelEffects fx, int levelIndex, PropKit kit = null)
        {
            var go = new GameObject("Deep Storage");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<DeepStorageVisuals>();
            v.sim = sim; v.fx = fx;
            MakeMaterials();
            // Levels 1-4 brighter (Matt), cold fill; The Watcher's Well stays the dark one
            bool well = def.watcher != null;
            // the lighting plan (art pass Phase 1 item 3; Matt approved the Level 1 recipe 2026-11-03, every vault level):
            // the fixtures are the light and the frame falls to true black between them (low ambient, volumetric
            // cones, floor pools, big emergency halos)
            v.lightPlan = true;
            v.beacons = levelIndex == Levels.HallsLevel;   // the Sentry Halls' red sweeping beacons (Matt approved 2026-11-03)
            v.hatchShaft = levelIndex == Levels.ShaftLevel; // the Drone Shaft's shaft of light from the top hatch (approved too)
            v.magentaKey = levelIndex == Levels.WellLevel; // the Well: the Watcher's magenta the only key in the fight (approved, with its cold fill)
            LevelLighting.SetAmbient(well ? new Color(0.03f, 0.03f, 0.042f) : v.lightPlan ? new Color(0.045f, 0.05f, 0.06f) : new Color(0.1f, 0.11f, 0.13f));
            v.DoorCells(def);
            v.PlanSlots(def, well);
            // the Blender vault kit (hex panels, columns; Matt approved Docs/DeepStorage_VaultKit_Sheet_v0.1.png, 2026-11-03)
            v.kit = kit != null && kit.Has("VaultPanel_A") ? kit : null;
            if (v.kit != null) { v.KitWall(def, levelIndex); v.Columns(def); }
            else v.BackWall(def, levelIndex);
            v.SparkerDoors();
            if (!def.vertical && !well) v.CeilingBand(def);   // the Watcher hangs from the dark above its well
            v.HazardEdges(def);
            // (the eye monitors are gone since v0.10.3: each is an opening the Watcher looks through, built with the glimpses)
            v.StripLights(def);
            v.lampMagenta = LampMagenta(levelIndex); v.lampSteady = levelIndex >= 11;
            v.EmergencyLamps(def);
            if (v.kit != null) v.Scorch(def);
            if (v.hatchShaft) v.HatchShaft(def);
            v.Trenches(def);
            if (levelIndex == 0) { v.Cradle(def); v.HangingCable(); }
            v.Hatches();
            v.Glimpses(def);
            v.Veins(def, VeinLevel(levelIndex), levelIndex);
            if (def.requires == "watcher") v.TeleporterPad(def);
            if (def.watcher != null && WellStagingOn) v.WellStaging(def);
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
            BackingWall(baseWall, x0, x1, top, bottom);
            baseWall.Build("Vault Wall", transform, graphite);

            var a = new HexBatch(); var b = new HexBatch();
            var rng = new System.Random(1000 + seed);
            int cols = Mathf.CeilToInt((x1 - x0) / 100f / HexW), rows = Mathf.CeilToInt((bottom - top) / 100f / (HexR * 1.5f));
            for (int row = 0; row < rows; row++)
                for (int col = 0; col < cols; col++)
                {
                    bool shaken = rng.NextDouble() < 0.035;   // a panel shaken out by the tremors
                    var c = CellCentre(def, row, col);
                    const float r = HexR;
                    if (shaken || doors.Exists(d => d.row == row && d.col == col)) continue;   // the Sparker doors are built on their own
                    float inset = 0.945f + (float)rng.NextDouble() * 0.02f, depth = 0.05f + (float)rng.NextDouble() * 0.04f;
                    (rng.NextDouble() < 0.3 ? b : a).Add(c, r * inset, depth, (float)rng.NextDouble() * 2 - 1);
                }
            a.Build("Vault Panels", transform, plain);
            b.Build("Vault Panels (dusty)", transform, dusty);
        }

        // ---------------- the back wall from the vault kit (Tools/Blender/build_props.py) ----------------
        // The same cells as BackWall, built from the machined panels: mostly A and B, about 1 in 12 cracked, 1 in 30
        // open on the machinery behind, and the cells the tremors shook loose left as bare sockets, their panels lying
        // at the wall's foot. Every piece is merged into one mesh per material (the kit is the same few meshes).
        PropKit kit;
        readonly Dictionary<Material, List<CombineInstance>> merged = new();
        static Material vaultPanelDusty;

        void Place(string part, Vector3 pos, Quaternion rot, Vector3 scale, Func<Material, Material> swap = null)
        {
            var src = kit.Get(part); if (!src) return;
            var at = Matrix4x4.TRS(pos, rot, scale);
            foreach (var mf in src.GetComponentsInChildren<MeshFilter>())
            {
                var r = mf.GetComponent<MeshRenderer>(); var mesh = mf.sharedMesh; if (!r || !mesh) continue;
                var t = mf.transform;
                var m = at * (t == src.transform ? Matrix4x4.identity : Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale));
                var mats = r.sharedMaterials;
                for (int k = 0; k < mesh.subMeshCount && k < mats.Length; k++)
                {
                    var mat = swap != null ? swap(mats[k]) : mats[k];
                    if (!merged.TryGetValue(mat, out var list)) merged[mat] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = mesh, subMeshIndex = k, transform = m });
                }
            }
        }

        void BuildMerged(string name)
        {
            foreach (var (mat, list) in merged)
            {
                var mesh = new UnityEngine.Mesh { name = name + " " + mat.name, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(list.ToArray(), true, true);
                var go = new GameObject(name + " (" + mat.name + ")");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            merged.Clear();
        }

        void KitWall(LevelDef def, int seed)
        {
            float x0 = -400, x1 = def.xMax + 400, top = WallTop(def), bottom = 1000;
            var baseWall = new Boxes();
            BackingWall(baseWall, x0, x1, top, bottom);
            baseWall.Build("Vault Wall", transform, graphite);
            if (!vaultPanelDusty)   // play mode keeps statics between runs; check before reuse
                foreach (var m in kit.Get("VaultPanel_A").GetComponentInChildren<MeshRenderer>().sharedMaterials)
                    if (m && m.name == "Vault_Panel") { vaultPanelDusty = new Material(m) { name = "Vault_Panel (dusty)" }; vaultPanelDusty.color = Color.Lerp(m.color, new Color(0.33f, 0.32f, 0.3f), 0.3f); }
            Material Dusty(Material m) => m && m.name == "Vault_Panel" && vaultPanelDusty ? vaultPanelDusty : m;

            var rng = new System.Random(1000 + seed);
            int cols = Mathf.CeilToInt((x1 - x0) / 100f / HexW), rows = Mathf.CeilToInt((bottom - top) / 100f / (HexR * 1.5f));
            for (int row = 0; row < rows; row++)
                for (int col = 0; col < cols; col++)
                {
                    var c = CellCentre(def, row, col);
                    double roll = rng.NextDouble(), look = rng.NextDouble();
                    float inset = 0.945f + (float)rng.NextDouble() * 0.02f, depth = 0.88f + (float)rng.NextDouble() * 0.22f, spin = (float)rng.NextDouble() * 2 - 1;
                    if (doors.Exists(d => d.row == row && d.col == col)) continue;   // the Sparker doors are built on their own
                    if (InSlot(row, col)) continue;                                         // panels broken out round the observation slot
                    var rot = Quaternion.Euler(0, 0, spin);
                    var scale = new Vector3(HexR * inset, HexR * inset, depth);
                    Func<Material, Material> swap = look < 0.3 ? Dusty : null;
                    if (roll < 0.035)
                    {
                        // shaken out by the tremors: a bare socket, the panel lying at the foot of the wall below it
                        Place("VaultSocket", c, rot, new Vector3(HexR * inset, HexR * inset, 1));
                        float fx0 = c.x * 100 + (float)(rng.NextDouble() * 60 - 30);
                        bool overPit = def.pits.Exists(p => fx0 > p.x - 120 && fx0 < p.y + 120);
                        float? under = def.vertical || overPit ? null : TopBelow(def, fx0, -c.y * 100);
                        if (under is float fy && fy + c.y * 100 < 600 && (watcherX == null || fx0 < watcherX.Value.x || fx0 > watcherX.Value.y))
                            Place("VaultPanel_Fallen", new Vector3(fx0 / 100f, -fy / 100f - 0.15f, WallZ - 0.2f), Quaternion.Euler(-20, 0, (float)(rng.NextDouble() * 8 - 4)), new Vector3(HexR * 0.72f, HexR * 0.72f, 1));   // small, wedged and undusted: wall debris, never a step
                        continue;
                    }
                    string part = roll < 0.035 + 1 / 30.0 ? "VaultPanel_Open"
                        : roll < 0.035 + 1 / 30.0 + 1 / 12.0 ? (look < 0.5 ? "VaultPanel_Cracked" : "VaultPanel_Cracked2")
                        : look < 0.6 ? "VaultPanel_A" : "VaultPanel_B";
                    Place(part, c, rot, scale, swap);
                }
            BuildMerged("Vault Panels");
        }

        Vector2? watcherX => def.watcher != null ? new Vector2(def.watcher.x0, def.watcher.x1) : null;

        // the first walkable top (game px, y down) at x at or below y, or null: a flat edge of a level polygon with
        // solid just under it
        static float? TopBelow(LevelDef def, float x, float y)
        {
            float? best = null;
            foreach (var poly in def.polys)
                for (int i = 0; i < poly.Length; i++)
                {
                    var a = poly[i]; var b = poly[(i + 1) % poly.Length];
                    if (Mathf.Abs(a.y - b.y) > 0.5f || a.y < y || x < Mathf.Min(a.x, b.x) || x > Mathf.Max(a.x, b.x)) continue;
                    if (!Inside(poly, new Vector2(x, a.y + 4))) continue;
                    if (best == null || a.y < best) best = a.y;
                }
            return best;
        }

        static bool Inside(Vector2[] poly, Vector2 q)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > q.y) != (poly[j].y > q.y) && q.x < (poly[j].x - poly[i].x) * (q.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            return inside;
        }

        // load-bearing columns every 6-8 m in front of the panels, one at each emergency lamp (which hangs in its caged
        // housing), clear of the monitors, the pits and Level 1's cradle and cable
        const float ColumnBackZ = WallZ - 0.15f;
        readonly HashSet<int> lampOnColumn = new();

        void Columns(LevelDef def)
        {
            if (def.vertical) return;
            float floorY = -460 / 100f, end = def.cubby != null ? def.cubby.x0 - 260 : def.xMax;
            var keepOut = new List<Vector2> { new(60, 450), new(end, def.xMax + 400) };   // the cradle and hanging cable; the bay and exit
            if (watcherX is Vector2 arena) keepOut.Add(new Vector2(arena.x - 60, def.xMax + 400));   // the Well's arena stays open
            foreach (var m in def.monitors) keepOut.Add(new Vector2(m.x - ScreenW * 50 - 50, m.x + ScreenW * 50 + 50));
            foreach (var p in def.pits) keepOut.Add(new Vector2(p.x - 60, p.y + 60));
            bool Free(float x) => !keepOut.Exists(k => x > k.x && x < k.y);
            var xs = new List<(float x, bool lamp)>();
            for (int i = 0; i < def.emergency.Count; i++)
                // only lamps hung near the housing's height (2.6 m up, y 200) over the 460 floor move onto a column
                if (Free(def.emergency[i].x) && Mathf.Abs(def.emergency[i].y - 200) <= 35 && TopBelow(def, def.emergency[i].x, def.emergency[i].y) == 460)
                { xs.Add((def.emergency[i].x, true)); lampOnColumn.Add(i); }
            // fill each gap so no two columns are more than ~7.5 m apart, nudging fillers out of the keep-out spans
            var anchors = new List<float> { 450, end };
            foreach (var (x, _) in xs) anchors.Add(x);
            anchors.Sort();
            for (int i = 0; i + 1 < anchors.Count; i++)
            {
                float a = anchors[i], b = anchors[i + 1];
                int n = Mathf.FloorToInt((b - a) / 750f);
                for (int k = 1; k <= n; k++)
                {
                    float x = Mathf.Lerp(a, b, k / (n + 1f));
                    for (int step = 0; step < 12 && !Free(x); step++) x += (step % 2 == 0 ? 1 : -1) * (step + 1) * 40;
                    if (Free(x) && x - a > 300 && b - x > 300) xs.Add((x, false));
                }
            }
            xs.RemoveAll(c => !c.lamp && TopBelow(def, c.x, 300) != 460);   // a filler stands on open 460 floor, not rising out of a step
            foreach (var (x, lamp) in xs)
                Place(lamp ? "VaultColumnLamp" : "VaultColumn", new Vector3(x / 100f, floorY, ColumnBackZ), Quaternion.identity, Vector3.one);
            BuildMerged("Vault Columns");
        }

        // soot above the emergency lamps: a soft dark smudge on the panels behind each lamp, and up the column over it
        void Scorch(LevelDef def)
        {
            for (int i = 0; i < def.emergency.Count; i++)
            {
                var p = def.emergency[i];
                Smudge(RivetSpace.ToWorld(p.x, p.y - 60, WallZ - 0.135f), new Vector2(1.5f, 2.2f), 0.75f);
                if (lampOnColumn.Contains(i)) Smudge(RivetSpace.ToWorld(p.x, p.y - 45, ColumnBackZ - 0.375f), new Vector2(0.42f, 0.9f), 0.6f);
            }
        }

        void Smudge(Vector3 at, Vector2 size, float alpha)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(go.GetComponent<Collider>());
            go.name = "Scorch"; go.transform.SetParent(transform, false); go.transform.localPosition = at; go.transform.localScale = new Vector3(size.x, size.y, 1);
            var m = LevelEffects.AlphaBlend(); m.SetTexture("_BaseMap", SoftDot()); m.SetColor("_BaseColor", new Color(0.01f, 0.008f, 0.006f, alpha));
            go.GetComponent<Renderer>().sharedMaterial = m;
        }

        // ---------------- the Sparkers' hexagon doors ----------------
        // Wall panels that are doors: when a Sparker comes out, its panel slides up suddenly off a dark socket with a
        // magenta glow inside, then slides back down once it's out (Matt). Docks (Level 4) and the Well's two doors.
        const float HexR = 1.1f, HexW = HexR * 1.732f;   // large panels, so the wall reads calm behind the play (Matt: twice v0.8.5)
        class Door { public int row, col; public Vector2 at; public Transform slab; public Material glow; public float open, hold; }
        readonly List<Door> doors = new();

        static float WallTop(LevelDef def) => def.vertical ? def.roof - 300 : -300;
        static Vector3 CellCentre(LevelDef def, int row, int col) =>
            new(-400 / 100f + col * HexW + (row % 2) * HexW / 2, -WallTop(def) / 100f - row * HexR * 1.5f, WallZ - 0.02f);

        // the wall panel nearest a point in the level (game px): its row and column
        static (int row, int col) CellAt(LevelDef def, Vector2 p)
        {
            var w = RivetSpace.ToWorld(p);
            int row = Mathf.RoundToInt((-WallTop(def) / 100f - w.y) / (HexR * 1.5f));
            int col = Mathf.RoundToInt((w.x + 4f - (row % 2) * HexW / 2) / HexW);
            return (row, col);
        }

        // where a Sparker's door is on the wall (world), so it can be seen coming out of it
        public static Vector3 DoorCentre(LevelDef def, Vector2 door) { var (row, col) = CellAt(def, door); return CellCentre(def, row, col); }

        void DoorCells(LevelDef def)
        {
            var spots = new List<Vector2>();
            foreach (var d in def.docks) spots.Add(RivetSim.DockDoor(d));
            if (def.watcher != null) { spots.Add(RivetSim.VentDoor(def.watcher, -1)); spots.Add(RivetSim.VentDoor(def.watcher, 1)); }
            foreach (var p in spots) { var (row, col) = CellAt(def, p); doors.Add(new Door { row = row, col = col, at = p }); }
            this.def = def;
        }

        LevelDef def;

        void SparkerDoors()
        {
            foreach (var d in doors)
            {
                var c = CellCentre(def, d.row, d.col);
                // the socket: dark, with a magenta glow deep inside that brightens as the door opens
                d.glow = Lit("Door Socket", Color.black, 0, 0.2f, Magenta * 0.05f);
                var socket = new HexBatch(); socket.Add(new Vector3(c.x, c.y, WallZ - 0.005f), HexR * 0.95f, 0.01f, 0);
                socket.Build("Sparker Door Socket", transform, d.glow);
                // the door itself: a wall panel with a hazard-dark band, on its own so it can slide
                var slab = new GameObject("Sparker Door").transform; slab.SetParent(transform, false); slab.localPosition = c;
                if (kit != null) kit.Spawn("VaultPanel_A", slab, Vector3.zero, new Vector3(HexR * 0.92f, HexR * 0.92f, 1));
                else { var panel = new HexBatch(); panel.Add(Vector3.zero, HexR * 0.92f, 0.07f, 0); panel.Build("Panel", slab, plain); }
                var band = new HexBatch(); band.Add(new Vector3(0, 0, -0.072f), HexR * 0.32f, 0.01f, 0);
                band.Build("Door Lens", slab, Lit("Door Lens", Color.black, 0, 0.3f, Magenta * 0.6f));
                d.slab = slab;
            }
        }

        void UpdateDoors(RivetSim s)
        {
            float dt = Time.deltaTime;
            foreach (var d in doors)
            {
                foreach (var sp in s.sparkers)
                    if (sp.state == RivetSim.SparkerState.Emerge && (sp.door - d.at).sqrMagnitude < 1) d.hold = 0.55f;
                d.hold -= dt;
                // up suddenly (in 0.12 s), back down more slowly
                d.open = d.hold > 0 ? Mathf.MoveTowards(d.open, 1, dt / 0.12f) : Mathf.MoveTowards(d.open, 0, dt / 0.45f);
                float k = d.hold > 0 ? 1 - (1 - d.open) * (1 - d.open) : d.open * d.open;
                d.slab.localPosition = CellCentre(def, d.row, d.col) + new Vector3(0, k * HexR * 1.9f, -0.03f * k);
                d.glow.SetColor("_EmissionColor", Magenta * (0.05f + 1.6f * k));
            }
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
                // a soft cone of light under the tube (the plan: a lit-air volume down to the floor, dust drifting in it)
                float drop = Mathf.Min(FloorBelow(def, s) - (s.y + 8) / 100f, MaxConeDrop);   // the shaft's strips: no 15 m cones
                var cone = lightPlan ? VolumeCone(RivetSpace.ToWorld(s.x, s.y + 8, 0.6f), 1.3f, Mathf.Lerp(1.3f, 4.6f, drop / 4.2f), drop)
                                     : Cone(RivetSpace.ToWorld(s.x, s.y + 8, 0.6f), 1.2f, 3.4f, 2.6f);
                if (lightPlan) { l.intensity = 32; l.range = 9; l.spotAngle = 80; l.innerSpotAngle = 34; }
                Material pool = null;
                if (lightPlan && FloorBelow(def, s) - (s.y + 8) / 100f <= MaxConeDrop)
                {
                    // where the cone lands: a soft pool on the floor top
                    var pg = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(pg.GetComponent<Collider>());
                    pg.name = "Light Pool"; pg.transform.SetParent(transform, false);
                    pg.transform.localPosition = new Vector3(s.x / 100f, -FloorBelow(def, s) + 0.006f, 0);
                    pg.transform.localRotation = Quaternion.Euler(90, 0, 0); pg.transform.localScale = new Vector3(4.2f, LevelBuilder.Depth, 1);
                    pool = LevelEffects.Additive(); pool.SetTexture("_BaseMap", SoftDot());
                    pg.GetComponent<Renderer>().sharedMaterial = pool;
                }
                strips.Add(new Strip { light = l, mat = m, cone = cone, pool = pool, state = state, seed = k * 1.7f + 0.3f, volume = lightPlan, x = s.x });
            }
        }

        // whether lamp i has turned: the ones furthest along (nearest the way out) go first, so the colour is ahead of him
        float LampPick(int i) => lampMagenta >= 1 ? 1 : i >= Mathf.CeilToInt(def.emergency.Count * (1 - lampMagenta)) - 0.01f ? 1 : 0;

        void UpdateLampColours(float t)
        {
            for (int i = 0; i < lamps.Count && i < lampMag.Count; i++)
            {
                if (lampMag[i] <= 0) continue;
                var (l, halo, _) = lamps[i];
                float k = lampSteady ? 1 : Mathf.PerlinNoise(t * 3f, i * 7.1f) > 0.45f ? 1 : 0;   // stuttering between the two
                var c = Color.Lerp(Emergency, Magenta, k);
                if (l) l.color = c;
                var hc = halo.GetColor("_BaseColor"); halo.SetColor("_BaseColor", new Color(c.r, c.g * 1.1f + 0.02f, c.b, hc.a));
            }
        }

        void EmergencyLamps(LevelDef def)
        {
            var housings = new Boxes();
            var glow = Lit("Emergency Lamp", Color.black, 0, 0.1f, Emergency * 1.6f);   // deep red, not clipped to cream
            var lens = new Boxes();
            for (int i = 0; i < def.emergency.Count; i++)
            {
                var p = def.emergency[i];
                if (lampOnColumn.Contains(i))
                {
                    // the lamp is in the column's caged housing (lens 2.6 m up, about half a metre out from the column's back)
                    var cl = new GameObject("Emergency Glow").AddComponent<Light>();
                    cl.transform.SetParent(transform, false);
                    cl.transform.localPosition = RivetSpace.ToWorld(p.x, p.y + 20, -1.0f);
                    cl.type = LightType.Point; cl.color = Emergency; cl.range = 5.5f; cl.intensity = 6f;
                    var hm = Halo(new Vector3(p.x / 100f, -460 / 100f + 2.6f, ColumnBackZ - 0.55f), lightPlan ? HaloPlan : 0.9f, new Color(1f, 0.22f, 0.06f, lightPlan ? 0.3f : 0.35f));
                    if (beacons) AddBeacon(p, hm, i);
                    lamps.Add((cl, hm, p.x)); lampMag.Add(LampPick(i));
                    if (lightPlan) { cl.range = 7.5f; cl.intensity = 7f; }
                    continue;
                }
                housings.Box(RivetSpace.ToWorld(p.x, p.y, WallZ - 0.08f), new Vector3(0.16f, 0.22f, 0.12f));
                lens.Box(RivetSpace.ToWorld(p.x, p.y + 2, WallZ - 0.15f), new Vector3(0.1f, 0.14f, 0.04f));
                var l = new GameObject("Emergency Glow").AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.transform.localPosition = RivetSpace.ToWorld(p.x, p.y + 20, -1.0f);
                l.type = LightType.Point; l.color = Emergency; l.range = 5.5f; l.intensity = 6f;
                var wh = Halo(RivetSpace.ToWorld(p.x, p.y + 2, WallZ - 0.2f), lightPlan ? HaloPlan : 0.9f, new Color(1f, 0.22f, 0.06f, lightPlan ? 0.3f : 0.35f));
                if (beacons) AddBeacon(p, wh, i);
                lamps.Add((l, wh, p.x)); lampMag.Add(LampPick(i));
            }
            housings.Build("Emergency Lamp Housings", transform, graphite);
            lens.Build("Emergency Lamps", transform, glow);
        }

        void Update()
        {
            var s = sim?.Invoke();
            float t = Time.time;
            if (magentaKey && s?.watcher != null)
            {
                // the Well: as it wakes, the arena's strips and lamps die and its magenta is the only key; when it's
                // destroyed the power comes back, stuttering on
                var ws = s.watcher.state;
                if (ws is RivetSim.WatcherState.Fight or RivetSim.WatcherState.Dying) arenaK = Mathf.MoveTowards(arenaK, 0, Time.deltaTime / 1.2f);
                else if (ws == RivetSim.WatcherState.Dead) arenaK = Mathf.MoveTowards(arenaK, 1, Time.deltaTime / 3f) * (Mathf.PerlinNoise(t * 14, 2) > 0.3f || arenaK > 0.95f ? 1 : 0.2f);
                else arenaK = 1;
                foreach (var (l, halo, x) in lamps)
                {
                    float k = x > s.watcher.def.x0 - 100 ? arenaK : 1;
                    if (l) l.intensity = (lightPlan ? 7f : 6f) * k;
                    halo.SetColor("_BaseColor", new Color(1f, 0.22f, 0.06f, (lightPlan ? 0.3f : 0.35f) * k));
                }
            }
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
                if (beacons) k *= StripUnderBeacons;
                if (hatchShaft) k *= StripInShaft;
                if (magentaKey && def.watcher != null && st.x > def.watcher.x0 - 100) k *= arenaK;
                st.light.intensity = (st.volume ? 32 : 14) * k;
                st.mat.SetColor("_EmissionColor", StripWhite * 2.2f * k);
                if (st.volume) { st.cone.SetFloat("_Intensity", ConeIntensity * k); if (st.pool) st.pool.SetColor("_BaseColor", new Color(StripWhite.r, StripWhite.g, StripWhite.b, 0.22f * k)); }
                else st.cone.SetColor("_BaseColor", new Color(StripWhite.r, StripWhite.g, StripWhite.b, 0.07f * k));
            }
            if (shaftSpot)
            {
                // leaking round the sealed hatch, flooding through once it's broken; a slow shimmer of dust in it
                float open = shaftHatch != null && shaftHatch.broken ? 1 : 0.45f;
                float shimmer = 0.92f + 0.08f * Mathf.PerlinNoise(t * 0.7f, 5);
                shaftSpot.intensity = Mathf.MoveTowards(shaftSpot.intensity, 120 * open * shimmer, Time.deltaTime * 200);
                shaftCone.SetFloat("_Intensity", 0.22f * open * shimmer);
            }
            foreach (var b in beaconViews)
            {
                // round about the vertical: across the wall and the floor, then away toward the camera (where it hits nothing)
                float a = (t * BeaconRevPerSec + b.phase) * Mathf.PI * 2;
                b.spot.transform.localRotation = Quaternion.LookRotation(new Vector3(Mathf.Sin(a) * 1.6f, -0.3f, 0.6f + 0.4f * Mathf.Cos(a)));   // always leaning into the wall, so the beam sweeps across it
                float facing = Mathf.Clamp01(Mathf.Cos(a));
                b.halo.SetColor("_BaseColor", new Color(1f, 0.22f, 0.06f, 0.18f + 0.4f * facing * facing));
            }
            if (s == null) return;
            UpdateMonitors(s, t);
            UpdateGlimpses(s, Time.deltaTime);
            UpdateVeins(t);
            UpdateLampColours(t);
            UpdateWellStaging(s, t);
            UpdateDoors(s);
            UpdateCable(t);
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

        // ---------------- the ceiling band, hazard edges, light cones and halos ----------------
        // a graphite band along the top of horizontal levels for the strip lights to hang from
        void CeilingBand(LevelDef def)
        {
            var band = new Boxes(); var lip = new Boxes();
            band.Box(RivetSpace.ToWorld(def.xMax / 2, -150, 0.5f), new Vector3(def.xMax / 100f + 8, 3.7f, 1.8f));
            lip.Box(RivetSpace.ToWorld(def.xMax / 2, 36, -0.35f), new Vector3(def.xMax / 100f + 8, 0.08f, 0.1f));
            band.Build("Ceiling Band", transform, graphite);
            lip.Build("Ceiling Lip", transform, rib);
        }

        // black-and-yellow hazard stripes along the front of every walkable top (the concept's floor edge)
        void HazardEdges(LevelDef def)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            float zf = -LevelBuilder.Depth / 2 - 0.004f;
            foreach (var poly in def.polys)
            {
                var pts = new List<Vector2>();
                foreach (var p in poly) pts.Add(new Vector2(p.x / 100f, -p.y / 100f));
                float area = 0; for (int i = 0; i < pts.Count; i++) { var a0 = pts[i]; var b0 = pts[(i + 1) % pts.Count]; area += a0.x * b0.y - b0.x * a0.y; }
                if (area < 0) pts.Reverse();
                for (int i = 0; i < pts.Count; i++)
                {
                    var a = pts[i]; var b = pts[(i + 1) % pts.Count]; var d = b - a; float len = d.magnitude;
                    if (len < 0.1f || a.y < -Levels.FB / 100f + 0.05f) continue;
                    var n = new Vector2(d.y, -d.x) / len;
                    if (n.y < 0.9f) continue;   // flat tops only
                    int k = v.Count;
                    v.Add(new Vector3(a.x, a.y, zf)); v.Add(new Vector3(b.x, b.y, zf)); v.Add(new Vector3(b.x, b.y - 0.07f, zf)); v.Add(new Vector3(a.x, a.y - 0.07f, zf));
                    uv.Add(new Vector2(a.x * 2.2f, 1)); uv.Add(new Vector2(b.x * 2.2f, 1)); uv.Add(new Vector2(b.x * 2.2f, 0)); uv.Add(new Vector2(a.x * 2.2f, 0));
                    t.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 });
                }
            }
            if (v.Count == 0) return;
            var mesh = new UnityEngine.Mesh { name = "Hazard Edges", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Hazard Edges"); go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var m = Lit("Hazard Edge", Color.white, 0, 0.1f, new Color(0.25f, 0.2f, 0.05f)); m.SetTexture("_BaseMap", SignPlates.HazardTexture()); m.SetFloat("_Cull", 0);
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
        }

        // an additive trapezoid of light falling from a fixture (top width w0, bottom width w1, height h, world units)
        Material Cone(Vector3 top, float w0, float w1, float h)
        {
            var go = new GameObject("Light Cone"); go.transform.SetParent(transform, false); go.transform.localPosition = top;
            var mesh = new UnityEngine.Mesh();
            mesh.vertices = new[] { new Vector3(-w0 / 2, 0, 0), new Vector3(w0 / 2, 0, 0), new Vector3(w1 / 2, -h, 0), new Vector3(-w1 / 2, -h, 0) };
            mesh.uv = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var m = LevelEffects.Additive(); m.SetTexture("_BaseMap", LevelLighting.BeamTexture());
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return m;
        }

        const float MaxConeDrop = 4.5f;
        const float ConeIntensity = 0.2f, HaloPlan = 3.4f;   // the plan's cone brightness; emergency halos 3-4x the old 0.9

        // the plan's light volume: the same trapezoid as Cone, drawn by Rivet/Light Cone (soft sides, dust noise)
        Material VolumeCone(Vector3 top, float w0, float w1, float h)
        {
            var go = new GameObject("Light Volume"); go.transform.SetParent(transform, false); go.transform.localPosition = top;
            var mesh = new UnityEngine.Mesh();
            mesh.vertices = new[] { new Vector3(-w0 / 2, 0, 0), new Vector3(w0 / 2, 0, 0), new Vector3(w1 / 2, -h, 0), new Vector3(-w1 / 2, -h, 0) };
            mesh.uv = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var m = new Material(Resources.Load<Shader>("RivetShaders/RivetLightCone")) { name = "Light Volume" };
            m.SetColor("_Color", StripWhite); m.SetTexture("_NoiseTex", DustNoise()); m.SetTextureScale("_NoiseTex", new Vector2(0.45f, 0.3f)); m.SetFloat("_NoiseAmount", 0.35f); m.SetFloat("_Intensity", ConeIntensity);
            m.SetFloat("_W0", w0); m.SetFloat("_W1", w1); m.SetFloat("_H", h);
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return m;
        }

        // how far (world units) from a strip down to the first walkable top under it, else to Level 1's floor height
        static float FloorBelow(LevelDef def, Vector3 strip) => (TopBelow(def, strip.x, strip.y + 20) ?? strip.y + 1000) / 100f;   // none (the shaft): far below

        // tileable value noise (alpha) for the light volumes' drifting dust
        static Texture2D dustNoise;
        static Texture2D DustNoise()
        {
            if (dustNoise) return dustNoise;
            const int n = 128, g = 8;
            var rng = new System.Random(7);
            var lattice = new float[g, g];
            for (int y = 0; y < g; y++) for (int x = 0; x < g; x++) lattice[x, y] = (float)rng.NextDouble();
            dustNoise = new Texture2D(n, n, TextureFormat.Alpha8, false) { wrapMode = TextureWrapMode.Repeat, name = "Dust Noise" };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float fx = x * g / (float)n, fy = y * g / (float)n;
                    int x0 = (int)fx, y0 = (int)fy; float tx = Mathf.SmoothStep(0, 1, fx - x0), ty = Mathf.SmoothStep(0, 1, fy - y0);
                    float v = Mathf.Lerp(Mathf.Lerp(lattice[x0, y0], lattice[(x0 + 1) % g, y0], tx), Mathf.Lerp(lattice[x0, (y0 + 1) % g], lattice[(x0 + 1) % g, (y0 + 1) % g], tx), ty);
                    dustNoise.SetPixel(x, y, new Color(1, 1, 1, 0.35f + 0.65f * v));
                }
            dustNoise.Apply();
            return dustNoise;
        }

        Material Halo(Vector3 at, float size, Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(go.GetComponent<Collider>());
            go.name = "Halo"; go.transform.SetParent(transform, false); go.transform.localPosition = at; go.transform.localScale = Vector3.one * size;
            var m = LevelEffects.Additive(); m.SetTexture("_BaseMap", SoftDot()); m.SetColor("_BaseColor", c);
            go.GetComponent<Renderer>().sharedMaterial = m;
            return m;
        }

        // Level 4: the climb reads toward the light. A tall shaft from the exit room above, through the
        // hatch only a Slam breaks, down the whole shaft: a lit-air volume and a hard spot from above the hatch.
        void HatchShaft(LevelDef def)
        {
            var s = sim();
            if (s.hatches.Count == 0) return;
            shaftHatch = s.hatches[0];
            float x = shaftHatch.r.center.x, top = shaftHatch.r.y;
            float drop = (460 - top) / 100f;
            shaftCone = VolumeCone(RivetSpace.ToWorld(x, top, 0.5f), 1.4f, 6.5f, drop);
            shaftCone.SetColor("_Color", new Color(0.82f, 0.9f, 1f));
            shaftCone.SetFloat("_Falloff", 0.7f);
            shaftSpot = new GameObject("Hatch Shaft").AddComponent<Light>();
            shaftSpot.transform.SetParent(transform, false); shaftSpot.transform.localPosition = RivetSpace.ToWorld(x, top - 120, -1.2f);
            shaftSpot.transform.localRotation = Quaternion.LookRotation(new Vector3(0, -1, 0.12f));
            shaftSpot.type = LightType.Spot; shaftSpot.color = new Color(0.82f, 0.9f, 1f); shaftSpot.range = drop + 4; shaftSpot.intensity = 0;
            shaftSpot.spotAngle = 32; shaftSpot.innerSpotAngle = 10;
            shaftSpot.shadows = LightShadows.Soft; shaftSpot.shadowStrength = 0.8f;   // the gantries' shadows down the shaft (one of the level's shadow lights)
        }

        // Level 3: a rotating red beacon at each emergency lamp, its spot sweeping the wall and the floor
        // and its halo flaring each time it faces the wall
        void AddBeacon(Vector2 p, Material halo, int k)
        {
            var l = new GameObject("Beacon").AddComponent<Light>();
            l.transform.SetParent(transform, false); l.transform.localPosition = RivetSpace.ToWorld(p.x, p.y + 10, -1.0f);
            l.type = LightType.Spot; l.color = Emergency; l.range = 10f; l.intensity = 70f; l.spotAngle = 46; l.innerSpotAngle = 16;
            beaconViews.Add(new Beacon { spot = l, halo = halo, phase = k * 1.7f });
        }

        static Texture2D softDot;
        static Texture2D SoftDot()
        {
            if (softDot) return softDot;
            const int n = 64;
            softDot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Halo" };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2 - 1, w = (y + 0.5f) / n * 2 - 1;
                    softDot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - Mathf.Sqrt(u * u + w * w)), 2)));
                }
            softDot.Apply();
            return softDot;
        }

        // ---------------- the Watcher's monitors (Levels 1-4) ----------------
        // One or two large screens per level, placed by hand (LevelDef.monitors) on open wall with a long view of Rivet.
        // Each shows the Watcher's great eye, which turns slowly to follow him, its pupil tightening as he comes closer,
        // with the odd blink and rolling interference (Matt: fewer, larger, more menacing).
        const float ScreenW = 2.3f, ScreenH = 1.5f, IrisR = 0.62f, PupilR = 0.2f, Gaze = 0.36f;

        // Level 1's first screen is on a swivel arm, out from the wall, and turns to follow him (intro review: the
        // first thing he rolls past after the intro is watched)
        void Monitors(LevelDef def, bool swivelFirst)
        {
            var frames = new Boxes();
            var screenTex = Scanlines();
            foreach (var p in def.monitors)
            {
                bool swivel = swivelFirst && monitors.Count == 0;
                var c = RivetSpace.ToWorld(p.x, p.y, WallZ - 0.14f - (swivel ? 0.3f : 0));
                var own = swivel ? new Boxes() : frames;
                own.Box(c, new Vector3(ScreenW + 0.16f, ScreenH + 0.16f, 0.16f));
                foreach (float sx in new[] { -0.7f, 0.7f }) own.Box(c + new Vector3(sx, ScreenH / 2 + 0.25f, 0.06f), new Vector3(0.08f, 0.5f, 0.08f));   // hangers
                if (swivel) { frames.Box(c + new Vector3(0, 0, 0.26f), new Vector3(0.16f, 0.16f, 0.36f)); frames.Box(c + new Vector3(0, 0, 0.42f), new Vector3(0.4f, 0.4f, 0.04f)); }   // the arm and its wall plate
                var screen = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(screen.GetComponent<Collider>());
                screen.name = "Watcher Monitor"; screen.transform.SetParent(transform, false);
                screen.transform.localPosition = c + new Vector3(0, 0, -0.085f); screen.transform.localScale = new Vector3(ScreenW, ScreenH, 1);
                var sm = Lit("Monitor Screen", Color.black, 0, 0.1f, new Color(0.18f, 0.02f, 0.1f)); sm.SetTexture("_EmissionMap", screenTex); sm.EnableKeyword("_EMISSION");
                screen.GetComponent<Renderer>().sharedMaterial = sm;
                var mon = new Monitor { screen = sm, centre = c + new Vector3(0, 0, -0.095f), seed = p.x * 0.013f, blink = 2.5f + (p.x % 7) * 0.3f };
                // the eye: a dark socket, the magenta iris, a hot pupil
                var socket = Part(PrimitiveType.Cylinder, "Eye Socket", mon.centre + new Vector3(0, 0, 0.004f), new Vector3(IrisR * 2.5f, 0.004f, IrisR * 2.5f), Lit("Monitor Socket", new Color(0.04f, 0.01f, 0.03f), 0, 0.1f, new Color(0.1f, 0.01f, 0.05f)), new Vector3(90, 0, 0));
                mon.iris = Part(PrimitiveType.Cylinder, "Iris", mon.centre, new Vector3(IrisR * 2, 0.004f, IrisR * 2), Lit("Monitor Iris", new Color(0.01f, 0.005f, 0.01f), 0, 0.6f, Color.black), new Vector3(90, 0, 0));
                mon.pupilMat = Lit("Monitor Pupil", Color.black, 0, 0.1f, Magenta * 2.5f);   // a black iris with a hot magenta pupil, like the Watcher's own eye (Matt)
                Part(PrimitiveType.Cylinder, "Iris Rim", mon.centre + new Vector3(0, 0, 0.002f), new Vector3(IrisR * 2.12f, 0.004f, IrisR * 2.12f), Lit("Monitor Iris Rim", Color.black, 0, 0.1f, Magenta * 1.6f), new Vector3(90, 0, 0)).SetParent(mon.iris, true);   // a hot rim that moves and blinks with the iris
                mon.pupil = Part(PrimitiveType.Cylinder, "Pupil", mon.centre + new Vector3(0, 0, -0.005f), new Vector3(PupilR * 2, 0.004f, PupilR * 2), mon.pupilMat, new Vector3(90, 0, 0));
                mon.glow = new GameObject("Monitor Glow").AddComponent<Light>();
                mon.glow.transform.SetParent(transform, false); mon.glow.transform.localPosition = c + new Vector3(0, -0.3f, -1.2f);
                mon.glow.type = LightType.Point; mon.glow.color = Magenta; mon.glow.range = 4f; mon.glow.intensity = 1.6f;
                mon.irisFlat = mon.centre;
                if (swivel)
                {
                    mon.pivot = new GameObject("Monitor Swivel").transform; mon.pivot.SetParent(transform, false); mon.pivot.localPosition = c;
                    own.Build("Monitor Frame", transform, graphite).transform.SetParent(mon.pivot, true);
                    screen.transform.SetParent(mon.pivot, true);
                    socket.SetParent(mon.pivot, true);
                }
                monitors.Add(mon);
            }
            frames.Build("Monitor Frames", transform, graphite);
        }

        Transform Part(PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material m, Vector3 euler)
        {
            var go = GameObject.CreatePrimitive(type); Destroy(go.GetComponent<Collider>());
            go.name = name; go.transform.SetParent(transform, false);
            go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localEulerAngles = euler;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go.transform;
        }

        void UpdateMonitors(RivetSim s, float t)
        {
            var me = RivetSpace.ToWorld(s.x, s.y, 0);
            foreach (var m in monitors)
            {
                var d = me - m.centre; d.z = 0;
                // the gaze: the iris turns slowly and deliberately toward Rivet, the pupil a little further
                var look = Vector3.ClampMagnitude(d * 0.06f, Gaze);
                m.irisFlat = Vector3.Lerp(m.irisFlat, m.centre + look, 1 - Mathf.Exp(-Time.deltaTime * 2.5f));
                var pupilFlat = m.irisFlat + (m.irisFlat - m.centre) * 0.9f + new Vector3(0, 0, -0.005f);
                if (m.pivot)
                {
                    // the swivel screen turns (up to 14 degrees) to face him, the eye on it with it
                    m.yaw = Mathf.Lerp(m.yaw, -Mathf.Clamp(d.x * 6, -14, 14), 1 - Mathf.Exp(-Time.deltaTime * 1.8f));
                    var r = Quaternion.Euler(0, m.yaw, 0); var c0 = m.pivot.localPosition;
                    m.pivot.localRotation = r;
                    m.iris.localPosition = c0 + r * (m.irisFlat - c0); m.iris.localRotation = r * Quaternion.Euler(90, 0, 0);
                    m.pupil.localPosition = c0 + r * (pupilFlat - c0); m.pupil.localRotation = r * Quaternion.Euler(90, 0, 0);
                }
                else { m.iris.localPosition = m.irisFlat; m.pupil.localPosition = pupilFlat; }
                // the pupil tightens and burns hotter as he comes close
                float near = Mathf.Clamp01(1 - d.magnitude / 8f);
                float pupil = PupilR * 2 * Mathf.Lerp(0.8f, 0.45f, near);
                // a slow blink every several seconds, and the odd rolling interference
                m.blink -= Time.deltaTime;
                if (m.blink < -0.15f) m.blink = 4 + Mathf.PerlinNoise(m.seed, t * 0.1f) * 5;
                float lid = m.blink < 0 ? 0.12f : 1;
                float wake = 1, screenK = 1;   // the power-on: the screen flickers up, then the eye opens
                if (m.asleep) { lid = 0.001f; wake = 0; screenK = 0; m.irisFlat = m.centre; }
                else if (m.wakeT >= 0)
                {
                    m.wakeT += Time.deltaTime;
                    float w = m.wakeT;
                    if (w < MonitorPowerOn)
                    {
                        float k = w / MonitorPowerOn;
                        screenK = k * (Mathf.PerlinNoise(t * 40, m.seed) > 0.35f ? 1.6f : 0.2f);   // static stuttering up
                        lid = 0.001f; wake = 0; m.irisFlat = m.centre;
                    }
                    else
                    {
                        float o = Mathf.Clamp01((w - MonitorPowerOn) / MonitorEyeOpen);
                        lid = Mathf.SmoothStep(0.001f, 1, o);
                        wake = o * (1 + 1.5f * Mathf.Exp(-(w - MonitorPowerOn) * 2.5f));
                        near = Mathf.Max(near, Mathf.Clamp01(1 - (w - MonitorPowerOn) / 1.2f));   // it finds him: the pupil pinches tight
                        pupil = PupilR * 2 * Mathf.Lerp(0.8f, 0.45f, near);
                    }
                    if (w > 4) m.wakeT = -1;
                }
                m.iris.localScale = new Vector3(IrisR * 2, 0.004f, IrisR * 2 * lid);
                m.pupil.localScale = new Vector3(pupil, 0.004f, pupil * lid);
                m.pupilMat.SetColor("_EmissionColor", Color.Lerp(Magenta, Color.white, 0.3f * near) * (2.5f + 2.5f * near) * wake);
                bool fuzz = Mathf.PerlinNoise(t * 0.5f, m.seed) > 0.85f;
                m.screen.SetColor("_EmissionColor", new Color(0.1f, 0.012f, 0.06f) * (fuzz ? 1.8f + Mathf.Sin(t * 60) : 1) * screenK * Mathf.Max(1, Mathf.Min(wake, 2)));
                m.screen.SetTextureOffset("_EmissionMap", new Vector2(0, t * (fuzz || screenK != 1 ? 2.5f : 0.1f)));
                m.glow.intensity = (1.6f + 1.2f * near) * (fuzz ? 0.5f : 1) * Mathf.Max(wake, screenK * 0.4f);
            }
        }

        // faint horizontal scanlines for the monitor screens
        static Texture2D scan;
        static Texture2D Scanlines()
        {
            if (scan) return scan;
            scan = new Texture2D(4, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, name = "Scanlines" };
            for (int y = 0; y < 64; y++) for (int x = 0; x < 4; x++) { float v = y % 4 < 2 ? 1 : 0.55f; scan.SetPixel(x, y, new Color(v, v, v, 1)); }
            scan.Apply();
            return scan;
        }

        // the dark backing behind the panels, with the observation slot (if any) cut out of it
        void BackingWall(Boxes baseWall, float x0, float x1, float top, float bottom)
        {
            // the wall as rectangles (world units), each slot cut out of whichever it overlaps
            var pieces = new List<Rect> { Rect.MinMaxRect(x0 / 100f, -bottom / 100f, x1 / 100f, -top / 100f) };
            foreach (var r in slots)
            {
                var next = new List<Rect>();
                foreach (var q in pieces)
                {
                    if (!q.Overlaps(r)) { next.Add(q); continue; }
                    void Add(float ax, float ay, float bx, float by) { if (bx - ax > 1e-3f && by - ay > 1e-3f) next.Add(Rect.MinMaxRect(ax, ay, bx, by)); }
                    Add(q.xMin, q.yMin, r.xMin, q.yMax); Add(r.xMax, q.yMin, q.xMax, q.yMax);   // left and right of it
                    float lx = Mathf.Max(q.xMin, r.xMin), hx = Mathf.Min(q.xMax, r.xMax);
                    Add(lx, q.yMin, hx, r.yMin); Add(lx, r.yMax, hx, q.yMax);                     // below and above it
                }
                pieces = next;
            }
            foreach (var q in pieces) baseWall.Box(new Vector3(q.center.x, q.center.y, WallZ + 0.05f), new Vector3(q.width, q.height, 0.1f));
        }

        // ---------------- the Well, staged as the climax (Matt approved 2026-11-04) ----------------
        // The Well is the top of the facility, just under the warehouse floor: a grate high over the teleporter lets the
        // act's only daylight fall through dust onto the way out, and the arena's back wall holds a bank of dead
        // monitors, their screens cracked and dark, the odd one stuttering magenta. Neither changes the fight.
        public static bool WellStagingOn = true;   // Matt approved 2026-11-04
        static readonly Color Daylight = new(1f, 0.93f, 0.8f);
        Light daySpot; Material dayCone; readonly List<Material> bankScreens = new();

        void WellStaging(LevelDef def)
        {
            var w = def.watcher;
            // the daylight: a grate at the top of the view over the pad, a warm dusty shaft down onto it
            float gx = def.exit.x - 40, gy = -30;
            var grate = new Boxes();
            for (int k = -3; k <= 3; k++) grate.Box(RivetSpace.ToWorld(gx + k * 34, gy, 0.3f), new Vector3(0.06f, 0.12f, 1.4f));
            grate.Box(RivetSpace.ToWorld(gx, gy - 10, 0.3f), new Vector3(2.6f, 0.08f, 1.6f));
            grate.Build("Daylight Grate", transform, graphite);
            float drop = (460 - gy) / 100f;
            dayCone = VolumeCone(RivetSpace.ToWorld(gx, gy, 0.4f), 1.6f, 4.2f, drop);
            dayCone.SetColor("_Color", Daylight); dayCone.SetFloat("_Falloff", 0.55f); dayCone.SetFloat("_Intensity", 0.28f);
            daySpot = new GameObject("Daylight").AddComponent<Light>();
            daySpot.transform.SetParent(transform, false); daySpot.transform.localPosition = RivetSpace.ToWorld(gx, gy - 150, -0.8f);
            daySpot.transform.localRotation = Quaternion.LookRotation(new Vector3(-0.05f, -1, 0.15f));
            daySpot.type = LightType.Spot; daySpot.color = Daylight; daySpot.range = drop + 5; daySpot.intensity = 90; daySpot.spotAngle = 38; daySpot.innerSpotAngle = 14;
            // the bank of dead monitors: two rows of four on the arena's back wall, left of the Watcher
            var frames = new Boxes(); var tex = Scanlines();
            for (int row = 0; row < 2; row++)
                for (int col = 0; col < 4; col++)
                {
                    var c = new Vector3((w.x0 + 120) / 100f + col * (ScreenW * 0.62f + 0.12f), -(90 + row * 115) / 100f, WallZ - 0.12f);
                    frames.Box(c, new Vector3(ScreenW * 0.62f + 0.1f, ScreenH * 0.62f + 0.1f, 0.14f));
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
                    q.name = "Dead Monitor"; q.transform.SetParent(transform, false);
                    q.transform.localPosition = c + new Vector3(0, 0, -0.075f); q.transform.localScale = new Vector3(ScreenW * 0.62f, ScreenH * 0.62f, 1);
                    q.transform.localRotation = Quaternion.Euler(0, 0, (row * 4 + col) % 3 == 1 ? 3 : (row * 4 + col) % 3 == 2 ? -2 : 0);   // hung crooked by the tremors
                    var m = Lit("Dead Screen", Color.black, 0, 0.6f, Color.black); m.SetTexture("_EmissionMap", tex); m.EnableKeyword("_EMISSION");
                    q.GetComponent<Renderer>().sharedMaterial = m; bankScreens.Add(m);
                }
            frames.Build("Monitor Bank", transform, graphite);
        }

        void UpdateWellStaging(RivetSim s, float t)
        {
            if (!daySpot) return;
            float dust = 0.9f + 0.1f * Mathf.PerlinNoise(t * 0.5f, 3);
            daySpot.intensity = 90 * dust;   // the daylight never dies: the Watcher's power isn't in it
            dayCone.SetFloat("_Intensity", 0.28f * dust);
            for (int i = 0; i < bankScreens.Count; i++)
            {
                bool stutter = Mathf.PerlinNoise(t * 2.2f, i * 3.3f) > 0.82f;
                bankScreens[i].SetColor("_EmissionColor", stutter ? Magenta * 0.35f : Color.black);
                bankScreens[i].SetTextureOffset("_EmissionMap", new Vector2(0, t * 3f));
            }
        }

        // ---------------- the Watcher's veins (Matt approved 2026-11-04) ----------------
        // Magenta veins of the Watcher's power run through the seams between the wall panels, behind them, so they glow
        // out of the gaps. None in the Cradle Deck; faint and few in the Sentry Galleries, pulsing in the Drone Works,
        // thick in the Threshold. A slow pulse travels along them toward the way out (and the Watcher).
        // Matt approved 2026-11-04: every vault level by its stratum (the Well, at the top, as thick as the Threshold)
        public static int VeinLevel(int levelIndex) =>
            levelIndex < 0 || levelIndex >= Levels.WarehouseStart ? 0 : levelIndex < 3 ? 0 : levelIndex < 7 ? 1 : levelIndex < 11 ? 2 : 3;
        readonly List<Material> veinMats = new(); int veinLevel;

        // v0.13.5 (Matt): no vein runs behind the end-of-level teleporter. The exit's pylons, pad and light, plus VeinKeepOut game px on every side (in front of
        // it, behind it, above and below), are kept clear: a vein piece that would touch the zone is left out (the walk itself is unchanged, so every other vein
        // is where it was). The zone in world units; also read by the test that fails on any overlap.
        public const float VeinKeepOut = 110;
        public static bool VeinKeepOutOn = true;   // captures switch it off to show the before
        public static Rect VeinKeepOutRect(LevelDef def) => Rect.MinMaxRect(
            (def.exit.x - VeinKeepOut) / 100f, -(def.exit.y + VeinKeepOut) / 100f,
            (def.exit.x + RivetSim.EXIT_W + VeinKeepOut) / 100f, -(def.exit.y - RivetSim.EXIT_H - VeinKeepOut) / 100f);

        // The vein pieces of a level: centre (world x, y), the beam's rotation about z, its length and thickness. keepOut false gives the untrimmed walk.
        public static List<(Vector2 mid, float rot, float length, float thick)> VeinPlan(LevelDef def, int level, int seed, bool keepOut = true)
        {
            var plan = new List<(Vector2, float, float, float)>();
            if (level <= 0) return plan;
            var rng = new System.Random(500 + seed);
            float x0 = -400, x1 = def.xMax + 400, top = WallTop(def), bottom = 1000;
            int cols = Mathf.CeilToInt((x1 - x0) / 100f / HexW), rows = Mathf.CeilToInt((bottom - top) / 100f / (HexR * 1.5f));
            int runs = Mathf.RoundToInt((x1 - x0) / 100f / 12f * (level == 1 ? 2f : level == 2 ? 2.6f : 4f) * (def.vertical ? 3f : 1f));
            float thick = level == 1 ? 0.04f : level == 2 ? 0.065f : 0.1f;
            int steps = level == 1 ? 6 : level == 2 ? 9 : 14;
            var zone = VeinKeepOutRect(def);
            for (int k = 0; k < runs; k++)
            {
                int row = rng.Next(1, Mathf.Max(2, rows - 1)), col = rng.Next(0, cols);
                var c = CellCentre(def, row, col);
                var at = new Vector2(c.x, c.y + HexR); bool typeA = true; int lastDir = -1;
                for (int st = 0; st < steps; st++)
                {
                    // the three edges from a vertex: up, down-right, down-left (type A) or down, up-right, up-left (B)
                    float[] angs = typeA ? new[] { 90f, -30f, 210f } : new[] { -90f, 30f, 150f };
                    int pick; do pick = rng.Next(0, 3); while (pick == lastDir && rng.NextDouble() < 0.8);
                    if (rng.NextDouble() < 0.55) pick = rng.NextDouble() < 0.5 ? 1 : 2;   // mostly sideways: veins creep along the wall
                    float a = angs[pick] * Mathf.Deg2Rad;
                    var next = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * HexR;
                    var mid = (at + next) / 2;
                    if (-mid.y * 100 > top + 150 && -mid.y * 100 < 1000)
                    {
                        var box = Rect.MinMaxRect(Mathf.Min(at.x, next.x) - thick, Mathf.Min(at.y, next.y) - thick, Mathf.Max(at.x, next.x) + thick, Mathf.Max(at.y, next.y) + thick);
                        if (!(keepOut && box.Overlaps(zone))) plan.Add((mid, angs[pick] - 90, HexR + thick, thick));
                    }
                    at = next; typeA = !typeA; lastDir = pick == 0 ? 0 : 3 - pick;
                }
            }
            return plan;
        }

        void Veins(LevelDef def, int level, int seed)
        {
            veinLevel = level;
            if (level <= 0) return;
            const int Bands = 6;   // the pulse travels along x through six materials a step apart
            var batches = new Boxes[Bands];
            for (int i = 0; i < Bands; i++) { batches[i] = new Boxes(); var m = Lit("Watcher Vein", Color.black, 0, 0.1f, Magenta); veinMats.Add(m); }
            float z = WallZ + 0.0f;
            foreach (var (mid, rot, length, thick) in VeinPlan(def, level, seed, VeinKeepOutOn))
            {
                int band = Mathf.Abs(Mathf.FloorToInt(mid.x / 1.6f)) % Bands;
                batches[band].Box(new Vector3(mid.x, mid.y, z), new Vector3(thick, length, thick), Quaternion.Euler(0, 0, rot));
            }
            for (int i = 0; i < Bands; i++) batches[i].Build("Watcher Veins", transform, veinMats[i]);
        }

        void UpdateVeins(float t)
        {
            if (veinMats.Count == 0) return;
            float baseK = veinLevel == 1 ? 0.45f : veinLevel == 2 ? 1f : 2f, amp = veinLevel == 1 ? 0.35f : veinLevel == 2 ? 1.1f : 2.2f;
            for (int i = 0; i < veinMats.Count; i++)
            {
                float pulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 2.2f - i * 1.05f), 3);   // a beat that travels band to band
                veinMats[i].SetColor("_EmissionColor", Magenta * (baseK + amp * pulse));
            }
        }

        // ---------------- the Watcher, glimpsed (Matt, 2026-11-04: a presence through the act) ----------------
        // An observation slot cut through the back wall, barred, with a dark hall behind it. When Rivet reaches the
        // trigger, the Watcher itself (the real rig, scaled down, far back, lit only by its own magenta) glides in behind
        // the slot, stops, opens its eye on him, then closes it and glides off. Never close, never interactive.
        public const float SlotW = 7.2f, SlotH = 1.3f, GlimpseLength = 4.2f, GlimpseZ = WallZ + 4.2f;
        readonly List<Rect> slots = new();   // world units
        readonly HashSet<(int, int)> slotCells = new();   // the wall panels taken out for a slot: three in one row
        class GlimpseView
        {
            public WatcherRail.Rig rail; public WatcherRail.Pendulum pend; public Vector3 prevPos; public Vector4 def; public WatcherVisuals.WatcherRig rig; public float t = -1, p, side = -1; public bool held, fast, voiced; public Light light; public Rect slot;
            public WatchEye eye;
        }

        // The Watcher's eye as seen through a slot or an opening (Matt, 2026-11-04: it should look like an eye, blink and
        // move in its socket, its gaze following RIVET through the area): the monitor eye's design on the real Watcher, a
        // dark socket, a black iris ringed in magenta that turns in the socket toward him, a hot pupil that leads it and
        // tightens as he comes near, and a blink every few seconds (the lids squeeze it shut, the iris blades with it).
        public class WatchEye
        {
            public Transform iris, pupil; public Material pupilMat; public Vector3 look; public float blink = 2.5f, near;
            public const float SocketR = 0.6f, IrisR = 0.4f, PupilR = 0.13f, Reach = 0.2f, Z = -0.42f;
        }

        WatchEye AddEye(WatcherVisuals.WatcherRig rig)
        {
            var e = new WatchEye();
            // the rig's own glowing disc and core would show through: they go dark, the new eye sits in front of them
            rig.irisMat?.SetColor("_EmissionColor", Color.black); rig.pupilMat?.SetColor("_EmissionColor", Color.black);
            Transform Disc(string n, Transform parent, float r, float z, Material m)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(go.GetComponent<Collider>());
                go.name = n; go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(0, 0, z); go.transform.localRotation = Quaternion.Euler(90, 0, 0);
                go.transform.localScale = new Vector3(r * 2, 0.004f, r * 2);
                go.GetComponent<Renderer>().sharedMaterial = m;
                return go.transform;
            }
            Disc("Eye Socket", rig.root, WatchEye.SocketR, WatchEye.Z + 0.006f, Lit("Watch Eye Socket", new Color(0.03f, 0.01f, 0.025f), 0, 0.2f, new Color(0.08f, 0.01f, 0.05f)));
            e.iris = new GameObject("Watch Eye Iris").transform; e.iris.SetParent(rig.root, false);
            Disc("Iris Rim", e.iris, WatchEye.IrisR * 1.07f, WatchEye.Z + 0.002f, Lit("Watch Eye Rim", Color.black, 0, 0.1f, Magenta * 3.2f));
            Disc("Iris", e.iris, WatchEye.IrisR, WatchEye.Z, Lit("Watch Eye Iris", new Color(0.05f, 0.01f, 0.035f), 0, 0.7f, new Color(0.12f, 0.01f, 0.07f)));
            e.pupilMat = Lit("Watch Eye Pupil", Color.black, 0, 0.1f, Magenta * 3f);
            e.pupil = new GameObject("Watch Eye Pupil").transform; e.pupil.SetParent(rig.root, false);
            Disc("Pupil", e.pupil, WatchEye.PupilR, WatchEye.Z - 0.004f, e.pupilMat);
            return e;
        }

        // open 0..1 (0 = shut); toward: Rivet in the rig's parent space
        void DriveEye(GlimpseView v, Vector3 me, float open, float dt)
        {
            var e = v.eye; if (e == null) return;
            var d = me - v.rig.root.position; d.z = 0;
            // the gaze turns in its socket toward him, the pupil a little further, deliberate rather than snapping
            var want = d.sqrMagnitude > 1e-6f ? d.normalized * Mathf.Min(WatchEye.Reach, d.magnitude * 0.05f) : Vector3.zero;
            e.look = Vector3.Lerp(e.look, want * open, 1 - Mathf.Exp(-dt * 3f));
            e.near = Mathf.Clamp01(1 - d.magnitude / 7f);
            e.blink -= dt;
            if (e.blink < -0.16f) e.blink = 2.5f + UnityEngine.Random.value * 3.5f;
            float lid = (e.blink < 0 ? 0.1f : 1) * Mathf.Max(open, 0.02f);
            e.iris.localPosition = e.look;
            e.pupil.localPosition = e.look * 1.9f;
            e.iris.localScale = new Vector3(1, lid, 1);
            float pr = Mathf.Lerp(1f, 0.6f, e.near);
            e.pupil.localScale = new Vector3(pr, pr * lid, 1);
            e.pupilMat.SetColor("_EmissionColor", Color.Lerp(Magenta, Color.white, 0.3f * e.near) * (4f + 3f * e.near) * Mathf.Max(open, 0.05f));
            v.rig.SetIris(e.blink < 0 ? 0.15f : 0.2f + 0.75f * open);   // the blades close with the lids
        }
        readonly List<GlimpseView> watchViews = new();   // kind 3: an opening where a monitor used to be (in monitor order)
        readonly List<Vector4> spots = new();            // every slot's glimpse: the level's glimpses, then its openings
        readonly List<GlimpseView> glimpseViews = new();

        void PlanSlots(LevelDef def, bool well)
        {
            spots.AddRange(def.glimpses);
            // the old monitor spots: openings where the Watcher comes to watch him (kind 3), skipped if a glimpse's slot is there
            if (!well) foreach (var m in def.monitors) spots.Add(new Vector4(0, m.x, m.y, 3));
            // snapped to the panel grid: the three panels of one row around the spot come out, and the slot is the band
            // through their middles (in a pointy-top row nothing else overlaps it)
            for (int i = 0; i < spots.Count; i++)
            {
                var g = spots[i];
                var (row, col) = CellAt(def, new Vector2(g.y, g.z));
                for (int c = col - 1; c <= col + 1; c++) slotCells.Add((row, c));
                var a = CellCentre(def, row, col - 1); var b = CellCentre(def, row, col + 1);
                slots.Add(Rect.MinMaxRect(a.x - HexW / 2, a.y - HexR * 0.5f, b.x + HexW / 2, a.y + HexR * 0.5f));
            }
        }

        bool InSlot(int row, int col) => slotCells.Contains((row, col));

        void Glimpses(LevelDef def)
        {
            for (int i = 0; i < spots.Count; i++)
            {
                var g = spots[i]; var r = slots[i];
                var frame = new Boxes();
                float z = WallZ - 0.06f, rimH = 0.14f;   // thin steel rims along the band; the panels' empty points above and below show the dark backing
                frame.Box(new Vector3(r.center.x, r.yMax + rimH / 2, z), new Vector3(r.width + 0.3f, rimH, 0.3f));   // lintel
                frame.Box(new Vector3(r.center.x, r.yMin - rimH / 2, z), new Vector3(r.width + 0.3f, rimH, 0.3f));   // sill
                foreach (float sx in new[] { -1f, 1f }) frame.Box(new Vector3(r.center.x + sx * (r.width / 2 + 0.06f), r.center.y, z), new Vector3(0.16f, r.height + 2 * rimH, 0.3f));
                for (float bx = r.xMin + 0.65f; bx < r.xMax - 0.3f; bx += 0.65f) frame.Box(new Vector3(bx, r.center.y, z + 0.08f), new Vector3(0.045f, r.height, 0.045f));   // the bars
                frame.Build("Observation Slot", transform, graphite);
                // the hall behind: dark walls and floor so the slot never shows the void
                var hall = new Boxes();
                hall.Box(new Vector3(r.center.x, r.center.y, WallZ + 8f), new Vector3(SlotW + 14, 10, 0.2f));
                hall.Box(new Vector3(r.center.x, r.yMin - 1.8f, WallZ + 4f), new Vector3(SlotW + 14, 0.2f, 8f));
                hall.Build("Observation Hall", transform, Lit("Hall Dark", new Color(0.008f, 0.008f, 0.012f), 0f, 0.05f));
                var v = new GlimpseView { def = g, slot = r, rig = WatcherVisuals.BuildRig(transform) };
                v.rig.root.localScale = Vector3.one * 0.7f;
                v.eye = AddEye(v.rig);
                v.rig.root.gameObject.SetActive(false);
                // v0.13.5 (v0.13.7: BEHIND it, so nothing crosses its face): it rides a rail low across the slot (a vertical one beside it for the rising and descending kinds), on a trolley with cables to its body
                bool vert = (int)g.w is 1 or 2;
                var railPos = vert ? new Vector3(r.center.x - 2.6f, r.center.y, GlimpseZ + 1.2f) : new Vector3(r.center.x, r.yMin + 0.17f, GlimpseZ + 1.2f);
                var railSteel = Lit("Watcher Rail", new Color(0.3f, 0.32f, 0.36f), 0.7f, 0.5f, new Color(0.03f, 0.035f, 0.05f));
                v.rail = WatcherRail.Create(transform, railPos, vert ? 18f : SlotW + 16f, vert, 2, railSteel, Lit("Watcher Rail Stripe", WatcherRail.Stripe, 0.2f, 0.3f, Magenta * 1.4f),
                    Lit("Watcher Cable", new Color(0.16f, 0.16f, 0.18f), 0.7f, 0.5f), invert: !vert);
                v.rail.SetActive(false);
                v.light = new GameObject("Glimpse Light").AddComponent<Light>();
                v.light.transform.SetParent(transform, false); v.light.transform.localPosition = new Vector3(r.center.x, r.center.y + 0.4f, WallZ + 2.6f);
                v.light.type = LightType.Point; v.light.color = Magenta; v.light.range = 9; v.light.intensity = 0;
                glimpseViews.Add(v);
                if ((int)g.w == 3) watchViews.Add(v);
            }
        }

        // An opening (kind 3): the Watcher glides in behind it while Rivet is near, its eye following him, and glides off
        // when he's gone. Its presence p eases 0..1; Level 1's first is held until RIVET reaches it, then comes in fast.
        public const float WatchNearX = 820, WatchNearY = 450;   // about the width of the screen: it watches until he's out of sight
        public System.Action WatcherAppeared;   // the game plays the Watcher's command (once per window)
        GlimpseView watching;   // the one opening the Watcher is at (there is one Watcher)
        // The rail, trolley and cables for a glimpse at (x, y): the trolley follows it along the rail, the cables run from the trolley to its flanks, and it swings
        // on them like a pendulum pushed by the trolley's acceleration (WatcherRail). Called every frame it is on screen.
        void RailTrack(GlimpseView v, float x, float y, float dt, float t, bool on)
        {
            v.rail.SetActive(on);
            if (!on) { v.prevPos = new Vector3(x, y, 0); v.pend = default; return; }
            bool vert = v.rail.vertical;
            var c = v.rail.root.localPosition;
            float vel = dt > 0 ? ((vert ? y - v.prevPos.y : x - v.prevPos.x) / dt) : 0;
            v.prevPos = new Vector3(x, y, 0);
            float ang = v.pend.Step(dt, vel);
            v.rig.root.localRotation = Quaternion.Euler(0, 0, ang);
            WatcherRail.Place(v.rail, vert ? y - c.y : x - c.x);
            var hook = v.rail.trolley;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                var from = transform.InverseTransformPoint(hook.TransformPoint(new Vector3(side * 0.2f, -0.36f, 0)));
                var meet = vert ? new Vector3(-0.95f, i == 0 ? 0.9f : -0.7f, 0) : new Vector3(side * 0.95f, -0.15f, 0);   // where each cable meets its body (rig space)
                var to = transform.InverseTransformPoint(v.rig.root.TransformPoint(meet));
                WatcherRail.Hang(v.rail, i, from, to, 0.35f, t, Mathf.Abs(ang) * 0.02f + 0.03f);
            }
        }

        void UpdateWatch(GlimpseView v, RivetSim s, float dt, float[] roots)
        {
            bool inRange = !v.held && Mathf.Abs(s.x - v.def.y) < WatchNearX && Mathf.Abs(s.y - v.def.z) < WatchNearY && s.watcher == null;
            // only one opening at a time: it stays where it is until he's out of its sight and it has gone
            if (inRange && (watching == null || watching == v || watching.p <= 0)) watching = v;
            bool near = inRange && watching == v;
            // one Watcher (Matt, 2026-11-04): it comes in from the side RIVET came from, and leaves toward the side he went
            float hisSide = s.x < v.def.y ? -1 : 1;
            if (near && v.p <= 0) v.side = hisSide;
            else if (!near && v.p >= 1) v.side = hisSide;
            v.p = Mathf.MoveTowards(v.p, near ? 1 : 0, dt / (v.fast ? MonitorPowerOn : 1.1f));
            if (v.p >= 1) v.fast = false;
            bool on = v.p > 0.001f;
            v.rig.root.gameObject.SetActive(on);
            if (!on) { v.light.intensity = 0; RailTrack(v, v.slot.center.x, v.slot.center.y, 0, 0, false); return; }
            if (!v.voiced) { v.voiced = true; WatcherAppeared?.Invoke(); }
            float cx = v.slot.center.x, cy = v.slot.center.y, t = Time.time;
            float e = Mathf.SmoothStep(0, 1, v.p);
            float x = cx + v.side * (1 - e) * 7.5f;
            v.rig.root.localPosition = new Vector3(x, cy + 0.05f, GlimpseZ);   // still once it's there: only its eye follows him
            RailTrack(v, x, cy + 0.05f, dt, t, true);
            float look = Mathf.Clamp01((v.p - 0.8f) / 0.2f);
            var me = RivetSpace.ToWorld(s.x, s.y, 0);
            DriveEye(v, me, look, dt);
            v.rig.SetVeins(0.35f + 0.9f * look + 0.15f * Mathf.Sin(t * 5));
            v.rig.SetLenses(Magenta * (0.4f + 2f * look));
            for (int i = 0; i < v.rig.tentacles.Count; i++)
            {
                var r0 = transform.InverseTransformPoint(v.rig.root.TransformPoint(WatcherVisuals.SocketLocal(roots[i], v.rig.ceramic)));
                float sway = 0.25f * Mathf.Sin(t * 1.7f + i * 1.1f), trail = (near ? 1 : -1) * v.side * (1 - e);
                var tip = r0 + new Vector3(trail * 1.1f + sway + (i - 2.5f) * 0.12f, -2.6f, 0.15f);
                WatcherVisuals.Lay(v.rig, i, WatcherVisuals.Curve(r0, r0 + new Vector3(0, -0.7f, 0), tip + new Vector3(-trail * 0.4f, 0.7f, 0), tip));
            }
            v.light.intensity = (1.2f + 2.5f * look) * e;
            v.light.transform.localPosition = new Vector3(x, cy + 0.6f, GlimpseZ - 1.6f);
        }

        void UpdateGlimpses(RivetSim s, float dt)
        {
            float[] roots = { -210, -130, -50, 50, 130, 210 };
            foreach (var v in glimpseViews)
            {
                int kind = (int)v.def.w;
                if (kind == 3) { UpdateWatch(v, s, dt, roots); continue; }
                if (v.t < 0)
                {
                    bool go = kind == 2 ? s.y < v.def.x && s.y > v.def.x - 900 : s.x > v.def.x && s.x < v.def.y + 300;
                    if (go && s.watcher == null) { v.t = 0; if (!v.voiced) { v.voiced = true; WatcherAppeared?.Invoke(); } } else continue;
                }
                v.t += dt;
                float t = v.t;
                bool on = t < GlimpseLength;
                v.rig.root.gameObject.SetActive(on);
                if (!on) { v.light.intensity = 0; RailTrack(v, v.slot.center.x, v.slot.center.y, 0, 0, false); continue; }
                float cx = v.slot.center.x, cy = v.slot.center.y;
                float x = cx, y = cy + 0.05f, look = 0;
                if (kind == 0)
                {
                    // glides in from behind him (the left, the way he came), stops dead behind the slot and looks at him, then
                    // glides on ahead of him to the right (Matt: one Watcher, so it always comes from where he came from)
                    x = t < 2.6f ? WatcherRail.Slide(t, 0, 1.4f, cx - 7, cx, 0.14f)   // an eased slide along its rail that overshoots a hair and settles
                      : WatcherRail.Slide(t, 2.6f, GlimpseLength, cx, cx + 8, 0);
                    look = Mathf.Clamp01((t - 1.5f) / 0.15f) * (1 - Mathf.Clamp01((t - 2.45f) / 0.15f));
                }
                else if (kind == 1)
                {
                    // rises past, backlit, its eye shut: going up ahead of him (slowest as the eye crosses the slot)
                    float k = t / GlimpseLength;
                    y = cy - 4.5f + 9f * (k + 0.12f * Mathf.Sin(k * Mathf.PI * 2));
                    x = cx + 0.4f;
                }
                else
                {
                    // comes down into the slot from above, its eye opening on him below, then withdraws upward
                    y = t < 2.8f ? WatcherRail.Slide(t, 0, 1.3f, cy + 4.5f, cy + 0.15f, 0.1f)
                      : WatcherRail.Slide(t, 2.8f, GlimpseLength, cy + 0.15f, cy + 5f, 0);
                    look = Mathf.Clamp01((t - 1.35f) / 0.15f) * (1 - Mathf.Clamp01((t - 2.65f) / 0.15f));
                }
                v.rig.root.localPosition = new Vector3(x, y, GlimpseZ);
                RailTrack(v, x, y, dt, t, true);
                var me = RivetSpace.ToWorld(s.x, s.y, 0);
                DriveEye(v, me, kind == 1 ? 0 : look, dt);   // the rising silhouette keeps its eye shut
                v.rig.SetVeins(0.35f + 0.9f * look + 0.15f * Mathf.Sin(t * 5));
                v.rig.SetLenses(Magenta * (0.4f + 2f * look));
                float vel = kind != 0 ? 0 : t < 1.4f ? -1 : t < 2.6f ? 0 : -1;   // its tentacles trail behind it
                for (int i = 0; i < v.rig.tentacles.Count; i++)
                {
                    var r0 = transform.InverseTransformPoint(v.rig.root.TransformPoint(WatcherVisuals.SocketLocal(roots[i], v.rig.ceramic)));
                    float sway = 0.25f * Mathf.Sin(t * 1.7f + i * 1.1f);
                    var tip = r0 + new Vector3(vel * 1.1f + sway + (i - 2.5f) * 0.12f, -2.6f, 0.15f);
                    WatcherVisuals.Lay(v.rig, i, WatcherVisuals.Curve(r0, r0 + new Vector3(0, -0.7f, 0), tip + new Vector3(-vel * 0.4f, 0.7f, 0), tip));
                }
                float presence = Mathf.Clamp01(t / 0.8f) * Mathf.Clamp01((GlimpseLength - t) / 0.8f);
                if (kind == 1)
                {
                    // backlight: a cold light far behind it, so it reads as a silhouette with magenta veins
                    v.light.color = new Color(0.55f, 0.7f, 1f);
                    v.light.intensity = 9f * presence;
                    v.light.transform.localPosition = new Vector3(cx, cy, GlimpseZ + 2.4f);
                }
                else
                {
                    v.light.intensity = (1.2f + 2.5f * look) * presence;
                    v.light.transform.localPosition = new Vector3(x, cy + 0.6f, GlimpseZ - 1.6f);
                }
            }
        }

        // ---------------- Level 1's broken cable ----------------
        // the same rope as the intro's cable (RopeCable: 24 points, a swept tube, peeled tip, copper strands), still
        // swinging from the intro's flailing; a slow draught keeps it swaying once that dies down
        void HangingCable()
        {
            cableTop = RivetSpace.ToWorld(CableX, 36, -0.1f);
            brokenCable ??= Lit("Broken Cable", new Color(0.2f, 0.2f, 0.22f), 0.6f, 0.45f);   // grey-sheathed, as in the intro
            brokenCable.SetFloat("_Cull", 0);
            var copper = Lit("Frayed Wire", new Color(0.8f, 0.42f, 0.18f), 0.9f, 0.4f, new Color(1f, 0.45f, 0.1f) * 0.9f);
            copper.SetFloat("_Cull", 0);
            rope = RopeCable.Create(transform, cableTop, (CableTipY - 36) / 100f, brokenCable, copper);
            rope.sim.collide = q => Cutscenes.CableCollideAt(q - CradleAt) + CradleAt;   // it never swings through the cradle
            rope.sim.force = i => new Vector3(0.9f * Mathf.Sin(Time.time * 1.3f) + 0.35f * Mathf.Sin(Time.time * 3.7f + i * 0.2f), 0, 0) * (i / (float)RopeSim.Count);
            // a big swing left over from the fall, more at the tip
            for (int i = 0; i < RopeSim.Count; i++) rope.sim.prev[i] = rope.sim.p[i] - new Vector3(2.2f * i / (RopeSim.Count - 1f), 0, 0) * RopeSim.Step;
            cableLight = new GameObject("Cable Spark Light").AddComponent<Light>();
            cableLight.transform.SetParent(transform, false);
            cableLight.type = LightType.Point; cableLight.color = new Color(1f, 0.7f, 0.4f); cableLight.range = 2.2f; cableLight.intensity = 0;
        }
        RopeCable rope;

        // the cable sways (it was flailing when it fell) and spits sparks down onto the floor every so often
        void UpdateCable(float t)
        {
            if (!rope) return;
            rope.sim.Advance(Time.deltaTime);
            var prev = rope.sim.Tip;
            cableSparkT -= Time.deltaTime;
            bool burst = cableSparkT <= 0;
            // Rivet rolling under it gets showered
            var s = sim?.Invoke();
            if (s != null && !showeredRivet && Mathf.Abs(s.x - CableX) < 40) { showeredRivet = true; burst = true; }
            if (s != null && Mathf.Abs(s.x - CableX) > 200) showeredRivet = false;
            if (burst) cableSparkT = 0.4f + Mathf.PerlinNoise(t * 0.7f, 3) * 1.4f;
            cableLight.transform.localPosition = prev + new Vector3(0, -0.05f, -0.6f);
            cableLight.intensity = burst ? 4 : Mathf.MoveTowards(cableLight.intensity, 0, Time.deltaTime * 20);
            if (burst && fx) { fx.Sparks(prev + new Vector3(0, -0.04f, -0.05f), 12, new Color(1f, 0.75f, 0.4f)); fx.Sparks(prev, 4, new Color(0.7f, 0.85f, 1f)); }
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
        // Level 1's dead cradle: the intro's own kit pieces (Matt, 2026-11-04: the same detail as the cutscene), dark
        public static readonly Vector3 CradleAt = RivetSpace.ToWorld(210, 460, 0.55f);
        void Cradle(LevelDef def)
        {
            var root = new GameObject("Stasis Cradle").transform;
            root.SetParent(transform, false);
            root.localPosition = CradleAt;
            var setModel = Resources.Load<GameObject>("RivetIntro/IntroSet");
            if (setModel)
            {
                var ik = new PropKit(setModel);
                GameObject Put(string n, float y)
                {
                    var go = ik.Spawn(n, root, new Vector3(0, y, 0));
                    if (!go) return null;
                    Cutscenes.Grime(go);
                    // dead and dusty under the strip light (the intro's cradle is lit by its own beam): the ceramic dulled
                    foreach (var r in go.GetComponentsInChildren<Renderer>())
                    {
                        var ms = r.materials;
                        foreach (var m in ms) if (m.name.Contains("Ceramic") || m.name.Contains("CERAMIC")) { m.color *= 0.42f; m.SetFloat("_Smoothness", 0.2f); }
                        r.materials = ms;
                    }
                    return go;
                }
                bool ok = Put("Dais", 0) && Put("EmitterRingLow", Cutscenes.BeamBottom) && Put("EmitterRingHigh", Cutscenes.BeamTop) && Put("Housing", 2.75f);
                if (ok)
                {
                    foreach (float y in new[] { Cutscenes.BeamBottom, Cutscenes.BeamTop })
                    {
                        var g = Put("EmitterGlow", y);
                        if (!g) continue;
                        var r = g.GetComponent<Renderer>(); var m = new Material(r.sharedMaterial);
                        m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.3f, 0.45f, 0.55f) * 0.08f);   // dead, as he left it
                        r.sharedMaterial = m;
                    }
                    var hang = new Boxes();
                    foreach (float sx in new[] { -0.55f, 0.55f }) hang.Box(new Vector3(sx, 3.85f, 0), new Vector3(0.12f, 1.1f, 0.12f));   // hangers to the roof
                    hang.Build("Cradle Hangers", root, graphite);
                    return;
                }
            }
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
