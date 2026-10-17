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
    // senses Rivet and goes dark while it's down. Falls back to a block figure posed by hand if the art is missing.
    // Reads the sim; never changes it.
    public class ScamperVisuals : MonoBehaviour
    {
        static readonly Color Idle = new(0.557f, 0.62f, 0.212f), Sensing = new(0.788f, 0.855f, 0.333f);   // the Loader's optic
        // rusty red over all (Matt, 2026-10-16: grey read too close to the Heavy Loader), dark frame, deep rust accents
        static readonly Color Plate = new(0.48f, 0.18f, 0.11f), Frame = new(0.17f, 0.18f, 0.2f), RustC = new(0.23f, 0.1f, 0.055f);
        const float Fade = 10;   // clip crossfade speed
        const int Run = 0, IdleC = 1, Leap = 2, Cling = 3, Tumble = 4, Flung = 5;

        System.Func<RivetSim> sim;
        LevelEffects fx;
        ScamperArt art;

        class View
        {
            public Transform root, model, body, head, armL, armR, legL, legR;
            public List<Material> eyes = new(); public Light light;
            public PlayableGraph graph; public AnimationMixerPlayable mixer; public AnimationClipPlayable[] clips;
            public float[] w = new float[6];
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
                if (art) MakeModel(v); else MakeBlocks(v);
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
                foreach (var mat in mats) if (mat.name.Contains("Sensor")) { mat.EnableKeyword("_EMISSION"); v.eyes.Add(mat); }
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
            eyeMat.EnableKeyword("_EMISSION"); v.eyes.Add(eyeMat);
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
                bool show = c.state != RivetSim.ScamperState.Gone && c.state != RivetSim.ScamperState.Destroyed;
                if (v.root.gameObject.activeSelf != show) v.root.gameObject.SetActive(show);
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
                        RivetSim.ScamperState.Leap => Leap,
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
                    v.clips[Leap].SetTime(c.state == RivetSim.ScamperState.Leap ? Mathf.Min(v.stateT, art.leap.length) : 0);
                    v.clips[Cling].SetTime(Mathf.Repeat(time + i * 0.21f, art.cling.length));
                    v.clips[Tumble].SetTime(c.state == RivetSim.ScamperState.Down ? Mathf.Min(v.stateT, art.tumble.length) : art.tumble.length);
                    v.clips[Flung].SetTime(Mathf.Repeat(time * 1.3f + i * 0.13f, art.flung.length));
                    v.graph.Evaluate(0);
                }
                else Pose(v, c, i, dt, time, downNow, flung, spinRot, lift);

                // eye: dim olive pacing, flaring when it senses energy, dark while knocked down
                float target = downNow ? 0 : c.Alert ? 1 : 0.3f;
                v.glow = Mathf.MoveTowards(v.glow, target, dt * 6);
                var col = Color.Lerp(Idle, Sensing, v.glow);
                foreach (var m in v.eyes) m.SetColor("_EmissionColor", col * (downNow ? 0.03f : Mathf.Lerp(0.8f, 4f, v.glow)));
                v.light.color = col; v.light.intensity = downNow ? 0 : Mathf.Lerp(0.3f, 1.4f, v.glow);
                if (c.state == RivetSim.ScamperState.Down && fx && Random.value < dt * 3) fx.Sparks(RivetSpace.ToWorld(c.x, c.y - 20, -0.2f), 2, new Color(0.9f, 1f, 0.6f));
            }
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
            foreach (var v in views) { if (v.graph.IsValid()) v.graph.Destroy(); foreach (var m in v.eyes) if (m) Destroy(m); }
            if (plate) Destroy(plate); if (frame) Destroy(frame); if (rust) Destroy(rust);
        }
    }
}
