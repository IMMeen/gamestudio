using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // How the Scampers look: the Blender model (ScamperArt, concept Art/Concept/Scamper_Concept_v0.2.png, rusty red)
    // with its six clips driven straight from the sim's state through a small playable mixer, like the Loader: run
    // (timed by distance run, so feet stay planted), idle, leap, cling (curled on the pile), tumble (knocked flat) and
    // flung (flailing through the air after a Static Burst, spinning as it flies). Its sensor eye brightens when it
    // senses Rivet and goes dark while it's down. Its eye is red (Matt, 2026-10-20); when it spots Rivet, or another
    // Scamper's alert reaches it, the eye flashes, pulsing quickly between red and a hot white-orange. Falls back to a block figure posed by hand if the art is missing.
    // Reads the sim; never changes it.
    public partial class ScamperVisuals : MonoBehaviour
    {
        // red eye (Matt, 2026-10-20; was the Loader's olive optic): dim pacing, bright when it senses Rivet, and the alert
        // flash pulses up to a hot white-orange
        static readonly Color Idle = new(0.55f, 0.07f, 0.04f), Sensing = new(1f, 0.13f, 0.06f), FlashHot = new(1f, 0.82f, 0.55f);
        const float FlashHz = 9;   // alert pulses per second
        // rusty red over all (Matt, 2026-10-16: grey read too close to the Heavy Loader), dark frame, deep rust accents
        static readonly Color Plate = new(0.48f, 0.18f, 0.11f), Frame = new(0.17f, 0.18f, 0.2f), RustC = new(0.23f, 0.1f, 0.055f);
        const float Fade = 10;   // clip crossfade speed
        const int Run = 0, IdleC = 1, Leap = 2, Cling = 3, Tumble = 4, Flung = 5;

        System.Func<RivetSim> sim;
        LevelEffects fx;
        ScamperArt art;

        // A head cord (concept v0.5, Matt: thin and supple, swinging like a braid, free to touch the body): the 7-bone
        // chain plus its CableTip, run as a soft spring chain after the clips (which hold the cords at rest), so it
        // trails, sways and whips with the body. While the Scamper is on the pile its tip reaches for Rivet's shell.
        class Cord
        {
            public Transform[] b;            // Cable.X.01..07, then CableTip.X
            public Vector3[] p, prev; public float[] len;
            public bool ready;
        }

        class View
        {
            public Transform root, model, body, head, armL, armR, legL, legR, shadow;
            public List<Material> eyes = new(), sparks = new(); public Light light;
            public List<Cord> cords = new();
            public LODGroup lod; public SkinnedMeshRenderer lod0;   // three bodies (about 19,000 / 6,000 / 2,000 triangles) in one LOD group
            public PlayableGraph graph; public AnimationMixerPlayable mixer; public AnimationClipPlayable[] clips;
            public float[] w = new float[6]; public Var vr;
            public float yaw, glow, down, spin, stateT; public RivetSim.ScamperState last;
        }
        readonly List<View> views = new();
        Material plate, frame, rust;

        public static ScamperVisuals Build(Transform parent, System.Func<RivetSim> sim, LevelEffects fx)
        {
            var go = new GameObject("Scampers");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<ScamperVisuals>();
            v.sim = sim; v.fx = fx;
            v.Make();
            return v;
        }

        static Material Lit(Color c, float smooth, float metal)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            return m;
        }

        void Make()
        {
            art = Resources.Load<ScamperArt>(ScamperArt.ResourcePath);
            if (art && !art.Complete) { Debug.LogWarning("RIVET: Scamper art is incomplete (menu RIVET/Create Scamper Art); using blocks."); art = null; }
            if (!art) { plate = Lit(Plate, 0.2f, 0.4f); frame = Lit(Frame, 0.3f, 0.7f); rust = Lit(RustC, 0.1f, 0.2f); }
            foreach (var s in sim().scampers)
            {
                var v = new View { root = new GameObject("Scamper").transform };
                v.root.SetParent(transform, false);
                if (art) { MakeModel(v); SetupVariant(v, s.def.kind); } else MakeBlocks(v);
                v.light = new GameObject("Eye Light").AddComponent<Light>();
                v.light.transform.SetParent(v.root, false); v.light.transform.localPosition = new Vector3(0, 0.42f, -0.9f);
                v.light.type = LightType.Point; v.light.range = 0.9f; v.light.intensity = 0.4f; v.light.color = Idle; v.light.shadows = LightShadows.None;
                v.yaw = 50;
                views.Add(v);
            }
        }

        void MakeModel(View v)
        {
            var m = Instantiate(art.model, v.root, false);
            m.name = "Model"; v.model = m.transform;
            foreach (var r in m.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                var mats = r.materials;   // instances, so each robot's eye glows on its own
                foreach (var mat in mats)
                {
                    if (mat.name.Contains("Sensor")) { mat.EnableKeyword("_EMISSION"); v.eyes.Add(mat); }
                    if (mat.name.Contains("CableSpark")) { mat.EnableKeyword("_EMISSION"); v.sparks.Add(mat); }
                }
            }
            // LODs: the FBX carries CorruptedRobot_Scamper plus _LOD1 and _LOD2 on the same rig; the group switches by screen height
            // (at gameplay size the 2,000-triangle body is used; the full one only in close-ups). The cord spring chain runs only while the
            // full body is on screen.
            SkinnedMeshRenderer r0 = null, r1 = null, r2 = null;
            foreach (var smr in m.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.name.EndsWith("_LOD1")) r1 = smr; else if (smr.name.EndsWith("_LOD2")) r2 = smr; else r0 = smr;
            }
            if (r0 && r1 && r2)
            {
                r1.updateWhenOffscreen = false; r2.updateWhenOffscreen = false;
                var g = m.AddComponent<LODGroup>();
                g.SetLODs(new[] { new LOD(0.22f, new Renderer[] { r0 }), new LOD(0.11f, new Renderer[] { r1 }), new LOD(0.01f, new Renderer[] { r2 }) });
                g.fadeMode = LODFadeMode.None; g.RecalculateBounds();
                v.lod = g; v.lod0 = r0;
            }
            foreach (var side in new[] { "L", "R" })
            {
                var chain = new List<Transform>();
                for (int k = 1; k <= 9; k++) { var t = Find(m.transform, $"Cable.{side}.{k:00}"); if (!t) break; chain.Add(t); }
                var tip = Find(m.transform, $"CableTip.{side}");
                if (chain.Count < 2 || !tip) continue;
                chain.Add(tip);
                var c = new Cord { b = chain.ToArray() };
                c.p = new Vector3[c.b.Length]; c.prev = new Vector3[c.b.Length]; c.len = new float[c.b.Length];
                v.cords.Add(c);
            }
            var anim = m.GetComponentInChildren<Animator>();
            if (!anim) anim = m.AddComponent<Animator>();
            anim.applyRootMotion = false;
            v.graph = PlayableGraph.Create("Scamper");
            v.graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var list = new[] { art.run, art.idle, art.leap, art.cling, art.tumble, art.flung };
            v.mixer = AnimationMixerPlayable.Create(v.graph, list.Length);
            v.clips = new AnimationClipPlayable[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                v.clips[i] = AnimationClipPlayable.Create(v.graph, list[i]);
                v.clips[i].SetApplyFootIK(false);
                v.graph.Connect(v.clips[i], 0, v.mixer, i);
            }
            v.w[IdleC] = 1;
            AnimationPlayableOutput.Create(v.graph, "Out", anim).SetSourcePlayable(v.mixer);
        }

        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var f = Find(c, name); if (f) return f; }
            return null;
        }

        // The cords' spring chain, after the clips have posed the body (and held the cords at rest). rivet: Rivet's
        // centre and radius in world space, for a tip to reach for while the Scamper is on the pile; floorY: the street.
        static void Swing(Cord c, float dt, bool reach, Vector3 rivet, float rivetR, float floorY, int seed)
        {
            int n = c.b.Length;
            if (!c.ready || (c.p[0] - c.b[0].position).sqrMagnitude > 0.25f)   // first frame, or it was teleported
            {
                for (int k = 0; k < n; k++) { c.p[k] = c.prev[k] = c.b[k].position; if (k > 0) c.len[k] = Vector3.Distance(c.b[k].position, c.b[k - 1].position); }
                c.ready = true;
            }
            dt = Mathf.Min(dt, 1 / 30f);
            const int Sub = 2;
            float h = dt / Sub;
            for (int sub = 0; sub < Sub; sub++)
            {
                c.p[0] = c.b[0].position;   // the socket rides on the head
                for (int k = 1; k < n; k++)
                {
                    var rest = c.b[k].position;   // where the draped pose would put it
                    var vel = (c.p[k] - c.prev[k]) * 0.94f;   // a little drag: supple, not floppy
                    c.prev[k] = c.p[k];
                    float stiff = Mathf.Lerp(18f, 3.5f, k / (float)(n - 1));   // firm near the socket, loose at the tip
                    var pull = (rest - c.p[k]) * (1 - Mathf.Exp(-stiff * h));
                    c.p[k] += vel + new Vector3(0, -6f, 0) * h * h + pull;
                    if (reach && k >= n - 2)   // on the pile: the tip feels for Rivet's shell
                    {
                        var d = c.p[k] - rivet; float m = d.magnitude;
                        var onShell = rivet + (m > 1e-4f ? d / m : Vector3.up) * rivetR;
                        c.p[k] += (onShell - c.p[k]) * (1 - Mathf.Exp(-14f * h));
                    }
                }
                for (int it = 0; it < 3; it++)
                    for (int k = 1; k < n; k++)
                    {
                        var d = c.p[k] - c.p[k - 1]; float m = d.magnitude;
                        c.p[k] = c.p[k - 1] + (m > 1e-5f ? d / m : Vector3.down) * c.len[k];
                        if (c.p[k].y < floorY + 0.01f) c.p[k].y = floorY + 0.01f;   // never through the street
                    }
            }
            // turn each bone so its child lands on the simulated point
            for (int k = 0; k < n - 1; k++)
            {
                var from = c.b[k + 1].position - c.b[k].position;
                var to = c.p[k + 1] - c.b[k].position;
                if (from.sqrMagnitude > 1e-8f && to.sqrMagnitude > 1e-8f) c.b[k].rotation = Quaternion.FromToRotation(from, to) * c.b[k].rotation;
            }
        }

        // no art: a block figure built to the concept, posed by hand
        void MakeBlocks(View v)
        {
            v.body = Pivot("Body", v.root, new Vector3(0, 0.2f, 0));   // the body pivots at the hips; limbs at shoulders and hips
            Box(v.body, new Vector3(0, 0.1f, 0.01f), new Vector3(0.2f, 0.17f, 0.15f), plate, 0);   // torso
            Box(v.body, new Vector3(0, 0.15f, 0.07f), new Vector3(0.16f, 0.1f, 0.06f), rust, -20);  // back hump
            Box(v.body, new Vector3(0.03f, 0.08f, -0.08f), new Vector3(0.07f, 0.07f, 0.02f), rust, 8); // torn chest panel
            v.head = Pivot("Head", v.body, new Vector3(0, 0.2f, -0.03f));
            Box(v.head, new Vector3(0, 0.03f, -0.01f), new Vector3(0.16f, 0.12f, 0.13f), plate, 0);
            Box(v.head, new Vector3(0.05f, 0.11f, 0.02f), new Vector3(0.012f, 0.06f, 0.012f), frame, -15);   // snapped antenna
            var eyeMat = new Material(plate) { color = Idle };
            eyeMat.EnableKeyword("_EMISSION"); v.eyes.Add(eyeMat);   // the block figure's eye, recoloured each frame
            var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(eye.GetComponent<Collider>());
            eye.transform.SetParent(v.head, false); eye.transform.localPosition = new Vector3(-0.01f, 0.035f, -0.075f);
            eye.transform.localScale = new Vector3(0.085f, 0.085f, 0.03f);
            eye.GetComponent<Renderer>().sharedMaterial = eyeMat;
            v.armL = Limb(v.body, new Vector3(-0.12f, 0.15f, 0), 0.26f, 0.035f, frame, plate);
            v.armR = Limb(v.body, new Vector3(0.12f, 0.15f, 0), 0.26f, 0.035f, frame, plate);
            v.legL = Limb(v.root, new Vector3(-0.055f, 0.2f, 0), 0.2f, 0.04f, frame, rust);
            v.legR = Limb(v.root, new Vector3(0.055f, 0.2f, 0), 0.2f, 0.04f, frame, rust);
        }

        static Transform Pivot(string name, Transform parent, Vector3 at)
        {
            var t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = at; return t;
        }

        static void Box(Transform parent, Vector3 pos, Vector3 size, Material m, float rotX)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = size;
            g.transform.localRotation = Quaternion.Euler(rotX, 0, 0);
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.On;
        }

        // a limb hanging down from its pivot, ending in a claw
        static Transform Limb(Transform parent, Vector3 at, float len, float w, Material m, Material end)
        {
            var p = Pivot("Limb", parent, at);
            Box(p, new Vector3(0, -len / 2, 0), new Vector3(w, len, w), m, 0);
            Box(p, new Vector3(0, -len, -0.015f), new Vector3(w * 1.6f, 0.035f, w * 1.8f), end, 20);
            return p;
        }

        // Event hooks from RivetGame
        public void OnStomp(RivetSim s) { if (fx) foreach (var c in s.scampers) if (c.state == RivetSim.ScamperState.Down && c.t > RivetSim.SCAMPER_STOMP_DOWN - 0.02f) fx.Scuffle(RivetSpace.ToWorld(c.x, c.y, -0.2f)); }
        public void OnShaken(RivetSim s) { if (fx) fx.Scuffle(RivetSpace.ToWorld(s.x, s.y - RivetSim.R, -0.3f)); }

        void LateUpdate()
        {
            var s = sim(); if (s == null) return;
            float dt = Time.deltaTime, time = Time.time;
            for (int i = 0; i < views.Count && i < s.scampers.Count; i++)
            {
                var v = views[i]; var c = s.scampers[i];
                bool show = c.state != RivetSim.ScamperState.Gone && c.state != RivetSim.ScamperState.Destroyed && c.state != RivetSim.ScamperState.Lurk;
                if (v.root.gameObject.activeSelf != show) v.root.gameObject.SetActive(show);
                DropShadow(v, c, s, i);
                if (!show) continue;
                if (c.state != v.last) { v.stateT = 0; if (c.state == RivetSim.ScamperState.Thrown) v.spin = 0; v.last = c.state; } else v.stateT += dt;
                bool flung = c.state == RivetSim.ScamperState.Thrown;
                bool downNow = c.state == RivetSim.ScamperState.Down || flung;

                // centred on its body while it spins through the air, standing on its feet otherwise
                v.root.localPosition = RivetSpace.ToWorld(c.x, c.y - (flung ? 25 : 0), c.state == RivetSim.ScamperState.Cling ? -0.12f - 0.03f * s.clingers.IndexOf(c) : 0.05f * ((i % 3) - 1));
                // facing: three-quarter toward travel, so the eye still reads; square on while it claws at Rivet
                float want = c.state == RivetSim.ScamperState.Cling ? 0 : -50 * c.dir;
                v.yaw = Mathf.MoveTowards(v.yaw, want, 600 * dt);
                // flung: tumbling end over end the way it flies (about the screen axis)
                if (flung) v.spin -= Mathf.Sign(c.vx == 0 ? 1 : c.vx) * 720 * dt;
                else v.spin = Mathf.MoveTowards(v.spin, Mathf.Round(v.spin / 360) * 360, 1440 * dt);
                var spinRot = Quaternion.Euler(0, 0, v.spin);
                var lift = flung ? new Vector3(0, -0.25f, 0) : Vector3.zero;   // spin about its middle, not its feet

                if (v.graph.IsValid())
                {
                    v.root.localRotation = spinRot * Quaternion.Euler(0, v.yaw, 0);
                    v.model.localPosition = lift;
                    if (c.state == RivetSim.ScamperState.Cling)
                    {
                        // the cling clip claws at a ball 0.17 u in front of it and 0.06 u above its feet: turned side-on
                        // to Rivet, the first one sprawls over his top, the next two grab his sides
                        int k = s.clingers.IndexOf(c);
                        float side = k == 2 || (k > 2 && k % 2 == 1) ? -1 : 1;   // which way it faces
                        float px = s.x - side * (k == 0 ? 10 : 17), py = s.y + (k == 0 ? -16 : 6);
                        if (k > 2) { var o = RivetSim.PileOffset(k); px = s.x + o.x - side * 10; py = s.y + o.y; }   // the rest heap up on top
                        v.root.localPosition = RivetSpace.ToWorld(px, py, k == 0 ? -0.1f : 0.02f * k);
                        v.root.localRotation = Quaternion.Euler(0, 0, k == 0 || k > 2 ? -45 * side : 0) * Quaternion.Euler(0, -90 * side, 0);
                        v.yaw = -50 * side;
                    }
                    int want2 = c.state switch
                    {
                        RivetSim.ScamperState.Leap or RivetSim.ScamperState.Drop => Leap,
                        RivetSim.ScamperState.Cling => Cling,
                        RivetSim.ScamperState.Down => Tumble,
                        RivetSim.ScamperState.Thrown => Flung,
                        RivetSim.ScamperState.Wander or RivetSim.ScamperState.Chase => c.moving ? Run : IdleC,
                        _ => IdleC,
                    };
                    for (int k = 0; k < v.w.Length; k++) v.w[k] = Mathf.MoveTowards(v.w[k], k == want2 ? 1 : 0, dt * Fade);
                    if (want2 == Leap || want2 == Tumble) for (int k = 0; k < v.w.Length; k++) if (k != want2) v.w[k] = Mathf.Min(v.w[k], 1 - v.w[want2]);
                    float sum = 0; foreach (var x in v.w) sum += x;
                    for (int k = 0; k < v.w.Length; k++) v.mixer.SetInputWeight(k, sum > 0 ? v.w[k] / sum : (k == IdleC ? 1 : 0));
                    v.clips[Run].SetTime(Mathf.Repeat(c.runDist / RivetSim.SCAMPER_RUN, art.run.length));
                    v.clips[IdleC].SetTime(Mathf.Repeat(c.clock + i * 0.37f, art.idle.length));
                    v.clips[Leap].SetTime(c.state == RivetSim.ScamperState.Leap ? Mathf.Min(v.stateT, art.leap.length)
                        : c.state == RivetSim.ScamperState.Drop ? art.leap.length * 0.55f : 0);   // dropping: arms up, legs tucked, as at the top of a leap
                    v.clips[Cling].SetTime(Mathf.Repeat(time + i * 0.21f, art.cling.length));
                    v.clips[Tumble].SetTime(c.state == RivetSim.ScamperState.Down ? Mathf.Min(v.stateT, art.tumble.length) : art.tumble.length);
                    v.clips[Flung].SetTime(Mathf.Repeat(time * 1.3f + i * 0.13f, art.flung.length));
                    v.graph.Evaluate(0);
                    if (v.vr != null) VariantPost(v, c, s, dt, time, i);
                    // the cords swing after the clips have posed the body; on the pile their tips reach for Rivet
                    bool reach = c.state == RivetSim.ScamperState.Cling;
                    var rivet = transform.TransformPoint(RivetSpace.ToWorld(s.x, s.y, 0));
                    float floorY = transform.TransformPoint(RivetSpace.ToWorld(c.x, c.state == RivetSim.ScamperState.Cling ? s.FloorBelow(s.x, s.y) : c.def.y, 0)).y;
                    bool cordsLive = !v.lod || v.lod0.isVisible;   // off screen, or drawn as a LOD body: the cords stay at rest
                    if (cordsLive) foreach (var cord in v.cords) Swing(cord, dt, reach, rivet, RivetSim.R / RivetSpace.PxPerUnit, floorY, i);
                    // the emitter tips: a restless green glow, spitting sparks (a stream of them into Rivet while it drains him)
                    float flick = 0.6f + 0.8f * Mathf.PerlinNoise(time * 9f, i * 1.7f);
                    foreach (var m in v.sparks) m.SetColor("_EmissionColor", CordGreen * (downNow ? 0.4f : reach ? 6f * flick : 3f * flick));
                    if (fx && !downNow)
                        foreach (var cord in v.cords)
                            if (Random.value < dt * (reach ? 22 : 1.5f)) fx.Sparks(cord.b[^1].position, reach ? 2 : 1, CordGreen);
                }
                else Pose(v, c, i, dt, time, downNow, flung, spinRot, lift);

                // eye: dim red pacing, flaring when it senses energy, dark while knocked down; the alert flash pulses
                // it between red and a hot white-orange (starting on the hot colour, so the first pulse lands at once)
                float target = downNow ? 0 : c.Alert ? 1 : 0.3f;
                v.glow = Mathf.MoveTowards(v.glow, target, dt * 6);
                var col = Color.Lerp(Idle, Sensing, v.glow);
                float bright = Mathf.Lerp(0.8f, 4f, v.glow), lightI = Mathf.Lerp(0.3f, 1.4f, v.glow);
                if (c.flash > 0 && !downNow)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Cos((RivetSim.SCAMPER_FLASH - c.flash) * FlashHz * 2 * Mathf.PI);
                    col = Color.Lerp(Sensing, FlashHot, pulse);
                    bright = Mathf.Lerp(4f, 9f, pulse); lightI = Mathf.Lerp(1.4f, 3.2f, pulse);
                }
                foreach (var m in v.eyes) m.SetColor("_EmissionColor", col * (downNow ? 0.03f : bright));
                v.light.color = col; v.light.intensity = downNow ? 0 : lightI;
                if (c.state == RivetSim.ScamperState.Down && fx && Random.value < dt * 3) fx.Sparks(RivetSpace.ToWorld(c.x, c.y - 20, -0.2f), 2, new Color(0.9f, 1f, 0.6f));
            }
        }

        static readonly Color CordGreen = new(0.55f, 1f, 0.25f);

        // While a Scamper drops in, a dark blot on the street where it will land (like the tremor debris), so it's no
        // surprise. Made on first use; hidden the rest of the time.
        void DropShadow(View v, RivetSim.Scamper c, RivetSim s, int i)
        {
            bool on = c.state == RivetSim.ScamperState.Drop || (c.state == RivetSim.ScamperState.Lurk && c.warn);   // a reinforcement's warning shadow shows too
            if (!on) { if (v.shadow) v.shadow.gameObject.SetActive(false); return; }
            if (!v.shadow) { v.shadow = CityVisuals.MakeShadowBlot(transform).transform; v.shadow.name = "Drop Shadow"; }
            v.shadow.gameObject.SetActive(true);
            float drop = Mathf.Max(0, c.def.y - c.y);
            float near = Mathf.Clamp01(1 - drop / 500f);
            v.shadow.localPosition = RivetSpace.ToWorld(c.x, c.def.y - 2, 0.05f * ((i % 3) - 1));
            v.shadow.localRotation = Quaternion.Euler(90, 0, 0);
            v.shadow.localScale = new Vector3(Mathf.Lerp(0.55f, 0.4f, near), LevelBuilder.Depth * 0.6f, 1);
            var r = v.shadow.GetComponent<Renderer>();
            r.sharedMaterial.SetColor("_BaseColor", new Color(0, 0, 0, Mathf.Lerp(0.55f, 0.85f, near)));
        }

        // the block figure, posed by hand
        void Pose(View v, RivetSim.Scamper c, int i, float dt, float time, bool downNow, bool flung, Quaternion spinRot, Vector3 lift)
        {
            v.down = Mathf.MoveTowards(v.down, c.state == RivetSim.ScamperState.Down ? 1 : 0, dt * (downNow ? 8 : 3));
            // knocked over: rolled onto its back (about the screen axis), limbs splayed
            v.root.localRotation = spinRot * Quaternion.Euler(0, v.yaw, 0) * Quaternion.Euler(0, 0, v.down * 95 * (c.dir >= 0 ? 1 : -1));
            v.body.localPosition = new Vector3(0, 0.2f, 0) + lift;
            v.legL.localPosition = new Vector3(-0.055f, 0.2f, 0) + lift; v.legR.localPosition = new Vector3(0.055f, 0.2f, 0) + lift;

            float phase = c.runDist / RivetSim.SCAMPER_RUN * Mathf.PI * 4;   // 0.5 s stride at full run
            float swing = c.moving ? Mathf.Sin(phase) * (c.state == RivetSim.ScamperState.Chase ? 40 : 22) : 0;
            float hunch = 25, armL = -swing, armR = swing, legL = swing, legR = -swing, headTilt = 0;
            switch (c.state)
            {
                case RivetSim.ScamperState.Sense: headTilt = 18 * Mathf.Sin(time * 40); hunch = 10; armL = armR = -30; break;
                case RivetSim.ScamperState.Leap: hunch = -10; armL = armR = -150; legL = legR = 35; break;
                case RivetSim.ScamperState.Cling:
                    hunch = 55; armL = -140 + 25 * Mathf.Sin(time * 18 + i); armR = -140 + 25 * Mathf.Sin(time * 18 + i + 2);
                    legL = 40 * Mathf.Sin(time * 14 + i); legR = -legL; break;
                case RivetSim.ScamperState.Thrown:   // flailing: every limb windmilling, out of step
                    hunch = -25; armL = 140 * Mathf.Sin(time * 26 + i); armR = 140 * Mathf.Sin(time * 23 + i + 1.7f);
                    legL = 70 * Mathf.Sin(time * 30 + i + 0.6f); legR = 70 * Mathf.Sin(time * 27 + i + 2.4f); headTilt = 25 * Mathf.Sin(time * 19 + i); break;
                case RivetSim.ScamperState.Down:
                    armL = -70 + 10 * Mathf.Sin(time * 25 + i); armR = 70; legL = 30; legR = -40; hunch = 0; break;
                default:
                    if (!c.moving) { headTilt = 8 * Mathf.Sin(time * 2.3f + i) * Mathf.Sin(time * 7 + i); armL = -10 + 6 * Mathf.Sin(time * 3 + i); armR = -armL; }
                    break;
            }
            v.body.localRotation = Quaternion.Euler(hunch, 0, 0);
            v.head.localRotation = Quaternion.Euler(-hunch * 0.6f, headTilt, 0);
            v.armL.localRotation = Quaternion.Euler(armL, 0, -8); v.armR.localRotation = Quaternion.Euler(armR, 0, 8);
            v.legL.localRotation = Quaternion.Euler(legL, 0, 0); v.legR.localRotation = Quaternion.Euler(legR, 0, 0);
        }

        void OnDestroy()
        {
            foreach (var v in views) { if (v.graph.IsValid()) v.graph.Destroy(); foreach (var m in v.eyes) if (m) Destroy(m); foreach (var m in v.sparks) if (m) Destroy(m); }
            if (plate) Destroy(plate); if (frame) Destroy(frame); if (rust) Destroy(rust);
        }
    }
}
