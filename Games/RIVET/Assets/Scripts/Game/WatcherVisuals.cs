using System;
using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Game
{
    // The Watcher, concept v0.5 (Docs/TheWatcher_Concept_v0.5.png; Matt approved it with magenta veins, 2026-11-03): one
    // continuous ceramic body, a shark-fin mantle running down into the eye section, the great eye flush in its front
    // behind an 8-blade mechanical iris, four side lenses, magenta LED veins pulsing up the body from the eye; a collar
    // below with six ring-chain tentacles (white ceramic rings over a cable core, brass every 4th ring, a weak-point
    // joint 60% down that pulses while pinned), each skinned to a chain of bones Lay drives. The hull is a Blender model
    // (Tools/Blender/build_watcher_ceramic.py -> Resources/RivetWatcher/WatcherCeramic.fbx); without it the old
    // primitives stand in. It shows its damage: after 2 broken tentacles a cracked mantle and a dead side lens, after 4
    // a flickering iris, a snapped swinging cable and smoke, and a cracked eye when it dies.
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
            public Material eyeGlass, irisMat, pupilMat, lensMat;   // lensMat: the first of the four small lenses
            public readonly List<Material> lensMats = new();
            public int deadLens = -1;                                // damage state 1 kills one side lens
            public void SetLenses(Color c) { for (int i = 0; i < lensMats.Count; i++) lensMats[i].SetColor("_EmissionColor", i == deadLens ? Color.black : c); }
            public readonly List<Transform[]> tentacles = new();
            public readonly List<Material> tentacleMats = new();
            public readonly List<Transform> tips = new();
            // concept v0.5: the iris blades, the veins, the weak-point joints and the damage pieces
            public bool ceramic;
            public readonly List<Transform> blades = new();
            public readonly List<Material> veinMats = new(); public readonly List<Color> veinBase = new();
            public readonly List<Material> weakMats = new();
            public GameObject dmgCrack, dmgCable, dmgEyeCrack;
            public int damage;

            // 1 = open (watching), 0 = closed to a pinpoint (the Eye Blast tell)
            public void SetIris(float open)
            {
                if (blades.Count == 0) { iris.localScale = new Vector3(0.35f + 0.55f * open, 0.01f, 0.35f + 0.55f * open); return; }
                foreach (var b in blades) b.localRotation = Quaternion.Euler(0, 0, IrisSign * (30 + 40 * Mathf.Clamp01(open)));
            }

            // the eye's look toward a point (rig-local offset): the hot core drifts inside the iris
            public void Gaze(Vector3 g)
            {
                if (blades.Count == 0) { iris.localPosition = new Vector3(0, 0, -0.36f) + g; pupil.localPosition = new Vector3(0, 0, -0.37f) + g * 1.15f; return; }
                pupil.localPosition = g * 0.6f;
            }

            public void SetVeins(float k) { for (int i = 0; i < veinMats.Count; i++) veinMats[i].SetColor("_EmissionColor", veinBase[i] * k); }
            public void SetWeak(int i, float k) { if (i < weakMats.Count) weakMats[i].SetColor("_EmissionColor", new Color(0.6f, 0.82f, 1f) * k); }

            // 0 intact; 1 after two tentacles (cracked mantle, a dead side lens); 2 after four (the snapped cable too); 3 the eye cracks
            public void SetDamage(int level)
            {
                damage = level;
                if (dmgCrack) dmgCrack.SetActive(level >= 1);
                if (dmgCable) dmgCable.SetActive(level >= 2);
                if (dmgEyeCrack) dmgEyeCrack.SetActive(level >= 3);
                deadLens = level >= 1 ? 1 : -1;
            }
        }
        const float IrisSign = 1;

        Func<RivetSim> sim;
        LevelEffects fx;
        WatcherRig rig;
        RivetSim.Watcher w;
        Transform beam, floorGlow; Material beamMat, glowMat; Light eyeLight, beamLight;
        Transform leftDoor, rightDoor; Light doorWarn; float leftSeen, rightSeen, warnT;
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
            var hull = Resources.Load<GameObject>(CeramicPath);
            if (hull) BuildCeramic(r, body, hull);
            else { BuildPrimitiveHull(body); BuildEye(r, body); }
            // the collar's six tentacles: one skinned, banded tube each
            float[] roots = { -2.1f, -1.3f, -0.5f, 0.5f, 1.3f, 2.1f };
            for (int i = 0; i < roots.Length; i++)
            {
                if (!hull) Part(PrimitiveType.Sphere, "Socket", body, new Vector3(roots[i] * 0.55f, -1.1f, 0.35f), Vector3.one * 0.24f, steel);
                var mat = Lit("Tentacle", TentacleWhite, 0.05f, 0.35f, Crackle * 0f);
                r.tentacleMats.Add(mat);
                if (r.ceramic)
                {
                    var weak = Lit("Weak Point", Color.black, 0, 0.3f, new Color(0.6f, 0.82f, 1f) * 0.6f);
                    r.weakMats.Add(weak);
                    r.tentacles.Add(RingChain(r.root, mat, weak, i));
                }
                else r.tentacles.Add(TentacleTube(r.root, mat, i));
                var tip = new GameObject("Electrode").transform; tip.SetParent(r.root, false);
                Part(PrimitiveType.Sphere, "Electrode", tip, Vector3.zero, new Vector3(0.12f, 0.2f, 0.12f), steel);
                Part(PrimitiveType.Sphere, "Spark", tip, new Vector3(0, -0.1f, 0), Vector3.one * 0.07f, Lit("Electrode Glow", Color.black, 0, 0.1f, Crackle * 3f));
                r.tips.Add(tip);
            }
            return r;
        }

        public const string CeramicPath = "RivetWatcher/WatcherCeramic";
        public static readonly Color TentacleWhite = new(0.66f, 0.67f, 0.68f);
        static Material brass, coreCable;

        // the sockets on the collar, rig-local: the sim's tentacle roots (px from the centre) scaled onto the body
        public static Vector3 SocketLocal(float rootDX, bool ceramic) =>
            ceramic ? new Vector3(rootDX / 100f * 0.36f, -1.3f, -0.2f) : new Vector3(rootDX / 100f * 0.55f, -1.1f, -0.55f);

        static void BuildCeramic(WatcherRig r, Transform body, GameObject hull)
        {
            r.ceramic = true;
            Transform Add(string n, Transform parent)
            {
                var src = hull.transform.Find(n); if (!src) return null;
                var go = Instantiate(src.gameObject, parent, false); go.name = n;
                return go.transform;
            }
            Material Instance(Renderer rd, string name)
            {
                var mats = rd.materials;   // per-rig copies: each Watcher drives its own glow
                foreach (var m in mats) if (m.name.StartsWith(name)) return m;
                return null;
            }
            foreach (var n in new[] { "WC_Mantle", "WC_Stencil", "WC_Crack", "WC_Housing", "WC_Collar", "WC_Cables" }) Add(n, body);
            r.dmgCrack = Add("WC_Dmg1_Crack", body)?.gameObject; r.dmgCable = Add("WC_Dmg2_Cable", body)?.gameObject; r.dmgEyeCrack = Add("WC_Dmg3_EyeCrack", body)?.gameObject;
            r.SetDamage(0);
            for (int i = 0; i < 4; i++)
            {
                var lens = Add("WC_SideLens_" + i, body);
                r.lensMats.Add(lens.GetComponent<Renderer>().material);
            }
            r.lensMat = r.lensMats[0];
            // the eye's glass: a faint additive sheen (an opaque dome would hide the iris behind it)
            var glass = Add("WC_EyeGlass", body);
            r.eyeGlass = LevelEffects.Additive(); r.eyeGlass.SetTexture("_BaseMap", Texture2D.whiteTexture); r.eyeGlass.SetColor("_BaseColor", new Color(0.35f, 0.08f, 0.25f, 0.18f));
            glass.GetComponent<Renderer>().sharedMaterial = r.eyeGlass;
            r.pupil = Add("WC_Pupil", body);
            var pr = r.pupil.GetComponent<Renderer>();
            r.pupilMat = Instance(pr, "WC_Pupil"); r.irisMat = Instance(pr, "WC_IrisGlow");
            r.iris = new GameObject("Iris").transform; r.iris.SetParent(body, false);
            for (int k = 0; k < 8; k++) r.blades.Add(Add("WC_IrisBlade_" + k, r.iris));
            r.SetIris(1);
            var veins = Add("WC_Veins", body);
            if (veins)
                foreach (var m in veins.GetComponent<Renderer>().materials)
                    if (m.name.StartsWith("WC_Vein")) { r.veinMats.Add(m); r.veinBase.Add(m.GetColor("_EmissionColor")); }
            if (!brass) brass = Lit("Tentacle Brass", new Color(0.72f, 0.52f, 0.22f), 0.9f, 0.5f);
            if (!coreCable) coreCable = Lit("Tentacle Core", new Color(0.04f, 0.04f, 0.045f), 0.2f, 0.3f);
        }

        // A ring-chain tentacle (concept v0.5): a thin cable core skinned smoothly along the bones, and on each bone a
        // short ceramic ring (brass every 4th) held rigidly to it, so when the bones spread the gaps open on the core; a
        // glowing weak-point joint 60% of the way down. Bind pose hangs straight down from the root at RingStep.
        const float RingStep = 0.2f;
        static Transform[] RingChain(Transform root, Material ceramicMat, Material weakMat, int index)
        {
            var go = new GameObject("Tentacle " + index); go.transform.SetParent(root, false);
            var bones = new Transform[Segments + 1];
            var bind = new Matrix4x4[Segments + 1];
            for (int k = 0; k <= Segments; k++)
            {
                bones[k] = new GameObject("Bone " + k).transform; bones[k].SetParent(root, false);
                bones[k].localPosition = new Vector3(0, -k * RingStep, 0);
                bind[k] = Matrix4x4.Translate(new Vector3(0, k * RingStep, 0));
            }
            var v = new List<Vector3>(); var n = new List<Vector3>(); var w = new List<BoneWeight>();
            var tris = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };   // ceramic, brass, core, weak
            const int Sides = 14;
            int weakBone = Mathf.RoundToInt(Segments * 0.6f);
            void Ring(int bone, float y0, float y1, float rad, int sub)
            {
                int b = v.Count;
                for (int j = 0; j <= Sides; j++)
                {
                    float a = j * Mathf.PI * 2 / Sides; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    foreach (var (y, rr) in new[] { (y0, rad * 0.82f), (y0 - 0.012f, rad), (y1 + 0.012f, rad), (y1, rad * 0.82f) })
                    { v.Add(new Vector3(0, y, 0) + d * rr); n.Add(d); w.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1 }); }
                }
                for (int j = 0; j < Sides; j++)
                    for (int q = 0; q < 3; q++)
                    {
                        int a0 = b + j * 4 + q, a1 = a0 + 4;
                        tris[sub].AddRange(new[] { a0, a1, a0 + 1, a0 + 1, a1, a1 + 1 });
                    }
                // caps (the lips' inner faces are hidden by the core)
                int c0 = v.Count; v.Add(new Vector3(0, y0, 0)); n.Add(Vector3.up); w.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1 });
                int c1 = v.Count; v.Add(new Vector3(0, y1, 0)); n.Add(Vector3.down); w.Add(new BoneWeight { boneIndex0 = bone, weight0 = 1 });
                for (int j = 0; j < Sides; j++)
                {
                    tris[sub].AddRange(new[] { c0, b + (j + 1) * 4, b + j * 4 });
                    tris[sub].AddRange(new[] { c1, b + j * 4 + 3, b + (j + 1) * 4 + 3 });
                }
            }
            for (int k = 1; k <= Segments; k++)
            {
                float y = -k * RingStep, rad = Mathf.Lerp(0.135f, 0.075f, k / (float)Segments);
                if (k == weakBone) Ring(k, y + 0.07f, y - 0.07f, rad * 1.18f, 3);
                else if (k < Segments) Ring(k, y + 0.06f, y - 0.06f, rad, k % 4 == 0 ? 1 : 0);
            }
            // the core: a smooth cable from root to tip, blended between bones so it stretches with them
            const int CoreSides = 8, Sub = 3;
            int rings = Segments * Sub + 1, cb = v.Count;
            for (int q = 0; q < rings; q++)
            {
                float sPos = q / (float)Sub; int k0 = Mathf.Min(Mathf.FloorToInt(sPos), Segments - 1); float f = sPos - k0;
                float rad = Mathf.Lerp(0.055f, 0.03f, sPos / Segments);
                for (int j = 0; j <= CoreSides; j++)
                {
                    float a = j * Mathf.PI * 2 / CoreSides; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    v.Add(new Vector3(0, -sPos * RingStep, 0) + d * rad); n.Add(d);
                    w.Add(new BoneWeight { boneIndex0 = k0, weight0 = 1 - f, boneIndex1 = k0 + 1, weight1 = f });
                }
            }
            for (int q = 0; q < rings - 1; q++)
                for (int j = 0; j < CoreSides; j++)
                {
                    int a = cb + q * (CoreSides + 1) + j, b2 = a + CoreSides + 1;
                    tris[2].AddRange(new[] { a, a + 1, b2, a + 1, b2 + 1, b2 });
                }
            var mesh = new Mesh { name = "Ring Chain", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.boneWeights = w.ToArray();
            mesh.subMeshCount = 4;
            for (int i = 0; i < 4; i++) mesh.SetTriangles(tris[i], i);
            mesh.bindposes = bind;
            mesh.RecalculateBounds();
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh; smr.bones = bones; smr.rootBone = bones[0];
            foreach (var m in new[] { ceramicMat, brass, coreCable, weakMat }) m.SetFloat("_Cull", 0);   // both faces: the rings are seen end-on as they curl
            smr.sharedMaterials = new[] { ceramicMat, brass, coreCable, weakMat };
            smr.updateWhenOffscreen = true; smr.quality = SkinQuality.Bone2;
            return bones;
        }

        // A tentacle: a banded steel tube (radius 0.1 at the root to 0.055 at the tip, a raised band on every segment)
        // skinned to Segments + 1 bones. Its bind pose hangs straight down from the root; Lay moves the bones.
        const float BindStep = 0.1f;
        static Transform[] TentacleTube(Transform root, Material mat, int index)
        {
            var go = new GameObject("Tentacle " + index); go.transform.SetParent(root, false);
            var bones = new Transform[Segments + 1];
            var bind = new Matrix4x4[Segments + 1];
            for (int k = 0; k <= Segments; k++)
            {
                bones[k] = new GameObject("Bone " + k).transform; bones[k].SetParent(root, false);
                bones[k].localPosition = new Vector3(0, -k * BindStep, 0);
                bind[k] = Matrix4x4.Translate(new Vector3(0, k * BindStep, 0));
            }
            const int Sides = 10, Sub = 4;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var w = new List<BoneWeight>(); var tri = new List<int>();
            int rings = Segments * Sub + 1;
            for (int q = 0; q < rings; q++)
            {
                float s = q / (float)Sub;                       // position along the bones (0..Segments)
                int k0 = Mathf.Min(Mathf.FloorToInt(s), Segments - 1); float f = s - k0;
                float rad = Mathf.Lerp(0.1f, 0.055f, s / Segments) * (q % Sub == 1 || q % Sub == 2 ? 1.16f : 1f);   // the bands
                if (q == rings - 1) rad *= 0.7f;
                for (int j = 0; j <= Sides; j++)
                {
                    float a = j * Mathf.PI * 2 / Sides; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    v.Add(new Vector3(0, -s * BindStep, 0) + d * rad); n.Add(d);
                    w.Add(new BoneWeight { boneIndex0 = k0, weight0 = 1 - f, boneIndex1 = k0 + 1, weight1 = f });
                }
            }
            for (int q = 0; q < rings - 1; q++)
                for (int j = 0; j < Sides; j++)
                {
                    int a = q * (Sides + 1) + j, b = a + Sides + 1;
                    tri.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                }
            var mesh = new Mesh { name = "Tentacle" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.boneWeights = w.ToArray(); mesh.SetTriangles(tri, 0); mesh.bindposes = bind;
            mesh.RecalculateBounds();
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh; smr.bones = bones; smr.rootBone = bones[0]; smr.sharedMaterial = mat; smr.updateWhenOffscreen = true;
            smr.quality = SkinQuality.Bone2;
            return bones;
        }

        static void BuildPrimitiveHull(Transform body)
        {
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
            Part(PrimitiveType.Cube, "Collar", body, new Vector3(0, -0.95f, 0.5f), new Vector3(2.4f, 0.32f, 1.0f), graphite);
        }

        static void BuildEye(WatcherRig r, Transform body)
        {
            Part(PrimitiveType.Cylinder, "Eye Socket", body, new Vector3(0, 0, 0.12f), new Vector3(1.75f, 0.08f, 1.75f), graphite, new Vector3(90, 0, 0));
            r.eyeGlass = Lit("Watcher Eye", new Color(0.12f, 0.02f, 0.08f), 0, 0.1f, Magenta * 0.25f);
            Part(PrimitiveType.Sphere, "Eye", body, new Vector3(0, 0, 0.1f), new Vector3(1.45f, 1.45f, 0.9f), r.eyeGlass);
            r.irisMat = Lit("Watcher Iris", new Color(0.3f, 0.04f, 0.18f), 0, 0.1f, Magenta * 1.4f);
            r.iris = Part(PrimitiveType.Cylinder, "Iris", body, new Vector3(0, 0, -0.36f), new Vector3(0.9f, 0.01f, 0.9f), r.irisMat, new Vector3(90, 0, 0)).transform;
            r.pupilMat = Lit("Watcher Pupil", Color.black, 0, 0.1f, Magenta * 4f);
            r.pupil = Part(PrimitiveType.Sphere, "Pupil", body, new Vector3(0, 0, -0.37f), new Vector3(0.3f, 0.3f, 0.05f), r.pupilMat).transform;
            // the four small lenses, each its own material so they can wake one by one; set in their armoured barrels
            foreach (var p in new[] { new Vector3(-1.05f, 0.45f, -0.08f), new Vector3(1.05f, 0.45f, -0.08f), new Vector3(-0.95f, -0.62f, -0.08f), new Vector3(0.95f, -0.62f, -0.08f) })
            {
                var lm = Lit("Watcher Lens", Color.black, 0, 0.1f, Magenta * 2.5f);
                r.lensMats.Add(lm);
                Part(PrimitiveType.Sphere, "Lens", body, p, Vector3.one * 0.16f, lm);
            }
            r.lensMat = r.lensMats[0];
        }

        // Lays a tentacle along points (in the rig root's parent space): bone k sits on point k, its length axis along the curve.
        public static void Lay(WatcherRig rig, int i, Vector3[] pts)
        {
            var bones = rig.tentacles[i];
            for (int k = 0; k < bones.Length; k++)
            {
                var d = k < pts.Length - 1 ? pts[k + 1] - pts[k] : pts[k] - pts[k - 1];
                bones[k].position = rig.root.parent.TransformPoint(pts[k]);
                bones[k].rotation = rig.root.parent.rotation * Quaternion.FromToRotation(Vector3.down, d.sqrMagnitude > 1e-8f ? d : Vector3.down);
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
            v.WellDressing();
            if (v.rig.ceramic)
            {
                v.DamageSmoke();
                // a dim cold key from above the arena on the body, so the white ceramic still reads white under the eye's magenta
                var key = new GameObject("Watcher Key").AddComponent<Light>();
                key.transform.SetParent(v.rig.root, false); key.transform.localPosition = new Vector3(-1.5f, 2.2f, -2.6f);
                key.type = LightType.Point; key.color = new Color(0.75f, 0.84f, 1f); key.range = 9f; key.intensity = 6f;
            }
            // the blast doors LevelBuilder built at full height, and an amber warning lamp for the right door's rise
            var s = sim();
            var built = parent.Find(s.level.name);
            if (built && s.leftGate != null)
            {
                v.leftDoor = built.Find(LevelBuilder.BlastDoorName(s.leftGate.slot));
                v.rightDoor = built.Find(LevelBuilder.BlastDoorName(s.rightGate.slot));
                v.leftSeen = s.leftGate.top; v.rightSeen = s.rightGate.top;
                v.doorWarn = new GameObject("Door Warning").AddComponent<Light>();
                v.doorWarn.transform.SetParent(go.transform, false);
                v.doorWarn.transform.localPosition = RivetSpace.ToWorld(s.rightGate.slot.center.x, s.rightGate.Floor - 30, -1.0f);
                v.doorWarn.type = LightType.Point; v.doorWarn.color = new Color(1f, 0.55f, 0.1f); v.doorWarn.range = 3.5f; v.doorWarn.intensity = 0;
            }
            v.UpdateDoors(0);
            return v;
        }

        // ---------------- the descent ----------------
        // An in-engine cutscene when Rivet reaches the first blast shield (Matt; cutscene production review, all changes
        // approved 2026-10-30), driven by RivetGame (descentT 0..Length; < 0 = not playing). Until then it hangs up in the
        // dark, coiled, its eye shut.
        //  0.0-0.8 high in the dark: its lenses glint far above while the camera rises from Rivet past the winch gear
        //  0.8-2.6 it lowers on its cables, backlit by one cold light from above: a silhouette for a second, then detail;
        //          dust and rust flakes shake off its cables
        //  2.6-3.8 a jolt, a 15 cm bounce on the cables and a 3 degree sway that dies over 1.5 s; the tentacles uncoil,
        //          the outer pair first, 80 ms apart, each whipping out with white-blue sparks at its tip
        //  3.8-5.6 the four small lenses snap on 60 ms apart, the iris shutter twitches twice, a pause, then it snaps open
        //          in a flood of magenta and drifts onto Rivet, locking with a slight overshoot (an insert of Rivet 5.0-5.6)
        //  5.6-6.4 back in the play frame, the tentacles in their first attack pose
        public const float DescentLength = 7.15f, JoltAt = 2.6f, LensesAt = 3.85f, EyeOpensAt = 4.65f, InsertAt = 4.85f, RedAt = 5.75f, BackAt = 6.35f, LowerAt = 0.8f;   // a 1.5 s insert since 2026-11-04 (RIVET reacts)
        public float descentT = -1;
        public bool Descending => descentT >= 0;
        public bool hidden = true;
        public Vector3 HomeWorld => transform.TransformPoint(rigHome);
        public Vector3 RivetWorld;     // where to look (set by RivetGame), for the eye to lock onto
        bool eyeOpened;
        readonly bool[] whipped = new bool[RivetSim.WATCHER_HP];
        Light backLight, frontFill;
        ParticleSystem flakes;

        // the order the tentacles uncoil in: the outer pair, then the middle pair, then the inner pair, 80 ms apart
        float UncoilStart(int i)
        {
            int n = w.tentacles.Count;
            int rank = Mathf.Min(i, n - 1 - i);          // 0 outer .. 2 inner
            return JoltAt + 0.05f + rank * 0.16f + (i < n / 2 ? 0 : 0.08f);
        }

        LineRenderer[] winchCables; Vector3 drumTop;
        float cableSlack;   // set by the state being drawn: a little sag while it hangs, more as it is lowered, none when the cables are taut

        void LateUpdate()
        {
            if (winchCables == null || rig == null) return;
            bool show = rig.root.gameObject.activeSelf && (w != null);
            foreach (var c in winchCables) c.gameObject.SetActive(show);
            if (!show) return;
            float t = Time.time;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1 : 1;
                var to = transform.InverseTransformPoint(rig.root.TransformPoint(new Vector3(side * 1.3f, 2.5f, 0)));
                var from = drumTop + new Vector3(side * 1.4f, 0, 0);
                from.y = Mathf.Max(from.y, to.y + 2.5f);   // pulled up through the ceiling as it is yanked
                WatcherRail.Hang(winchCables[i], i, from, to, cableSlack, t, 0.5f);
            }
        }

        void UpdateDescent(float t)
        {
            cableSlack = t < LowerAt ? 0.1f : t < JoltAt ? 0.55f : 0.12f + 0.5f * Mathf.Exp(-(t - JoltAt) * 2f);   // pays out as it is lowered, bounces and settles
            float drop = t < LowerAt ? 4.4f : t < JoltAt ? Mathf.Lerp(4.4f, 0, Mathf.SmoothStep(0, 1, (t - LowerAt) / (JoltAt - LowerAt))) : 0;
            // the jolt: a 15 cm bounce on the cables and a 3 degree sway, both dying away over 1.5 s
            float since = t - JoltAt;
            float bounce = since > 0 ? -0.15f * Mathf.Exp(-since * 3f) * Mathf.Cos(since * 11f) : 0;
            float sway = since > 0 ? 3 * Mathf.Exp(-since * 2f) * Mathf.Sin(since * 4.2f) : t > LowerAt ? Mathf.Sin(t * 2.2f) * 1.5f : 0;
            rig.root.localPosition = rigHome + new Vector3(0, drop + (since > 0 ? bounce + 0.15f * Mathf.Exp(-since * 3f) : 0), 0);
            rig.root.localRotation = Quaternion.Euler(0, 0, sway);
            // backlit by one cold light from above: a dark silhouette for a second, then the front comes up
            if (backLight) { backLight.intensity = t < LowerAt ? 0 : t < BackAt ? 26 : Mathf.Lerp(26, 0, (t - BackAt) / 0.8f); backLight.transform.localPosition = rig.root.localPosition + new Vector3(0, 6.5f, 2.6f); }
            if (frontFill) frontFill.intensity = t < LowerAt + 1.0f ? 0 : Mathf.Clamp01((t - LowerAt - 1.0f) / 0.8f) * 2.2f * (t < BackAt ? 1 : Mathf.Clamp01(1 - (t - BackAt) / 0.8f));
            if (flakes) { var em = flakes.emission; em.enabled = t > LowerAt && t < JoltAt + 0.6f; flakes.transform.localPosition = rig.root.localPosition + new Vector3(0, 3.5f, 1.0f); }
            // the four small lenses: glinting far above, then snapping on one by one
            for (int k = 0; k < rig.lensMats.Count; k++)
            {
                float on = t < LensesAt ? 0.35f + 0.25f * Mathf.PerlinNoise(t * 3, k) : t < LensesAt + k * 0.06f ? 0.1f : 3f;
                rig.lensMats[k].SetColor("_EmissionColor", Magenta * on);
            }
            // the iris shutter: shut, two twitches, a pause, then it snaps open in a flood of magenta
            float open;
            if (t < LensesAt + 0.3f) open = 0;
            else if (t < EyeOpensAt) open = Mathf.Max(Twitch(t - 4.15f), Twitch(t - 4.33f)) * 0.3f;
            else open = Mathf.Clamp01((t - EyeOpensAt) / 0.08f);
            float flare = t < EyeOpensAt ? 1 : 1 + 4f * Mathf.Exp(-(t - EyeOpensAt) * 2.2f);
            rig.irisMat.SetColor("_EmissionColor", Magenta * 1.6f * Mathf.Max(open, 0.04f) * flare);
            rig.eyeGlass.SetColor("_EmissionColor", Magenta * (t < EyeOpensAt ? 0.03f : 0.25f));   // dark until it opens
            rig.pupilMat.SetColor("_EmissionColor", Magenta * 6f * open * flare);
            rig.pupil.gameObject.SetActive(open > 0.05f);
            if (rig.ceramic) rig.SetIris(open); else rig.iris.localScale = new Vector3(0.3f + 0.6f * open, 0.01f, 0.3f + 0.6f * open);
            rig.SetVeins(t < EyeOpensAt ? 0.05f + 0.1f * Mathf.Clamp01((t - LensesAt) / 0.8f) : 1.6f * flare / 2.5f + 0.4f);   // the veins light up the body from the eye
            eyeLight.intensity = t < EyeOpensAt ? 0 : 7 * flare;
            if (open >= 1 && !eyeOpened) { eyeOpened = true; if (fx) fx.Sparks(rig.pupil.position, 30, Magenta); }
            if (t < EyeOpensAt) eyeOpened = false;
            // the eye drifts and locks onto Rivet: 0.3 s with a slight overshoot
            float lockK = t < EyeOpensAt ? 0 : Mathf.Clamp01((t - EyeOpensAt) / 0.3f);
            float over = lockK < 1 ? Mathf.SmoothStep(0, 1.12f, lockK) : 1 + 0.12f * Mathf.Exp(-(t - EyeOpensAt - 0.3f) * 8) * Mathf.Cos((t - EyeOpensAt - 0.3f) * 20);
            var toHim = rig.root.InverseTransformPoint(RivetWorld); toHim.z = 0;
            var gaze = Vector3.ClampMagnitude(toHim * 0.06f, 0.28f) * over + new Vector3(0.12f, 0.05f, 0) * (1 - lockK);
            rig.Gaze(gaze);
            // tentacles: coiled under the collar; each uncoils on its turn with a whip at the tip, rears and writhes; by
            // the cut back to play they're in their first attack pose (the outer pair half reared)
            for (int i = 0; i < w.tentacles.Count; i++)
            {
                var r = Root(i);
                float side = (w.tentacles[i].rootX - w.def.cx) >= 0 ? 1 : -1, spread = Mathf.Abs(w.tentacles[i].rootX - w.def.cx) / 100f;
                var tipC = r + new Vector3(side * 0.25f, -0.35f, -0.1f);
                var coil = Curve(r, r + new Vector3(side * 0.7f, -0.9f, 0), tipC + new Vector3(-side * 0.6f, -0.5f, 0), tipC);
                float u0 = UncoilStart(i);
                float uk = Mathf.Clamp01((t - u0) / 0.45f);
                float uncoil = uk <= 0 ? 0 : uk < 1 ? 1 - Mathf.Pow(1 - uk, 3) * Mathf.Cos(uk * 6) : 1;   // overshoots: the whip
                var wave = WavePose(i, side, spread, t);
                var attack = (i == 0 || i == w.tentacles.Count - 1) ? RearPose(i, 0.45f, t) : RestPose(i, t);
                float settle = Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - (BackAt - 0.6f)) / 0.6f));
                var p = new Vector3[coil.Length];
                for (int k = 0; k < p.Length; k++) p[k] = Vector3.Lerp(Vector3.LerpUnclamped(coil[k], wave[k], uncoil), attack[k], settle);
                pose[i] = p;
                Lay(rig, i, p);
                if (uk >= 0.55f && !whipped[i]) { whipped[i] = true; if (fx) { fx.Sparks(rig.tips[i].position, 14, Crackle); fx.Sparks(rig.tips[i].position, 6, Color.white); } }
                if (t < u0) whipped[i] = false;
                rig.tentacleMats[i].color = TentacleWhite;
                float crackle = t > u0 && t < BackAt ? 0.35f + 0.9f * Mathf.PerlinNoise(t * 30, i) : 0.1f;
                rig.tentacleMats[i].SetColor("_EmissionColor", Crackle * crackle);
                if (fx && t > u0 && t < BackAt && UnityEngine.Random.value < 0.12f) fx.Sparks(rig.tips[i].position, 1, Crackle);
                joints[i].gameObject.SetActive(false);
            }
            beam.gameObject.SetActive(false); floorGlow.gameObject.SetActive(false); beamLight.intensity = 0;
        }

        static float Twitch(float x) => x < 0 || x > 0.12f ? 0 : Mathf.Sin(x / 0.12f * Mathf.PI);

        // The well above the arena: the winch housing and cable drums it hangs from, chains hanging down past the first
        // shield with condensation dripping off them, a cold light from above (the descent's backlight) and a front fill.
        void WellDressing()
        {
            var dark = Lit("Winch Steel", new Color(0.16f, 0.17f, 0.19f), 0.7f, 0.3f);
            var rust = Lit("Winch Rust", new Color(0.3f, 0.14f, 0.07f), 0.3f, 0.1f);
            var top = rigHome + new Vector3(0, 4.4f, 0);
            Part(PrimitiveType.Cube, "Winch Housing", transform, top + new Vector3(0, 8.6f, 1.4f), new Vector3(4.2f, 1.2f, 1.6f), dark);
            Part(PrimitiveType.Cube, "Winch Gearbox", transform, top + new Vector3(2.4f, 8.4f, 1.3f), new Vector3(0.9f, 0.9f, 1.2f), rust);
            foreach (float sx in new[] { -1.4f, 1.4f })
            {
                Part(PrimitiveType.Cylinder, "Cable Drum", transform, top + new Vector3(sx, 7.6f, 1.25f), new Vector3(0.9f, 0.45f, 0.9f), dark, new Vector3(0, 0, 90));
                for (int k = -2; k <= 2; k++) Part(PrimitiveType.Cylinder, "Drum Wrap", transform, top + new Vector3(sx + k * 0.08f, 7.6f, 1.25f), new Vector3(0.96f, 0.025f, 0.96f), rust, new Vector3(0, 0, 90));
            }
            // chains hanging down the near side of the well, toward the first shield, dripping
            var s = sim(); float x0 = s.watcher.def.doorX;
            foreach (var cx in new[] { x0 - 60f, x0 + 70f, x0 + 210f })
            {
                var a = RivetSpace.ToWorld(cx, s.watcher.def.y - 900, -0.6f + (cx % 3) * 0.1f);
                float len = 4.2f + (cx % 5) * 0.3f;
                for (int k = 0; k < 26; k++)
                    Part(PrimitiveType.Cylinder, "Chain Link", transform, a + new Vector3(0, -k * len / 26f, 0), new Vector3(0.05f, len / 52f, k % 2 == 0 ? 0.05f : 0.015f), dark, new Vector3(0, k % 2 * 90, 0));
                var drip = new GameObject("Condensation").AddComponent<ParticleSystem>();
                drip.transform.SetParent(transform, false); drip.transform.localPosition = a + new Vector3(0, -len, 0);
                drip.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var m = drip.main; m.loop = true; m.startLifetime = 1.4f; m.startSpeed = 0; m.gravityModifier = 0.6f; m.startSize = 0.025f; m.maxParticles = 20;
                m.startColor = new Color(0.7f, 0.8f, 0.9f, 0.7f);
                var e = drip.emission; e.rateOverTime = 1.3f;
                var sh = drip.shape; sh.enabled = false;
                drip.GetComponent<ParticleSystemRenderer>().sharedMaterial = LevelEffects.Additive();
                drip.Play();
            }
            // v0.13.5: it hangs from the two winch drums on cables (they go taut for the yank)
            var cableMat = Lit("Winch Cable", new Color(0.2f, 0.2f, 0.22f), 0.7f, 0.5f);
            winchCables = new[] { WatcherRail.MakeCable(transform, cableMat, 0.11f), WatcherRail.MakeCable(transform, cableMat, 0.11f) };
            drumTop = top + new Vector3(0, 7.6f, 1.25f);
            backLight = new GameObject("Descent Backlight").AddComponent<Light>();
            backLight.transform.SetParent(transform, false); backLight.type = LightType.Spot; backLight.spotAngle = 50; backLight.range = 14;
            backLight.color = new Color(0.65f, 0.78f, 1f); backLight.intensity = 0;
            backLight.transform.localPosition = rigHome + new Vector3(0, 6.5f, 2.6f);
            backLight.transform.rotation = Quaternion.LookRotation(Vector3.down + Vector3.back * 0.35f);
            frontFill = new GameObject("Descent Fill").AddComponent<Light>();
            frontFill.transform.SetParent(rig.root, false); frontFill.type = LightType.Point; frontFill.range = 7;
            frontFill.color = new Color(0.55f, 0.62f, 0.75f); frontFill.intensity = 0; frontFill.transform.localPosition = new Vector3(0, -1.2f, -3.2f);
            // dust and rust flakes shaken off its cables as it comes down
            flakes = new GameObject("Cable Flakes").AddComponent<ParticleSystem>();
            flakes.transform.SetParent(transform, false);
            flakes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var fm = flakes.main; fm.loop = true; fm.startLifetime = 2.5f; fm.startSpeed = 0.2f; fm.gravityModifier = 0.25f; fm.maxParticles = 300;
            fm.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f); fm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.24f, 0.12f, 0.9f), new Color(0.55f, 0.53f, 0.5f, 0.8f));
            var fe = flakes.emission; fe.rateOverTime = 90; fe.enabled = false;
            var fsh = flakes.shape; fsh.shapeType = ParticleSystemShapeType.Box; fsh.scale = new Vector3(1.8f, 3f, 0.3f);
            flakes.GetComponent<ParticleSystemRenderer>().sharedMaterial = LevelEffects.AlphaBlend();
            flakes.Play();
        }

        // reared up and out to its side, each one writhing on its own beat: an S that curls and uncurls, the tip lashing
        Vector3[] WavePose(int i, float side, float spread, float t)
        {
            var r = Root(i);
            float ph = i * 1.37f, a = Mathf.Sin(t * 2.6f + ph), b = Mathf.Sin(t * 1.9f + ph * 2);
            var tip = r + new Vector3(side * (1.3f + spread * 0.9f + 0.35f * a), -0.6f + 0.9f * b, -0.5f + 0.2f * a);
            return Curve(r, r + new Vector3(side * (0.3f + 0.4f * b), -1.3f, 0), tip + new Vector3(-side * 0.6f * a, -1.0f - 0.4f * b, 0), tip);
        }

        Vector3 Root(int i) => rig.root.localPosition + SocketLocal(w.tentacles[i].rootX - w.def.cx, rig.ceramic);   // the sockets on the collar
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

        // The doors follow the sim: slid up from (or down into) their floor slots. Dust and sparks where one stops at
        // the ceiling or the floor, and the right door's lamp flashes amber before it comes back up.
        void UpdateDoors(float dt)
        {
            var s = sim?.Invoke();
            if (s == null || s.leftGate == null) return;
            void Door(Transform door, RivetSim.Gate g, ref float seen)
            {
                if (!door) return;
                door.localPosition = new Vector3(0, -(g.top - RivetSim.GATE_CEILING) / 100f, 0);
                bool stopped = Mathf.Abs(g.top - seen) < 0.01f;
                if (!stopped && fx && Mathf.Abs(g.top - g.Target) < 0.01f)
                {
                    // it has just arrived: a jolt of sparks and grit at the slot (or under the ceiling)
                    var at = RivetSpace.ToWorld(g.slot.center.x, g.top <= RivetSim.GATE_CEILING + 1 ? RivetSim.GATE_CEILING + 20 : g.Floor - 4, -0.45f);
                    fx.Sparks(at, 14, new Color(1f, 0.75f, 0.45f));
                    fx.Spray(RivetSpace.ToWorld(g.slot.center.x, g.Floor - 4, -0.45f), 10, new Color(0.4f, 0.4f, 0.42f), 0.4f, 1.6f, 0.8f);
                }
                seen = g.top;
            }
            Door(leftDoor, s.leftGate, ref leftSeen);
            Door(rightDoor, s.rightGate, ref rightSeen);
            if (doorWarn)
            {
                warnT = s.rightGate.Warning ? warnT + dt : 0;
                doorWarn.intensity = s.rightGate.Warning && Mathf.Repeat(warnT, 0.16f) < 0.08f ? 7 : 0;
                if (s.rightGate.Warning && fx && UnityEngine.Random.value < 0.15f)
                    fx.Sparks(RivetSpace.ToWorld(s.rightGate.slot.x + UnityEngine.Random.value * s.rightGate.slot.width, s.rightGate.Floor - 2, -0.45f), 1, new Color(1f, 0.6f, 0.2f));
            }
        }

        void Update()
        {
            var s = sim?.Invoke();
            if (s == null || s.watcher == null) return;
            w = s.watcher;
            float dt = Time.deltaTime, t = Time.time;
            UpdateDoors(dt);

            if (Descending) { UpdateDescent(descentT); return; }
            if (hidden) { UpdateDescent(0); return; }   // up in the dark until Rivet reaches the shields and it comes down
            if (w.state is RivetSim.WatcherState.Dying or RivetSim.WatcherState.Dead) { UpdateDeath(dt, t); return; }
            if (seenState is RivetSim.WatcherState.Dying or RivetSim.WatcherState.Dead) Restore();   // put back (resume after game over)
            seenState = w.state;
            cableSlack = 0.1f + 0.04f * Mathf.Sin(Time.time * 1.1f);   // hanging in the fight: a little sag that breathes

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
                else rig.tentacleMats[i].color = TentacleWhite;
                rig.tentacleMats[i].SetColor("_EmissionColor", (tn.damaged ? new Color(1f, 0.55f, 0.3f) : Crackle) * crackle);
                joints[i].gameObject.SetActive(false);
                // the weak point: dim at rest, pulsing hard while pinned (the Slam target), dead once it's broken
                rig.SetWeak(i, tn.state == RivetSim.TentacleState.Broken ? 0 : tn.state == RivetSim.TentacleState.Pinned ? 2.5f + 2.5f * Mathf.Sin(t * 9) : 0.6f);
            }
            UpdateDamage(dt, t);

            // the eye: the iris closes to a pinpoint through the charge, then the ray sweeps
            float open = 1;
            bool sweeping = w.blast == RivetSim.BlastState.Sweep;
            if (w.blast == RivetSim.BlastState.Charge) open = Mathf.Lerp(1, 0.15f, w.blastT / RivetSim.ChargeTime(w.Phase));
            else if (sweeping) open = 0.15f;
            // damage state 2 on: the iris flickers, catching and slipping
            float flick = rig.damage >= 2 && Mathf.PerlinNoise(t * 6, 7) > 0.72f ? 0.25f + 0.5f * Mathf.PerlinNoise(t * 40, 3) : 1;
            rig.SetIris(open * flick + (1 - flick) * 0.6f);
            float hot = w.blast == RivetSim.BlastState.None ? 1 : 1 + 4 * (1 - open);
            rig.pupilMat.SetColor("_EmissionColor", Magenta * (3 + 3 * hot));
            rig.irisMat.SetColor("_EmissionColor", Magenta * (w.Fighting ? 1.6f : 0.6f) * hot * 0.6f);
            rig.SetLenses(Magenta * (w.Fighting ? 3f : 1.5f) * (0.8f + 0.2f * Mathf.Sin(t * 2)));
            rig.eyeGlass.SetColor("_EmissionColor", Magenta * 0.25f);
            // the eye's light follows the iris: dim while it watches, ramping through the charge, flashing with the blast
            eyeLight.intensity = rig.ceramic
                ? (sweeping ? 8f + 3f * Mathf.PerlinNoise(t * 30, 1) : w.blast == RivetSim.BlastState.Charge ? Mathf.Lerp(1.8f, 7f, 1 - open) : 1.8f) * (rig.damage >= 2 ? Mathf.Lerp(0.6f, 1, flick) : 1)
                : 2.5f + 2 * (hot - 1);
            // the veins: a slow pulse up the body, brighter through the charge
            rig.SetVeins((0.75f + 0.25f * Mathf.Sin(t * 1.6f)) * (w.blast == RivetSim.BlastState.None ? 1 : 1 + 1.5f * (1 - open)));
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

            // a slow menacing drift and a 4.2 s sway on its cables (the tentacles keep their own, out of phase)
            rig.root.localPosition = rigHome + new Vector3(0, 0.05f * Mathf.Sin(t * 0.6f), 0);
            rig.root.localRotation = rig.ceramic ? Quaternion.Euler(0, 0, 1.1f * Mathf.Sin(t * Mathf.PI * 2 / 4.2f)) : Quaternion.identity;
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

        // v0.13.5 (Matt): when its last tentacle breaks the Watcher no longer goes dark and falls. It is not dead: the cables that hold it go taut, it jerks
        // down a hand's breadth, and they yank it straight up and out of sight (it comes back for the rooftop fight). The sim is unchanged (Dying for
        // RivetSim.WATCHER_YANK_T, then Dead, which powers the teleporter); this is the same timeline seen as the yank.
        //  0.0-1.0  the eye overloads, white-magenta, the whole machine shaking against the cables
        //  1.0-1.25 the cables snap taut: it drops a little (anticipation)
        //  1.25-2.45 it accelerates up the shaft (ease-in), tentacle stumps trailing, the eye still lit; it's gone before the sim says Dead
        float deathT;
        public const float YankDrop = 0.28f, YankHeight = 22f, YankStart = 1.0f, YankGo = 1.25f, YankEnd = 2.45f;
        // how far the rig is from home (world y) at a moment of the yank: used by the capture strip and the test
        public static float YankOffset(float deathT)
        {
            if (deathT < YankStart) return 0;
            if (deathT < YankGo) { float k = (deathT - YankStart) / (YankGo - YankStart); return -YankDrop * Mathf.Sin(k * Mathf.PI * 0.5f); }
            float u = Mathf.Clamp01((deathT - YankGo) / (YankEnd - YankGo));
            return -YankDrop + (YankHeight + YankDrop) * u * u * u;
        }

        void UpdateDeath(float dt, float t)
        {
            if (seenState is not (RivetSim.WatcherState.Dying or RivetSim.WatcherState.Dead)) { deathT = 0; rig.root.gameObject.SetActive(true); }
            seenState = w.state;
            deathT += dt;
            beam.gameObject.SetActive(false); floorGlow.gameObject.SetActive(false); beamLight.intensity = 0;
            foreach (var j in joints) j.gameObject.SetActive(false);
            cableSlack = deathT < YankStart ? 0.1f : 0;   // taut for the yank
            if (deathT >= YankEnd) { rig.root.gameObject.SetActive(false); eyeLight.intensity = 0; return; }   // out of sight, up in the dark
            if (rig.damage < 3) { rig.SetDamage(3); if (fx) fx.Sparks(rig.pupil.position, 40, Color.white); }
            // the eye overloads and stays lit
            float flare = Mathf.PerlinNoise(t * 30, 0) > 0.4f ? 1 : 0.35f, over = Mathf.Min(deathT, YankStart);
            rig.pupilMat.SetColor("_EmissionColor", Color.Lerp(Magenta, Color.white, 0.5f) * (6 + 10 * over) * flare);
            rig.irisMat.SetColor("_EmissionColor", Magenta * 5 * flare);
            eyeLight.intensity = (6 + 8 * over * flare) * (deathT > YankGo ? Mathf.Lerp(1, 0.3f, (deathT - YankGo) / (YankEnd - YankGo)) : 1);
            float shake = deathT < YankStart ? 0.05f * over : deathT < YankGo ? 0.02f : 0.012f;
            float sway = deathT > YankGo ? Mathf.Sin((deathT - YankGo) * 9) * 0.06f * (deathT - YankGo) : 0;
            rig.root.localPosition = rigHome + new Vector3(sway, YankOffset(deathT), 0) + (Vector3)(UnityEngine.Random.insideUnitCircle * shake);
            rig.root.localRotation = Quaternion.Euler(0, 0, sway * 14);
            if (fx && deathT < YankGo && UnityEngine.Random.value < 0.3f) fx.Sparks(rig.pupil.position + (Vector3)(UnityEngine.Random.insideUnitCircle * 0.8f), 3, Color.white);
            if (!landed && deathT >= YankGo)
            {
                landed = true;   // (the flag now means "the yank has started"): a spray of grit and sparks off the shaft as the cables bite
                if (fx) { var at = rig.root.TransformPoint(new Vector3(0, 1.4f, 0)); fx.Sparks(at, 40, new Color(1f, 0.75f, 0.45f)); fx.Spray(at, 30, new Color(0.45f, 0.45f, 0.48f), 1f, 4f, 1.2f); }
            }
            for (int i = 0; i < w.tentacles.Count; i++)
            {
                // the stumps and slack tentacles hang off the body and trail below it as it rises
                var r = rig.root.TransformPoint(new Vector3((w.tentacles[i].rootX - w.def.cx) / 100f * 0.55f, -1.1f, 0));
                r = transform.InverseTransformPoint(r);
                float trail = Mathf.Clamp01((deathT - YankGo) / 0.6f);
                var tip = r + new Vector3((i - 2.5f) * 0.28f + Mathf.Sin(t * 5 + i) * 0.12f, -(1.5f + 0.9f * trail), -0.1f);
                Lay(rig, i, Curve(r, r + new Vector3(0, -0.5f, 0), tip + new Vector3(0, 0.6f, 0), tip));
                rig.tentacleMats[i].SetColor("_EmissionColor", Color.black);
            }
        }

        bool landed;

        void Restore()
        {
            landed = false; deathT = 0; rig.root.gameObject.SetActive(true);
            rig.root.localRotation = Quaternion.identity; rig.root.localPosition = rigHome;
            rig.eyeGlass.SetColor("_EmissionColor", Magenta * 0.25f);
            foreach (var d in severed) foreach (var p in d) if (p) Destroy(p.gameObject);
            severed.Clear();
            rig.SetDamage(0);
            if (damageSmoke) damageSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        // ---------------- damage states (concept v0.5) ----------------
        // By broken tentacles: 2 cracks the mantle and kills a side lens (its stump already sparks); 4 snaps a cable that
        // swings from the mantle, flickers the iris and starts smoke pouring off the body.
        ParticleSystem damageSmoke;

        void UpdateDamage(float dt, float t)
        {
            if (!rig.ceramic) return;
            int broken = 0;
            foreach (var tn in w.tentacles) if (tn.state == RivetSim.TentacleState.Broken) broken++;
            int level = broken >= 4 ? 2 : broken >= 2 ? 1 : 0;
            if (level != rig.damage)
            {
                if (level > rig.damage && fx)
                {
                    var at = rig.root.TransformPoint(level == 1 ? new Vector3(-0.45f, 3f, -0.6f) : new Vector3(-1.3f, 4.2f, -0.2f));
                    fx.Sparks(at, 30, new Color(1f, 0.75f, 0.45f)); fx.Spray(at, 20, new Color(0.7f, 0.7f, 0.72f), 0.5f, 2f, 1f);
                }
                rig.SetDamage(level);
            }
            if (rig.dmgCable && rig.dmgCable.activeSelf)
            {
                // the snapped cable swings from where it hangs, sparking at its frayed end
                rig.dmgCable.transform.localRotation = Quaternion.Euler(0, 0, 6f * Mathf.Sin(t * 1.7f) + 2f * Mathf.Sin(t * 4.1f));
                if (fx && UnityEngine.Random.value < 0.3f) fx.Sparks(rig.dmgCable.transform.TransformPoint(new Vector3(-1.62f, 0.5f, -0.3f)), 3, new Color(1f, 0.7f, 0.4f));
            }
            if (damageSmoke)
            {
                if (level >= 2 && !damageSmoke.isPlaying) damageSmoke.Play();
                if (level < 2 && damageSmoke.isPlaying) damageSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        void DamageSmoke()
        {
            var go = new GameObject("Damage Smoke"); go.transform.SetParent(rig.root, false); go.transform.localPosition = new Vector3(-1.05f, 0.2f, -0.7f);   // off the cracked flank, rising past the eye
            var ps = damageSmoke = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.playOnAwake = false; main.startLifetime = 3.5f; main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.8f); main.maxParticles = 60; main.startColor = new Color(0.32f, 0.32f, 0.34f, 0.45f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 14;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.6f, 0.4f, 0.2f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.y = new ParticleSystem.MinMaxCurve(0.25f, 0.5f); vel.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.05f); vel.z = new ParticleSystem.MinMaxCurve(0, 0);
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.6f, 1, 2.2f));
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = LevelEffects.AlphaBlend();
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
