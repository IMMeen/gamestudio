using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Rivet.Game
{
    // Act Two, The Devastation: how the ruined city streets look. Wrecked vehicles and skeletal ruins from the city prop
    // kit (Resources/RivetCity/CityProps.fbx, Tools/Blender/build_city_props.py; extruded stand-ins if it's missing),
    // long-burning fires with smoke columns and embers, dusk firelight, and the tremor debris: each chunk hangs and
    // trickles grit over a shadow on the street where it will land, then falls and smashes. Reads the sim; never changes it.
    public class CityVisuals : MonoBehaviour
    {
        public const string KitPath = "RivetCity/CityProps";
        public const string Kit2Path = "RivetCity/CityKit2";
        static readonly Color Fire = new(1f, 0.52f, 0.2f), Smoke = new(0.17f, 0.15f, 0.14f), Ember = new(1f, 0.6f, 0.25f);

        System.Func<RivetSim> sim;
        LevelEffects fx;
        PropKit kit, kit2;   // kit2: the rounded vehicles and street props of city kit v2 (Resources/RivetCity/CityKit2)
        public static int LevelIndex = -1;   // set by RivetGame before Build: the street props dress Levels 29-41 (index 28 and up)
        CityRuinArt art;   // the Destroyed Buildings and Debris Pack; null falls back to the Blender kit's ruins
        Material rustMat, ruinMat, chunkMat, shadowMat;
        readonly List<(Light light, float seed, float baseI)> fires = new();
        readonly Dictionary<RivetSim.Chunk, (Transform t, Transform shadow)> chunkViews = new();
        readonly List<RivetSim.Chunk> seen = new();

        // v2: the Phase 1 look prototype (CityAtmosphere): cooler, darker, matte street; deeper darks; ash, foreground and haze layers
        public static bool V2;
        public static CityVisuals Build(LevelDef def, Transform parent, System.Func<RivetSim> sim, LevelEffects fx, Material ground = null, bool v2 = false)
        {
            V2 = v2; Desat = v2 ? 0.55f : 0f;
            var go = new GameObject("City");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<CityVisuals>();
            v.sim = sim; v.fx = fx;
            v.kit = new PropKit(Resources.Load<GameObject>(KitPath));
            v.kit2 = new PropKit(Resources.Load<GameObject>(Kit2Path));
            v.art = PackArt;
            v.MakeMaterials();
            v.Vehicles(def);
            if (v2 && !def.underground && LevelIndex >= 28) v.StreetProps(def);
            v.Ground(def, ground);
            if (!def.underground) { if (v.art) v.PackRuins(def); else v.Ruins(def); }   // no ruined blocks underground: the station wall and its breaches are the backdrop
            v.Fires(def);
            v.Light(def);
            if (v2) CityAtmosphere.Build(def, go.transform);
            return v;
        }

        // the pack's art asset, if it's been made (menu RIVET/Create City Ruin Art) and its prefabs are all there
        public static CityRuinArt PackArt
        {
            get
            {
                var a = Resources.Load<CityRuinArt>(CityRuinArt.ResourcePath);
                return a && a.Complete ? a : null;
            }
        }

        static Material Lit(Color c, float smooth = 0.1f, float metal = 0)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            return m;
        }

        void MakeMaterials()
        {
            rustMat = Lit(new Color(0.22f, 0.12f, 0.07f), 0.15f, 0.3f);
            ruinMat = Lit(new Color(0.2f, 0.19f, 0.18f), 0.05f);
            chunkMat = Lit(new Color(0.36f, 0.34f, 0.31f), 0.05f);
            shadowMat = LevelEffects.AlphaBlend();
            shadowMat.SetTexture("_BaseMap", ShadowDot());
            shadowMat.SetColor("_BaseColor", new Color(0, 0, 0, 0));
        }

        // ---------------- wrecked vehicles ----------------
        void Vehicles(LevelDef def)
        {
            foreach (var v in def.vehicles)
            {
                string name = v.kind switch { "van" => "Wreck_Van", "bus" => "Wreck_Bus", _ => "Wreck_Car" };
                // pivot at the rear, bottom; a flipped wreck faces left, so it's mirrored about its own length; a thrown
                // one turns in the screen plane exactly as its collision does (VehicleDef.ModelPose)
                var (at, turn, scale) = v.ModelPose();
                // the rounded, modern vehicles of kit v2 stand in for the old boxy wrecks: the same length and heights, so the collision matches
                string name2 = v.kind switch { "van" => "Veh_Van", "bus" => "Veh_CityBus", _ => "Veh_Sedan" };
                var go = kit2.Spawn(name2, transform, at, scale, turn) ?? kit.Spawn(name, transform, at, scale, turn);
                if (!go)
                {
                    go = LevelBuilder.Extrude(name, v.Points, rustMat, transform, 1.15f);
                    go.transform.localPosition = new Vector3(0, 0, 0);
                }
                foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.On; if (V2) Soot(r, 0.62f); }   // v2: one grime level for wrecks and ruins
            }
        }

        // ---------------- street props (kit v2) ----------------
        // Bus stops, benches, hydrants, dumpsters, barriers and the rest scattered along the back street behind the play strip (z 1.0 to 2.3, on
        // flat ground only), never in the way: the same seeded scatter every run.
        static readonly string[] StreetPieces = { "St_BusStop", "St_Bench", "St_Hydrant", "St_Dumpster", "St_TrashCan", "St_Mailbox", "St_JerseyBarrier", "St_Sandbags", "St_Barricade", "St_TrafficLight", "St_Signs" };
        void StreetProps(LevelDef def)
        {
            if (!kit2.Has("St_Bench")) return;
            var rng = new System.Random(def.name.GetHashCode() ^ 0x5eed);
            for (float x = 150; x < def.xMax; x += 300 + (float)rng.NextDouble() * 320)
            {
                string p = StreetPieces[rng.Next(StreetPieces.Length)];
                if (!kit2.Has(p)) continue;
                float z = 1.0f + (float)rng.NextDouble() * 1.3f;
                bool flip = rng.NextDouble() < 0.5;
                const float w = 120;
                float x0 = flip ? x - w : x, x1 = flip ? x : x + w;
                float baseY = LevelDressing.TopBelow(def, x0, 300);
                bool flat = baseY < 700;
                for (float sx = x0; sx <= x1 && flat; sx += 40) flat = Mathf.Abs(LevelDressing.TopBelow(def, sx, 300) - baseY) < 3;
                if (!flat) continue;
                var go = kit2.Spawn(p, transform, RivetSpace.ToWorld(x, baseY + 2, z), new Vector3(flip ? -1 : 1, 1, 1));
                if (!go) continue;
                foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; if (V2) Soot(r, 0.55f); }
            }
        }

        // ---------------- the street running back behind the play strip ----------------
        // The terrain is only 1.6 u deep, so the ruins behind it had nothing under them (Matt: decoration floating in
        // midair). Each street block carries on back to z 5.6, so ruins stand on ground and cracks and pits run back too.
        void Ground(LevelDef def, Material mat)
        {
            if (!mat) mat = ruinMat;
            if (V2) { mat = new Material(mat); mat.color = new Color(0.3f, 0.46f, 0.8f); if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.04f); }   // v2: cold blue-grey asphalt
            int n = 0;
            foreach (var poly in def.polys)
            {
                var go = LevelBuilder.Extrude($"Back Street {n++}", poly, mat, transform, 3f);
                go.transform.localPosition = new Vector3(0, -0.004f, LevelBuilder.Depth * 0.5f + LevelBuilder.Depth * 1.5f - 0.01f);
            }
            if (!art) return;
            // The pack's ruined blocks stand well back, so beyond the back street the ground runs on, flat and unbroken,
            // as far as the fog: the cracks and pits end against it, and the blocks can stand anywhere along it.
            float farY = FarStreetY(def);
            var far = new[] { new Vector2(-1500, FarFB), new Vector2(-1500, farY), new Vector2(def.xMax + 2500, farY), new Vector2(def.xMax + 2500, FarFB) };
            var farGo = LevelBuilder.Extrude("Far Street", far, mat, transform, FarDepth / LevelBuilder.Depth);
            farGo.transform.localPosition = new Vector3(0, -0.006f, BackZ + FarDepth * 0.5f - 0.01f);
            // background: out of the sun and sooted, so the open ground behind doesn't out-shine the play strip
            foreach (var r in farGo.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; ToBackground(r, FarStreetSoot); }
        }

        // ---------------- the background: everything beyond the back street ----------------
        // Matt: the background buildings were too lit and pulled the eye off the action. Everything standing beyond
        // the back street (z > 5.6) goes on its own rendering layer: the Smoky Sun, the firelight and the lamps light
        // only the foreground, and a dim Haze Light lights the background just enough to keep its form, so the play
        // strip is always the brightest, warmest part of the frame.
        public const uint BackLayer = 1u << 2;     // rendering layer 3 (RivetDressing uses 1 << 1 for Rivet's rim)
        const float FarStreetSoot = 0.7f;
        static readonly Color HazeColor = new(0.85f, 0.6f, 0.45f);
        const float HazeIntensity = 0.45f;

        static void ToBackground(Renderer r, float soot)
        {
            r.renderingLayerMask = BackLayer;
            r.receiveShadows = false;
            Soot(r, soot);
        }

        // the street height most of the level's ground stands at
        static float FarStreetY(LevelDef def)
        {
            var counts = new Dictionary<float, float>();
            foreach (var (x0, x1, y) in StreetSpans(def)) counts[y] = (counts.TryGetValue(y, out float w) ? w : 0) + x1 - x0;
            float best = 460, most = 0;
            foreach (var kv in counts) if (kv.Value > most) { most = kv.Value; best = kv.Key; }
            return best;
        }

        const float BackZ = LevelBuilder.Depth * 0.5f + LevelBuilder.Depth * 3f;   // where the back street ends (z 5.6)
        const float FarDepth = 60f, FarFB = 1300f;

        // The x extent and street height of every ground polygon (one that reaches down to the fill): the most common
        // height among its points near street level, so a rooftop or a crack's jagged wall doesn't count.
        static List<(float x0, float x1, float y)> StreetSpans(LevelDef def)
        {
            var spans = new List<(float, float, float)>();
            foreach (var poly in def.polys)
            {
                float maxY = float.MinValue, x0 = float.MaxValue, x1 = float.MinValue;
                var counts = new Dictionary<float, int>();
                foreach (var p in poly)
                {
                    maxY = Mathf.Max(maxY, p.y);
                    if (p.y > Levels.FB - 1) continue;
                    x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x);
                    if (p.y > 300 && p.y < 700) counts[p.y] = counts.TryGetValue(p.y, out int c) ? c + 1 : 1;
                }
                if (maxY < Levels.FB - 1 || counts.Count == 0 || x1 <= x0) continue;
                float y = 0; int best = 0;
                foreach (var kv in counts) if (kv.Value > best) { best = kv.Value; y = kv.Key; }
                spans.Add((x0, x1, y));
            }
            return spans;
        }

        // ---------------- the Destroyed Buildings and Debris Pack ----------------
        // Bands behind the play strip, all on solid level ground. On the back street (it has the cracks and pits): wall
        // stubs, broken pillars and slabs along its front edge, then rubble heaps. On the far street behind it: a row of
        // low gutted blocks, then the big ruined towers fading into the smoke. Pack units are metres; 0.9 u a metre
        // matches the wrecked vehicles (a car is 4.2 u long). Block depths are squeezed so the rows don't run into
        // each other; seen from the front it doesn't show.
        const float PackScale = 0.9f;

        void PackRuins(LevelDef def)
        {
            var rng = new System.Random(57 + (int)def.xMax);
            var street = art.InBand(CityRuinArt.Band.Street);
            var small = street.FindAll(p => !p.name.StartsWith("rubble"));
            var heaps = street.FindAll(p => p.name.StartsWith("rubble"));
            float farY = FarStreetY(def);
            System.Func<float, float, float> onBack = (x0, x1) => FlatStreet(def, x0, x1), onFar = (x0, x1) => farY;
            // never over a crack or pit and never under a raised piece of terrain
            Band(def, rng, small, -250, 40, 220, 1.0f, 1.7f, 0.45f, 0.8f, 1f, onBack, true, 0.6f);
            Band(def, rng, heaps, -250, 60, 320, 2.6f, 3.6f, 0.3f, 0.55f, 0.6f, onBack, false, 0.5f);
            // rubble heaps across the far street, so it's never a bare plain between the blocks
            Band(def, rng, heaps, -900, -100, 150, 7.6f, 10f, 0.55f, 0.95f, 0.5f, onFar, false, 0.28f, def.xMax + 1400);
            // gutted blocks with the odd gap for the towers to show through, then the towers
            Band(def, rng, art.InBand(CityRuinArt.Band.Near), -900, 40, 450, 6.0f, 7.0f, 0.7f, 0.95f, 0.4f, onFar, false, 0.3f, def.xMax + 1400);
            Band(def, rng, art.InBand(CityRuinArt.Band.Far), -1400, -300, 400, 18f, 24f, 0.6f, 0.8f, 0.45f, onFar, false, 0.18f, def.xMax + 2000);
        }

        // Darkens a pack piece with soot: its textures are lit for daylight, and the play strip has to read first.
        // The further back, the darker (and the haze does the rest).
        static MaterialPropertyBlock sootBlock;
        static float Desat;   // v2: how far soot pulls a piece's colour toward cool grey, so the pack's orange foil and the wrecks' rust stop fighting
        static void Soot(Renderer r, float k)
        {
            sootBlock ??= new MaterialPropertyBlock();
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (!mats[i] || !mats[i].HasProperty("_BaseColor")) continue;
                var c = mats[i].GetColor("_BaseColor");
                r.GetPropertyBlock(sootBlock, i);
                if (Desat > 0) { float l = c.r * 0.3f + c.g * 0.55f + c.b * 0.15f; c = Color.Lerp(c, new Color(l * 0.92f, l * 0.98f, l * 1.08f, c.a), Desat); }
                if (Desat > 0) { float l = c.r * 0.3f + c.g * 0.55f + c.b * 0.15f; c = Color.Lerp(c, new Color(l * 0.92f, l * 0.98f, l * 1.08f, c.a), Desat); }
                sootBlock.SetColor("_BaseColor", new Color(c.r * k, c.g * k * 0.96f, c.b * k * 0.92f, c.a));
                // soot is matt: the pack's shine glitters in the dusk light and pulls the eye off the play strip
                if (mats[i].HasProperty("_Smoothness")) sootBlock.SetFloat("_Smoothness", Mathf.Min(mats[i].GetFloat("_Smoothness"), 0.12f));
                r.SetPropertyBlock(sootBlock, i);
            }
        }

        // Lays one band of pieces left to right: each takes its footprint plus a random gap, and is skipped (the gap
        // stays) where the ground under its footprint fails the check.
        void Band(LevelDef def, System.Random rng, List<CityRuinArt.Piece> pieces, float xStart, float gapMin, float gapMax,
                  float zMin, float zMax, float sMin, float sMax, float zSquash, System.Func<float, float, float> ground, bool shadows, float tint, float xEnd = float.NaN)
        {
            if (pieces.Count == 0) return;
            float total = 0; foreach (var p in pieces) total += p.weight;
            if (float.IsNaN(xEnd)) xEnd = def.xMax + 500;
            CityRuinArt.Piece last = null;
            for (float x = xStart; x < xEnd;)
            {
                // a weighted pick, never the same piece twice running
                CityRuinArt.Piece piece = null;
                for (int tries = 0; tries < 4 && (piece == null || piece == last && pieces.Count > 1); tries++)
                {
                    piece = null;
                    float r = (float)rng.NextDouble() * total;
                    foreach (var p in pieces) { r -= p.weight; if (r <= 0) { piece = p; break; } }
                    piece ??= pieces[^1];
                }
                last = piece;
                float s = PackScale * Mathf.Lerp(sMin, sMax, (float)rng.NextDouble());
                bool flip = rng.NextDouble() < 0.5;
                float yaw = (piece.yaw < 0 ? rng.Next(4) * 90 : piece.yaw) + (float)(rng.NextDouble() - 0.5) * (shadows ? 50 : 12);
                var rot = Quaternion.Euler(0, yaw, 0);
                var scale = new Vector3(flip ? -s : s, s, s * zSquash);
                // footprint of the turned, scaled bounds
                var b = piece.bounds; Vector3 mn = Vector3.positiveInfinity, mx = Vector3.negativeInfinity;
                for (int c = 0; c < 8; c++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                    var w = rot * Vector3.Scale(corner, scale);
                    mn = Vector3.Min(mn, w); mx = Vector3.Max(mx, w);
                }
                float x0 = x, x1 = x + (mx.x - mn.x) * RivetSpace.PxPerUnit;
                float baseY = ground(x0, x1);
                if (!float.IsNaN(baseY))
                {
                    float z = Mathf.Lerp(zMin, zMax, (float)rng.NextDouble());
                    // the pivot goes where the footprint's left edge sits at x0 and its front at z; the base sinks a touch
                    var at = RivetSpace.ToWorld(x0, baseY + 3, 0) + new Vector3(-mn.x, 0, z - mn.z);
                    var go = Instantiate(piece.prefab, transform, false);
                    go.name = piece.name;
                    go.transform.localPosition = at;
                    go.transform.localRotation = rot;
                    go.transform.localScale = scale;
                    foreach (var col in go.GetComponentsInChildren<Collider>()) Destroy(col);   // the sim owns collision
                    bool back = z > BackZ;   // beyond the back street: the background, out of the sun
                    foreach (var r in go.GetComponentsInChildren<Renderer>())
                    {
                        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                        if (back) ToBackground(r, tint); else Soot(r, tint);
                    }
                }
                x = x1 + Mathf.Lerp(gapMin, gapMax, (float)rng.NextDouble());
            }
        }

        // The street height under x0..x1 if it's all level street with nothing raised over it, else NaN.
        static float FlatStreet(LevelDef def, float x0, float x1)
        {
            float baseY = LevelDressing.TopBelow(def, x0, 300);
            if (baseY > 700) return float.NaN;
            for (float sx = x0; sx <= x1 + 0.1f; sx += Mathf.Max(20, (x1 - x0) / 24))
            {
                if (Mathf.Abs(LevelDressing.TopBelow(def, sx, 300) - baseY) > 3) return float.NaN;
                if (LevelDressing.TopBelow(def, sx, -3000) < baseY - 3) return float.NaN;   // under the overpass deck or a roof
            }
            return baseY;
        }

        // ---------------- skeletal ruins behind the street ----------------
        void Ruins(LevelDef def)
        {
            var rng = new System.Random(31 + (int)def.xMax);
            string[] pieces = { "Ruin_Facade", "Ruin_Facade2", "Ruin_Column", "Ruin_Facade", "Street_Lamp" };
            for (float x = -200; x < def.xMax + 300; x += 380 + (float)rng.NextDouble() * 360)
            {
                string p = pieces[rng.Next(pieces.Length)];
                float z = p == "Street_Lamp" || p == "Ruin_Column" ? 1.2f + (float)rng.NextDouble() * 0.4f : 1.9f + (float)rng.NextDouble() * 1.6f;
                bool flip = rng.NextDouble() < 0.5;
                float w = p.StartsWith("Ruin_Facade") ? 410 : 60, x0 = flip ? x - w : x, x1 = flip ? x : x + w;
                // only on level street: the whole footprint must stand on the same ground, never over a crack or pit
                float baseY = LevelDressing.TopBelow(def, x0, 300);
                bool flat = baseY < 700;
                for (float sx = x0; sx <= x1 && flat; sx += 40) flat = Mathf.Abs(LevelDressing.TopBelow(def, sx, 300) - baseY) < 3;
                if (!flat) continue;
                var at = RivetSpace.ToWorld(x, baseY + 2, z);
                var go = kit.Spawn(p, transform, at, new Vector3(flip ? -1 : 1, 1, 1));
                if (!go) go = RuinStandIn(x, baseY, z, rng);
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // a jagged broken wall with window holes, if the kit is missing
        GameObject RuinStandIn(float x, float baseY, float z, System.Random rng)
        {
            float w = 300 + (float)rng.NextDouble() * 200, h = 380 + (float)rng.NextDouble() * 320;
            var pts = new List<Vector2> { new(x, baseY + 20), new(x, baseY - h * 0.7f) };
            for (float t = 0; t <= 1.001f; t += 0.125f) pts.Add(new Vector2(x + w * t, baseY - h + (float)rng.NextDouble() * h * 0.35f));
            pts.Add(new Vector2(x + w, baseY + 20));
            var go = LevelBuilder.Extrude("Ruin", pts.ToArray(), ruinMat, transform, 0.3f);
            go.transform.localPosition = new Vector3(0, 0, z);
            return go;
        }

        // ---------------- long-burning fires ----------------
        void Fires(LevelDef def)
        {
            var smokeMat = LevelEffects.AlphaBlend(); smokeMat.SetTexture("_BaseMap", SoftDot());
            var emberMat = LevelEffects.Additive(); emberMat.SetTexture("_BaseMap", SoftDot());
            int n = 0;
            foreach (var f in def.fires)
            {
                var root = new GameObject("Fire").transform;
                root.SetParent(transform, false);
                root.localPosition = RivetSpace.ToWorld(f.x, f.y, 0.5f);

                var smoke = LevelEffects.Particles("Smoke", root, smokeMat, 140, worldSpace: true);
                var m = smoke.main; m.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6.5f); m.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
                m.startColor = new Color(Smoke.r, Smoke.g, Smoke.b, 0.55f); m.gravityModifier = -0.03f;
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
                var e = smoke.emission; e.rateOverTime = 9;
                var sh = smoke.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8; sh.radius = 0.15f;
                sh.rotation = new Vector3(-90, 0, 0);
                var sol = smoke.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.6f, 1, 3.2f));
                var col = smoke.colorOverLifetime; col.enabled = true; col.color = LevelEffects.Fade();
                var vel = smoke.velocityOverLifetime; vel.enabled = true; vel.x = new ParticleSystem.MinMaxCurve(0.12f, 0.3f); vel.y = new ParticleSystem.MinMaxCurve(0f, 0f); vel.z = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
                var rot = smoke.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
                smoke.Simulate(6f, true, true); smoke.Play();   // already billowing when the level starts

                var embers = LevelEffects.Particles("Embers", root, emberMat, 60, worldSpace: true);
                m = embers.main; m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f); m.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
                m.startColor = Ember; m.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.0f); m.gravityModifier = -0.04f;
                e = embers.emission; e.rateOverTime = 7;
                sh = embers.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 25; sh.radius = 0.2f; sh.rotation = new Vector3(-90, 0, 0);
                var noise = embers.noise; noise.enabled = true; noise.strength = 0.5f; noise.frequency = 0.8f;
                col = embers.colorOverLifetime; col.enabled = true; col.color = LevelEffects.Fade();

                // the flames themselves: a low flickering core of additive flecks
                var flames = LevelEffects.Particles("Flames", root, emberMat, 80, worldSpace: false);
                m = flames.main; m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f); m.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
                m.startColor = new Color(1f, 0.45f, 0.15f, 0.8f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
                e = flames.emission; e.rateOverTime = 40;
                sh = flames.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.4f, 0.02f, 0.2f);
                var vo = flames.velocityOverLifetime; vo.enabled = true; vo.space = ParticleSystemSimulationSpace.Local; vo.x = new ParticleSystem.MinMaxCurve(0f, 0f); vo.y = new ParticleSystem.MinMaxCurve(0.3f, 0.6f); vo.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                sol = flames.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0.2f));
                col = flames.colorOverLifetime; col.enabled = true; col.color = LevelEffects.Fade();

                var l = new GameObject("Firelight").AddComponent<Light>();
                l.transform.SetParent(root, false); l.transform.localPosition = new Vector3(0, 0.45f, -1.5f);
                l.type = LightType.Point; l.color = Fire; l.range = 4.5f; l.intensity = 3.2f; l.shadows = n++ < 2 ? LightShadows.Soft : LightShadows.None;
                fires.Add((l, f.x * 0.013f, l.intensity));
            }
        }

        // Dusk over the ruins: a warm smoky ambient and a dim low sun through the smoke, so the street reads without lamps.
        void Light(LevelDef def)
        {
            LevelLighting.SetAmbient(def.underground ? new Color(0.11f, 0.2f, 0.17f) : V2 ? new Color(0.13f, 0.14f, 0.19f) : new Color(0.22f, 0.19f, 0.18f));   // underground: a cold green sliver, the tubes are the light   // less brown fill (art pass v1, item 8); v2: deep darks, only fires are warm
            var sun = new GameObject("Smoky Sun").AddComponent<Light>();
            sun.transform.SetParent(transform, false);
            sun.type = LightType.Directional; sun.color = V2 ? new Color(1f, 0.68f, 0.46f) : new Color(1f, 0.66f, 0.45f); sun.intensity = V2 ? 1.7f : 1.7f;
            sun.transform.localRotation = Quaternion.Euler(35, 28, 0);
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.6f;
            if (def.underground) { sun.color = new Color(0.5f, 1f, 0.78f); sun.intensity = 0.55f; sun.shadows = LightShadows.None; }   // no sun down here: a faint cold fill so the kit keeps its form
            RenderSettings.sun = sun;   // the main light, so it keeps the shadows over the Haze Light
            if (!art) return;
            // the sun lights everything but the background; the background gets a dim smoky haze from the same side
            sun.GetUniversalAdditionalLightData().renderingLayers = ~BackLayer;
            var haze = new GameObject("Haze Light").AddComponent<Light>();
            haze.transform.SetParent(transform, false);
            haze.type = LightType.Directional; haze.color = HazeColor; haze.intensity = HazeIntensity;
            haze.transform.localRotation = sun.transform.localRotation;
            haze.shadows = LightShadows.None;
            haze.GetUniversalAdditionalLightData().renderingLayers = BackLayer;
            // smoke haze: the pack's towers further back fade toward the dusk glow (LevelLighting turns fog off per level)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = def.underground ? new Color(0.03f, 0.08f, 0.06f) : V2 ? new Color(0.3f, 0.18f, 0.12f) : new Color(0.26f, 0.17f, 0.13f);   // a touch under the sky glow, so the towers sit back as silhouettes
            RenderSettings.fogStartDistance = 8;
            RenderSettings.fogEndDistance = 65;
        }

        void Update()
        {
            float t = Time.time;
            foreach (var (l, seed, baseI) in fires)
            {
                float n = Mathf.PerlinNoise(t * 6f, seed) * 0.6f + Mathf.PerlinNoise(t * 17f, seed + 3) * 0.4f;
                l.intensity = baseI * (0.65f + 0.6f * n);
            }
        }

        // ---------------- tremor debris ----------------
        void LateUpdate()
        {
            var s = sim(); if (s == null) return;
            seen.Clear();
            foreach (var c in s.chunks)
            {
                seen.Add(c);
                if (!chunkViews.TryGetValue(c, out var v))
                {
                    var t = PackChunk(c) ?? kit.Spawn(c.kind == 0 ? "Debris_ChunkA" : "Debris_ChunkB", transform, Vector3.zero)?.transform;
                    if (!t)
                    {
                        t = GameObject.CreatePrimitive(PrimitiveType.Cube).transform; Destroy(t.GetComponent<Collider>());
                        t.SetParent(transform, false); t.localScale = new Vector3(0.5f, 0.36f, 0.4f);
                        t.GetComponent<Renderer>().sharedMaterial = chunkMat;
                    }
                    var sh = GameObject.CreatePrimitive(PrimitiveType.Quad).transform; Destroy(sh.GetComponent<Collider>());
                    sh.SetParent(transform, false); sh.GetComponent<Renderer>().sharedMaterial = new Material(shadowMat);
                    sh.GetComponent<MeshFilter>().sharedMesh = ShadowQuad();
                    sh.localRotation = Quaternion.Euler(90, 0, 0);   // flat on the street
                    chunkViews[c] = v = (t, sh);
                }
                float k = c.warn > 0 ? 1 - c.warn / RivetSim.DEBRIS_WARN : 1;
                // while it comes loose it's out of sight (above the view, or inside the slab it breaks from)
                if (!c.landed) v.t.gameObject.SetActive(c.warn <= 0);
                v.t.localPosition = RivetSpace.ToWorld(c.x, c.y, -0.1f);
                v.t.localRotation = Quaternion.Euler(c.spin * 20, c.spin * 40, c.spin * (c.warn > 0 ? 8 : Time.time * 300));
                float drop = c.floor - c.y;
                v.shadow.localPosition = RivetSpace.ToWorld(c.x, c.floor - 2, 0);   // just above the street, so it never sinks into it
                // Matt: an obvious shadow from the moment it comes loose, so there's time to get out from under it.
                // It throbs while the chunk hangs out of sight, then darkens and tightens as the chunk comes down.
                float near = Mathf.Clamp01(1 - drop / 500f);
                float size = Mathf.Lerp(1.3f, 0.95f, near) * (c.warn > 0 ? 1 + 0.08f * Mathf.Sin(Time.time * 18) : 1);
                // the camera looks along the street almost level, so the shadow spans the strip's whole depth to read at all
                v.shadow.localScale = new Vector3(size, LevelBuilder.Depth * 0.95f, 1);
                float alpha = c.warn > 0 ? Mathf.Lerp(0.75f, 0.9f, k) : Mathf.Lerp(0.9f, 1f, near);
                v.shadow.GetComponent<Renderer>().sharedMaterial.SetColor("_BaseColor", new Color(0, 0, 0, alpha));
                // grit trickles down from the top of the view (or the slab's underside) over the spot
                if (c.warn > 0 && fx && Random.value < Time.deltaTime * 14) fx.Trickle(RivetSpace.ToWorld(c.x, Mathf.Max(c.y, s.ViewTop) + 10, -0.1f));
                if (c.landed && fx && v.t.gameObject.activeSelf) { fx.Crash(RivetSpace.ToWorld(c.x, c.floor, -0.1f)); v.t.gameObject.SetActive(false); v.shadow.gameObject.SetActive(false); }
            }
            // chunks the sim dropped (landed last step, or a respawn cleared them)
            if (chunkViews.Count != seen.Count)
            {
                var gone = new List<RivetSim.Chunk>();
                foreach (var kv in chunkViews) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
                foreach (var c in gone)
                {
                    var v = chunkViews[c];
                    if (v.t.gameObject.activeSelf && c.landed && fx) fx.Crash(RivetSpace.ToWorld(c.x, c.floor, -0.1f));
                    Destroy(v.t.gameObject); Destroy(v.shadow.gameObject);
                    chunkViews.Remove(c);
                }
            }
        }

        // A tremor chunk from the pack: a broken slab or block of concrete, about half a unit across, centred on a pivot
        // so it tumbles about its middle as it falls.
        Transform PackChunk(RivetSim.Chunk c)
        {
            var pieces = art ? art.InBand(CityRuinArt.Band.Debris) : null;
            if (pieces == null || pieces.Count == 0) return null;
            var piece = pieces[(c.kind + Mathf.Abs(Mathf.RoundToInt(c.x))) % pieces.Count];
            var pivot = new GameObject("Debris Chunk").transform;
            pivot.SetParent(transform, false);
            var go = Instantiate(piece.prefab, pivot, false);
            foreach (var col in go.GetComponentsInChildren<Collider>()) Destroy(col);
            float big = Mathf.Max(piece.bounds.size.x, piece.bounds.size.y);   // the face the camera sees; a long slab runs back into the screen
            float s = 0.6f / Mathf.Max(0.01f, big);
            go.transform.localScale = Vector3.one * s;
            go.transform.localPosition = -piece.bounds.center * s;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.On; Soot(r, 0.7f); }
            return pivot;
        }

        // A dark blot to lie on the street under something about to land (a tremor chunk, a Scamper dropping in): flat,
        // its own material so its darkness can be set per use.
        public static GameObject MakeShadowBlot(Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = ShadowQuad();
            var m = LevelEffects.AlphaBlend();
            m.SetTexture("_BaseMap", ShadowDot());
            m.SetColor("_BaseColor", new Color(0, 0, 0, 0));
            var r = go.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        // The built-in quad has no vertex colours, and the particle shader multiplies by them: on D3D the missing
        // colours read as zero, so the shadow drew fully transparent. This copy carries white.
        static Mesh shadowQuad;
        static Mesh ShadowQuad()
        {
            if (shadowQuad) return shadowQuad;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadowQuad = Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            shadowQuad.name = "Debris Shadow";
            var cols = new Color[shadowQuad.vertexCount];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
            shadowQuad.colors = cols;
            Destroy(go);
            return shadowQuad;
        }

        // A shadow blot: solid in the middle, a short soft edge (a soft dot fades out before it can read on the street).
        static Texture2D shadowDot;
        static Texture2D ShadowDot()
        {
            if (shadowDot) return shadowDot;
            const int N = 64;
            shadowDot = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Shadow Dot" };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                    shadowDot.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(0, 1, Mathf.Clamp01((1 - d) / 0.35f))));
                }
            shadowDot.Apply();
            return shadowDot;
        }

        static Texture2D softDot;
        static Texture2D SoftDot()
        {
            if (softDot) return softDot;
            const int N = 64;
            softDot = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Soft Dot" };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                    float a = Mathf.Clamp01(1 - d); a *= a;
                    softDot.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            softDot.Apply();
            return softDot;
        }
    }
}
