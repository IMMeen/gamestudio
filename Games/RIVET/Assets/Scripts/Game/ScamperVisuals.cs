using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // How the Scampers look. Until Matt signs off the concept (Art/Concept/Scamper_Concept_v0.1.png) and the rigged
    // model is made, each is a block figure built to the concept: 0.5 u tall, hunched, one big sensor eye in the
    // Loader's olive, long arms with claws, short legs, rusty red. Posed procedurally from the sim's state:
    // scuttling (legs and arms swing with distance run), the twitch when it senses Rivet, the leap, curled and
    // clawing on the pile, and flat on its back when knocked down. Reads the sim; never changes it.
    public class ScamperVisuals : MonoBehaviour
    {
        static readonly Color Idle = new(0.557f, 0.62f, 0.212f), Sensing = new(0.788f, 0.855f, 0.333f);   // the Loader's optic
        // rusty red over all (Matt, 2026-10-16: grey read too close to the Heavy Loader), dark frame, deep rust accents
        static readonly Color Plate = new(0.52f, 0.17f, 0.08f), Frame = new(0.15f, 0.12f, 0.11f), RustC = new(0.3f, 0.11f, 0.05f);

        System.Func<RivetSim> sim;
        LevelEffects fx;

        class View
        {
            public Transform root, body, head, armL, armR, legL, legR;
            public Material eye; public Light light;
            public float yaw, glow, down; public RivetSim.ScamperState last;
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
            plate = Lit(Plate, 0.2f, 0.4f); frame = Lit(Frame, 0.3f, 0.7f); rust = Lit(RustC, 0.1f, 0.2f);
            foreach (var s in sim().scampers)
            {
                var v = new View { root = new GameObject("Scamper").transform };
                v.root.SetParent(transform, false);
                // the body pivots at the hips (0.2 u up); limbs pivot at their shoulders and hips
                v.body = Pivot("Body", v.root, new Vector3(0, 0.2f, 0));
                Box(v.body, new Vector3(0, 0.1f, 0.01f), new Vector3(0.2f, 0.17f, 0.15f), plate, 0);   // torso
                Box(v.body, new Vector3(0, 0.15f, 0.07f), new Vector3(0.16f, 0.1f, 0.06f), rust, -20);  // back hump
                Box(v.body, new Vector3(0.03f, 0.08f, -0.08f), new Vector3(0.07f, 0.07f, 0.02f), rust, 8); // torn chest panel
                v.head = Pivot("Head", v.body, new Vector3(0, 0.2f, -0.03f));
                Box(v.head, new Vector3(0, 0.03f, -0.01f), new Vector3(0.16f, 0.12f, 0.13f), plate, 0);
                Box(v.head, new Vector3(0.05f, 0.11f, 0.02f), new Vector3(0.012f, 0.06f, 0.012f), frame, -15);   // snapped antenna
                v.eye = new Material(plate) { color = Idle };
                v.eye.EnableKeyword("_EMISSION");
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(eye.GetComponent<Collider>());
                eye.transform.SetParent(v.head, false); eye.transform.localPosition = new Vector3(-0.01f, 0.035f, -0.075f);
                eye.transform.localScale = new Vector3(0.085f, 0.085f, 0.03f);
                eye.GetComponent<Renderer>().sharedMaterial = v.eye;
                v.armL = Limb(v.body, new Vector3(-0.12f, 0.15f, 0), 0.26f, 0.035f, frame, plate);
                v.armR = Limb(v.body, new Vector3(0.12f, 0.15f, 0), 0.26f, 0.035f, frame, plate);
                v.legL = Limb(v.root, new Vector3(-0.055f, 0.2f, 0), 0.2f, 0.04f, frame, rust);
                v.legR = Limb(v.root, new Vector3(0.055f, 0.2f, 0), 0.2f, 0.04f, frame, rust);
                v.light = new GameObject("Eye Light").AddComponent<Light>();
                v.light.transform.SetParent(v.head, false); v.light.transform.localPosition = new Vector3(0, 0.03f, -0.9f);
                v.light.type = LightType.Point; v.light.range = 0.9f; v.light.intensity = 0.4f; v.light.color = Idle; v.light.shadows = LightShadows.None;
                v.yaw = 50;
                views.Add(v);
            }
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
                bool show = c.state != RivetSim.ScamperState.Gone;
                if (v.root.gameObject.activeSelf != show) v.root.gameObject.SetActive(show);
                if (!show) continue;
                v.root.localPosition = RivetSpace.ToWorld(c.x, c.y, c.state == RivetSim.ScamperState.Cling ? -0.12f - 0.03f * s.clingers.IndexOf(c) : 0.05f * ((i % 3) - 1));

                // facing: three-quarter toward travel, so the eye still reads
                float want = c.state == RivetSim.ScamperState.Cling ? 0 : -50 * c.dir;
                v.yaw = Mathf.MoveTowards(v.yaw, want, 600 * dt);
                bool downNow = c.state == RivetSim.ScamperState.Down || c.state == RivetSim.ScamperState.Thrown;
                v.down = Mathf.MoveTowards(v.down, downNow ? 1 : 0, dt * (downNow ? 8 : 3));
                // knocked over: rolled onto its back (about the screen axis), limbs splayed
                v.root.localRotation = Quaternion.Euler(0, v.yaw, 0) * Quaternion.Euler(0, 0, v.down * 95 * (c.dir >= 0 ? 1 : -1));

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
                    case RivetSim.ScamperState.Down: case RivetSim.ScamperState.Thrown:
                        armL = -70 + 10 * Mathf.Sin(time * 25 + i); armR = 70; legL = 30; legR = -40; hunch = 0; break;
                    default:
                        if (!c.moving) { headTilt = 8 * Mathf.Sin(time * 2.3f + i) * Mathf.Sin(time * 7 + i); armL = -10 + 6 * Mathf.Sin(time * 3 + i); armR = -armL; }
                        break;
                }
                v.body.localRotation = Quaternion.Euler(hunch, 0, 0);
                v.head.localRotation = Quaternion.Euler(-hunch * 0.6f, headTilt, 0);
                v.armL.localRotation = Quaternion.Euler(armL, 0, -8); v.armR.localRotation = Quaternion.Euler(armR, 0, 8);
                v.legL.localRotation = Quaternion.Euler(legL, 0, 0); v.legR.localRotation = Quaternion.Euler(legR, 0, 0);

                // eye: dim olive pacing, flaring when it senses energy, dark while knocked down
                float target = downNow ? 0 : c.Alert ? 1 : 0.3f;
                v.glow = Mathf.MoveTowards(v.glow, target, dt * 6);
                var col = Color.Lerp(Idle, Sensing, v.glow);
                v.eye.color = col;
                v.eye.SetColor("_EmissionColor", col * (downNow ? 0.03f : Mathf.Lerp(0.8f, 4f, v.glow)));
                v.light.color = col; v.light.intensity = downNow ? 0 : Mathf.Lerp(0.3f, 1.4f, v.glow);
                if (c.state == RivetSim.ScamperState.Down && fx && Random.value < dt * 3) fx.Sparks(RivetSpace.ToWorld(c.x, c.y - 20, -0.2f), 2, new Color(0.9f, 1f, 0.6f));
            }
        }

        void OnDestroy()
        {
            foreach (var v in views) if (v.eye) Destroy(v.eye);
            if (plate) Destroy(plate); if (frame) Destroy(frame); if (rust) Destroy(rust);
        }
    }
}
