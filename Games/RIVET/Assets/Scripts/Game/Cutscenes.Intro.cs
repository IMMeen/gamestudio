using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Rivet.Game
{
    // ---------- intro: "The stasis beam" (spec section 22) ----------
    // Production pass from the intro review (Art Director + 3D Modeler, 5.2/10; every change approved by Matt,
    // 2026-10-30). One clock, one Rivet (a character rig: RivetRig), one cable (a Verlet rope: RopeCable). Every time
    // comes from IntroTimeline (Resources/RivetIntro/IntroTimeline.asset, tunable in the Inspector).
    //  1 Reveal       0.0-4.8   wide and high over the vault, crane down and push in to him hanging dormant, lids shut,
    //                           in the last of a hall of empty cradles; at 2.6 the nearest Watcher lens turns to him
    //  2 Tremor       4.8-7.0   a distant boom and warm flash (4.6), two waves of shake, a crack runs across the vault
    //                           panels and one tilts out and hangs; grit and chips fall; the alarm's first tone
    //  3 Cable        7.0-9.8   the hatch bursts and the cable drops, snaps taut and swings; a whip-pan follows it onto
    //                           the housing at 8.0 (sparks, flash); a 0.4 s insert of a lens snapping focus; the beam buzzes
    //  4 Beam fails   9.8-12.8  a death surge at 10.15 and 0.6 s of dark silence; he rises 2 cm and drops (g 6), tumbles,
    //                           clangs onto the dais, bounces clear of the ring and rolls to rest, face 15 degrees off camera
    //  5 On the floor 12.8-15.0 low on his face axis: a clump of dust slides off him, a spark lands beside him, a
    //                           Watcher lens behind him pulls focus
    //  6 Eye wakes    15.0-18.4 an axial cut in on the same line: two blips, then the lids open, the aperture opens and
    //                           his eye catches blue; he looks left at the lens, then snaps right
    // Then Level 1 itself plays the roll-out under the same cable (RivetGame.NewGame).
    public partial class Cutscenes
    {
        public static float IntroLength => IntroTimeline.Load().length;
        public const float BeamTop = 2.05f, BeamBottom = 0.17f, HangY = 1.15f, DaisTop = 0.12f, RivetR = 0.18f, RingRadius = 0.5f, RingTube = 0.045f;
        static readonly Vector3 CablePivot = new(1.6f, 3.44f, -0.42f);
        const float CableLen = 2.32f;
        // the bounce off the dais (launch 1.4 m/s up, 1.9 out along RollDir, so it clears the emitter ring), a hop
        // tick on the floor, then a roll decelerating at 1.6 m/s^2 to rest at FloorSpot
        public const float FallG = 6f, BounceUp = 1.4f, BounceOut = 1.9f, TickUp = 0.35f, TickOut = 1.5f, RollV0 = 1.4f, RollDecel = 1.6f;
        public static readonly Vector3 RollDir = new Vector3(0.355f, 0, -0.935f).normalized;
        static readonly Vector3 HousingMin = new(-0.66f, 2.18f, -0.5f), HousingMax = new(0.66f, 3.33f, 0.5f);

        IntroTimeline tl;
        float introT, prevIntroT;
        public bool Skipped { get; private set; }
        RivetRig rr;
        RopeCable cable;
        Transform hatch, hangingPanel;
        Material beamMat, beamGlowMat, beamCoreMat, beamFrontMat, stripMat, alarmMat, scrapeMat, glintMat;
        readonly List<Material> ringGlowMats = new();
        Light beamLight, beamWash, stripSpot, emergencyLight, floorFill, sparkLight, boomLight, topEdge, landSparkLight;
        Transform glint;

        class Lens { public Transform housing; public Material glass; public Light light; public Quaternion rest; public Transform pupil; }
        readonly List<Lens> lenses = new();
        Lens nearLens, rackLens;

        Volume introVolume; DepthOfField dof; ChromaticAberration chroma;
        bool savedFog; FogMode savedFogMode; Color savedFogColor; float savedFogStart, savedFogEnd;

        // motion
        Vector3 rivetPos;
        readonly List<(float t, Vector3 p)> trail = new();
        float tLand1, tLand2, tRollStart, tRollEnd;
        bool landed1, landed2, rollStarted, settled, clumpDone, sparkDone;
        int crackShown;
        readonly List<(Vector3 a, Vector3 b)> crackPath = new();
        class Chunk { public Transform t; public Vector3 v, w; public bool bounced, resting; }
        readonly List<Chunk> chunks = new();
        Transform clump; Vector3 clumpVel; float clumpT = -1;
        Transform landSpark; float landSparkT = -1;
        float whooshCool, prevTipSpeed, flashRing, chromaKick;
        Mesh scrapeMesh;

        public static Vector3 FloorSpot => new Vector3(0, RivetR, 0) + RollDir * RestDistance;
        public static float RestDistance => BounceOut * BounceFlight + TickOut * (2 * TickUp / FallG) + RollV0 * RollV0 / (2 * RollDecel);
        public static float BounceFlight { get { float a = FallG / 2, b = BounceUp, c = DaisTop + RivetR - RivetR; return (b + Mathf.Sqrt(b * b + 4 * a * c)) / (2 * a); } }   // from the dais top down to the floor
        public static float FallTime => Mathf.Sqrt(2 * (HangY + 0.02f - (DaisTop + RivetR)) / FallG);
        // his face at rest turns 15 degrees off the camera axis (the axis runs from the floor spot along RollDir)
        static Vector3 FaceDir => Quaternion.Euler(0, -15, 0) * RollDir;

        // when he hits the dais, lands on the floor, starts to roll and comes to rest
        public static (float land1, float land2, float rollStart, float rollEnd) Landings(IntroTimeline tl)
        {
            float l1 = tl["drop"] + FallTime, l2 = l1 + BounceFlight, rs = l2 + 2 * TickUp / FallG;
            return (l1, l2, rs, rs + RollV0 / RollDecel);
        }

        // his centre on the bounce off the dais, ht seconds after he hits it
        public static Vector3 BounceAt(float ht) { var flat = RollDir * (BounceOut * ht); return new Vector3(flat.x, DaisTop + RivetR + BounceUp * ht - 0.5f * FallG * ht * ht, flat.z); }

        bool At(float when) => prevIntroT < when && introT >= when;
        bool AtCue(string cue) => At(tl[cue]);
        static float Smoother(float x) { x = Mathf.Clamp01(x); return x * x * x * (x * (x * 6 - 15) + 10); }
        static float EaseOut(float x) { x = Mathf.Clamp01(x); return 1 - (1 - x) * (1 - x) * (1 - x); }

        // ---------------- the set ----------------
        PropKit introKit;
        GameObject Piece(string name, Transform parent, Vector3 pos, Vector3? scale = null, Quaternion? rot = null)
        {
            var go = introKit?.Spawn(name, parent, pos, scale, rot);
            if (go) Grime(go);
            return go;
        }

        // recess and grime: the kit's panel and graphite surfaces take the grime map as detail albedo and the concrete
        // normal map at a fine scale (the kit gets box UVs from PropKit)
        static readonly Dictionary<Material, Material> grimed = new();
        static void Grime(GameObject go)
        {
            var grime = Resources.Load<Texture2D>("RivetTextures/Grime");
            var nrm = Resources.Load<Texture2D>("RivetTextures/ConcreteNormal");
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (!m || !(m.name.StartsWith("Intro_Panel") || m.name.StartsWith("Intro_Graphite") || m.name.StartsWith("Intro_Ceramic"))) continue;
                    if (!grimed.TryGetValue(m, out var g) || !g)
                    {
                        g = new Material(m) { name = m.name };
                        if (grime) { g.SetTexture("_DetailAlbedoMap", grime); g.SetTextureScale("_DetailAlbedoMap", new Vector2(1.5f, 1.5f)); g.SetFloat("_DetailAlbedoMapScale", 1); g.EnableKeyword("_DETAIL_MULX2"); }
                        if (nrm) { g.SetTexture("_BumpMap", nrm); g.SetTextureScale("_BumpMap", new Vector2(3, 3)); g.SetFloat("_BumpScale", 0.35f); g.EnableKeyword("_NORMALMAP"); }
                        g.SetTexture("_DetailMask", Texture2D.whiteTexture);
                        grimed[m] = g;
                    }
                    mats[i] = g;
                }
                r.sharedMaterials = mats;
            }
        }

        void BuildIntroSet()
        {
            var t = setRoot.transform;
            tl = IntroTimeline.Load();
            lenses.Clear(); ringGlowMats.Clear(); chunks.Clear(); crackPath.Clear(); trail.Clear();
            var setModel = Resources.Load<GameObject>("RivetIntro/IntroSet");
            introKit = setModel ? new PropKit(setModel) : null;
            LevelLighting.SetAmbient(new Color(0.01f, 0.012f, 0.017f));
            cam.backgroundColor = new Color(0.002f, 0.003f, 0.004f);
            cam.farClipPlane = 40;
            // the far vault falls to black
            savedFog = RenderSettings.fog; savedFogMode = RenderSettings.fogMode; savedFogColor = RenderSettings.fogColor;
            savedFogStart = RenderSettings.fogStartDistance; savedFogEnd = RenderSettings.fogEndDistance;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(0.003f, 0.004f, 0.006f);
            RenderSettings.fogStartDistance = 7; RenderSettings.fogEndDistance = 21;

            var graphite = Lit(new Color(0.1f, 0.105f, 0.12f), 0.55f, 0.35f);
            plateMat = Lit(new Color(0.19f, 0.195f, 0.21f), 0.5f, 0.3f);
            plateMat.SetTexture("_BaseMap", FloorPlates()); plateMat.SetTextureScale("_BaseMap", new Vector2(30 / 0.9f, 34 / 0.9f));
            RivetGame.DetailConcrete(plateMat); plateMat.SetTextureScale("_BaseMap", new Vector2(30 / 0.9f, 34 / 0.9f));
            plateMat.SetFloat("_Smoothness", 0.55f);

            // the vault floor, its ceiling, and its far end lost in the dark
            Box("Floor", t, new Vector3(0, -0.1f, 6), new Vector3(30, 0.2f, 34), plateMat);
            Box("Ceiling", t, new Vector3(0, 5.1f, 6), new Vector3(30, 0.2f, 34), graphite);
            for (float z = -3; z < 18; z += 2.4f) Box("Ceiling Beam", t, new Vector3(0, 4.85f, z), new Vector3(30, 0.3f, 0.22f), graphite);
            Box("Hazard", t, new Vector3(0, 0.002f, -1.05f), new Vector3(6, 0.003f, 0.09f), Lit(new Color(0.75f, 0.55f, 0.08f), 0, 0.2f));
            var black = Lit(new Color(0.03f, 0.03f, 0.03f));
            for (int s = 0; s < 24; s++) Box("Hazard Bar", t, new Vector3(-3f + s * 0.25f, 0.003f, -1.05f), new Vector3(0.12f, 0.004f, 0.091f), black);

            // Rivet's cradle: the last occupied one, in front of a bulkhead of hexagonal vault panels
            Cradle(t, Vector3.zero, live: true);
            Box("Bulkhead", t, new Vector3(0, 2.45f, 1.72f), new Vector3(3.0f, 4.9f, 0.2f), graphite);
            // smaller panels on the bulkhead (circumradius 0.6), so the rows of cradles show either side of it
            var rng = new System.Random(31);
            const float hr = 0.6f, hw = hr * 1.732f;
            for (int row = 0; row < 5; row++)
                for (int col = -1; col <= 1; col++)
                {
                    var pos = new Vector3(row % 2 == 0 ? col * hw : col * hw - hw / 2, 0.35f + row * hr * 1.5f, 1.62f);
                    if (Mathf.Abs(pos.x) > 1.6f) continue;
                    float s = hr * (0.945f + (float)rng.NextDouble() * 0.02f);
                    if (row == 2 && col == -1)
                    {
                        // the panel that comes loose in the tremor: it tilts forward about its top corner and hangs
                        hangingPanel = new GameObject("Hanging Panel Hinge").transform; hangingPanel.SetParent(t, false);
                        hangingPanel.localPosition = pos + new Vector3(0, s, -0.06f);
                        VaultPanel(hangingPanel, new Vector3(0, -s, 0.06f), s);
                    }
                    else VaultPanel(t, pos, s);
                }
            // the crack's path across the panels: a zig-zag from low left up to the right, shown 50 ms a segment
            var p = new Vector3(-1.25f, 0.95f, 1.552f);
            var crng = new System.Random(8);
            for (int k = 0; k < 12; k++)
            {
                float len = 0.12f + (float)crng.NextDouble() * 0.1f, ang = 16 + (float)(crng.NextDouble() * 70 - 35);
                var step = Quaternion.Euler(0, 0, ang) * new Vector3(len, 0, 0);
                crackPath.Add((p, p + step));
                p += step;
            }

            // two rows of identical cradles receding into the fog, all dark and empty
            for (int k = 0; k < 6; k++)
                foreach (float x in new[] { -2.6f, 2.6f })
                    Cradle(t, new Vector3(x, 0, 1.6f + k * 2.5f), live: false);
            // side walls of vault panels beyond the rows, and the far end
            for (float z = -2f; z < 17; z += hw)
                for (int row = 0; row < 3; row++)
                    foreach (float side in new[] { -1f, 1f })
                        VaultPanel(t, new Vector3(side * 4.2f, 0.7f + row * 1.5f, z + (row % 2) * hw / 2), 0.95f, Quaternion.Euler(0, side * 90, 0));
            for (float x = -3.5f; x < 4; x += hw)
                for (int row = 0; row < 3; row++)
                    VaultPanel(t, new Vector3(x + (row % 2) * hw / 2, 0.7f + row * 1.5f, 17.5f), 0.95f);
            // fog cards between the rows: faint sheets of haze, densest low
            var fogTex = HazeTexture();
            for (int k = 0; k < 6; k++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
                q.name = "Fog Card"; q.transform.SetParent(t, false);
                q.transform.localPosition = new Vector3(0, 1.4f, 2.9f + k * 2.5f); q.transform.localScale = new Vector3(9, 3.2f, 1);
                var fm = LevelEffects.AlphaBlend(); fm.SetTexture("_BaseMap", fogTex);
                fm.SetColor("_BaseColor", new Color(0.5f, 0.56f, 0.66f, 0.04f + 0.008f * k));
                q.GetComponent<Renderer>().sharedMaterial = fm;
            }

            // the stasis beam: a volume (Rivet/Stasis Beam on an open cylinder) whose far wall glows behind him, a
            // faint near wall and a wide soft halo, and a hot core
            var beamShader = Resources.Load<Shader>("RivetShaders/RivetBeam");
            Material BeamMat(float intensity, float edge, float cull, float bandAmount)
            {
                var m = new Material(beamShader ? beamShader : Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                m.SetColor("_Color", BeamColor); m.SetFloat("_Intensity", intensity); m.SetFloat("_EdgePower", edge);
                m.SetFloat("_Cull", cull); m.SetTexture("_BandTex", EnergyBands()); m.SetFloat("_BandAmount", bandAmount);
                m.SetTextureScale("_BandTex", new Vector2(1, 1.5f));
                return m;
            }
            beamMat = BeamMat(0.9f, 1.4f, (float)CullMode.Front, 0.45f);
            beamFrontMat = BeamMat(0.14f, 2.2f, (float)CullMode.Back, 0.6f);
            beamGlowMat = BeamMat(0.12f, 2.5f, (float)CullMode.Front, 0.2f);
            beamCoreMat = BeamMat(0.6f, 3f, (float)CullMode.Front, 0.3f);
            MeshObj(t, "Stasis Beam", OpenCylinder(0.42f, BeamTop - BeamBottom, 40), new Vector3(0, BeamBottom, 0), beamMat);
            MeshObj(t, "Stasis Beam Near", OpenCylinder(0.42f, BeamTop - BeamBottom, 40), new Vector3(0, BeamBottom, 0), beamFrontMat);
            MeshObj(t, "Stasis Halo", OpenCylinder(0.95f, BeamTop - BeamBottom, 40), new Vector3(0, BeamBottom, 0), beamGlowMat);
            MeshObj(t, "Stasis Core", OpenCylinder(0.13f, BeamTop - BeamBottom, 24), new Vector3(0, BeamBottom, 0), beamCoreMat);
            beamLight = AddLight(t, "Beam Light", LightType.Point, new Vector3(0, HangY, -0.8f), BeamColor, 1.6f, 2.5f);
            beamWash = AddLight(t, "Beam Wash", LightType.Spot, new Vector3(0, BeamTop - 0.05f, 0), BeamColor, 6, 3, new Vector3(0, 0, 0), 50);

            // the Watcher's lenses: one on a drop rod near him (it turns to him at 2.6 and tracks his fall), a cluster
            // high on the bulkhead's left, a pair on its right, and one low on it (the one that pulls focus in shot 5)
            nearLens = AddLens(t, new Vector3(-1.35f, 2.05f, 0.9f), rod: true);
            foreach (var lp in new[] { new Vector3(-1.2f, 3.32f, 1.555f), new Vector3(-1.0f, 3.18f, 1.555f), new Vector3(-1.38f, 3.12f, 1.555f), new Vector3(1.1f, 3.3f, 1.555f), new Vector3(1.3f, 3.18f, 1.555f) })
                AddLens(t, lp);
            rackLens = AddLens(t, new Vector3(-0.42f, 0.98f, 1.555f));

            // a stuttering cold strip light hung over the left of the cradle, a dead one on the right
            stripMat = Lit(Color.black, 0, 0.5f, StripWhite * 2f);
            Box("Strip Light", t, new Vector3(-1.0f, 3.35f, 0.9f), new Vector3(1.4f, 0.05f, 0.12f), stripMat);
            Box("Dead Strip", t, new Vector3(1.3f, 3.35f, 1.2f), new Vector3(1.4f, 0.05f, 0.12f), Lit(new Color(0.15f, 0.15f, 0.16f), 0, 0.6f));
            foreach (var hx in new[] { -1.55f, -0.45f, 0.75f, 1.85f }) Box("Hanger", t, new Vector3(hx, 4.1f, hx < 0 ? 0.9f : 1.2f), new Vector3(0.015f, 1.5f, 0.015f), graphite);
            stripSpot = AddLight(t, "Strip Spot", LightType.Spot, new Vector3(-0.4f, 3.25f, -0.2f), StripWhite, 2.5f, 6, new Vector3(0.3f, 0, -0.5f), 60);
            stripSpot.shadows = LightShadows.Soft;
            alarmMat = Lit(Color.black, 0, 0.1f, Color.black);
            Box("Emergency Lamp", t, new Vector3(-1.38f, 4.1f, 1.58f), new Vector3(0.1f, 0.16f, 0.06f), alarmMat);   // off until the tremor
            emergencyLight = AddLight(t, "Emergency Glow", LightType.Point, new Vector3(-1.3f, 3.9f, 1.2f), Emergency, 0, 3.4f);
            Motes(t, new Vector3(0, 1.3f, 0.2f), new Vector3(2.4f, 2.4f, 1.2f), 50, 0.25f);

            // the service duct the cable falls out of, and a torn hatch under it
            Box("Service Duct", t, new Vector3(1.9f, 3.62f, -0.65f), new Vector3(2.6f, 0.36f, 0.8f), graphite);
            hatch = new GameObject("Hatch Hinge").transform; hatch.SetParent(t, false); hatch.localPosition = CablePivot + new Vector3(-0.2f, 0.0f, 0);
            Box("Hatch", hatch, new Vector3(0.2f, -0.02f, 0), new Vector3(0.4f, 0.03f, 0.4f), Lit(new Color(0.22f, 0.23f, 0.25f), 0.5f, 0.3f));
            // the conduits from the housing up into the dark
            var conduit = Lit(new Color(0.06f, 0.06f, 0.065f), 0.2f, 0.3f);
            Cable(t, Bezier(new Vector3(0.45f, 3.3f, 0.1f), new Vector3(0.6f, 4.2f, 0.4f), new Vector3(1.2f, 4.75f, 1.0f), 12), 0.035f, conduit);
            Cable(t, Bezier(new Vector3(-0.4f, 3.3f, 0.15f), new Vector3(-0.6f, 4.3f, 0.6f), new Vector3(-1.4f, 4.75f, 1.3f), 12), 0.03f, conduit);

            // foreground: an out-of-focus gantry rail across the bottom of the opening shot, a conduit at the right
            // edge of the cable shot
            Piece("ForegroundRail", t, new Vector3(0, 3.02f, -7.5f), new Vector3(1, 0.5f, 0.5f));
            Piece("Conduit", t, new Vector3(2.28f, 0, -2.2f));

            // lights for later: the cable's sparks, the boom's flash in the far fog, a floor fill and a top edge for
            // the floor shots (his face stays dark until the eye lights), a spark that lands beside him
            sparkLight = AddLight(t, "Spark Key", LightType.Point, new Vector3(0.75f, 2.5f, -0.6f), new Color(1f, 0.7f, 0.4f), 0, 3.2f);
            boomLight = AddLight(t, "Boom Flash", LightType.Point, new Vector3(1.2f, 2.4f, 12.5f), new Color(1f, 0.62f, 0.3f), 0, 14f);
            floorFill = AddLight(t, "Floor Fill", LightType.Point, FloorSpot - RollDir * 1.2f + new Vector3(0.9f, 0.9f, 0), StripWhite, 0, 4.5f);
            topEdge = AddLight(t, "Top Edge", LightType.Spot, FloorSpot + new Vector3(0, 2.4f, 0) - RollDir * 0.5f, StripWhite, 0, 4, FloorSpot, 22);
            landSparkLight = AddLight(t, "Spark Glow", LightType.Point, FloorSpot, new Color(1f, 0.55f, 0.2f), 0, 0.7f);

            // post: depth of field (bokeh) and a chromatic aberration spike on the impact
            var volGo = new GameObject("Intro Volume"); volGo.transform.SetParent(t, false);
            introVolume = volGo.AddComponent<Volume>(); introVolume.isGlobal = true; introVolume.priority = 50;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            dof = profile.Add<DepthOfField>(true); dof.mode.Override(DepthOfFieldMode.Bokeh);
            dof.focusDistance.Override(9); dof.focalLength.Override(85); dof.aperture.Override(2.8f);
            chroma = profile.Add<ChromaticAberration>(true); chroma.intensity.Override(0);
            introVolume.sharedProfile = profile;
        }

        void FinishIntro()
        {
            RenderSettings.fog = savedFog; RenderSettings.fogMode = savedFogMode; RenderSettings.fogColor = savedFogColor;
            RenderSettings.fogStartDistance = savedFogStart; RenderSettings.fogEndDistance = savedFogEnd;
            if (introVolume) Destroy(introVolume.sharedProfile);
        }

        // a stasis cradle: the dais, the two emitter rings and the housing; the live one is Rivet's
        void Cradle(Transform t, Vector3 at, bool live)
        {
            var root = new GameObject(live ? "Stasis Cradle" : "Empty Cradle").transform;
            root.SetParent(t, false); root.localPosition = at;
            bool kit = Piece("Dais", root, Vector3.zero);
            if (!kit) Box("Dais", root, new Vector3(0, DaisTop / 2, 0), new Vector3(1.7f, DaisTop, 1.3f), Lit(new Color(0.1f, 0.105f, 0.12f), 0.55f, 0.35f));
            Piece("EmitterRingLow", root, new Vector3(0, BeamBottom, 0));
            Piece("EmitterRingHigh", root, new Vector3(0, BeamTop, 0));
            Piece("Housing", root, new Vector3(0, 2.75f, 0));
            foreach (float y in new[] { BeamBottom, BeamTop })
            {
                var g = Piece("EmitterGlow", root, new Vector3(0, y, 0));
                if (!g) continue;
                var r = g.GetComponent<Renderer>();
                var m = new Material(r.sharedMaterial);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", live ? BeamColor * 2f : Color.black);
                r.sharedMaterial = m;
                if (live) ringGlowMats.Add(m);
            }
        }

        Transform VaultPanel(Transform parent, Vector3 pos, float scale, Quaternion? rot = null)
        {
            var go = Piece("VaultPanel", parent, pos, new Vector3(scale, scale, 1), rot);
            if (go) return go.transform;
            var hex = new GameObject("Vault Panel"); hex.transform.SetParent(parent, false);
            hex.transform.localPosition = pos; hex.transform.localScale = new Vector3(scale, scale, 0.06f); hex.transform.localRotation = rot ?? Quaternion.identity;
            hex.AddComponent<MeshFilter>().sharedMesh = HexPrism();
            hex.AddComponent<MeshRenderer>().sharedMaterial = Lit(new Color(0.15f, 0.16f, 0.18f), 0.45f, 0.28f);
            return hex.transform;
        }

        Lens AddLens(Transform t, Vector3 at, bool rod = false)
        {
            var l = new Lens();
            l.housing = new GameObject("Watcher Lens").transform; l.housing.SetParent(t, false); l.housing.localPosition = at;
            if (!Piece("LensHousing", l.housing, Vector3.zero)) Box("Lens Housing", l.housing, new Vector3(0, 0, -0.08f), new Vector3(0.09f, 0.09f, 0.12f), Lit(new Color(0.1f, 0.105f, 0.12f), 0.55f, 0.35f));
            var glass = Piece("LensGlass", l.housing, Vector3.zero);
            l.glass = Lit(Color.black, 0, 0.9f, Magenta * 3f);
            if (glass) glass.GetComponent<Renderer>().sharedMaterial = l.glass;
            // the pupil: a hot point in the glass that tightens (scales down) as the lens fixes on him
            var pupil = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(pupil.GetComponent<Collider>());
            pupil.name = "Lens Pupil"; pupil.transform.SetParent(l.housing, false);
            pupil.transform.localPosition = new Vector3(0, 0, -0.137f); pupil.transform.localScale = new Vector3(0.02f, 0.02f, 0.008f);
            pupil.GetComponent<Renderer>().sharedMaterial = l.glass;
            l.pupil = pupil.transform;
            l.light = AddLight(l.housing, "Lens Glow", LightType.Point, new Vector3(0, 0, -0.14f), Magenta, 0.25f, 0.8f);
            if (rod) Box("Drop Rod", t, at + new Vector3(0, 1.5f, 0.02f), new Vector3(0.02f, 3.0f, 0.02f), Lit(new Color(0.1f, 0.105f, 0.12f), 0.55f, 0.35f));
            l.rest = l.housing.localRotation;
            lenses.Add(l);
            return l;
        }

        // ---------------- setup ----------------
        void SetupIntroTimeline()
        {
            var t = setRoot.transform;
            introT = prevIntroT = 0; Skipped = false;
            landed1 = landed2 = rollStarted = settled = clumpDone = sparkDone = false; crackShown = 0;
            clumpT = landSparkT = -1; whooshCool = 0; prevTipSpeed = 0; flashRing = 0; chromaKick = 0;
            (tLand1, tLand2, tRollStart, tRollEnd) = Landings(tl);

            // Rivet: dusty from storage, eye and antenna dark, lids shut, aperture closed
            rr = RivetRig.Build(t, rivetModel, new Vector3(0, HangY, 0));
            rivetCore = null; rivetAntenna = null;
            RivetDust.Apply(rr.root, rr.root.rotation, rr.dustMats, eye => { rivetCore = eye; coreBase = eye.HasProperty("_BaseColor") ? eye.GetColor("_BaseColor") : Color.white; }, st => rivetAntenna = st);
            rr.LidOpen = 0; rr.Aperture = 0; rr.CoreTarget = Quaternion.identity; rr.BodyRotation = Quaternion.identity;
            rr.Snap();
            rivetLight = AddLight(rr.root, "Core Light", LightType.Point, new Vector3(0, 0, -0.5f), RivetGame.EyeBlue, 0, 2.5f);
            SetCore(0, RivetGame.EyeBlue);
            rays = RaysQuad(rr.core ? rr.core : rr.root, RivetGame.EyeBlue).transform;
            rivet = rr.root;
            // a tiny magenta glint of the Watcher's lens on his dark lens at the cut to the close-up
            glint = GameObject.CreatePrimitive(PrimitiveType.Quad).transform; Destroy(glint.GetComponent<Collider>());
            glint.name = "Lens Glint"; glint.SetParent(rr.core ? rr.core : rr.root, false);
            glint.localPosition = new Vector3(0.012f, 0.014f, -0.186f); glint.localScale = Vector3.one * 0.016f;
            glintMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(glintMat);
            glintMat.SetTexture("_BaseMap", SoftDot()); glintMat.SetColor("_BaseColor", new Color(Magenta.r, Magenta.g, Magenta.b, 0));
            glint.GetComponent<Renderer>().sharedMaterial = glintMat;

            // the cable, coiled up in the duct until the hatch bursts
            var sheath = Lit(new Color(0.2f, 0.2f, 0.22f), 0.6f, 0.45f); sheath.SetFloat("_Cull", 0);
            var copper = Lit(new Color(0.8f, 0.42f, 0.18f), 0.9f, 0.4f, new Color(1f, 0.45f, 0.1f) * 0.9f); copper.SetFloat("_Cull", 0);
            cable = RopeCable.Create(t, CablePivot, CableLen, sheath, copper);
            cable.sim.Coil(Vector3.zero);
            cable.sim.collide = CableCollide;
            cable.sim.force = CableForce;
            cable.gameObject.SetActive(false);

            // the scrape his roll leaves in the dust on the floor
            scrapeMesh = new Mesh { name = "Scrape" };
            var sg = MeshObj(t, "Scrape", scrapeMesh, Vector3.zero, scrapeMat = LevelEffects.AlphaBlend());
            scrapeMat.SetTexture("_BaseMap", Texture2D.whiteTexture);
            scrapeMat.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.025f, 0.45f));
            sg.SetActive(false);

            rivetPos = new Vector3(0, HangY, 0);
            fade = 1;
            FrameIntro(0, 0);
        }

        Vector3 CableCollide(Vector3 q) => CableCollideAt(q);
        Vector3 CableForce(int i) => CableForceAt(introT, tl["cableDrop"], tl["impact"], i);

        // the intro's cable on its own, for tests: dropped at 'drop', thrown so it slaps the housing at 'hit'
        public static RopeSim NewIntroCable(float drop, float hit, System.Func<float> clock)
        {
            var sim = new RopeSim(CablePivot, CableLen) { collide = CableCollideAt };
            sim.force = i => CableForceAt(clock(), drop, hit, i);
            sim.Coil(CableBurst);
            return sim;
        }
        public static readonly Vector3 CableBurst = new(-0.6f, -4.2f, 0.1f);
        public static float ThrowForce = 16f, ThrowOnset = 0.18f;   // tuned so the first contact lands on the impact cue (CutsceneTests)
        public static Vector3 HousingClosest(Vector3 q) => new(Mathf.Clamp(q.x, HousingMin.x, HousingMax.x), Mathf.Clamp(q.y, HousingMin.y, HousingMax.y), Mathf.Clamp(q.z, HousingMin.z, HousingMax.z));

        // the cable can't pass through the housing, the dais or the floor
        public static Vector3 CableCollideAt(Vector3 q)
        {
            const float r = 0.03f;
            if (q.y < r) q.y = r;
            var lo = HousingMin - Vector3.one * r; var hi = HousingMax + Vector3.one * r;
            if (q.x > lo.x && q.x < hi.x && q.y > lo.y && q.y < hi.y && q.z > lo.z && q.z < hi.z)
            {
                // out through the nearest face
                float[] d = { q.x - lo.x, hi.x - q.x, q.y - lo.y, hi.y - q.y, q.z - lo.z, hi.z - q.z };
                int best = 0; for (int i = 1; i < 6; i++) if (d[i] < d[best]) best = i;
                switch (best) { case 0: q.x = lo.x; break; case 1: q.x = hi.x; break; case 2: q.y = lo.y; break; case 3: q.y = hi.y; break; case 4: q.z = lo.z; break; default: q.z = hi.z; break; }
            }
            if (Mathf.Abs(q.x) < 0.85f + r && Mathf.Abs(q.z) < 0.65f + r && q.y < DaisTop + r) q.y = DaisTop + r;
            // Rivet, hanging in the beam (the cable is far from there by the time he drops)
            var fromHim = q - new Vector3(0, HangY, 0);
            if (fromHim.sqrMagnitude < (RivetR + 0.07f) * (RivetR + 0.07f)) q = new Vector3(0, HangY, 0) + fromHim.normalized * (RivetR + 0.07f);
            return q;
        }

        // the choreography: as it pays out the cable is thrown left, so its first swing slaps the housing at 8.0
        public static Vector3 CableForceAt(float t, float drop, float hit, int i)
        {
            float u = i / (float)(RopeSim.Count - 1);
            if (t < drop || t > hit + 0.05f) return Vector3.zero;
            float k = Mathf.Clamp01((t - drop - ThrowOnset) / 0.35f);
            return new Vector3(-ThrowForce * k * Mathf.Sqrt(u), 0, 0);
        }

        // ---------------- per frame ----------------
        void AnimateIntroTimeline(float dt)
        {
            prevIntroT = introT; introT += dt;
            float t = introT;
            var root = setRoot.transform;
            Sounds(t);

            // ---- the tremor: the far boom, the crack, the loose panel, falling grit and chips ----
            float sinceBoom = t - tl["boomFlash"];
            boomLight.intensity = sinceBoom < 0 ? 0 : 30f * Mathf.Exp(-sinceBoom * 7) * (sinceBoom < 0.05f ? sinceBoom / 0.05f : 1);
            if (AtCue("crack")) Grit(root);
            float sinceCrack = t - tl["crack"];
            while (sinceCrack >= 0 && crackShown < crackPath.Count && sinceCrack >= crackShown * 0.05f)
            {
                var (a, b) = crackPath[crackShown++];
                var d = b - a;
                Shot(Box("Crack", root, (a + b) / 2, new Vector3(d.magnitude, 0.014f, 0.01f), Lit(new Color(0.01f, 0.01f, 0.012f), 0, 0.05f), new Vector3(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg)));
                Puff(root, b + new Vector3(0, 0, -0.03f), 10);
            }
            if (hangingPanel)
            {
                float u = t - tl["panelTilt"];
                // tilts 4 degrees forward with a small bounce, and hangs there
                float ang = u < 0 ? 0 : 4 * (1 - Mathf.Exp(-u * 9) * Mathf.Cos(u * 22));
                hangingPanel.localRotation = Quaternion.Euler(-ang, 0, 0);
            }
            if (AtCue("crack")) for (int k = 0; k < 8; k++) SpawnChunk(root, k);
            UpdateChunks(dt);

            // ---- the cable ----
            float drop = tl["cableDrop"];
            if (t >= drop && !cable.gameObject.activeSelf)
            {
                cable.gameObject.SetActive(true);
                cable.sim.Coil(CableBurst);   // bursting out of the duct
            }
            hatch.localRotation = Quaternion.Euler(0, 0, -100 * EaseOut((t - drop) / 0.12f));
            if (cable.gameObject.activeSelf)
            {
                cable.sim.anchor = CablePivot;
                cable.sim.Advance(dt);
                var tip = cable.sim.Tip;
                float tipSpeed = cable.sim.Velocity(RopeSim.Count - 1).magnitude;
                // the tip trails sparks while it moves fast, and showers them as it reverses
                if (tipSpeed > 2.2f && Random.value < dt * 8) SparkBurst(root, tip, 3, 6);
                bool reversal = prevTipSpeed > 1.6f && tipSpeed < prevTipSpeed * 0.55f && t > drop + 0.3f;
                if (reversal) { SparkBurst(root, tip, 8, 14); sparkLight.intensity = Mathf.Max(sparkLight.intensity, 3); }
                whooshCool -= dt;
                if (tipSpeed > 3f && prevTipSpeed <= 3f && whooshCool <= 0 && t < 12.8f) { audioFx?.Play("introWhoosh", Mathf.Clamp01(tipSpeed / 7f)); whooshCool = 0.35f; }
                prevTipSpeed = tipSpeed;
                if (t < 12.8f) sparkLight.transform.localPosition = Vector3.Lerp(sparkLight.transform.localPosition, tip + new Vector3(0.1f, -0.1f, -0.25f), 0.5f);
            }
            if (AtCue("impact"))
            {
                // the cable slaps the housing: a burst of 40-60 sparks with trails, some bouncing on the dais, a white
                // flash on the ring, a chromatic aberration spike
                var hit = ClosestOnHousing();
                ImpactSparks(root, hit);
                sparkLight.transform.localPosition = hit + new Vector3(0.25f, -0.3f, -0.3f);
                sparkLight.intensity = 6;
                flashRing = 2 / 60f; chromaKick = 0.4f;
            }
            sparkLight.intensity = Mathf.MoveTowards(sparkLight.intensity, t > drop && t < 10.15f ? 0.6f : 0, dt * 18);
            if (t > tl["impact"] && t < tl["beamDeath"] && Random.value < dt * 2.2f) { SparkBurst(root, ClosestOnHousing(), 6, 12); sparkLight.intensity = Random.Range(4f, 6f); }   // 4-6 per burst, keying him from the right

            // ---- the beam: steady, stuttering after the tremor, shorted after the impact, a death surge, then dead ----
            float beam, death = tl["beamDeath"];
            if (t < tl["shake1"]) beam = 0.92f + 0.08f * Mathf.Sin(t * 2 * Mathf.PI * 0.13f * 3);
            else if (t < tl["impact"]) beam = Mathf.PerlinNoise(t * 14, 5) > 0.42f ? 0.85f : 0.4f;
            else if (t < death) beam = (Mathf.PerlinNoise(t * 22, 2) > 0.5f ? 0.7f : 0.15f) * Mathf.Lerp(1, 0.6f, (t - tl["impact"]) / (death - tl["impact"]));
            else if (t < death + 0.12f) beam = 1.35f;      // the surge to full: the death pop
            else beam = 0;
            SetBeam(beam);
            flashRing -= dt;
            bool shorted = t > tl["impact"] && t < death;
            foreach (var m in ringGlowMats)
                m.SetColor("_EmissionColor", flashRing > 0 ? Color.white * 9 : shorted ? BeamColor * (Random.value < 0.35f ? 2.5f : 0.05f) : BeamColor * (0.05f + 2.2f * Mathf.Clamp01(beam)));

            // ---- Rivet ----
            AnimateRivet(t, dt, root);

            // ---- the eye: black, two blips, catches blue as the aperture opens (capped, so it never blows out) ----
            float b1 = tl["blip1"], b2 = tl["blip2"], ec = tl["eyeCatch"];
            float eye = 0;
            if (t >= b1 && t < b1 + 0.08f) eye = 0.35f;
            else if (t >= b2 && t < b2 + 0.08f) eye = 0.6f;
            else if (t >= ec) eye = Mathf.Lerp(0.15f, 1f, Smoother((t - ec) / 0.35f));
            SetCore(eye * 0.45f, RivetGame.EyeBlue);
            if (rivetLight) rivetLight.intensity *= t >= 15f ? 0.2f : 1;
            // the antenna light comes on two frames after the eye catches, with a small flick
            if (rivetAntenna) rivetAntenna.SetColor("_EmissionColor", t >= ec + 2 / 60f ? RivetGame.EyeBlue * Mathf.Lerp(0.3f, 3f, eye * 0.45f) : Color.black);
            if (At(ec + 2 / 60f)) rr.FlickAntenna(-260);
            rays.gameObject.SetActive(t > ec + 0.3f);
            rays.localRotation = Quaternion.Euler(0, 0, t * 8);
            raysMat.SetColor("_BaseColor", new Color(RivetGame.EyeBlue.r, RivetGame.EyeBlue.g, RivetGame.EyeBlue.b, Mathf.Clamp01((t - ec - 0.3f) * 1.5f) * 0.12f));
            float rf = tl["reflection"];
            glintMat.SetColor("_BaseColor", new Color(Magenta.r, Magenta.g, Magenta.b, t >= rf && t < b1 + 0.1f ? 0.55f * Mathf.Clamp01((t - rf) / 0.1f) : 0));

            // ---- lenses ----
            Lenses(t);

            // ---- strip light, alarm, fills ----
            float strip = t < tl["shake1"] ? 1 : Mathf.PerlinNoise(t * 9, 1) > 0.42f ? 1 : 0.08f;
            if (t > death && t < death + 0.72f) strip = 0;   // the dark beat
            stripMat.SetColor("_EmissionColor", StripWhite * 2f * strip);
            stripSpot.intensity = (t >= 12.8f ? 0 : 1.2f) * strip;
            float alarmT = t - tl["alarm"];
            float alarm = alarmT < 0 ? 0 : Mathf.Pow(0.5f + 0.5f * Mathf.Sin(alarmT * Mathf.PI * 2 * 1.2f - Mathf.PI / 2), 2);
            if (t > death && t < death + 0.72f) alarm = 0;
            alarmMat.SetColor("_EmissionColor", Emergency * 2.6f * alarm);
            if (t >= 12.8f)
            {
                // the floor shots: a red alarm rim from back left up to 2.5 a pulse, the strip light's top edge, a cold
                // floor fill fading from 1.6 to about 0.6; his face dark until the eye lights
                var right = Vector3.Cross(Vector3.up, -RollDir);
                emergencyLight.transform.localPosition = FloorSpot - RollDir * 0.9f - right * 0.7f + Vector3.up * 0.45f;
                emergencyLight.range = 2.2f;
                emergencyLight.intensity = 2.5f * alarm;
                floorFill.intensity = Mathf.Lerp(1.6f, 0.6f, Smoother((t - 12.8f) / 2.2f));
                topEdge.intensity = 2.2f * strip;
            }
            else
            {
                emergencyLight.intensity = 1.8f * alarm;
                floorFill.intensity = t < death + 0.72f ? 0 : 1.6f;
                topEdge.intensity = 0;
            }

            // ---- shot 5's micro-events: a clump of dust slides off him, a spark lands beside him ----
            if (AtCue("clumpSlide")) StartClump(root);
            UpdateClump(t, dt, root);
            if (AtCue("sparkLand")) StartLandSpark(root);
            UpdateLandSpark(dt);

            FrameIntro(t, dt);
        }

        // ---------------- Rivet's motion ----------------
        void AnimateRivet(float t, float dt, Transform root)
        {
            float rise = tl["rise"], drop = tl["drop"], s1 = tl["shake1"];
            var pos = new Vector3(0, HangY, 0);
            var drift = Quaternion.identity;
            if (t < drop)
            {
                // the hang: a slow drift, yaw +/-8 degrees at 0.13 Hz and roll +/-3 at 0.21 Hz, out of phase; level core
                drift = Quaternion.Euler(0, 8 * Mathf.Sin(t * Mathf.PI * 2 * 0.13f), 3 * Mathf.Sin(t * Mathf.PI * 2 * 0.21f + 1.7f));
                pos.y += 0.01f * Mathf.Sin(t * 0.9f);
                float sh = ShakeAt(t);
                if (t > s1 && t < tl["beamDeath"])
                {
                    // the tremor rattles him in the beam: the antenna chatters, the core counter-rotates
                    pos += new Vector3(Mathf.PerlinNoise(t * 23, 3) - 0.5f, Mathf.PerlinNoise(4, t * 19) - 0.5f, 0) * 0.025f * sh;
                    rr.KickCore(new Vector3(0, 0, -(Mathf.PerlinNoise(t * 17, 8) - 0.5f) * 30 * sh * dt * 4));
                }
                if (t >= rise)
                {
                    // anticipation: he rises 2 cm over 0.15 s and the lids twitch, then falls
                    pos.y += 0.02f * EaseOut((t - rise) / 0.15f);
                    rr.LidOpen = Mathf.Sin(Mathf.Clamp01((t - rise) / 0.15f) * Mathf.PI) * 0.12f;
                }
                rr.root.localRotation = drift;
                rr.BodyRotation = Quaternion.identity;
                rr.CoreTarget = Quaternion.identity;
            }
            else
            {
                rr.LidOpen = 0;
                rr.root.localRotation = Quaternion.Slerp(rr.root.localRotation, Quaternion.identity, 1 - Mathf.Exp(-dt * 8));
                var spinAxis = Vector3.Cross(Vector3.up, RollDir);
                float y0 = HangY + 0.02f;
                if (t < tLand1)
                {
                    // the fall, g = 6: he tumbles, the tumble easing in
                    float ft = t - drop;
                    pos = new Vector3(0, y0 - 0.5f * FallG * ft * ft, 0);
                    float u = ft / FallTime;
                    rr.BodyRotation = Quaternion.AngleAxis(-55 * u * u, spinAxis) * Quaternion.AngleAxis(20 * u * u, RollDir);
                }
                else if (t < tLand2)
                {
                    if (!landed1) Land1(root);
                    // bouncing the instant he hits: up 1.4 m/s and out along RollDir, spinning from the friction
                    float ht = t - tLand1;
                    pos = BounceAt(ht);
                    rr.BodyRotation = Quaternion.AngleAxis(-BounceOut * ht / RivetR * Mathf.Rad2Deg * 0.8f, spinAxis) * BodyAtLand();
                }
                else
                {
                    if (!landed1) Land1(root);
                    if (!landed2) Land2(root);
                    float dTick = BounceOut * BounceFlight;
                    float dist, spin;
                    if (t < tRollStart)
                    {
                        float ht = t - tLand2;
                        dist = dTick + TickOut * ht;
                        pos.y = RivetR + TickUp * ht - 0.5f * FallG * ht * ht;
                    }
                    else
                    {
                        if (!rollStarted) { rollStarted = true; audioFx?.Play("introRoll"); }
                        float rt = Mathf.Min(t, tRollEnd) - tRollStart;
                        dist = dTick + TickOut * (tRollStart - tLand2) + RollV0 * rt - 0.5f * RollDecel * rt * rt;
                        pos.y = RivetR;
                        if (t >= tRollEnd && !settled) { settled = true; audioFx?.Play("introSettle"); Dust(root, FloorSpot + new Vector3(0, -0.16f, 0), 10); }
                    }
                    var flat = RollDir * dist;
                    pos.x = flat.x; pos.z = flat.z;
                    spin = BounceOut * BounceFlight / RivetR * Mathf.Rad2Deg * 0.8f + (dist - dTick) / RivetR * Mathf.Rad2Deg;
                    var rolled = Quaternion.AngleAxis(-spin, spinAxis) * BodyAtLand();
                    // a 2 Hz wobble about his off-centre mass, decaying over 1.2 s once he stops; during the roll it rides on it
                    float since = t - tRollEnd;
                    float wob = since < 0 ? 3 * Mathf.Sin((t - tRollStart) * Mathf.PI * 4) : 6 * Mathf.Sin(since * Mathf.PI * 4) * Mathf.Exp(-since * 3);
                    // in the last half second of the roll he settles upright, band level and lined up with the face plate
                    var rest = Quaternion.LookRotation(-FaceDir, Vector3.up);
                    float up = Smoother((t - (tRollEnd - 0.5f)) / 0.5f);
                    rr.BodyRotation = Quaternion.AngleAxis(wob, RollDir) * Quaternion.Slerp(rolled, rest, up);
                    // the scrape line through the dust behind him
                    UpdateScrape(Mathf.Max(dTick, dist));
                }
                // the core: upright, turning to rest 15 degrees off the camera axis; the wake-up looks later
                rr.CoreTarget = CoreLook(t);
            }
            rr.root.localPosition = pos;
            rivetPos = pos;
            trail.Add((t, pos));
            while (trail.Count > 2 && trail[1].t < t - 0.2f) trail.RemoveAt(0);

            // the lids and the aperture in the close-up
            float b1 = tl["blip1"], b2 = tl["blip2"], ec = tl["eyeCatch"], ll = tl["lookLeft"], lr = tl["lookRight"];
            if (t >= b1)
            {
                float lid = 0;
                if (t < b1 + 0.2f) lid = 0.15f * Mathf.Sin(Mathf.Clamp01((t - b1) / 0.2f) * Mathf.PI);     // cracks to 15%, closes
                else if (t >= b2 && t < ec) lid = 0.3f * EaseOut((t - b2) / 0.1f);                        // opens to 30%
                else if (t >= ec)
                {
                    float u = (t - ec) / 0.25f;                                                           // 100% over 0.25 s, 5% overshoot
                    lid = u < 1 ? Mathf.Lerp(0.3f, 1.05f, EaseOut(u)) : Mathf.Lerp(1.05f, 1f, Mathf.Clamp01((u - 1) * 2));
                    if (t >= ll && t < lr) lid = Mathf.Lerp(1f, 0.7f, Smoother((t - ll) / 0.2f));            // narrows as he looks left
                    else if (t >= lr) lid = Mathf.Lerp(0.7f, 1.0f, EaseOut((t - lr) / 0.15f));             // and opens fully as he snaps right
                }
                rr.LidOpen = lid;
            }
            rr.Aperture = t < ec ? 0 : Smoother((t - ec) / 0.3f);
            rr.Tick(dt);
        }

        Quaternion bodyAtLand = Quaternion.identity;
        Quaternion BodyAtLand() => bodyAtLand;

        Quaternion CoreLook(float t)
        {
            float ll = tl["lookLeft"], lr = tl["lookRight"];
            float yaw = 0;
            if (t >= ll && t < lr) yaw = -20 * Smoother((t - ll) / 0.2f);                                // turns 20 degrees left toward the lens
            else if (t >= lr) yaw = Mathf.Lerp(-20, 8, EaseOut((t - lr) / 0.15f));                       // snaps right
            return Quaternion.LookRotation(-(Quaternion.Euler(0, yaw, 0) * FaceDir), Vector3.up);
        }

        void Land1(Transform root)
        {
            landed1 = true;
            bodyAtLand = rr.BodyRotation;
            rr.Contact();
            rr.KickCore(new Vector3(4, 0, -3));
            audioFx?.Play("introClang");
            DustRing(root, new Vector3(0, DaisTop + 0.01f, 0));
        }

        void Land2(Transform root)
        {
            landed2 = true;
            rr.Contact();
            rr.KickCore(new Vector3(2, 1, 0));
            audioFx?.Play("introHop");
            Dust(root, RollDir * (BounceOut * BounceFlight) + new Vector3(0, 0.02f, 0), 14);
            scrapeMesh.Clear();
        }

        void UpdateScrape(float dist)
        {
            float start = BounceOut * BounceFlight;
            if (dist <= start + 0.01f) return;
            var right = Vector3.Cross(Vector3.up, RollDir) * 0.012f;
            const int n = 16;
            var v = new Vector3[(n + 1) * 2]; var tri = new int[n * 6];
            for (int i = 0; i <= n; i++)
            {
                var c = RollDir * Mathf.Lerp(start, dist, i / (float)n) + new Vector3(0, 0.003f, 0);
                v[i * 2] = c - right; v[i * 2 + 1] = c + right;
                if (i < n) { int k = i * 6, a = i * 2; tri[k] = a; tri[k + 1] = a + 2; tri[k + 2] = a + 1; tri[k + 3] = a + 1; tri[k + 4] = a + 2; tri[k + 5] = a + 3; }
            }
            scrapeMesh.Clear(); scrapeMesh.vertices = v; scrapeMesh.triangles = tri; scrapeMesh.RecalculateBounds();
            scrapeMat.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.025f, 0.45f));
            var go = setRoot.transform.Find("Scrape"); if (go) go.gameObject.SetActive(true);
        }

        // ---------------- lenses ----------------
        void Lenses(float t)
        {
            float turn = tl["lensTurn"], death = tl["beamDeath"];
            float glow;
            if (t < turn) glow = 0.55f;
            else if (t < tl["shake1"]) glow = 0.7f;
            else if (t < death) glow = Mathf.PerlinNoise(t * 16, 9) > 0.5f ? 1 : 0.1f;
            else glow = 0.75f + 0.1f * Mathf.Sin(t * 0.8f);
            var me = setRoot.transform.TransformPoint(rivetPos);
            foreach (var l in lenses)
            {
                float g = glow;
                if (l == nearLens)
                {
                    // the nearest housing turns 12 degrees toward him at 2.6 (0.5 s, easing out) and its iris tightens;
                    // from the drop it tracks him down
                    var toHim = Quaternion.LookRotation(-(me - l.housing.position), Vector3.up);
                    var turned = Quaternion.RotateTowards(setRoot.transform.rotation * l.rest, toHim, 12);
                    float u = EaseOut((t - turn) / 0.5f);
                    var target = t < tl["drop"] ? Quaternion.Slerp(setRoot.transform.rotation * l.rest, turned, u) : toHim;
                    l.housing.rotation = t < tl["drop"] ? target : Quaternion.Slerp(l.housing.rotation, target, 1 - Mathf.Exp(-Time.deltaTime * 14));
                    float iris = Mathf.Lerp(1f, 0.55f, u);
                    if (t > 8.6f && t < 9.0f) iris = Mathf.PerlinNoise(t * 9, 2) > 0.5f ? 0.4f : 0.85f;        // the insert: the iris snapping focus
                    l.pupil.localScale = new Vector3(0.02f, 0.02f, 0.008f) * iris;
                    g = Mathf.Max(g, Mathf.Lerp(0.55f, 1.1f, u));
                }
                else if (t >= death + 0.12f && t > tl["drop"])
                {
                    // the rest follow him too once he's down, slowly
                    var toHim = Quaternion.LookRotation(-(me - l.housing.position), Vector3.up);
                    l.housing.rotation = Quaternion.RotateTowards(l.housing.rotation, Quaternion.Slerp(setRoot.transform.rotation * l.rest, toHim, 0.5f), Time.deltaTime * 20);
                }
                l.glass.SetColor("_EmissionColor", Magenta * (0.1f + 3f * g));
                l.light.intensity = 0.3f * g;
            }
        }

        // ---------------- camera ----------------
        float ShakeAt(float t)
        {
            float s = 0;
            float a = t - tl["shake1"];
            if (a >= 0) s = a < 0.15f ? a / 0.15f : a < 0.55f ? Mathf.Lerp(1, 0.45f, (a - 0.15f) / 0.4f) : 0.45f * Mathf.Exp(-(a - 0.55f) * 1.2f);   // spike, partial decay
            float b = t - tl["shake2"];
            if (b >= 0) s = Mathf.Max(s, b < 0.12f ? 0.7f * b / 0.12f : 0.7f * Mathf.Exp(-(b - 0.12f) * 0.9f));                                  // the smaller second hit, long decay
            if (t > tl["boomFlash"] + 0.2f && t < tl["shake1"]) s = 0.05f;
            return s;
        }

        void FrameIntro(float t, float dt)
        {
            int si = tl.ShotAt(t);
            var shot = tl.shots[si];
            IntroTimeline.Sample(shot, t, out var pos, out var look, out var fov);
            var anchorLook = look;
            if (shot.anchor == IntroTimeline.Anchor.Rivet)
            {
                var lagged = LaggedRivet(t - shot.lookLag);
                look = lagged + anchorLook;
            }
            else if (shot.anchor == IntroTimeline.Anchor.FaceAxis)
            {
                var axis = RollDir; var side = Vector3.Cross(Vector3.up, axis);
                pos = FloorSpot + side * pos.x + axis * pos.z + new Vector3(0, pos.y - FloorSpot.y, 0);
                look = FloorSpot + anchorLook;
            }
            float s = ShakeAt(t);
            if (landed1) s = Mathf.Max(s, 0.5f * Mathf.Exp(-(t - tLand1) * 9));    // the impact jolt
            float ia = t - tl["impact"];
            if (ia >= 0 && ia < 0.6f) s = Mathf.Max(s, 0.35f * Mathf.Exp(-ia * 8));
            cam.fieldOfView = fov;
            var root = setRoot.transform;
            var rot = Quaternion.LookRotation(root.TransformPoint(look) - root.TransformPoint(pos));
            var hand = Quaternion.Euler(0.15f * Mathf.Sin(t * 4.4f) + s * 1.2f * (Mathf.PerlinNoise(t * 11, 1) * 2 - 1),
                                        0.15f * Mathf.Sin(t * 3.1f + 1) + s * 1.2f * (Mathf.PerlinNoise(1, t * 13) * 2 - 1),
                                        s * 0.8f * (Mathf.PerlinNoise(t * 9, 7) * 2 - 1));
            float ec = tl["eyeCatch"];
            if (t >= ec && t < ec + 0.25f) hand *= Quaternion.Euler(-0.1f * Mathf.Sin((t - ec) / 0.25f * Mathf.PI), 0, 0);   // a 0.1 degree recoil on the catch
            cam.transform.position = root.TransformPoint(pos) + new Vector3(Mathf.PerlinNoise(t * 29, 2) - 0.5f, Mathf.PerlinNoise(3, t * 31) - 0.5f, 0) * 0.04f * s;
            cam.transform.rotation = rot * hand;

            // depth of field: focus on Rivet unless the shot says otherwise; the rack focus to the lens at 14.5
            if (dof)
            {
                float focus = shot.focus > 0 ? shot.focus : Vector3.Distance(cam.transform.position, root.TransformPoint(rivetPos));
                float rf = t - tl["rackFocus"];
                if (rackLens != null && rf >= 0 && rf < 1.0f)
                {
                    float toLens = Vector3.Distance(cam.transform.position, rackLens.housing.position);
                    float k = rf < 0.3f ? Smoother(rf / 0.3f) : rf < 0.6f ? 1 : 1 - Smoother((rf - 0.6f) / 0.3f);
                    focus = Mathf.Lerp(focus, toLens, k);
                }
                dof.focusDistance.value = focus;
                dof.focalLength.value = shot.focalLength;
                dof.aperture.value = shot.aperture;
            }
            if (chroma)
            {
                chromaKick = Mathf.Max(0, chromaKick - dt * (0.4f / 0.3f));
                chroma.intensity.value = chromaKick;
            }
        }

        Vector3 LaggedRivet(float at)
        {
            if (trail.Count == 0) return rivetPos;
            for (int i = trail.Count - 1; i > 0; i--)
                if (trail[i - 1].t <= at)
                {
                    float u = Mathf.InverseLerp(trail[i - 1].t, trail[i].t, at);
                    return Vector3.Lerp(trail[i - 1].p, trail[i].p, u);
                }
            return trail[0].p;
        }

        // ---------------- the beam ----------------
        void SetBeam(float p)
        {
            float q = Mathf.Max(0, p);
            beamMat.SetFloat("_Intensity", 0.9f * q);
            beamFrontMat.SetFloat("_Intensity", 0.14f * q);
            beamGlowMat.SetFloat("_Intensity", 0.12f * q);
            beamCoreMat.SetFloat("_Intensity", 0.6f * q);
            beamLight.intensity = 0.9f * q;
            beamWash.intensity = 6 * Mathf.Min(q, 1.2f);
        }

        Vector3 ClosestOnHousing()
        {
            // where the cable touches the housing (or comes nearest to it)
            var best = cable.sim.p[0]; float bd = float.MaxValue;
            foreach (var q in cable.sim.p)
            {
                var c = new Vector3(Mathf.Clamp(q.x, HousingMin.x, HousingMax.x), Mathf.Clamp(q.y, HousingMin.y, HousingMax.y), Mathf.Clamp(q.z, HousingMin.z, HousingMax.z));
                float d = (c - q).sqrMagnitude;
                if (d < bd) { bd = d; best = (c + q) / 2; }
            }
            return best;
        }

        // ---------------- effects ----------------
        static Material litAlpha;
        // lit, alpha-blended particles (grit, dust): they take the scene's light instead of glowing
        static Material LitAlpha()
        {
            if (litAlpha) return new Material(litAlpha);
            var template = Resources.Load<Material>("RivetMaterials/ParticlesLitAlpha");
            if (template) litAlpha = new Material(template);
            else
            {
                litAlpha = new Material(Shader.Find("Universal Render Pipeline/Particles/Lit"));
                litAlpha.SetFloat("_Surface", 1); litAlpha.SetFloat("_Blend", 0);
                litAlpha.SetOverrideTag("RenderType", "Transparent");
                litAlpha.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); litAlpha.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); litAlpha.SetFloat("_ZWrite", 0);
                litAlpha.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); litAlpha.renderQueue = (int)RenderQueue.Transparent;
            }
            litAlpha.SetTexture("_BaseMap", SoftDot());
            return new Material(litAlpha);
        }

        // grit shaken down from the ceiling: lit and alpha-blended, as fine streaks
        void Grit(Transform parent)
        {
            var go = Shot(new GameObject("Falling Grit")); go.transform.SetParent(parent, false); go.transform.localPosition = new Vector3(0, 4.8f, 0.4f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.startLifetime = 2.4f; main.startSpeed = 0.2f;
            main.gravityModifier = 0.25f; main.maxParticles = 500; main.startSize = new ParticleSystem.MinMaxCurve(0.003f, 0.007f);
            main.startColor = new Color(0.55f, 0.53f, 0.49f, 0.85f);
            main.duration = 3;
            var em = ps.emission; em.rateOverTime = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 260), new Keyframe(0.4f, 200), new Keyframe(1, 60)));
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(5f, 0.1f, 3.2f); sh.rotation = new Vector3(90, 0, 0);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = LitAlpha(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.05f; r.lengthScale = 2.5f;
            ps.Play();
        }

        // a puff of grit where the crack opens
        void Puff(Transform parent, Vector3 at, int count)
        {
            var go = Shot(new GameObject("Grit Puff")); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.duration = 0.2f; main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f); main.gravityModifier = 0.3f; main.maxParticles = count;
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.02f); main.startColor = new Color(0.5f, 0.48f, 0.44f, 0.6f);
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.02f; sh.rotation = new Vector3(0, 180, 0);
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.6f, 1, 1.6f));
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = LitAlpha();
            ps.Play();
        }

        // 6-10 chips of 1-2 cm come down with the grit; each bounces once on the dais or floor with a tick
        void SpawnChunk(Transform parent, int k)
        {
            var r = new System.Random(40 + k);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(go.GetComponent<Collider>());
            go.name = "Chip"; go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3((float)r.NextDouble() * 1.6f - 0.8f, 3.3f + (float)r.NextDouble() * 1.2f, (float)r.NextDouble() * 1.2f - 0.6f);
            go.transform.localScale = Vector3.one * (0.01f + (float)r.NextDouble() * 0.01f);
            go.transform.localRotation = Random.rotation;
            go.GetComponent<Renderer>().sharedMaterial = Lit(new Color(0.22f, 0.22f, 0.23f), 0.3f, 0.2f);
            Shot(go);
            chunks.Add(new Chunk { t = go.transform, v = new Vector3((float)r.NextDouble() - 0.5f, -0.5f - (float)r.NextDouble(), (float)r.NextDouble() - 0.5f) * 0.4f, w = Random.insideUnitSphere * 600 });
        }

        void UpdateChunks(float dt)
        {
            foreach (var c in chunks)
            {
                if (c.resting) continue;
                c.v += Vector3.down * 9.8f * dt;
                var p = c.t.localPosition + c.v * dt;
                float floor = Mathf.Abs(p.x) < 0.85f && Mathf.Abs(p.z) < 0.65f ? DaisTop : 0;
                floor += c.t.localScale.x * 0.5f;
                if (p.y < floor)
                {
                    p.y = floor;
                    if (!c.bounced) { c.bounced = true; c.v = new Vector3(c.v.x * 0.5f + Random.Range(-0.2f, 0.2f), -c.v.y * 0.3f, c.v.z * 0.5f); audioFx?.Play("introTick", Random.Range(0.35f, 0.7f)); }
                    else { c.resting = true; c.v = Vector3.zero; }
                }
                c.t.localPosition = p;
                if (!c.resting) c.t.localRotation = Quaternion.Euler(c.w * dt) * c.t.localRotation;
            }
        }

        // the impact: 40-60 sparks with trails, 0.4-1.2 s, some bouncing and rolling on the dais
        void ImpactSparks(Transform parent, Vector3 at)
        {
            var go = Shot(new GameObject("Impact Sparks")); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.duration = 0.1f; main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 3.4f); main.gravityModifier = 0.8f; main.maxParticles = 80;
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f); main.startColor = new Color(1f, 0.82f, 0.5f, 1);
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0, 40, 60) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.03f;
            var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.Planes; col.mode = ParticleSystemCollisionMode.Collision3D;
            var plane = new GameObject("Dais Plane").transform; plane.SetParent(parent, false); plane.localPosition = new Vector3(0, DaisTop, 0);
            Shot(plane.gameObject);
            col.SetPlane(0, plane);
            col.bounce = 0.35f; col.dampen = 0.25f; col.lifetimeLoss = 0;
            var tr = ps.trails; tr.enabled = true; tr.lifetime = 0.08f; tr.widthOverTrail = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0)); tr.dieWithParticles = true;
            var col2 = ps.colorOverLifetime; col2.enabled = true;
            var grad = new Gradient(); grad.SetKeys(new[] { new GradientColorKey(new Color(1, 0.95f, 0.8f), 0), new GradientColorKey(new Color(1f, 0.5f, 0.15f), 0.6f), new GradientColorKey(new Color(0.6f, 0.15f, 0.05f), 1) },
                                                  new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
            col2.color = grad;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(mat);
            r.sharedMaterial = mat; r.trailMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play();
        }

        // a one-off shower of sparks (they fall, fade and the emitter goes)
        void SparkBurst(Transform parent, Vector3 at, int min, int max)
        {
            var go = new GameObject("Spark Burst"); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.duration = 0.1f; main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.6f); main.gravityModifier = 0.9f; main.maxParticles = 40;
            main.startSize = new ParticleSystem.MinMaxCurve(0.005f, 0.012f); main.startColor = new Color(1f, 0.78f, 0.45f, 1);
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0, (short)min, (short)max) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.02f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = sparkMat ? sparkMat : (sparkMat = AdditiveMat()); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.03f; r.lengthScale = 1.5f;
            ps.Play();
        }
        Material sparkMat;
        static Material AdditiveMat() { var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(m); return m; }

        // the dust he knocks off the dais: a flat ring spreading out across it
        void DustRing(Transform parent, Vector3 at)
        {
            var go = Shot(new GameObject("Dust Ring")); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.duration = 0.1f; main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.3f); main.gravityModifier = 0; main.maxParticles = 120;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f); main.startColor = new Color(0.54f, 0.52f, 0.47f, 0.4f);
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0, 90) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.12f; sh.rotation = new Vector3(90, 0, 0); sh.radiusThickness = 0;
            var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 0.1f; lim.dampen = 0.08f;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.6f, 1, 2.2f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0, 1) });
            col.color = g;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = LitAlpha();
            ps.Play();
        }

        void StartClump(Transform root)
        {
            if (clumpDone || !rr.body) return;
            clumpDone = true;
            // the dust patch on top of his shell (where it faces up now) goes, and a clump slides off toward the camera side
            var upInBody = rr.body.InverseTransformDirection(setRoot.transform.TransformDirection((Vector3.up + RollDir * 0.35f).normalized));
            clumpT = 0;
            clump = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform; Destroy(clump.GetComponent<Collider>());
            clump.name = "Dust Clump"; clump.SetParent(root, false); clump.localScale = new Vector3(0.035f, 0.014f, 0.03f);
            clump.GetComponent<Renderer>().sharedMaterial = Lit(new Color(0.54f, 0.52f, 0.47f), 0, 0.05f);
            Shot(clump.gameObject);
            clumpDir = upInBody;
            audioFx?.Play("introSlide");
        }
        Vector3 clumpDir;

        void UpdateClump(float t, float dt, Transform root)
        {
            if (clumpT < 0 || !clump) return;
            clumpT += dt;
            const float slide = 0.35f;
            if (clumpT < slide)
            {
                rr.ClearDust(clumpDir, 15 * Smoother(clumpT / slide));
                // slides over the shell from the top toward the camera side
                float a = Mathf.Lerp(20, 80, Smoother(clumpT / slide));
                var dir = Quaternion.AngleAxis(a, Vector3.Cross(RollDir, Vector3.up)) * Vector3.up;
                clump.localPosition = rivetPos + dir * (RivetR + 0.006f);
                clump.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
                clumpVel = Vector3.Cross(Vector3.Cross(RollDir, Vector3.up), dir).normalized * 0.4f;
            }
            else
            {
                clumpVel += Vector3.down * 9.8f * dt;
                var p = clump.localPosition + clumpVel * dt;
                if (p.y < 0.008f) { Dust(root, new Vector3(p.x, 0.01f, p.z), 8); clump.gameObject.SetActive(false); clumpT = -1; return; }
                clump.localPosition = p;
            }
        }

        void StartLandSpark(Transform root)
        {
            if (sparkDone) return;
            sparkDone = true;
            var side = Vector3.Cross(Vector3.up, RollDir);
            landSpark = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform; Destroy(landSpark.GetComponent<Collider>());
            landSpark.name = "Landed Spark"; landSpark.SetParent(root, false); landSpark.localScale = Vector3.one * 0.008f;
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(1f, 0.75f, 0.4f) * 3 };
            landSpark.GetComponent<Renderer>().sharedMaterial = m;
            landSpark.localPosition = FloorSpot + side * 0.1f + RollDir * 0.05f + new Vector3(0, 0.25f, 0);
            Shot(landSpark.gameObject);
            landSparkT = 0;
        }

        void UpdateLandSpark(float dt)
        {
            if (landSparkT < 0 || !landSpark) return;
            landSparkT += dt;
            var side = Vector3.Cross(Vector3.up, RollDir);
            var basePos = FloorSpot + side * 0.1f + RollDir * 0.05f;
            float fallT = 0.22f;
            if (landSparkT < fallT) landSpark.localPosition = basePos + new Vector3(0, 0.25f * (1 - (landSparkT / fallT) * (landSparkT / fallT)) - 0.17f * (landSparkT / fallT), 0) + new Vector3(0, 0.17f, 0) - new Vector3(0, RivetR - 0.005f, 0);
            else
            {
                // skitters 6 cm along the floor and dies
                float u = (landSparkT - fallT) / 0.45f;
                landSpark.localPosition = new Vector3(basePos.x, 0.005f, basePos.z) + side * 0.06f * EaseOut(u) + new Vector3(0, Mathf.Abs(Mathf.Sin(u * 18)) * 0.01f * (1 - u), 0);
                float life = Mathf.Clamp01(1 - u);
                landSpark.localScale = Vector3.one * 0.008f * life;
                if (u >= 1) { landSpark.gameObject.SetActive(false); landSparkT = -1; landSparkLight.intensity = 0; return; }
            }
            if (landSparkT < fallT + 0.02f && landSparkT + dt >= fallT) audioFx?.Play("introTick", 0.5f);
            landSparkLight.transform.localPosition = landSpark.localPosition + new Vector3(0, 0.04f, 0);
            landSparkLight.intensity = 1.6f * Mathf.Clamp01(1 - Mathf.Max(0, landSparkT - fallT) / 0.45f) * (0.8f + 0.2f * Mathf.Sin(landSparkT * 70));   // an orange rim on his shell
        }

        // ---------------- sound ----------------
        void Sounds(float t)
        {
            if (!audioFx) return;
            if (AtCue("vaultBed")) audioFx.Play("introVault");
            if (AtCue("lensTurn")) audioFx.Play("introServo", 0.8f);
            if (AtCue("boomSound")) audioFx.Play("introBoom");
            if (AtCue("shake1")) audioFx.Play("introRumble");
            if (AtCue("shake2")) audioFx.Play("introHit2");
            if (AtCue("alarm")) audioFx.Play("introAlarm");
            if (AtCue("panelTilt")) audioFx.Play("creak", 0.8f);
            if (AtCue("cableDrop")) audioFx.Play("introTear");
            if (AtCue("impact")) audioFx.Play("introImpact");
            if (At(8.6f)) audioFx.Play("introFocus");
            if (AtCue("buzz")) audioFx.Play("introBuzz");
            if (AtCue("beamDeath")) { audioFx.StopAll(); audioFx.Play("introDeathPop"); }   // then true silence
            if (At(tl["beamDeath"] + 0.38f)) audioFx.Play("introTick", 0.25f);                // but a spark ticking
            if (At(12.8f)) audioFx.Play("introFloor");
            if (At(14.2f)) audioFx.Play("creak", 0.45f);
            if (AtCue("blip2")) audioFx.Play("introPowerUp");
            if (AtCue("eyeCatch")) { audioFx.Play("introAperture"); audioFx.Play("introNote"); }
            if (AtCue("lookRight")) audioFx.Play("introChirp");
            if (AtCue("jCut")) audioFx.Play("introVaultAmbience");
        }

        // ---------------- textures and meshes ----------------
        // vault floor plates: a 0.9 m plate with a dark seam round it and a little tonal variation
        static Texture2D floorTex;
        static Texture2D FloorPlates()
        {
            if (floorTex) return floorTex;
            const int n = 128;
            floorTex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "Floor Plates" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float e = Mathf.Min(Mathf.Min(x, n - 1 - x), Mathf.Min(y, n - 1 - y));
                    float seam = e < 1.5f ? 0.15f : e < 3 ? 0.7f : 1;
                    float bolt = 0;
                    foreach (var (bx, by) in new[] { (8, 8), (n - 9, 8), (8, n - 9), (n - 9, n - 9) }) bolt = Mathf.Max(bolt, 1 - Mathf.Clamp01(((x - bx) * (x - bx) + (y - by) * (y - by)) / 9f));
                    float v = seam * (0.92f + 0.08f * Mathf.PerlinNoise(x * 0.05f, y * 0.05f)) + bolt * 0.25f;
                    floorTex.SetPixel(x, y, new Color(v, v, v, 1));
                }
            floorTex.Apply();
            return floorTex;
        }

        // an open cylinder (no caps) standing on its base, with v running up it
        static Mesh OpenCylinder(float r, float h, int segs)
        {
            var v = new Vector3[(segs + 1) * 2]; var n = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var tri = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float a = i * Mathf.PI * 2 / segs; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v[i * 2] = d * r; v[i * 2 + 1] = d * r + Vector3.up * h; n[i * 2] = n[i * 2 + 1] = d;
                uv[i * 2] = new Vector2(i / (float)segs, 0); uv[i * 2 + 1] = new Vector2(i / (float)segs, 1);
                if (i < segs) { int k = i * 6, b = i * 2; tri[k] = b; tri[k + 1] = b + 1; tri[k + 2] = b + 2; tri[k + 3] = b + 2; tri[k + 4] = b + 1; tri[k + 5] = b + 3; }
            }
            var m = new Mesh { name = "Open Cylinder", vertices = v, normals = n, uv = uv, triangles = tri };
            m.RecalculateBounds();
            return m;
        }
    }
}
