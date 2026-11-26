using System;
using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Game
{
    // The Watcher's sentries as the sentries concept sheet v0.1 draws them (Docs/DeepStorage_Sentries_Concept_v0.1.png),
    // built from primitives: ceramic white over graphite, dusty, each looking through a magenta lens. The Roller: a
    // squat black metal dome (Matt) on a tracked chassis with two fat wheels and twin emitters; its charge flares the
    // lens and the emitters, then it spits a short magenta bolt that flies until it hits something. The Sparker: a black metal
    // boomerang with a magenta dome (the Watcher's eye, Matt); its capacitor glows white-blue as it arms; while it locks on, a magenta ring marks the floor where it
    // will dive; its EMP is a white-blue sphere. Sparkers come out of hexagon doors in the back wall (DeepStorageVisuals' doors).
    public class SentryVisuals : MonoBehaviour
    {
        static readonly Color Magenta = DeepStorageVisuals.Magenta, Emp = new(0.6f, 0.8f, 1f);

        Func<RivetSim> sim;
        LevelEffects fx;
        static Material blackDome, pupil, ceramic, graphite, slate, tyre, chevron, chevronDark, beamMat, sightMat, ringMat, burstMat, thruster;

        class RollerView
        {
            public RivetSim.Roller r; public Transform root, dome, wheelF, wheelB; public Material lens, glow; public Light lensLight;
            public Vector3 domeHome; public bool model;
            public Light beamLight; public bool wrecked; public float spin;
        }
        public class SparkerView
        {
            public Transform root, ring, body; public Material lens, belly; public Light light; public Vector2 last; public float t, spin;
        }
        class BurstFx { public Transform t; public Light light; public float age; }
        readonly List<RollerView> rollers = new();
        readonly Dictionary<RivetSim.Sparker, SparkerView> sparkers = new();
        readonly List<BurstFx> bursts = new();

        public static SentryVisuals Build(Transform parent, Func<RivetSim> sim, LevelEffects fx)
        {
            var go = new GameObject("Sentries");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<SentryVisuals>();
            v.sim = sim; v.fx = fx;
            v.rollerModel = Resources.Load<GameObject>(RollerPath);
            MakeMaterials();
            var s = sim();
            foreach (var r in s.rollers) v.rollers.Add(v.BuildRoller(r));
            return v;
        }

        static Material Lit(string name, Color c, float metal, float smooth, Color? emit = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = c };
            m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
            if (emit.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit.Value); }
            return m;
        }

        static Material Additive(Texture2D tex = null)
        {
            var m = LevelEffects.Additive();
            if (tex) m.SetTexture("_BaseMap", tex);
            return m;
        }

        // The Roller model (Tools/Blender/build_roller.py; Matt approved sheet v0.4 without the sigil, 2026-11-03)
        public const string RollerPath = "RivetSentries/Roller";
        GameObject rollerModel;
        const float CollarY = 0.255f;   // the dome's pivot: the collar's top (build_roller.py CZ)

        static void MakeMaterials()
        {
            if (ceramic) return;
            ceramic = Lit("Sentry Ceramic", new Color(0.72f, 0.73f, 0.75f), 0.05f, 0.1f);
            blackDome = Lit("Roller Dome", new Color(0.035f, 0.035f, 0.04f), 0.85f, 0.6f);   // black metal: more menacing (Matt); glossy so it catches the lights
            graphite = Lit("Sentry Graphite", new Color(0.24f, 0.26f, 0.29f), 0.3f, 0.1f);
            slate = Lit("Sentry Slate", new Color(0.16f, 0.16f, 0.2f), 0.3f, 0.1f);
            tyre = Lit("Sentry Tyre", new Color(0.07f, 0.08f, 0.09f), 0, 0.08f);
            chevron = Lit("Sentry Chevron", new Color(0.8f, 0.8f, 0.8f), 0, 0.1f);
            chevronDark = Lit("Sentry Chevron Dark", new Color(0.1f, 0.11f, 0.12f), 0, 0.1f);
            thruster = Lit("Sparker Thruster", Color.black, 0, 0.1f, Emp * 2.5f);
            pupil = Lit("Sparker Pupil", Color.black, 0, 0.9f, Color.Lerp(Magenta, Color.white, 0.5f) * 4f);
            beamMat = Additive(LevelLighting.BeamTexture());
            sightMat = Additive(Dashes());
            ringMat = Additive();
            burstMat = Additive(Glow());
        }

        static GameObject Part(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material m, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale; go.transform.localEulerAngles = euler ?? Vector3.zero;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        // ---------------- Roller ----------------
        // 0.55 u tall and 0.75 u long; built facing +x, mirrored to face its direction. Its origin is on the floor.
        RollerView BuildRoller(RivetSim.Roller r)
        {
            if (rollerModel) return BuildRollerModel(r);
            var v = new RollerView { r = r };
            v.root = new GameObject("Roller").transform;
            v.root.SetParent(transform, false);
            var body = new GameObject("Body").transform; body.SetParent(v.root, false);
            // tracks and wheels
            Part(PrimitiveType.Cube, "Chassis", body, new Vector3(0, 0.2f, 0), new Vector3(0.74f, 0.13f, 0.5f), graphite);
            for (int k = 0; k < 9; k++)
                Part(PrimitiveType.Cube, "Chevron", body, new Vector3(-0.32f + k * 0.08f, 0.2f, -0.252f), new Vector3(0.035f, 0.1f, 0.01f), k % 2 == 0 ? chevron : chevronDark, new Vector3(0, 0, 30));
            v.wheelF = Part(PrimitiveType.Cylinder, "Wheel", body, new Vector3(0.24f, 0.13f, -0.27f), new Vector3(0.26f, 0.05f, 0.26f), tyre, new Vector3(90, 0, 0)).transform;
            v.wheelB = Part(PrimitiveType.Cylinder, "Wheel", body, new Vector3(-0.24f, 0.13f, -0.27f), new Vector3(0.26f, 0.05f, 0.26f), tyre, new Vector3(90, 0, 0)).transform;
            foreach (var w in new[] { v.wheelF, v.wheelB }) Part(PrimitiveType.Cube, "Hub", w, new Vector3(0, -0.6f, 0), new Vector3(0.4f, 0.4f, 0.4f), slate);
            Part(PrimitiveType.Cube, "Deck", body, new Vector3(0, 0.3f, 0), new Vector3(0.58f, 0.08f, 0.44f), slate);
            // the dome, its lens and the twin emitters
            v.dome = new GameObject("Dome").transform; v.dome.SetParent(body, false); v.dome.localPosition = new Vector3(-0.02f, 0.33f, 0);
            Part(PrimitiveType.Sphere, "Shell", v.dome, new Vector3(0, 0.02f, 0), new Vector3(0.5f, 0.42f, 0.44f), blackDome);
            v.lens = Lit("Roller Lens", Color.black, 0, 0.1f, Magenta * 2f);
            Part(PrimitiveType.Cylinder, "Lens Housing", v.dome, new Vector3(0.18f, 0.08f, -0.13f), new Vector3(0.13f, 0.03f, 0.13f), slate, new Vector3(90, 0, 0));
            Part(PrimitiveType.Sphere, "Lens", v.dome, new Vector3(0.18f, 0.08f, -0.16f), new Vector3(0.085f, 0.085f, 0.05f), v.lens);
            foreach (float y in new[] { 0.06f, -0.01f })
            {
                Part(PrimitiveType.Cylinder, "Emitter", v.dome, new Vector3(0.36f, y, -0.04f), new Vector3(0.05f, 0.17f, 0.05f), graphite, new Vector3(0, 0, 90));
                Part(PrimitiveType.Sphere, "Emitter Tip", v.dome, new Vector3(0.53f, y, -0.04f), Vector3.one * 0.04f, v.lens);
            }
            Part(PrimitiveType.Cylinder, "Antenna", v.dome, new Vector3(-0.08f, 0.32f, 0.04f), new Vector3(0.012f, 0.13f, 0.012f), slate, new Vector3(0, 0, 18));
            Part(PrimitiveType.Sphere, "Antenna Tip", v.dome, new Vector3(-0.12f, 0.45f, 0.04f), Vector3.one * 0.03f, v.lens);
            v.lensLight = new GameObject("Lens Light").AddComponent<Light>();
            v.lensLight.transform.SetParent(v.dome, false); v.lensLight.transform.localPosition = new Vector3(0.25f, 0.1f, -1.0f);
            v.lensLight.type = LightType.Point; v.lensLight.color = Magenta; v.lensLight.range = 1.4f; v.lensLight.intensity = 0.6f;
            // a cold rim from above and behind, so the black dome's outline reads against the dark wall
            var rim = new GameObject("Rim Light").AddComponent<Light>();
            rim.transform.SetParent(v.root, false); rim.transform.localPosition = new Vector3(-0.3f, 1.0f, 0.9f);
            rim.type = LightType.Point; rim.color = new Color(0.7f, 0.82f, 1f); rim.range = 1.6f; rim.intensity = 1.6f;

            v.beamLight = new GameObject("Muzzle Light").AddComponent<Light>();
            v.beamLight.transform.SetParent(transform, false);
            v.beamLight.type = LightType.Point; v.beamLight.color = Magenta; v.beamLight.range = 3.5f; v.beamLight.intensity = 0;
            v.domeHome = v.dome.localPosition;
            return v;
        }

        // The modelled Roller: body, wheels (spinning about their hubs), and the dome with its lens and emitters on the
        // collar's pivot, so a Slam caves them together. The lens light is small and just ahead of the lens, so little
        // pink spills on the white shell.
        RollerView BuildRollerModel(RivetSim.Roller r)
        {
            var v = new RollerView { r = r, model = true };
            v.root = new GameObject("Roller").transform;
            v.root.SetParent(transform, false);
            Transform Add(string n, Transform parent)
            {
                var src = rollerModel.transform.Find(n); if (!src) return null;
                var go = Instantiate(src.gameObject, parent, false); go.name = n;
                return go.transform;
            }
            Add("RL_Body", v.root);
            v.wheelF = Add("RL_WheelF", v.root); v.wheelB = Add("RL_WheelB", v.root);
            v.dome = Add("RL_Dome", v.root);
            v.domeHome = v.dome.localPosition;
            foreach (var n in new[] { "RL_Lens", "RL_Emitters", "RL_EmitterGlow" })
            {
                var part = Add(n, v.dome);
                part.localPosition = Vector3.zero;   // same pivot as the dome
                var rd = part.GetComponent<Renderer>();
                if (n == "RL_Lens") foreach (var m in rd.materials) { if (m.name.StartsWith("RL_Lens") && !m.name.StartsWith("RL_LensBack")) v.lens = m; }
                if (n == "RL_EmitterGlow") v.glow = rd.material;
            }
            v.lens ??= Lit("Roller Lens", Color.black, 0, 0.1f, Magenta * 2f);
            v.lensLight = new GameObject("Lens Light").AddComponent<Light>();
            v.lensLight.transform.SetParent(v.dome, false); v.lensLight.transform.localPosition = new Vector3(0.33f, 0.12f, -0.25f);
            v.lensLight.type = LightType.Point; v.lensLight.color = Magenta; v.lensLight.range = 0.9f; v.lensLight.intensity = 0.3f;
            var rim = new GameObject("Rim Light").AddComponent<Light>();   // a cold rim from above and behind, for the silhouette
            rim.transform.SetParent(v.root, false); rim.transform.localPosition = new Vector3(-0.3f, 1.0f, 0.9f);
            rim.type = LightType.Point; rim.color = new Color(0.7f, 0.82f, 1f); rim.range = 1.6f; rim.intensity = 0.9f;
            v.beamLight = new GameObject("Muzzle Light").AddComponent<Light>();
            v.beamLight.transform.SetParent(transform, false);
            v.beamLight.type = LightType.Point; v.beamLight.color = Magenta; v.beamLight.range = 3.5f; v.beamLight.intensity = 0;
            return v;
        }

        void UpdateRoller(RollerView v, float dt)
        {
            var r = v.r;
            v.root.localPosition = RivetSpace.ToWorld(r.x, r.y, -0.05f);
            // the model turns round to face left, so its stencils read the right way from either side; the primitives mirror
            if (v.model) v.root.localRotation = Quaternion.Euler(0, r.dir < 0 ? 180 : 0, 0);
            else v.root.localScale = new Vector3(r.dir, 1, 1);
            bool dead = r.state == RivetSim.RollerState.Destroyed;
            if (dead && !v.wrecked)
            {
                // slammed or shorted out: the dome caves, the lens dies, sparks and smoke
                v.wrecked = true;
                v.dome.localRotation = Quaternion.Euler(0, 0, -16); v.dome.localScale = new Vector3(1.05f, 0.62f, 1); v.dome.localPosition = v.domeHome + new Vector3(0, -0.07f, 0);
                v.lens.SetColor("_EmissionColor", Color.black); v.lensLight.enabled = false;
                if (v.glow) v.glow.SetColor("_EmissionColor", Color.black);
                if (fx) { var at = RivetSpace.ToWorld(r.x, r.y - 30, -0.4f); fx.Sparks(at, 30, new Color(1f, 0.7f, 0.4f)); fx.Spray(at, 16, new Color(0.35f, 0.35f, 0.38f), 0.5f, 2.2f, 1.0f); }
            }
            else if (!dead && v.wrecked)
            {
                // put back (resume after game over)
                v.wrecked = false; v.dome.localRotation = Quaternion.identity; v.dome.localScale = Vector3.one; v.dome.localPosition = v.domeHome;
                v.lensLight.enabled = true;
            }
            if (dead) { v.beamLight.intensity = 0; return; }

            bool moving = r.state is RivetSim.RollerState.Patrol or RivetSim.RollerState.Pursue;
            v.spin += (moving ? (r.state == RivetSim.RollerState.Pursue ? RivetSim.ROLLER_CHASE : RivetSim.ROLLER_PATROL) : 0) * dt / 16f * Mathf.Rad2Deg;
            v.wheelF.localRotation = v.model ? Quaternion.Euler(0, 0, -v.spin) : Quaternion.Euler(90, 0, 0) * Quaternion.Euler(0, -v.spin, 0);
            v.wheelB.localRotation = v.wheelF.localRotation;
            float shake = r.state == RivetSim.RollerState.Turn ? Mathf.Sin(Time.time * 60) * 0.006f : 0;
            v.root.localPosition += new Vector3(shake, 0, 0);

            // the lens: dim on patrol, bright once it has seen him, flaring through the charge
            float glow = r.state switch
            {
                RivetSim.RollerState.Patrol => 1.2f,
                RivetSim.RollerState.Charge => 2.5f + 6f * (r.t / RivetSim.ROLLER_CHARGE) * (0.7f + 0.3f * Mathf.Sin(Time.time * 50)),
                RivetSim.RollerState.Fire => 9f,
                _ => 3.2f,
            };
            v.lens.SetColor("_EmissionColor", Magenta * glow);
            v.lensLight.intensity = (v.model ? 0.12f : 0.25f) * glow;

            // the charge: the emitters glow up at the muzzle (the bolt itself is drawn in UpdateBolts)
            bool charging = r.state == RivetSim.RollerState.Charge, firing = r.state == RivetSim.RollerState.Fire;
            float k = charging ? r.t / RivetSim.ROLLER_CHARGE : firing ? 1 : 0;
            v.beamLight.transform.localPosition = RivetSpace.ToWorld(r.Muzzle, r.BeamY, -1.0f);
            v.beamLight.range = v.model ? 1.3f : 1.8f;
            v.beamLight.intensity = firing ? 7 : (v.model ? 1.1f : 2.5f) * k * k;   // softer on the white shell through the charge; the full flash on firing
            // the muzzle cores glow up through the 0.6 s charge and flare as it fires
            if (v.glow) v.glow.SetColor("_EmissionColor", Magenta * (firing ? 9f : 0.4f + 7f * k * k));
        }

        // ---------------- Roller bolts ----------------
        // a short, hot magenta bolt with a glow; a puff of sparks where it stops
        readonly List<(Transform t, Light l)> boltViews = new();
        void UpdateBolts(RivetSim s)
        {
            while (boltViews.Count < s.rollerBolts.Count)
            {
                var q = Part(PrimitiveType.Quad, "Roller Bolt", transform, Vector3.zero, Vector3.one, beamMat).transform;
                q.localRotation = Quaternion.Euler(0, 0, 90);
                var l = new GameObject("Bolt Light").AddComponent<Light>();
                l.transform.SetParent(q, false); l.transform.localPosition = new Vector3(0, 0, -1.0f);
                l.type = LightType.Point; l.color = Magenta; l.range = 1.6f; l.intensity = 4;
                boltViews.Add((q, l));
            }
            for (int i = 0; i < boltViews.Count; i++)
            {
                bool on = i < s.rollerBolts.Count;
                if (boltViews[i].t.gameObject.activeSelf != on) boltViews[i].t.gameObject.SetActive(on);
                if (!on) continue;
                var b = s.rollerBolts[i];
                boltViews[i].t.localPosition = RivetSpace.ToWorld(b.x, b.y, -0.12f);
                boltViews[i].t.localScale = new Vector3(0.16f + 0.03f * Mathf.Sin(Time.time * 60 + i), RivetSim.BOLT_HALF * 2 / 100f * 1.4f, 1);
            }
            beamMat.SetColor("_BaseColor", new Color(1f, 0.4f, 0.8f, 1f));
            if (fx) foreach (var h in s.boltHits) { var at = RivetSpace.ToWorld(h, -0.25f); fx.Sparks(at, 10, new Color(1f, 0.45f, 0.85f)); fx.Sparks(at, 4, Color.white); }
        }

        // ---------------- Sparker ----------------
        // A black metal boomerang 0.6 u across with a magenta dome on top: the Watcher's eye, watching through each of
        // them (Matt). Its arms sweep back from the dome; blue-white thrusters under the tips, magenta running lights on
        // them, a capacitor disc underneath that glows as it arms. Built around its centre, tipped toward the camera so
        // the V reads from the side view; the body spins like a thrown boomerang while it dives.
        public SparkerView BuildSparker()
        {
            var v = new SparkerView();
            v.root = new GameObject("Sparker").transform;
            v.root.SetParent(transform, false);
            v.body = new GameObject("Body").transform; v.body.SetParent(v.root, false);
            v.body.localRotation = Quaternion.Euler(-28, 0, 0);
            v.lens = Lit("Sparker Dome", new Color(0.35f, 0.02f, 0.2f), 0.2f, 0.92f, Magenta * 0.7f);
            v.belly = Lit("Sparker Belly", new Color(0.12f, 0.13f, 0.15f), 0, 0.1f, Emp * 0.3f);
            var wing = new GameObject("Wing"); wing.transform.SetParent(v.body, false);
            wing.AddComponent<MeshFilter>().sharedMesh = BoomerangMesh();
            wing.AddComponent<MeshRenderer>().sharedMaterial = blackDome;
            // a thin magenta edge all round the wing, so the black shape reads against the dark vault
            var edge = new GameObject("Wing Edge"); edge.transform.SetParent(v.body, false);
            edge.AddComponent<MeshFilter>().sharedMesh = BoomerangMesh(1.16f, 0.2f);
            edge.AddComponent<MeshRenderer>().sharedMaterial = v.lens;
            foreach (int side in new[] { -1, 1 })
            {
                var tip = BoomerangAt(side * 0.94f);
                Part(PrimitiveType.Sphere, "Running Light", v.body, tip + new Vector3(0, 0.012f, 0), Vector3.one * 0.026f, v.lens);
                Part(PrimitiveType.Cylinder, "Thruster", v.body, BoomerangAt(side * 0.72f) + new Vector3(0, -0.022f, 0), new Vector3(0.06f, 0.006f, 0.06f), thruster);
            }
            // the apex: a graphite collar and the dome, with the Watcher's hot pupil looking out of it
            Part(PrimitiveType.Cylinder, "Collar", v.body, new Vector3(0, 0.02f, 0.01f), new Vector3(0.17f, 0.016f, 0.17f), graphite);
            Part(PrimitiveType.Sphere, "Dome", v.body, new Vector3(0, 0.035f, 0.01f), new Vector3(0.14f, 0.12f, 0.14f), v.lens);
            Part(PrimitiveType.Sphere, "Pupil", v.body, new Vector3(0, 0.06f, -0.06f), new Vector3(0.04f, 0.04f, 0.015f), pupil, new Vector3(-30, 0, 0));
            Part(PrimitiveType.Cylinder, "Capacitor", v.body, new Vector3(0, -0.024f, 0.01f), new Vector3(0.13f, 0.008f, 0.13f), v.belly);
            v.light = new GameObject("Sparker Light").AddComponent<Light>();
            v.light.transform.SetParent(v.root, false); v.light.transform.localPosition = new Vector3(0, 0, -0.8f);
            v.light.type = LightType.Point; v.light.color = Magenta; v.light.range = 1.4f; v.light.intensity = 0.6f;
            // the lock-on ring on the floor (75 px: the burst's reach)
            var ring = new GameObject("Lock Ring");
            ring.transform.SetParent(transform, false);
            ring.AddComponent<MeshFilter>().sharedMesh = Cutscenes.Torus(0.75f, 0.018f, 64, 6);
            ring.AddComponent<MeshRenderer>().sharedMaterial = ringMat;
            v.ring = ring.transform; ring.SetActive(false);
            return v;
        }

        // The wing's centreline: a rounded V, apex at the origin, the arms sweeping back (+z) to the tips at u = -1 and 1.
        static Vector3 BoomerangAt(float u)
        {
            float bend = (Mathf.Sqrt(u * u + 0.05f) - Mathf.Sqrt(0.05f)) / (Mathf.Sqrt(1.05f) - Mathf.Sqrt(0.05f));
            return new Vector3(u * 0.31f, 0, 0.17f * bend);
        }

        // A boomerang wing: one piece, broad and thick at the elbow, thinning to rounded tips, lens-shaped in section.
        static readonly Dictionary<(float, float), Mesh> boomerangs = new();
        static Mesh BoomerangMesh(float wide = 1, float tall = 1)
        {
            if (boomerangs.TryGetValue((wide, tall), out var mesh) && mesh) return mesh;
            const int N = 48, R = 12;
            var verts = new List<Vector3>(); var tris = new List<int>();
            for (int i = 0; i <= N; i++)
            {
                float u = -1 + 2f * i / N;
                var c = BoomerangAt(u);
                var tan = (BoomerangAt(Mathf.Clamp(u + 0.01f, -1, 1)) - BoomerangAt(Mathf.Clamp(u - 0.01f, -1, 1))).normalized;
                var side = Vector3.Cross(Vector3.up, tan);   // in-plane, across the arm
                float end = Mathf.Sqrt(Mathf.Clamp01((1 - Mathf.Abs(u)) / 0.12f));   // rounded tips
                float w = wide * 0.085f * (1 - 0.5f * Mathf.Abs(u)) * end + (wide - 1) * 0.04f * end, h = tall * 0.028f * (1 - 0.35f * Mathf.Abs(u)) * Mathf.Max(end, 0.3f);
                for (int k = 0; k < R; k++)
                {
                    float a = k * Mathf.PI * 2 / R;
                    float cy = Mathf.Sin(a), sy = Mathf.Sign(cy) * Mathf.Pow(Mathf.Abs(cy), 0.8f);
                    verts.Add(c + side * (Mathf.Cos(a) * w) + Vector3.up * (sy * h * (cy > 0 ? 1 : 0.6f)));
                }
            }
            for (int i = 0; i < N; i++)
                for (int k = 0; k < R; k++)
                {
                    int a0 = i * R + k, a1 = i * R + (k + 1) % R, b0 = a0 + R, b1 = a1 + R;
                    tris.Add(a0); tris.Add(a1); tris.Add(b0);
                    tris.Add(a1); tris.Add(b1); tris.Add(b0);
                }
            mesh = new Mesh { name = "Sparker Wing" };
            mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return boomerangs[(wide, tall)] = mesh;
        }

        void UpdateSparker(RivetSim.Sparker s, SparkerView v, float dt)
        {
            v.t += dt;
            v.last = new Vector2(s.x, s.y);
            v.root.localPosition = RivetSpace.ToWorld(s.x, s.y, -0.1f);
            bool locking = s.state == RivetSim.SparkerState.Lock, diving = s.state == RivetSim.SparkerState.Dive;
            if (s.state == RivetSim.SparkerState.Emerge)
            {
                // out of its hexagon door: hidden in the socket while the door slides up, then it flies out of the wall
                var from = DeepStorageVisuals.DoorCentre(sim().level, s.door) + new Vector3(0, 0, 0.1f);
                float k = Mathf.Clamp01((s.t - RivetSim.SPARKER_DOOR) / (RivetSim.SPARKER_EMERGE - RivetSim.SPARKER_DOOR));
                float e = 1 - (1 - k) * (1 - k);
                v.root.localPosition = Vector3.Lerp(from, RivetSpace.ToWorld(s.x, s.y, -0.1f), e);
                v.root.localScale = Vector3.one * (k > 0 ? 1 : 0.001f);
                v.root.localRotation = Quaternion.identity;
                v.body.localRotation = Quaternion.Euler(Mathf.Lerp(-80, -28, e), 0, 0);
            }
            else v.root.localScale = Vector3.one;
            // it leans into its patrol; diving, it banks toward Rivet and spins like a thrown boomerang
            var dive = RivetSpace.ToWorld(s.target) - RivetSpace.ToWorld(s.x, s.y);
            var tilt = diving ? Quaternion.Euler(0, 0, Mathf.Clamp(-dive.x * 40, -35, 35)) : Quaternion.Euler(0, s.dir * -10, -s.dir * 8);
            if (s.state != RivetSim.SparkerState.Emerge)
            {
                v.root.localRotation = Quaternion.Slerp(v.root.localRotation, tilt, 1 - Mathf.Exp(-dt * 12));
                v.spin = diving ? v.spin + dt * 1080 : Mathf.LerpAngle(v.spin, 0, 1 - Mathf.Exp(-dt * 6));
                v.body.localRotation = Quaternion.Euler(-28, 0, 0) * Quaternion.Euler(0, v.spin, 0);
            }
            float arm = locking ? s.t / s.lockTime : diving ? 1 : 0;
            v.belly.SetColor("_EmissionColor", Emp * (0.3f + 4f * arm * (0.7f + 0.3f * Mathf.Sin(Time.time * (20 + 40 * arm)))));
            v.lens.SetColor("_EmissionColor", Magenta * (locking || diving ? 2.2f : 0.7f));
            v.light.color = arm > 0 ? Color.Lerp(Magenta, Emp, arm) : Magenta;
            v.light.intensity = 0.5f + 2.5f * arm;
            v.ring.gameObject.SetActive(locking || diving);
            if (locking || diving)
            {
                v.ring.localPosition = RivetSpace.ToWorld(s.target.x, s.target.y - 2, 0);
                float pulse = locking ? 1.25f - 0.25f * arm : 1;
                v.ring.localScale = new Vector3(pulse, 1, pulse);
                ringMat.SetColor("_BaseColor", new Color(Magenta.r, Magenta.g, Magenta.b, 0.5f + 0.4f * Mathf.Sin(Time.time * (8 + 24 * arm))));
            }
        }

        void Burst(Vector2 at)
        {
            var go = Part(PrimitiveType.Sphere, "EMP", transform, RivetSpace.ToWorld(at, -0.1f), Vector3.one * 0.1f, burstMat);
            var l = new GameObject("EMP Light").AddComponent<Light>();
            l.transform.SetParent(go.transform, false); l.transform.localPosition = new Vector3(0, 0, -6f);
            l.type = LightType.Point; l.color = Emp; l.range = 4; l.intensity = 8;
            bursts.Add(new BurstFx { t = go.transform, light = l });
            if (fx) { var w = RivetSpace.ToWorld(at, -0.2f); fx.Sparks(w, 26, Emp); fx.Sparks(w, 10, Color.white); }
        }

        void Update()
        {
            var s = sim?.Invoke();
            if (s == null) return;
            float dt = Time.deltaTime;
            foreach (var v in rollers) UpdateRoller(v, dt);
            UpdateBolts(s);
            // Sparkers come and go (docks, the Watcher's vents): views follow the sim's list
            foreach (var sp in s.sparkers)
            {
                if (!sparkers.TryGetValue(sp, out var v))
                {
                    if (!sp.Alive) continue;
                    sparkers[sp] = v = BuildSparker();
                }
                if (sp.Alive) UpdateSparker(sp, v, dt);
            }
            // gone: it burst (or was popped); a level Sparker put back after game over shows again
            var gone = new List<RivetSim.Sparker>();
            foreach (var kv in sparkers)
            {
                bool inList = s.sparkers.Contains(kv.Key), alive = inList && kv.Key.Alive;
                var go = kv.Value.root.gameObject;
                if (!alive && go.activeSelf) { Burst(kv.Value.last); go.SetActive(false); kv.Value.ring.gameObject.SetActive(false); }
                else if (alive && !go.activeSelf) go.SetActive(true);
                if (!inList) gone.Add(kv.Key);
            }
            foreach (var k in gone) { Destroy(sparkers[k].root.gameObject); Destroy(sparkers[k].ring.gameObject); sparkers.Remove(k); }

            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                var b = bursts[i];
                b.age += dt;
                float k = b.age / 0.35f;
                b.t.localScale = Vector3.one * (RivetSim.SPARKER_BURST * 2 / 100f) * Mathf.Min(1, 0.3f + k * 1.4f);
                b.t.GetComponent<Renderer>().material.SetColor("_BaseColor", new Color(Emp.r, Emp.g, Emp.b, Mathf.Clamp01(1 - k) * 0.85f));
                b.light.intensity = 8 * Mathf.Clamp01(1 - k);
                if (k >= 1) { Destroy(b.t.gameObject); bursts.RemoveAt(i); }
            }
        }

        // ---------------- textures ----------------
        static Texture2D dashes, glow;
        static Texture2D Dashes()
        {
            if (dashes) return dashes;
            dashes = new Texture2D(32, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, name = "Dashes" };
            for (int x = 0; x < 32; x++) for (int y = 0; y < 4; y++) dashes.SetPixel(x, y, new Color(1, 1, 1, x < 18 ? 1 : 0));
            dashes.Apply();
            return dashes;
        }

        // a soft ball: bright rim and core for the EMP sphere
        static Texture2D Glow()
        {
            if (glow) return glow;
            const int n = 64;
            glow = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "EMP" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1, r = Mathf.Sqrt(u * u + v * v);
                    glow.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1 - r) * 0.6f + Mathf.Exp(-Mathf.Pow((r - 0.85f) / 0.08f, 2)) * 0.5f));
                }
            glow.Apply();
            return glow;
        }
    }
}
