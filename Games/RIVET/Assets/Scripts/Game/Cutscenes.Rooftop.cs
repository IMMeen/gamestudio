using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Rivet.Game
{
    // ---------- "The beacon" on the warehouse roof (spec section 8), production pass ----------
    // Cutscene production review (Art Director + 3D Modeler; every change approved by Matt, 2026-10-30, including the
    // end: no fade, it cuts on his drop to Level 17). Times: Resources/RivetIntro/RooftopTimeline (RooftopDefault).
    //  1 Out onto the roof  0.0-3.2   he bumps the stair-house door open (warm light spills, a gust lifts grit and ash),
    //                                 pauses on the threshold, lids narrowed and antenna bent by the wind, and rolls out
    //                                 over the gravel to a short skid at the parapet
    //  2 The city           3.2-7.4   the camera cranes up over his shoulder (80% of the move in 2.5 s, then holds) to a
    //                                 skyline in three layers of ruins, haze, lit smoke and cloud; his face core scans:
    //                                 a fire (a squint), a collapsed tower, the dark
    //  3 The beacon         7.4-10.8  a green beacon punches up in 0.3 s, lighting the cloud's underside; his antenna
    //                                 flicks up, he freezes, his face core turns to it and his body follows
    //  4 His eye            10.8-14.6 two beats: the beacon's light rims him from the right while his eye is still blue;
    //                                 then his aperture closes a little, a slow blink, and his eye turns green from the
    //                                 centre out, the antenna after it; a rack focus from the beacon to his eye
    //  5 He goes            14.6-16.8 he rocks back, then rolls hard for the edge and drops; it cuts to Level 17
    public partial class Cutscenes
    {
        public static float RoofLength => IntroTimeline.Load("RooftopTimeline", IntroTimeline.RooftopDefault).length;
        // v0.13.5 (Matt): the beacon is much further away: the same bearing from the roof, 1.8 times the distance (was 34, -40, 180), a thinner column
        static readonly Vector3 BeaconAt = new(60, -71, 320), RoofMark = new(0.4f, 0.18f, 3.2f), DoorOut = new(-1.62f, 0.18f, -1.5f), DoorIn = new(-2.15f, 0.18f, -1.5f);
        static readonly Vector3 HousePos = new(-2.8f, 0, -1.5f);
        RivetRig roofRig;
        Transform door; Light doorLight, beaconKey, beaconCloud, beaconWash, rimLight;
        Material beaconMat; Transform beaconCol;
        ParticleSystem gust;
        Volume roofVolume; DepthOfField roofDof;
        bool skidded, gustDone;

        void BuildRoofSet()
        {
            var t = setRoot.transform;
            tl = IntroTimeline.Load("RooftopTimeline", IntroTimeline.RooftopDefault);
            LevelLighting.SetAmbient(new Color(0.09f, 0.095f, 0.115f));
            cam.backgroundColor = new Color(0.07f, 0.075f, 0.09f);
            var roofModel = Resources.Load<GameObject>("RivetCity/RoofProps");
            var roofKit = roofModel ? new PropKit(roofModel) : null;
            GameObject Prop(string name, Vector3 at, float yaw = 0) => roofKit?.Spawn(name, t, at, null, Quaternion.Euler(0, yaw, 0));

            // the roof: tar under a scatter of gravel, puddles that catch the sky
            var tar = Lit(new Color(0.12f, 0.12f, 0.125f), 0.05f, 0.25f);
            Box("Roof", t, new Vector3(0.25f, -0.25f, 0), new Vector3(12.5f, 0.5f, 8.2f), tar);
            var gravel = new DeepStorageVisuals.Boxes();
            var rng = new System.Random(77);
            for (int k = 0; k < 900; k++)
            {
                float s = 0.012f + (float)rng.NextDouble() * 0.02f;
                gravel.Box(new Vector3(-5.8f + (float)rng.NextDouble() * 12f, s * 0.35f, -3.9f + (float)rng.NextDouble() * 7.6f), new Vector3(s, s * 0.8f, s * 1.1f));
            }
            gravel.Build("Gravel", t, Lit(new Color(0.27f, 0.26f, 0.25f), 0, 0.15f));
            var wet = Lit(new Color(0.02f, 0.022f, 0.026f), 0.0f, 0.97f);
            foreach (var (at, r) in new[] { (new Vector3(1.4f, 0.004f, 1.0f), 0.65f), (new Vector3(-0.9f, 0.004f, 2.3f), 0.42f) })
                Box("Puddle", t, at, new Vector3(r * 2, 0.004f, r * 1.4f), wet);
            // the parapet round the city side and the right edge, open where he goes over (a fire escape below)
            for (float x = -5.5f; x <= 5.5f; x += 1f) if (!Prop("Parapet", new Vector3(x, 0, 3.97f))) Box("Parapet", t, new Vector3(x, 0.12f, 3.97f), new Vector3(1, 0.25f, 0.25f), Lit(new Color(0.27f, 0.27f, 0.28f), 0, 0.1f));
            for (float z = -3.5f; z <= 1.5f; z += 1f) Prop("Parapet", new Vector3(6.37f, 0, z), 90);
            Box("Fire Escape", t, new Vector3(7.1f, -2.4f, 3.0f), new Vector3(1.2f, 0.06f, 1.6f), Lit(new Color(0.15f, 0.12f, 0.1f), 0.6f, 0.3f));
            // the stair house he comes out of, its door, the tank, pipes and the mast
            if (!Prop("StairHouse", HousePos)) Box("Stair House", t, HousePos + new Vector3(0, 1.1f, 0), new Vector3(1.8f, 2.2f, 1.8f), Lit(new Color(0.22f, 0.22f, 0.23f), 0, 0.05f));
            var hinge = new GameObject("Door Hinge").transform; hinge.SetParent(t, false); hinge.localPosition = HousePos + new Vector3(0.9f, 0, -0.29f);
            door = hinge;
            if (roofKit != null) roofKit.Spawn("StairDoor", hinge, Vector3.zero);
            Prop("WaterTank", new Vector3(3.6f, 0, -2.0f));
            Prop("PipeRun", new Vector3(-0.8f, 0, -3.4f));
            Prop("AntennaMast", new Vector3(-4.6f, 0, 1.6f));
            doorLight = AddLight(t, "Doorway Light", LightType.Spot, HousePos + new Vector3(0.3f, 0.7f, 0), new Color(1f, 0.62f, 0.32f), 0, 4, HousePos + new Vector3(2.5f, 0, 0.3f), 65);
            doorLight.shadows = LightShadows.Soft;
            gust = Gust(t, HousePos + new Vector3(1.4f, 0.1f, 0));

            // hazy moonlight from behind the city
            var moon = AddLight(t, "Moon", LightType.Directional, Vector3.zero, new Color(0.55f, 0.6f, 0.72f), 0.5f, 0);
            var cityFill = AddLight(t, "City Fill", LightType.Directional, Vector3.zero, new Color(0.42f, 0.4f, 0.45f), 0.22f, 0);   // the ruins' faces toward him, just readable
            cityFill.transform.rotation = Quaternion.Euler(18, 15, 0);
            moon.transform.rotation = Quaternion.Euler(25, 200, 0);
            moon.shadows = LightShadows.Soft; moon.shadowStrength = 0.7f;
            var skyMat = Unlit(Color.white); skyMat.SetTexture("_BaseMap", SkyTexture());
            foreach (float z in new[] { 400f, -150f })   // (v0.13.5: the sky behind the city moved back from 200 to 400, so it stays behind the beacon)
            {
                var sky = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(sky.GetComponent<Collider>());
                sky.name = "Sky"; sky.transform.SetParent(t, false);
                float sk = z > 0 ? 2f : 1f; sky.transform.localPosition = new Vector3(0, 30 * sk, z); sky.transform.localScale = new Vector3(520 * sk, 160 * sk, 1);
                if (z < 0) sky.transform.localRotation = Quaternion.Euler(0, 180, 0);
                sky.GetComponent<Renderer>().sharedMaterial = skyMat;
            }

            // the skyline: the Destroyed Buildings pack in three depth layers with haze between them
            Skyline(t);
            var hazeTex = HazeTexture();
            foreach (var (z, a) in new[] { (50f, 0.2f), (88f, 0.28f), (140f, 0.36f), (190f, 0.42f), (-38f, 0.25f), (-75f, 0.35f) })
            {
                var haze = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(haze.GetComponent<Collider>());
                haze.name = "City Haze"; haze.transform.SetParent(t, false);
                haze.transform.localPosition = new Vector3(10, -14, z); haze.transform.localScale = new Vector3(340, 60, 1);
                if (z < 0) haze.transform.localRotation = Quaternion.Euler(0, 180, 0);
                var hm = LevelEffects.AlphaBlend(); hm.SetTexture("_BaseMap", hazeTex);
                hm.SetColor("_BaseColor", new Color(0.3f, 0.24f, 0.2f, a));
                haze.GetComponent<Renderer>().sharedMaterial = hm;
            }
            // fires among the ruins, smoke columns lit from below, a cloud layer lit orange by them
            foreach (var f in new[] { new Vector3(-48, -36, 58), new Vector3(30, -34, 92), new Vector3(-12, -36, 120), new Vector3(70, -35, 70) })
            {
                AddLight(t, "Fire Glow", LightType.Point, f + new Vector3(0, 5, -6), new Color(1f, 0.5f, 0.2f), 34, 45);
                AddLight(t, "Smoke Glow", LightType.Point, f + new Vector3(0, 30, 0), new Color(1f, 0.45f, 0.18f), 18, 55);
                Fire(t, f);
                LitSmoke(t, f + new Vector3(0, 6, 4));
            }
            Clouds(t);
            Ash(t);

            // the beacon: a soft-edged column (Rivet/Stasis Beam), and the green light it throws
            var beamShader = Resources.Load<Shader>("RivetShaders/RivetBeam");
            beaconMat = new Material(beamShader ? beamShader : Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            beaconMat.SetColor("_Color", BeaconGreen); beaconMat.SetFloat("_Intensity", 0); beaconMat.SetFloat("_EdgePower", 2.4f);
            beaconMat.SetTexture("_BandTex", EnergyBands()); beaconMat.SetFloat("_BandAmount", 0.25f); beaconMat.SetFloat("_EndFade", 0.1f);   // the foot dissolves into the haze
            beaconCol = MeshObj(t, "Beacon", OpenCylinder(2.4f, 480, 32), BeaconAt, beaconMat).transform;
            beaconCol.localScale = new Vector3(1, 0, 1);
            beaconCloud = AddLight(t, "Beacon Cloud Glow", LightType.Point, new Vector3(34, 18, 170), BeaconGreen, 0, 130)   /* the clouds are where the beacon used to stand: the glow stays under them */;
            beaconWash = AddLight(t, "Beacon Wash", LightType.Directional, Vector3.zero, BeaconGreen, 0, 0);
            beaconWash.transform.rotation = Quaternion.LookRotation(-new Vector3(34, 30, 180).normalized);
            rimLight = AddLight(t, "Beacon Rim", LightType.Spot, RoofMark + new Vector3(1.4f, 0.5f, 1.2f), BeaconGreen, 0, 4, RoofMark, 35);

            // depth of field: the parapet soft in the foreground, the rack focus in the close-up
            var volGo = new GameObject("Roof Volume"); volGo.transform.SetParent(t, false);
            roofVolume = volGo.AddComponent<Volume>(); roofVolume.isGlobal = true; roofVolume.priority = 50;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            roofDof = profile.Add<DepthOfField>(true); roofDof.mode.Override(DepthOfFieldMode.Bokeh);
            roofDof.focusDistance.Override(20); roofDof.focalLength.Override(60); roofDof.aperture.Override(2.8f);
            roofVolume.sharedProfile = profile;
            // the puddles catch the sky: one reflection probe, rendered once
            var probe = new GameObject("Roof Probe").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(t, false); probe.transform.localPosition = new Vector3(0.5f, 1.2f, 1.5f);
            probe.mode = ReflectionProbeMode.Realtime; probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting; probe.size = new Vector3(14, 6, 10);
            probe.farClipPlane = 260; probe.RenderProbe();
        }

        void Skyline(Transform t)
        {
            var art = Resources.Load<CityRuinArt>(CityRuinArt.ResourcePath);
            var city = new GameObject("City").transform; city.SetParent(t, false);
            var rng = new System.Random(2077);
            if (art == null || !art.Complete) { return; }
            // three layers out over the city, and two behind the warehouse (the close-up looks back past him)
            // (z, the tallest a piece may stand in metres from the street 40 m below the roof, spacing): most of the city
            // sits below his eye line, a few towers rise above it, the far rows taller
            var layers = new[] { (art.InBand(CityRuinArt.Band.Near), 62f, 30f, 14f), (art.InBand(CityRuinArt.Band.Far), 105f, 46f, 20f), (art.InBand(CityRuinArt.Band.Far), 165f, 62f, 26f),
                                 (art.InBand(CityRuinArt.Band.Near), -48f, 28f, 16f), (art.InBand(CityRuinArt.Band.Far), -90f, 44f, 22f) };
            foreach (var (pieces, z, tallest, step) in layers)
            {
                if (pieces.Count == 0) continue;
                for (float x = -110; x < 130; x += step + (float)rng.NextDouble() * step * 0.6f)
                {
                    var pc = pieces[rng.Next(pieces.Count)];
                    if (Mathf.Abs(x - BeaconAt.x * z / BeaconAt.z) < 14 && z > 120) continue;   // a clear view down to the beacon's foot
                    var go = Instantiate(pc.prefab, city, false);
                    go.name = pc.name;
                    float yaw = pc.yaw >= 0 ? pc.yaw : rng.Next(4) * 90;
                    go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
                    float s = Mathf.Min(1.2f, tallest / Mathf.Max(1, pc.bounds.size.y)) * (0.7f + (float)rng.NextDouble() * 0.3f);
                    go.transform.localScale = Vector3.one * s;
                    go.transform.localPosition = new Vector3(x, -40 - pc.bounds.min.y * s, z + (float)rng.NextDouble() * 10);
                    foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
                }
            }
        }

        // smoke that takes the fires' light (alpha-blended, lit), rising in slow columns
        void LitSmoke(Transform parent, Vector3 at)
        {
            var go = new GameObject("Smoke Column"); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.prewarm = true; main.startLifetime = 18; main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(5f, 9f); main.maxParticles = 140;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 0.27f, 0.18f, 0.5f), new Color(0.2f, 0.19f, 0.19f, 0.5f));   // lit orange from below
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var em = ps.emission; em.rateOverTime = 7;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 7; sh.radius = 2f; sh.rotation = new Vector3(-90, 0, 0);
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.5f, 1, 2.8f));
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.x = new ParticleSystem.MinMaxCurve(0.5f, 1.1f); vel.y = new ParticleSystem.MinMaxCurve(0, 0); vel.z = new ParticleSystem.MinMaxCurve(0, 0);
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            var m = LitAlpha(); m.SetTexture("_BaseMap", SoftDot());
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = m;
            ps.Play();
        }

        // a broken cloud layer over the city, lit from below by the fires (and, later, the beacon)
        readonly List<Material> clouds = new();
        void Clouds(Transform t)
        {
            clouds.Clear();
            var tex = CloudTexture();
            for (int k = 0; k < 3; k++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
                q.name = "Clouds"; q.transform.SetParent(t, false);
                q.transform.localPosition = new Vector3(10 + k * 15, 48 + k * 8, 150 + k * 30); q.transform.localRotation = Quaternion.Euler(90 - 12, 0, 0);
                q.transform.localScale = new Vector3(320, 160, 1);
                var m = LitAlpha(); m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", new Color(0.26f, 0.17f, 0.13f, 0.6f));   // their undersides lit by the fires
                clouds.Add(m);
                m.SetTextureScale("_BaseMap", new Vector2(2, 1)); m.SetTextureOffset("_BaseMap", new Vector2(k * 0.37f, k * 0.21f));
                q.GetComponent<Renderer>().sharedMaterial = m;
            }
        }

        static Texture2D cloudTex;
        static Texture2D CloudTexture()
        {
            if (cloudTex) return cloudTex;
            const int n = 256;
            cloudTex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "Clouds" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n, f = 0, amp = 0.5f, fr = 4;
                    for (int o = 0; o < 5; o++) { f += amp * (Mathf.PerlinNoise(u * fr + 17 * o, v * fr * 0.6f + 31 * o)); amp *= 0.5f; fr *= 2; }
                    float a = Mathf.Clamp01((f - 0.38f) * 1.3f) * 0.8f;   // soft-edged
                    px[y * n + x] = new Color(1, 1, 1, a);
                }
            cloudTex.SetPixels(px); cloudTex.Apply();
            return cloudTex;
        }

        ParticleSystem Gust(Transform parent, Vector3 at)
        {
            var ps = new GameObject("Gust").AddComponent<ParticleSystem>();
            ps.transform.SetParent(parent, false); ps.transform.localPosition = at;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.duration = 0.4f; main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.2f); main.gravityModifier = 0.05f; main.maxParticles = 120;
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.022f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.5f, 0.48f, 0.45f, 0.9f), new Color(0.75f, 0.72f, 0.68f, 0.7f));
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0, 70), new ParticleSystem.Burst(0.15f, 30) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.6f, 0.1f, 1.2f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.x = new ParticleSystem.MinMaxCurve(0.8f, 1.6f); vel.y = new ParticleSystem.MinMaxCurve(0.2f, 0.7f); vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 1.2f;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = LitAlpha();
            return ps;
        }

        void SetupRoofTimeline()
        {
            var t = setRoot.transform;
            introT = prevIntroT = 0; skidded = false; gustDone = false;
            roofRig = RivetRig.Build(t, rivetModel, DoorIn);
            RivetDust.Apply(roofRig.root, roofRig.root.rotation, null, dusty: false, eye: e => { rivetCore = e; coreBase = e.HasProperty("_BaseColor") ? e.GetColor("_BaseColor") : Color.white; }, status: st => rivetAntenna = st);   // shiny
            rivet = roofRig.root;
            rivetLight = AddLight(roofRig.root, "Core Light", LightType.Point, new Vector3(0, 0, -0.5f), RivetGame.EyeBlue, 0, 2.5f);
            // he comes out facing +X (the roof), then turns to the city (-Z front faces the camera's way: yaw 180 faces +Z)
            roofRig.CoreTarget = Quaternion.Euler(0, -90, 0); roofRig.BodyRotation = Quaternion.Euler(0, -90, 0);
            roofRig.Snap();
            SetCore(0.75f, RivetGame.EyeBlue);
            rays = RaysQuad(roofRig.core ? roofRig.core : roofRig.root, new Color(0.45f, 1f, 0.5f)).transform;
            fade = 1;
            FrameRoof(0, 0);
        }

        // where he is: in the doorway, out over the gravel to the parapet, then hard right off the edge
        Vector3 RoofPos(float t, out float rollDist, out float speed)
        {
            float roll = tl["roll"], skid = tl["skid"], go = tl["go"], drop = tl["drop"];
            Vector3 p; rollDist = 0; speed = 0;
            if (t < tl["doorBump"]) p = DoorIn;
            else if (t < roll)
            {
                float u = Mathf.Clamp01((t - tl["doorBump"]) / 0.45f);
                p = Vector3.Lerp(DoorIn, DoorOut, EaseOut(u));   // nudges the door open and rolls onto the threshold
                rollDist = Vector3.Distance(DoorIn, p);
            }
            else if (t < go)
            {
                float u = Mathf.Clamp01((t - roll) / (skid + 0.35f - roll));
                float k = u < 0.8f ? Smoother(u / 0.8f) * 0.96f : 0.96f + 0.04f * EaseOut((u - 0.8f) / 0.2f);   // a short skid at the end
                p = Vector3.Lerp(DoorOut, RoofMark, k);
                rollDist = Vector3.Distance(DoorIn, DoorOut) + Vector3.Distance(DoorOut, p);
                speed = u < 1 ? 1 : 0;
                // gravel: 0.5 cm bumps at 8 Hz while he rolls
                if (u > 0 && u < 0.85f) p.y += 0.005f * Mathf.Abs(Mathf.Sin((t - roll) * Mathf.PI * 8));
            }
            else
            {
                float u = Mathf.Clamp01((t - go) / (drop - go));
                float x = RoofMark.x + (6.6f - RoofMark.x) * Mathf.Pow(u, 1.6f);
                p = new Vector3(x, RoofMark.y, RoofMark.z);
                rollDist = 100 + x;
                speed = 3;
                if (t > drop) { float f = t - drop; p += new Vector3(3.5f * f, -0.5f * 9.8f * f * f, 0); }
            }
            return p;
        }

        void FrameRoof(float t, float dt)
        {
            Vector3 pos, look; float fov; float focus = 6;
            var him = rivet.localPosition;
            int shot = tl.ShotAt(t);
            if (shot == 0)
            {
                // low on the roof, the door ahead: he bumps it open and rolls past toward the parapet
                pos = new Vector3(0.55f, 0.28f, 0.15f);
                look = Vector3.Lerp(DoorOut + new Vector3(-0.2f, 0.25f, 0), him + new Vector3(0, 0.05f, 0), Smoother((t - tl["doorBump"]) / 0.6f));
                fov = 42; focus = Vector3.Distance(pos, him);
            }
            else if (shot == 1)
            {
                // up over his shoulder to the city: 80% of the move in the first 2.5 s, then holding
                float u = Mathf.Clamp01((t - 3.2f) / 3.4f), k = 1 - Mathf.Pow(1 - u, 2.3f);
                pos = Vector3.Lerp(RoofMark + new Vector3(0.5f, 0.2f, -1.0f), RoofMark + new Vector3(0.65f, 0.42f, -1.6f), k);
                look = Vector3.Lerp(RoofMark + new Vector3(0, 0.3f, 3), new Vector3(10f, -8f, 95f), k);
                fov = 44; focus = 40;
            }
            else if (shot == 2)
            {
                float k = Smoother((t - 7.4f) / 2.6f);
                pos = RoofMark + new Vector3(0.65f, 0.42f, -1.6f) + new Vector3(-0.1f, 0, 0.15f) * k;
                look = Vector3.Lerp(new Vector3(10f, -8f, 95f), new Vector3(32f, 8f, 180f), Smoother((t - 7.7f) / 1.4f));
                fov = 44; focus = 60;
            }
            else if (shot == 3)
            {
                // a three-quarter on his face, the skyline soft behind him, pushing in 50 -> 44
                var face = (new Vector3(BeaconAt.x, 0, BeaconAt.z) - new Vector3(RoofMark.x, 0, RoofMark.z)).normalized;
                var side = Vector3.Cross(Vector3.up, face);
                pos = RoofMark + face * 0.62f - side * 0.55f + new Vector3(0, 0.08f, 0);
                look = RoofMark + new Vector3(0, 0.02f, 0) + side * 0.05f;
                fov = Mathf.Lerp(50, 44, Smoother((t - 10.8f) / 3.8f));
                float rk = Smoother((t - tl["rack"]) / 0.3f);
                focus = Mathf.Lerp(Vector3.Distance(pos, BeaconAt + new Vector3(0, 60, 0)), Vector3.Distance(pos, RoofMark), rk);   // the rack: beacon to eye
            }
            else
            {
                // wide from behind as he goes for the edge
                pos = RoofMark + new Vector3(-1.6f, 1.4f, -3.6f);
                look = Vector3.Lerp(RoofMark + new Vector3(1.0f, 0.2f, 1.0f), new Vector3(Mathf.Min(him.x, 6.4f), 0.1f, him.z + 0.3f), 0.6f);
                fov = 46; focus = Vector3.Distance(pos, him);
            }
            cam.fieldOfView = fov;
            cam.transform.position = setRoot.transform.TransformPoint(pos);
            cam.transform.rotation = Quaternion.LookRotation(setRoot.transform.TransformPoint(look) - cam.transform.position)
                                   * Quaternion.Euler(0.15f * Mathf.Sin(t * 4.4f), 0.15f * Mathf.Sin(t * 3.1f + 1), 0);
            if (roofDof) { roofDof.focusDistance.value = focus; roofDof.focalLength.value = shot == 3 ? 85 : 60; }
        }

        void AnimateRoofTimeline(float dt)
        {
            prevIntroT = introT; introT += dt;
            float t = introT;
            var root = setRoot.transform;
            RoofSounds();

            // ---- the door: bumped open, 70 degrees with a two-frame shudder on its hinge; warm light spills, a gust ----
            float db = tl["doorBump"];
            float swing = t < db ? 0 : 70 * EaseOut((t - db) / 0.35f);
            if (t > db + 0.35f && t < db + 0.35f + 2 / 60f) swing += 3 * Mathf.Sin((t - db - 0.35f) * 60 * Mathf.PI);
            door.localRotation = Quaternion.Euler(0, swing, 0);
            doorLight.intensity = t < db ? 0.15f : Mathf.Lerp(0.15f, 1.3f, EaseOut((t - db) / 0.4f));
            if (!gustDone && t >= db + 0.1f) { gustDone = true; gust.Play(); }

            // ---- Rivet ----
            var p = RoofPos(t, out float dist, out float speed);
            roofRig.root.localPosition = p;
            var dir = t < tl["go"] ? (RoofMark - DoorIn).normalized : Vector3.right;
            var axis = Vector3.Cross(Vector3.up, dir);
            float rolled = dist / RivetRig.Radius * Mathf.Rad2Deg;
            float bodyYaw = Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg;
            // he settles at the parapet facing the city (yaw 180); the body follows the face to the beacon 0.2 s late
            float th = tl["threshold"];
            var bodyRest = Quaternion.Euler(0, 180, 0);
            float turnBody = Smoother((t - tl["turn"] - 0.2f) / 0.5f);
            var faceBeacon = Quaternion.Euler(0, 180 + Mathf.Atan2(BeaconAt.x - RoofMark.x, BeaconAt.z - RoofMark.z) * Mathf.Rad2Deg, 0);
            if (t < tl["skid"] + 0.4f) roofRig.BodyRotation = Quaternion.AngleAxis(-rolled, axis) * Quaternion.Euler(0, bodyYaw, 0);
            else if (t < tl["anticipation"])
            {
                var settled = Quaternion.Slerp(Quaternion.AngleAxis(-rolled, axis) * Quaternion.Euler(0, bodyYaw, 0), bodyRest, Smoother((t - tl["skid"] - 0.4f) / 0.4f));
                roofRig.BodyRotation = Quaternion.Slerp(settled, faceBeacon, turnBody);
            }
            else
            {
                // anticipation: he rocks back 6 degrees, then rolls hard right
                float an = tl["anticipation"], go = tl["go"];
                float rock = t < go ? 6 * Mathf.Sin(Mathf.Clamp01((t - an) / (go - an)) * Mathf.PI * 0.5f) : 6 * (1 - Mathf.Clamp01((t - go) / 0.1f));
                roofRig.BodyRotation = Quaternion.AngleAxis(rock, Vector3.forward) * Quaternion.AngleAxis(-(dist - 100 - RoofMark.x) / RivetRig.Radius * Mathf.Rad2Deg, Vector3.back) * faceBeacon;
            }
            // his face core: forward while he rolls out, a pause on the threshold, the scan, the turn to the beacon
            float yaw = bodyYaw, pitch = 0, lid = 1;
            if (t >= th && t < tl["roll"]) { lid = 0.75f; }
            if (t >= tl["skid"] + 0.4f)
            {
                yaw = Mathf.LerpAngle(bodyYaw, 180, Smoother((t - tl["skid"] - 0.4f) / 0.4f));
                float sf = tl["scanFire"], st = tl["scanTower"], sd = tl["scanDark"];
                if (t >= sf - 0.3f) yaw = Mathf.LerpAngle(yaw, 180 + 26, Smoother((t - sf + 0.3f) / 0.3f));        // a fire, far left
                if (t >= sf && t < sf + 0.4f) lid = 0.72f;                                                         // a squint at it
                if (t >= st - 0.3f) { yaw = Mathf.LerpAngle(180 + 26, 180 - 8, Smoother((t - st + 0.3f) / 0.4f)); pitch = 6 * Smoother((t - st + 0.3f) / 0.4f); }   // a collapsed tower
                if (t >= sd - 0.3f) { yaw = Mathf.LerpAngle(180 - 8, 180 - 34, Smoother((t - sd + 0.3f) / 0.4f)); pitch = 6 - 8 * Smoother((t - sd + 0.3f) / 0.4f); }   // the dark
                float turn = tl["turn"];
                if (t >= turn) { yaw = Mathf.LerpAngle(180 - 34, faceBeacon.eulerAngles.y, Smoother((t - turn) / 0.35f)); pitch = Mathf.Lerp(-2, 4, Smoother((t - turn) / 0.35f)); }
            }
            if (t >= tl["anticipation"]) { yaw = Mathf.LerpAngle(faceBeacon.eulerAngles.y, -90, Smoother((t - tl["anticipation"]) / 0.25f)); pitch = 0; }
            roofRig.CoreTarget = Quaternion.Euler(-pitch, yaw, t >= tl["anticipation"] && t < tl["go"] ? -6 : 0);
            // the antenna: bent 15 degrees in the wind on the threshold, a flick up when the beacon punches up
            roofRig.AntennaBias = new Vector2(0, t >= db && t < tl["skid"] ? 15 * Smoother((t - db) / 0.5f) * (1 - Smoother((t - tl["roll"] - 0.8f) / 0.6f)) : 0);
            if (AtCue("antennaFlick")) roofRig.FlickAntenna(-420);
            if (!skidded && t >= tl["skid"]) { skidded = true; Dust(root, RoofMark + new Vector3(0, -0.16f, 0.1f), 12); }
            // his eye: blue; a slow blink and a slight close of the aperture; then green from the centre out
            float ap = tl["aperture"], bl = tl["blink"], gr = tl["green"];
            if (t >= bl && t < bl + 0.4f) lid = 1 - Mathf.Sin((t - bl) / 0.4f * Mathf.PI);
            roofRig.LidOpen = lid;
            float apert = t < ap ? 1 : t < gr ? Mathf.Lerp(1, 0.72f, Smoother((t - ap) / 0.3f)) : Mathf.Lerp(0.72f, 1, Smoother((t - gr) / 0.5f));
            roofRig.Aperture = apert;
            float green = Smoother((t - gr) / 0.3f);   // v0.13.5: a short ramp (was 0.5 s)
            // and a flare as the green takes him: a fast bell that peaks 0.12 s in, over the lens, the antenna and his light (his aperture keeps its own timing)
            float flare = t < gr ? 0 : Mathf.Exp(-Mathf.Pow((t - gr - 0.12f) / 0.2f, 2)) + 0.25f * Mathf.Exp(-(t - gr) / 0.9f);
            var eyeCol = Color.Lerp(RivetGame.EyeBlue, RivetGame.EyeBeacon, green);
            bool close = tl.ShotAt(t) == 3;
            SetCore(0.85f * (close ? 0.5f : 0.8f) * (1 + 1.8f * flare), eyeCol);   // the flare peaks bright (bloom takes it toward white for a beat) and settles to a clear green
            if (rivetAntenna) rivetAntenna.SetColor("_EmissionColor", (t >= gr + 2 / 60f ? eyeCol : RivetGame.EyeBlue) * 2.4f * (1 + 1.6f * flare));
            if (rivetLight) rivetLight.intensity *= (close ? 0.15f : 0.5f) * (1 + 2.5f * flare);
            rays.gameObject.SetActive(t > gr + 0.1f && t < gr + 1.1f);
            raysMat.SetColor("_BaseColor", new Color(BeaconGreen.r, BeaconGreen.g, BeaconGreen.b, 0.12f * Mathf.Sin(Mathf.Clamp01((t - gr - 0.1f) / 1f) * Mathf.PI)));
            rays.localRotation = Quaternion.Euler(0, 0, t * 10);
            roofRig.Tick(dt);

            // ---- the beacon: up in 0.3 s, pulsing at 0.5 Hz; green under the clouds and faintly over the ruins ----
            float bt = tl["beacon"];
            float rise = t < bt ? 0 : EaseOut((t - bt) / 0.3f);
            float pulse = 0.85f + 0.15f * Mathf.Sin((t - bt) * Mathf.PI);
            beaconCol.localScale = new Vector3(1, rise, 1);
            beaconMat.SetFloat("_Intensity", BeaconPower * rise * pulse);
            beaconCloud.intensity = 60 * rise * pulse;
            foreach (var m in clouds) m.SetColor("_BaseColor", Color.Lerp(new Color(0.26f, 0.17f, 0.13f, 0.6f), new Color(0.12f, 0.4f, 0.2f, 0.65f), 0.6f * rise * pulse));   // the beacon lights them green
            beaconWash.intensity = 0.12f * rise * pulse;
            rimLight.intensity = t < tl["rim"] ? 0 : 2.6f * pulse;

            FrameRoof(t, dt);
        }

        // a clear green (v0.13.5: it read greenish yellow after bloom): almost no red, a little blue, so the tonemapped, bloomed colour stays green
        static readonly Color BeaconGreen = new(0.06f, 1f, 0.2f);
        const float BeaconPower = 1.7f;   // a thin, green column, dimmer than at 180 units (it was 1.4 there, with a wider core)

        void RoofSounds()
        {
            if (!audioFx) return;
            if (At(0.01f)) audioFx.Play("roofWind");
            if (AtCue("doorBump")) audioFx.Play("doorBump");
            if (At(tl["doorBump"] + 0.1f)) audioFx.Play("gust");
            if (AtCue("roll")) audioFx.Play("gravelRoll");
            if (AtCue("skid")) audioFx.Play("skid");
            if (At(3.4f)) audioFx.Play("cityDistant");
            if (AtCue("beacon")) audioFx.Play("beaconTone");
            if (AtCue("green")) audioFx.Play("roofTheme");
            if (AtCue("go")) audioFx.Play("rollOff");
            if (AtCue("drop")) audioFx.Play("dropWhoosh");
        }
    }
}
