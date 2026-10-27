using System;
using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Game
{
    // The Watcher as its concept sheet v0.2 draws it (Docs/TheWatcher_Concept_v0.2.png), built from primitives: a tall
    // ceramic mantle with fins hanging from cable bundles, a graphite face plate around one great eye with a magenta
    // iris and a cluster of smaller lenses, and six segmented steel tentacles with electrode tips on a collar below.
    // Only the eye and the tentacles fit in the view; the mantle rises into the dark. The rig (WatcherRig) is shared
    // with the teleporter cutscene, which poses it wrecked.
    //
    // Tentacles follow the sim: hanging and swaying at rest; rearing back and crackling white-blue; whipped down and
    // pinned along the floor with a glowing joint at the slam point; pulled back; snapped (a sparking stump, the dead
    // end left lying on the floor). The Eye Blast closes the iris to a pinpoint, then a magenta ray sweeps the floor.
    // Destroyed: the eye overloads and goes dark, and the whole machine tears loose and crashes into the well.
    public class WatcherVisuals : MonoBehaviour
    {
        public const int Segments = 20;
        static readonly Color Magenta = DeepStorageVisuals.Magenta, Crackle = new(0.6f, 0.82f, 1f);

        public class WatcherRig
        {
            public Transform root, iris, pupil;
            public Material eyeGlass, irisMat, pupilMat, lensMat;
            public readonly List<Transform[]> tentacles = new();
            public readonly List<Material> tentacleMats = new();
            public readonly List<Transform> tips = new();
        }

        Func<RivetSim> sim;
        LevelEffects fx;
        WatcherRig rig;
        RivetSim.Watcher w;
        Transform beam, floorGlow; Material beamMat, glowMat; Light eyeLight, beamLight;
        readonly List<Transform> joints = new();
        readonly List<Transform[]> severed = new();     // the dead ends left lying where they snapped
        readonly RivetSim.TentacleState[] seen = new RivetSim.TentacleState[RivetSim.WATCHER_HP];
        readonly Vector3[][] pose = new Vector3[RivetSim.WATCHER_HP][];
        float rearSeen, sparkT;
        RivetSim.WatcherState seenState;
        Vector3 rigHome;

        static Material ceramic, graphite, slate, steel, cable;

        static Material Lit(string name, Color c, float metal, float smooth, Color? emit = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name, color = c };
            m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
            if (emit.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit.Value); }
            return m;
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

        static void MakeMaterials()
        {
            if (ceramic) return;
            ceramic = Lit("Watcher Ceramic", new Color(0.66f, 0.67f, 0.69f), 0.05f, 0.1f);
            graphite = Lit("Watcher Graphite", new Color(0.13f, 0.14f, 0.16f), 0.3f, 0.1f);
            slate = Lit("Watcher Slate", new Color(0.22f, 0.22f, 0.26f), 0.3f, 0.1f);
            steel = Lit("Watcher Steel", new Color(0.42f, 0.43f, 0.46f), 0.3f, 0.12f);
            cable = Lit("Watcher Cable", new Color(0.05f, 0.05f, 0.06f), 0.2f, 0.1f);
        }

        // The rig, with the eye's centre at the root's origin (world units; the mantle above, the collar below).
        public static WatcherRig BuildRig(Transform parent)
        {
            MakeMaterials();
            var r = new WatcherRig();
            r.root = new GameObject("Watcher").transform;
            r.root.SetParent(parent, false);
            var body = new GameObject("Body").transform; body.SetParent(r.root, false);
            // the mantle: a tall ceramic hull rising into the dark, with fins, and the cables it hangs from
            Part(PrimitiveType.Capsule, "Mantle", body, new Vector3(0, 3.1f, 1.1f), new Vector3(2.5f, 2.6f, 1.6f), ceramic);
            Part(PrimitiveType.Cube, "Mantle Band", body, new Vector3(0, 1.45f, 0.75f), new Vector3(2.7f, 0.22f, 1.5f), graphite);
            for (int k = 0; k < 7; k++)   // hazard chevrons on the band
                Part(PrimitiveType.Cube, "Chevron", body, new Vector3(-1.05f + k * 0.35f, 1.45f, -0.01f), new Vector3(0.13f, 0.2f, 0.02f), k % 2 == 0 ? ceramic : graphite, new Vector3(0, 0, 30));
            foreach (int s in new[] { -1, 1 })
                Part(PrimitiveType.Cube, "Fin", body, new Vector3(s * 1.55f, 3.2f, 1.1f), new Vector3(1.6f, 0.08f, 0.9f), ceramic, new Vector3(0, 0, s * -28));
            foreach (float cx in new[] { -0.7f, -0.25f, 0.25f, 0.7f })
                Part(PrimitiveType.Cylinder, "Cable Bundle", body, new Vector3(cx, 8.5f, 1.2f), new Vector3(0.16f, 3.6f, 0.16f), cable, new Vector3(0, 0, cx * 6));
            // the face plate and the eye
            Part(PrimitiveType.Cube, "Face Plate", body, new Vector3(0, 0.15f, 0.55f), new Vector3(2.6f, 1.75f, 0.9f), slate);
            foreach (int s in new[] { -1, 1 })
            {
                for (int k = 0; k < 3; k++) Part(PrimitiveType.Cube, "Vent", body, new Vector3(s * 1.05f, -0.05f - k * 0.1f, 0.08f), new Vector3(0.32f, 0.04f, 0.04f), graphite);
                Part(PrimitiveType.Sphere, "Bolt", body, new Vector3(s * 1.15f, 0.7f, 0.08f), Vector3.one * 0.1f, steel);
                Part(PrimitiveType.Sphere, "Bolt", body, new Vector3(s * 1.15f, -0.55f, 0.08f), Vector3.one * 0.1f, steel);
            }
            Part(PrimitiveType.Cylinder, "Eye Socket", body, new Vector3(0, 0, 0.12f), new Vector3(1.75f, 0.08f, 1.75f), graphite, new Vector3(90, 0, 0));
            r.eyeGlass = Lit("Watcher Eye", new Color(0.12f, 0.02f, 0.08f), 0, 0.1f, Magenta * 0.25f);
            Part(PrimitiveType.Sphere, "Eye", body, new Vector3(0, 0, 0.1f), new Vector3(1.45f, 1.45f, 0.9f), r.eyeGlass);
            r.irisMat = Lit("Watcher Iris", new Color(0.3f, 0.04f, 0.18f), 0, 0.1f, Magenta * 1.4f);
            r.iris = Part(PrimitiveType.Cylinder, "Iris", body, new Vector3(0, 0, -0.36f), new Vector3(0.9f, 0.01f, 0.9f), r.irisMat, new Vector3(90, 0, 0)).transform;
            r.pupilMat = Lit("Watcher Pupil", Color.black, 0, 0.1f, Magenta * 4f);
            r.pupil = Part(PrimitiveType.Sphere, "Pupil", body, new Vector3(0, 0, -0.37f), new Vector3(0.3f, 0.3f, 0.05f), r.pupilMat).transform;
            r.lensMat = Lit("Watcher Lenses", Color.black, 0, 0.1f, Magenta * 2.5f);
            foreach (var p in new[] { new Vector3(-1.05f, 0.45f, -0.0f), new Vector3(1.05f, 0.45f, 0f), new Vector3(-0.95f, -0.62f, 0f), new Vector3(0.95f, -0.62f, 0f) })
                Part(PrimitiveType.Sphere, "Lens", body, p, Vector3.one * 0.16f, r.lensMat);
            // the collar the tentacles hang from
            Part(PrimitiveType.Cube, "Collar", body, new Vector3(0, -0.95f, 0.5f), new Vector3(2.4f, 0.32f, 1.0f), graphite);
            float[] roots = { -2.1f, -1.3f, -0.5f, 0.5f, 1.3f, 2.1f };
            for (int i = 0; i < roots.Length; i++)
            {
                Part(PrimitiveType.Sphere, "Socket", body, new Vector3(roots[i] * 0.55f, -1.1f, 0.35f), Vector3.one * 0.24f, steel);
                var mat = Lit("Tentacle", new Color(0.66f, 0.67f, 0.7f), 0.3f, 0.12f, Crackle * 0f);
                r.tentacleMats.Add(mat);
                var segs = new Transform[Segments];
                for (int k = 0; k < Segments; k++)
                {
                    float rad = Mathf.Lerp(0.2f, 0.11f, k / (float)(Segments - 1));
                    segs[k] = Part(PrimitiveType.Cylinder, "Ring", r.root, Vector3.zero, new Vector3(rad, 0.05f, rad), mat).transform;
                }
                r.tentacles.Add(segs);
                var tip = new GameObject("Electrode").transform; tip.SetParent(r.root, false);
                Part(PrimitiveType.Sphere, "Electrode", tip, Vector3.zero, new Vector3(0.12f, 0.2f, 0.12f), steel);
                Part(PrimitiveType.Sphere, "Spark", tip, new Vector3(0, -0.1f, 0), Vector3.one * 0.07f, Lit("Electrode Glow", Color.black, 0, 0.1f, Crackle * 3f));
                r.tips.Add(tip);
            }
            return r;
        }

        // Lays a tentacle's rings along points (world, in the rig root's parent space).
        public static void Lay(WatcherRig rig, int i, Vector3[] pts)
        {
            var segs = rig.tentacles[i];
            for (int k = 0; k < segs.Length; k++)
            {
                var a = pts[k]; var b = pts[k + 1];
                var d = b - a;
                segs[k].position = rig.root.parent.TransformPoint((a + b) / 2);
                segs[k].rotation = rig.root.parent.rotation * Quaternion.FromToRotation(Vector3.up, d.sqrMagnitude > 1e-6f ? d : Vector3.down);
                var sc = segs[k].localScale; segs[k].localScale = new Vector3(sc.x, Mathf.Max(0.02f, d.magnitude * 0.5f * 0.82f), sc.z);
            }
            var last = pts[^1]; var prev = pts[^2];
            rig.tips[i].position = rig.root.parent.TransformPoint(last);
            rig.tips[i].rotation = rig.root.parent.rotation * Quaternion.FromToRotation(Vector3.down, last - prev);
        }

        // A cubic curve through Segments + 1 points.
        public static Vector3[] Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float from = 0, float to = 1)
        {
            var p = new Vector3[Segments + 1];
            for (int k = 0; k <= Segments; k++)
            {
                float u = Mathf.Lerp(from, to, k / (float)Segments), v = 1 - u;
                p[k] = v * v * v * a + 3 * v * v * u * b + 3 * v * u * u * c + u * u * u * d;
            }
            return p;
        }

        // ---------------- in a level ----------------
        public static WatcherVisuals Build(Transform parent, Func<RivetSim> sim, LevelEffects fx)
        {
            var go = new GameObject("The Watcher");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<WatcherVisuals>();
            v.sim = sim; v.fx = fx; v.w = sim().watcher;
            v.rig = BuildRig(go.transform);
            v.rigHome = RivetSpace.ToWorld(v.w.def.cx, v.w.EyeY, 0.9f);
            v.rig.root.localPosition = v.rigHome;
            // the Eye Blast's ray and the glow where it strikes
            v.beamMat = LevelEffects.Additive(); v.beamMat.SetTexture("_BaseMap", LevelLighting.BeamTexture());
            v.beam = Part(PrimitiveType.Quad, "Eye Blast", go.transform, Vector3.zero, Vector3.one, v.beamMat).transform;
            v.glowMat = LevelEffects.Additive();
            v.floorGlow = Part(PrimitiveType.Quad, "Blast Glow", go.transform, Vector3.zero, new Vector3(1.4f, 0.25f, 1), v.glowMat).transform;
            v.beam.gameObject.SetActive(false); v.floorGlow.gameObject.SetActive(false);
            v.eyeLight = new GameObject("Eye Light").AddComponent<Light>();
            v.eyeLight.transform.SetParent(v.rig.root, false); v.eyeLight.transform.localPosition = new Vector3(0, -0.2f, -2.4f);
            v.eyeLight.type = LightType.Point; v.eyeLight.color = Magenta; v.eyeLight.range = 9; v.eyeLight.intensity = 3;   // reaches the arena floor
            v.beamLight = new GameObject("Blast Light").AddComponent<Light>();
            v.beamLight.transform.SetParent(go.transform, false);
            v.beamLight.type = LightType.Point; v.beamLight.color = Magenta; v.beamLight.range = 3; v.beamLight.intensity = 0;
            for (int i = 0; i < RivetSim.WATCHER_HP; i++)
            {
                var j = Part(PrimitiveType.Sphere, "Joint", go.transform, Vector3.zero, Vector3.one * 0.2f, Lit("Joint", Color.black, 0, 0.1f, new Color(1f, 0.95f, 0.85f) * 4)).transform;
                j.gameObject.SetActive(false);
                v.joints.Add(j);
            }
            for (int i = 0; i < RivetSim.WATCHER_HP; i++) v.pose[i] = v.RestPose(i, 0);
            return v;
        }

        // ---------------- the descent ----------------
        // An in-engine cutscene when Rivet reaches the first blast shield (Matt), driven by RivetGame (descentT
        // 0..Length; < 0 = not playing). Until then it hangs up in the dark, coiled, its eye shut.
        // 0-0.6 high in the dark, lenses glimmering; 0.6-2.4 it lowers on its cables, tentacles coiled, eye shut;
        // 2.4-2.8 a jolt to a stop and the tentacles uncoil; 2.8-5.6 they rear and wave, writhing and crackling, and the
        // eye snaps open at 3.4; 5.6-6.6 they settle to rest over the floor; then back to play.
        public const float DescentLength = 6.6f, EyeOpensAt = 3.4f, JoltAt = 2.4f;
        public float descentT = -1;
        public bool Descending => descentT >= 0;
        public bool hidden = true;
        public Vector3 HomeWorld => transform.TransformPoint(rigHome);
        bool eyeOpened;

        void UpdateDescent(float t)
        {
            float drop = t < 0.6f ? 4.4f : t < JoltAt ? Mathf.Lerp(4.4f, 0, Mathf.SmoothStep(0, 1, (t - 0.6f) / 1.8f)) : 0;
            float jolt = t > JoltAt && t < JoltAt + 0.4f ? Mathf.Sin((t - JoltAt) * 40) * 0.06f * (1 - (t - JoltAt) / 0.4f) : 0;
            rig.root.localPosition = rigHome + new Vector3(0, drop + jolt, 0);
            rig.root.localRotation = Quaternion.Euler(0, 0, t > 0.6f && t < JoltAt ? Mathf.Sin(t * 2.2f) * 3 : t > JoltAt ? Mathf.Sin(t * 1.4f) * 1.2f : 0);
            // the eye: shut until it snaps open
            float open = t < EyeOpensAt ? 0 : Mathf.Clamp01((t - EyeOpensAt) / 0.15f);
            float flare = t < EyeOpensAt ? 0 : 1 + 2.5f * Mathf.Exp(-(t - EyeOpensAt) * 2.5f);
            rig.irisMat.SetColor("_EmissionColor", Magenta * 1.6f * open * flare);
            rig.pupilMat.SetColor("_EmissionColor", Magenta * 6f * open * flare);
            rig.pupil.gameObject.SetActive(open > 0);
            rig.iris.localScale = new Vector3(0.35f + 0.55f * open, 0.01f, 0.35f + 0.55f * open);
            rig.lensMat.SetColor("_EmissionColor", Magenta * (2.5f + 0.8f * Mathf.Sin(t * 5)));
            eyeLight.intensity = 5 * open * flare;
            if (open > 0 && !eyeOpened) { eyeOpened = true; if (fx) fx.Sparks(rig.pupil.position, 30, Magenta); }
            if (t < EyeOpensAt) eyeOpened = false;
            // tentacles: coiled under the collar; uncoiling into a menacing wave; settling to rest
            float uncoil = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - JoltAt) / 0.8f));
            float settle = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - 5.6f) / 1.0f));
            for (int i = 0; i < w.tentacles.Count; i++)
            {
                var r = Root(i);
                float side = (w.tentacles[i].rootX - w.def.cx) >= 0 ? 1 : -1, spread = Mathf.Abs(w.tentacles[i].rootX - w.def.cx) / 100f;
                var tipC = r + new Vector3(side * 0.25f, -0.35f, -0.1f);
                var coil = Curve(r, r + new Vector3(side * 0.7f, -0.9f, 0), tipC + new Vector3(-side * 0.6f, -0.5f, 0), tipC);
                var wave = WavePose(i, side, spread, t);
                var rest = RestPose(i, t);
                var p = new Vector3[coil.Length];
                for (int k = 0; k < p.Length; k++) p[k] = Vector3.Lerp(Vector3.Lerp(coil[k], wave[k], uncoil), rest[k], settle);
                pose[i] = p;
                Lay(rig, i, p);
                rig.tentacleMats[i].color = new Color(0.66f, 0.67f, 0.7f);
                float crackle = t > JoltAt && t < 5.8f ? 0.35f + 0.9f * Mathf.PerlinNoise(t * 30, i) : 0.1f;
                rig.tentacleMats[i].SetColor("_EmissionColor", Crackle * crackle);
                if (fx && t > JoltAt && t < 5.6f && UnityEngine.Random.value < 0.2f) fx.Sparks(rig.tips[i].position, 1, Crackle);
                joints[i].gameObject.SetActive(false);
            }
            beam.gameObject.SetActive(false); floorGlow.gameObject.SetActive(false); beamLight.intensity = 0;
        }

        // reared up and out to its side, each one writhing on its own beat: an S that curls and uncurls, the tip lashing
        Vector3[] WavePose(int i, float side, float spread, float t)
        {
            var r = Root(i);
            float ph = i * 1.37f, a = Mathf.Sin(t * 2.6f + ph), b = Mathf.Sin(t * 1.9f + ph * 2);
            var tip = r + new Vector3(side * (1.3f + spread * 0.9f + 0.35f * a), -0.6f + 0.9f * b, -0.5f + 0.2f * a);
            return Curve(r, r + new Vector3(side * (0.3f + 0.4f * b), -1.3f, 0), tip + new Vector3(-side * 0.6f * a, -1.0f - 0.4f * b, 0), tip);
        }

        Vector3 Root(int i) => rig.root.localPosition + new Vector3((w.tentacles[i].rootX - w.def.cx) / 100f * 0.55f, -1.1f, -0.55f);   // the sockets on the collar
        float FloorY => -w.def.y / 100f;

        Vector3[] RestPose(int i, float t)
        {
            var r = Root(i);
            float side = (w.tentacles[i].rootX - w.def.cx) >= 0 ? 1 : -1, spread = Mathf.Abs(w.tentacles[i].rootX - w.def.cx) / 100f;
            float sway = 0.12f * Mathf.Sin(t * 0.9f + i * 1.3f);
            var tip = new Vector3(r.x + side * (0.5f + spread * 0.8f) + sway, FloorY + 0.75f + 0.08f * Mathf.Sin(t * 1.3f + i), -0.45f);
            return Curve(r, r + new Vector3(side * 0.1f, -1.2f, 0), tip + new Vector3(side * 0.7f, 0.9f, 0), tip);
        }

        Vector3[] RearPose(int i, float k, float t)
        {
            var r = Root(i); var tn = w.tentacles[i];
            float side = tn.aim >= tn.rootX ? 1 : -1;
            var tip = new Vector3(r.x - side * 0.9f, r.y + 0.6f, -0.6f) + (Vector3)(UnityEngine.Random.insideUnitCircle * 0.03f * k);
            var rest = RestPose(i, t);
            var rear = Curve(r, r + new Vector3(side * 0.6f, -0.9f, 0), tip + new Vector3(side * 1.1f, -0.8f, 0), tip);
            for (int p = 0; p < rest.Length; p++) rear[p] = Vector3.Lerp(rest[p], rear[p], Mathf.SmoothStep(0, 1, k));
            return rear;
        }

        // down from the root to the near end of the pinned stretch, then flat along the floor to its far end
        Vector3[] PinnedPose(int i)
        {
            var r = Root(i); var tn = w.tentacles[i];
            float side = tn.aim >= tn.rootX ? 1 : -1;
            float near = side > 0 ? tn.x0 : tn.x1, far = side > 0 ? tn.x1 : tn.x0;
            var nearP = new Vector3(near / 100f, FloorY + 0.12f, 0); var farP = new Vector3(far / 100f, FloorY + 0.12f, 0);
            var p = new Vector3[Segments + 1];
            int bend = Segments * 2 / 5;
            var drop = Curve(r, r + new Vector3(side * 0.2f, -1.4f, 0), nearP + new Vector3(-side * 0.9f, 0.2f, 0), nearP);
            for (int k = 0; k <= bend; k++) p[k] = drop[Mathf.RoundToInt(k * Segments / (float)bend)];
            for (int k = bend + 1; k <= Segments; k++) p[k] = Vector3.Lerp(nearP, farP, (k - bend) / (float)(Segments - bend));
            return p;
        }

        void Update()
        {
            var s = sim?.Invoke();
            if (s == null || s.watcher == null) return;
            w = s.watcher;
            float dt = Time.deltaTime, t = Time.time;

            if (Descending) { UpdateDescent(descentT); return; }
            if (hidden) { UpdateDescent(0); return; }   // up in the dark until Rivet reaches the shields and it comes down
            if (w.state is RivetSim.WatcherState.Dying or RivetSim.WatcherState.Dead) { UpdateDeath(dt, t); return; }
            if (seenState is RivetSim.WatcherState.Dying or RivetSim.WatcherState.Dead) Restore();   // put back (resume after game over)
            seenState = w.state;

            // tentacles
            for (int i = 0; i < w.tentacles.Count; i++)
            {
                var tn = w.tentacles[i];
                Vector3[] target;
                float crackle = 0;
                switch (tn.state)
                {
                    case RivetSim.TentacleState.Rear:
                        float rk = Mathf.Clamp01(tn.t / RivetSim.RearTime(w.Phase));
                        target = RearPose(i, rk, t); crackle = 0.3f + 1.4f * rk * (0.5f + 0.5f * Mathf.Sin(t * 70 + i));
                        pose[i] = target;
                        if (fx && UnityEngine.Random.value < 0.25f) fx.Sparks(pose[i][Segments - UnityEngine.Random.Range(1, 8)], 1, Crackle);
                        break;
                    case RivetSim.TentacleState.Pinned:
                        target = PinnedPose(i);
                        // the whip: snaps into place in a tenth of a second
                        for (int p = 0; p < target.Length; p++) pose[i][p] = Vector3.Lerp(pose[i][p], target[p], 1 - Mathf.Exp(-dt * 30));
                        crackle = 0.25f + 0.5f * Mathf.PerlinNoise(t * 20, i);   // live, but the steel still reads
                        if (seen[i] != RivetSim.TentacleState.Pinned && fx)
                        {
                            var hit = RivetSpace.ToWorld(tn.aim, w.def.y, -0.2f);
                            fx.Spray(hit, 18, new Color(0.45f, 0.45f, 0.48f), 0.6f, 2.4f, 1.0f); fx.Sparks(hit, 20, Crackle);
                        }
                        if (fx && UnityEngine.Random.value < 0.2f) fx.Sparks(RivetSpace.ToWorld(Mathf.Lerp(tn.x0, tn.x1, UnityEngine.Random.value), w.def.y - 8, -0.2f), 1, Crackle);
                        break;
                    case RivetSim.TentacleState.Broken:
                        if (seen[i] != RivetSim.TentacleState.Broken) Snap(i);
                        target = RestPose(i, t);
                        for (int p = 0; p < target.Length; p++) pose[i][p] = Vector3.Lerp(pose[i][p], target[p], 1 - Mathf.Exp(-dt * 6));
                        if (fx && UnityEngine.Random.value < 0.12f) fx.Sparks(rig.tips[i].position, 2, new Color(1f, 0.7f, 0.4f));
                        break;
                    default:   // rest, and pulling back
                        if (tn.state == RivetSim.TentacleState.Retract && tn.damaged && seen[i] == RivetSim.TentacleState.Pinned && fx)
                        {
                            // the first Slam: it's yanked back, sparking
                            var at = RivetSpace.ToWorld(tn.aim, w.def.y - 14, -0.3f);
                            fx.Sparks(at, 34, new Color(1f, 0.7f, 0.4f)); fx.Sparks(at, 16, Crackle);
                        }
                        target = RestPose(i, t);
                        for (int p = 0; p < target.Length; p++) pose[i][p] = Vector3.Lerp(pose[i][p], target[p], 1 - Mathf.Exp(-dt * (tn.state == RivetSim.TentacleState.Retract ? 6 : 3)));
                        break;
                }
                seen[i] = tn.state;
                var shown = pose[i];
                if (tn.state == RivetSim.TentacleState.Broken)
                {
                    // only the stump hangs from the collar
                    shown = (Vector3[])pose[i].Clone();
                    int keep = Segments * 2 / 5;
                    for (int p = keep + 1; p <= Segments; p++) shown[p] = shown[keep] + (shown[keep] - shown[keep - 1]) * 0.05f * (p - keep);
                }
                Lay(rig, i, shown);
                // damaged (one Slam): scorched darker and spitting orange sparks along its length
                if (tn.damaged && tn.state != RivetSim.TentacleState.Broken)
                {
                    rig.tentacleMats[i].color = new Color(0.36f, 0.33f, 0.3f);
                    crackle += Mathf.PerlinNoise(t * 25, i * 3) > 0.7f ? 0.9f : 0;
                    if (fx && UnityEngine.Random.value < 0.18f) fx.Sparks(rig.tentacles[i][UnityEngine.Random.Range(3, Segments)].position, 2, new Color(1f, 0.62f, 0.3f));
                }
                else rig.tentacleMats[i].color = new Color(0.66f, 0.67f, 0.7f);
                rig.tentacleMats[i].SetColor("_EmissionColor", (tn.damaged ? new Color(1f, 0.55f, 0.3f) : Crackle) * crackle);
                joints[i].gameObject.SetActive(false);
            }

            // the eye: the iris closes to a pinpoint through the charge, then the ray sweeps
            float open = 1;
            bool sweeping = w.blast == RivetSim.BlastState.Sweep;
            if (w.blast == RivetSim.BlastState.Charge) open = Mathf.Lerp(1, 0.15f, w.blastT / RivetSim.ChargeTime(w.Phase));
            else if (sweeping) open = 0.15f;
            rig.iris.localScale = new Vector3(0.35f + 0.55f * open, 0.01f, 0.35f + 0.55f * open);
            float hot = w.blast == RivetSim.BlastState.None ? 1 : 1 + 4 * (1 - open);
            rig.pupilMat.SetColor("_EmissionColor", Magenta * (3 + 3 * hot));
            rig.irisMat.SetColor("_EmissionColor", Magenta * (w.Fighting ? 1.6f : 0.6f) * hot * 0.6f);
            rig.lensMat.SetColor("_EmissionColor", Magenta * (w.Fighting ? 3f : 1.5f) * (0.8f + 0.2f * Mathf.Sin(t * 2)));
            eyeLight.intensity = 2.5f + 2 * (hot - 1);
            beam.gameObject.SetActive(sweeping); floorGlow.gameObject.SetActive(sweeping);
            if (sweeping)
            {
                // the ray ends where it strikes: the floor, or a blast shield it can't get through
                var eye = rig.pupil.position; var hit = RivetSpace.ToWorld(w.blastEnd.x, w.blastEnd.y, 0);
                var d = hit - eye;
                beam.position = (eye + hit) / 2;
                beam.rotation = Quaternion.LookRotation(Vector3.forward, d.normalized);
                beam.localScale = new Vector3(0.22f + 0.04f * Mathf.Sin(t * 80), d.magnitude, 1);
                beamMat.SetColor("_BaseColor", new Color(1f, 0.3f, 0.75f, 0.95f));
                floorGlow.gameObject.SetActive(!w.blastBlocked);
                floorGlow.localPosition = RivetSpace.ToWorld(w.blastX, w.def.y - 6, -0.2f);
                glowMat.SetColor("_BaseColor", new Color(1f, 0.35f, 0.75f, 0.8f));
                beamLight.transform.localPosition = RivetSpace.ToWorld(w.blastEnd.x, w.blastEnd.y - 40, -1.0f);
                beamLight.intensity = w.blastBlocked ? 9 : 6;
                sparkT += dt;
                if (fx && sparkT > 0.04f)
                {
                    sparkT = 0;
                    var at = RivetSpace.ToWorld(w.blastEnd.x, w.blastEnd.y, -0.35f);
                    // on a shield: a shower of sparks off its face
                    if (w.blastBlocked) { fx.Sparks(at, 9, new Color(1f, 0.55f, 0.85f)); fx.Sparks(at, 5, new Color(1f, 0.85f, 0.6f)); }
                    else fx.Sparks(at, 3, new Color(1f, 0.45f, 0.8f));
                }
            }
            else beamLight.intensity = 0;

            // a slow menacing drift
            rig.root.localPosition = rigHome + new Vector3(0, 0.05f * Mathf.Sin(t * 0.6f), 0);
        }

        // the second Slam breaks it: the dead end drops where it was pinned
        void Snap(int i)
        {
            var tn = w.tentacles[i];
            var deadEnd = new Transform[Segments / 2];
            var mat = Lit("Severed Tentacle", new Color(0.26f, 0.27f, 0.29f), 0.3f, 0.1f);
            float side = tn.aim >= tn.rootX ? 1 : -1;
            float x0 = tn.aim, x1 = side > 0 ? tn.x1 : tn.x0;
            for (int k = 0; k < deadEnd.Length; k++)
            {
                float u0 = k / (float)deadEnd.Length, u1 = (k + 1) / (float)deadEnd.Length;
                var a = RivetSpace.ToWorld(Mathf.Lerp(x0, x1, u0), w.def.y - 10, 0.05f); var b = RivetSpace.ToWorld(Mathf.Lerp(x0, x1, u1), w.def.y - 10, 0.05f);
                float rad = Mathf.Lerp(0.15f, 0.11f, u0);
                deadEnd[k] = Part(PrimitiveType.Cylinder, "Dead Ring", transform, (a + b) / 2, new Vector3(rad, (b - a).magnitude * 0.41f, rad), mat, new Vector3(0, 0, 90)).transform;
            }
            severed.Add(deadEnd);
            if (fx) { var at = RivetSpace.ToWorld(tn.aim, w.def.y - 12, -0.3f); fx.Sparks(at, 40, new Color(1f, 0.75f, 0.45f)); fx.Sparks(at, 20, Crackle); }
        }

        float deathT;
        void UpdateDeath(float dt, float t)
        {
            if (seenState is not (RivetSim.WatcherState.Dying or RivetSim.WatcherState.Dead)) deathT = 0;
            seenState = w.state;
            deathT += dt;
            beam.gameObject.SetActive(false); floorGlow.gameObject.SetActive(false); beamLight.intensity = 0;
            foreach (var j in joints) j.gameObject.SetActive(false);
            if (w.state == RivetSim.WatcherState.Dying && deathT < 1.4f)
            {
                // the eye overloads: flaring white-magenta, the whole machine shaking
                float f = Mathf.PerlinNoise(t * 30, 0) > 0.4f ? 1 : 0.2f;
                rig.pupilMat.SetColor("_EmissionColor", Color.Lerp(Magenta, Color.white, 0.5f) * (6 + 10 * deathT) * f);
                rig.irisMat.SetColor("_EmissionColor", Magenta * 5 * f);
                eyeLight.intensity = 6 + 8 * deathT * f;
                rig.root.localPosition = rigHome + (Vector3)(UnityEngine.Random.insideUnitCircle * 0.05f * deathT);
                if (fx && UnityEngine.Random.value < 0.3f) fx.Sparks(rig.pupil.position + (Vector3)(UnityEngine.Random.insideUnitCircle * 0.8f), 3, Color.white);
                return;
            }
            // the eye shatters dark and it tears loose: falling, tipping over, into the well
            rig.pupilMat.SetColor("_EmissionColor", Color.black); rig.irisMat.SetColor("_EmissionColor", Color.black);
            rig.lensMat.SetColor("_EmissionColor", Color.black); rig.eyeGlass.SetColor("_EmissionColor", Color.black);
            eyeLight.intensity = 0;
            float k = Mathf.Clamp01((deathT - 1.4f) / 1.2f);
            var lying = RivetSpace.ToWorld(w.def.cx + 120, w.def.y - 40, 1.2f);
            rig.root.localPosition = Vector3.Lerp(rigHome, lying, k * k);
            rig.root.localRotation = Quaternion.Euler(0, 0, -62 * k * k);
            if (k >= 1 && !landed)
            {
                landed = true;
                if (fx) { var at = RivetSpace.ToWorld(w.def.cx, w.def.y, -0.3f); fx.Spray(at, 60, new Color(0.45f, 0.45f, 0.48f), 1f, 4f, 1.2f); fx.Sparks(at, 50, new Color(1f, 0.7f, 0.4f)); }
                Smoke(RivetSpace.ToWorld(w.def.cx + 60, w.def.y - 60, 0.2f));
            }
            for (int i = 0; i < w.tentacles.Count; i++)
            {
                // limp tentacles trailing on the floor
                var r = rig.root.TransformPoint(new Vector3((w.tentacles[i].rootX - w.def.cx) / 100f * 0.55f, -1.1f, 0));
                r = transform.InverseTransformPoint(r);
                var tip = new Vector3(r.x + (i - 2.5f) * 0.5f, FloorY + 0.12f, -0.2f);
                Lay(rig, i, Curve(r, r + new Vector3(0, -0.6f, 0), tip + new Vector3(0, 0.5f, 0), tip));
                rig.tentacleMats[i].SetColor("_EmissionColor", Color.black);
            }
        }

        bool landed;

        void Restore()
        {
            landed = false; deathT = 0;
            rig.root.localRotation = Quaternion.identity; rig.root.localPosition = rigHome;
            rig.eyeGlass.SetColor("_EmissionColor", Magenta * 0.25f);
            foreach (var d in severed) foreach (var p in d) if (p) Destroy(p.gameObject);
            severed.Clear();
        }

        void Smoke(Vector3 at)
        {
            var go = new GameObject("Wreck Smoke"); go.transform.SetParent(transform, false); go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.startLifetime = 5; main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.4f); main.maxParticles = 80; main.startColor = new Color(0.16f, 0.16f, 0.17f, 0.35f);
            var em = ps.emission; em.rateOverTime = 10;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(2.2f, 0.2f, 0.6f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.y = new ParticleSystem.MinMaxCurve(0.2f, 0.45f); vel.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.1f); vel.z = new ParticleSystem.MinMaxCurve(0, 0);
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.6f, 1, 2f));
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = LevelEffects.AlphaBlend();
            ps.Play();
        }
    }
}
