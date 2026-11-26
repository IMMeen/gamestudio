using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // How the Flingers look: the Blender model (FlingerArt) and its six clips driven straight from the sim's state through a
    // small playable mixer, so the tracks roll at the sim's speed, the throw leaves the arm on the release frame and the
    // chunk in the scoop goes with it. The robot turns into profile towards Rivet (mirrored for the left, so the sling
    // arm is always on the camera's side), its eye flares when it sees him, and a lobbed chunk of rubble is drawn in
    // flight with a shadow on the street where it will land (as for tremor debris). Reads the sim; never changes it.
    // Falls back to a block figure if the art is missing.
    public class FlingerVisuals : MonoBehaviour
    {
        static readonly Color Idle = new(0.557f, 0.62f, 0.212f), Sensing = new(0.95f, 0.45f, 0.12f);   // olive, then an amber alert
        static readonly Color Dust = new(0.45f, 0.4f, 0.33f), Rust = new(0.55f, 0.24f, 0.09f);
        const float TurnRate = 330, Fade = 8, ProfileYaw = 88, WatchYaw = 62;

        System.Func<RivetSim> sim;
        LevelEffects fx;
        FlingerArt art;
        Material rubbleMat;

        class View
        {
            public Transform root, model, hand;   // hand: the Rubble bone, the stone in the scoop
            public PlayableGraph graph; public AnimationMixerPlayable mixer; public AnimationClipPlayable[] clips;
            public float[] w = new float[6];
            public List<Material> sensors = new();
            public Light light;
            public float yaw, glow, slump, side = 1, depth;
            public ShockOutline shock; public bool wasDown;
        }
        readonly List<View> views = new();
        class Chunk { public Transform t, shadow; public Material shadowMat; public Vector3 handOffset; }
        readonly Dictionary<RivetSim.Rubble, Chunk> chunks = new();
        readonly HashSet<RivetSim.Rubble> seen = new();

        public static FlingerVisuals Build(Transform parent, System.Func<RivetSim> sim, LevelEffects fx)
        {
            var go = new GameObject("Flingers");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<FlingerVisuals>();
            v.sim = sim; v.fx = fx;
            v.Make();
            return v;
        }

        void Make()
        {
            art = Resources.Load<FlingerArt>(FlingerArt.ResourcePath);
            if (art && !art.Complete) { Debug.LogWarning("RIVET: Flinger art is incomplete (menu RIVET/Create Flinger Art); using blocks."); art = null; }
            rubbleMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.36f, 0.34f, 0.31f) };
            rubbleMat.SetFloat("_Smoothness", 0.05f);
            foreach (var f in sim().flingers)
            {
                var v = new View { root = new GameObject("Flinger").transform };
                v.root.SetParent(transform, false);
                if (art) MakeModel(v); else MakeBlocks(v);
                v.hand = FindBone(v.model, "Rubble");
                v.light = new GameObject("Sensor Light").AddComponent<Light>();
                v.light.transform.SetParent(v.root, false);
                v.light.transform.localPosition = new Vector3(0, 0.95f, -1.0f);
                v.light.type = LightType.Point; v.light.color = Idle; v.light.range = 1.4f; v.light.intensity = 0.5f; v.light.shadows = LightShadows.None;
                v.side = f.dir >= 0 ? 1 : -1;
                v.yaw = -v.side * WatchYaw;
                v.depth = f.def.depth;
                if (f.def.Background) MakeLedge(f.def);
                v.shock = ShockOutline.Make(transform, fx);
                views.Add(v);
            }
        }

        // The background Flinger's perch (v0.13.2 the broken roof of a ruined shopfront far behind the lane, v0.13.4 also a steel gantry
        // for the tunnels and the crane yard), lit from in front so the robot reads against it.
        const float BgScale = RivetSim.FLINGER_BG_SCALE, BgYaw = 50;
        void MakeLedge(FlingerDef d)
        {
            bool gantry = d.perch >= 1, tunnel = d.perch == 2;   // 2: a tunnel gantry, lit warm so the red-orange robot stands out against the green
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = gantry ? new Color(0.13f, 0.15f, 0.16f) : new Color(0.17f, 0.16f, 0.15f) };
            mat.SetFloat("_Smoothness", gantry ? 0.25f : 0.05f);
            var rust = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.30f, 0.15f, 0.08f) };
            rust.SetFloat("_Smoothness", 0.1f);
            var hazard = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.55f, 0.42f, 0.06f) };
            hazard.SetFloat("_Smoothness", 0.2f);
            var root = new GameObject("Flinger Perch").transform; root.SetParent(transform, false);
            void Box(Vector3 p, Vector3 sc, Material m, float roll = 0)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(root, false); g.transform.localPosition = p; g.transform.localScale = sc; g.transform.localRotation = Quaternion.Euler(0, 0, roll);
                var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.On;
            }
            float x0 = (d.x0 - 160) / 100f, x1 = (d.x1 + 160) / 100f, top = -d.y / 100f, z = d.depth;
            float w = x1 - x0, cx = (x0 + x1) / 2;
            if (!gantry)
            {
                Box(new Vector3(cx, top - 0.25f, z), new Vector3(w, 0.5f, 3.2f), mat);                       // the roof slab
                Box(new Vector3(cx, top - 3.2f, z + 0.2f), new Vector3(w - 0.5f, 5.4f, 2.6f), mat);          // the shopfront wall under it, going down into the dark
                Box(new Vector3(x0 + 0.05f, top + 0.55f, z - 1.4f), new Vector3(0.3f, 1.1f, 0.3f), rust);     // a sheared pillar
                Box(new Vector3(x1 - 0.5f, top + 0.12f, z - 1.2f), new Vector3(1.4f, 0.24f, 0.7f), mat, -9);  // a fallen slab
                for (int i = 0; i < 5; i++) Box(new Vector3(cx - w / 2 + 0.5f + i * w / 5, top + 0.35f, z - 1.55f), new Vector3(0.05f, 0.7f, 0.05f), rust, (i % 2 == 0 ? 8 : -6));   // rebar
            }
            else
            {
                // a steel gantry: a grated deck on trussed legs running down into the dark, a rail along the front, a hazard-striped lip
                Box(new Vector3(cx, top - 0.12f, z), new Vector3(w, 0.24f, 2.6f), mat);                                   // the deck
                Box(new Vector3(cx, top - 0.02f, z - 1.28f), new Vector3(w, 0.1f, 0.12f), hazard);                         // hazard lip
                Box(new Vector3(cx, top + 0.62f, z - 1.25f), new Vector3(w, 0.05f, 0.05f), mat);                           // top rail
                for (float px = x0 + 0.2f; px <= x1 - 0.1f; px += 0.9f) Box(new Vector3(px, top + 0.3f, z - 1.25f), new Vector3(0.05f, 0.6f, 0.05f), mat);   // rail posts
                int legs = Mathf.Max(2, Mathf.RoundToInt(w / 3f));
                for (int i = 0; i < legs; i++)
                {
                    float lx = Mathf.Lerp(x0 + 0.4f, x1 - 0.4f, legs == 1 ? 0.5f : i / (float)(legs - 1));
                    Box(new Vector3(lx, top - 3.2f, z), new Vector3(0.28f, 6.2f, 0.28f), mat);                              // a leg going down into the dark
                    Box(new Vector3(lx + 0.8f, top - 1.6f, z), new Vector3(0.09f, 3.9f, 0.09f), mat, 27);                   // truss braces
                    Box(new Vector3(lx - 0.8f, top - 1.6f, z), new Vector3(0.09f, 3.9f, 0.09f), mat, -27);
                }
                Box(new Vector3(cx, top - 1.2f, z), new Vector3(w, 0.12f, 0.12f), mat);                                     // a cross girder
                Box(new Vector3(x1 - 0.3f, top + 0.35f, z - 0.6f), new Vector3(0.7f, 0.7f, 0.7f), rust);                   // a crate of scrap
            }
            var lamp = new GameObject("Perch Light").AddComponent<Light>();
            lamp.transform.SetParent(root, false); lamp.transform.localPosition = new Vector3(cx, top + 2.2f, z - 3.5f);
            lamp.type = LightType.Point; lamp.color = tunnel ? new Color(1f, 0.72f, 0.4f) : gantry ? new Color(0.55f, 0.85f, 0.7f) : new Color(0.62f, 0.72f, 0.9f); lamp.range = tunnel ? 12 : 10; lamp.intensity = tunnel ? 26 : 12; lamp.shadows = LightShadows.None;
        }

        static Transform FindBone(Transform root, string name)
        {
            if (!root) return null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        void MakeModel(View v)
        {
            var m = Instantiate(art.model, v.root, false);
            m.name = "Model"; v.model = m.transform;
            foreach (var r in m.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;   // bounds follow the swing, so it doesn't pop out at screen edges
                var mats = r.materials;   // instances, so each robot's eye glows on its own
                foreach (var mat in mats) if (mat.name.Contains("Sensor")) { mat.EnableKeyword("_EMISSION"); v.sensors.Add(mat); }
            }
            var anim = m.GetComponentInChildren<Animator>();
            if (!anim) anim = m.AddComponent<Animator>();
            anim.applyRootMotion = false;
            v.graph = PlayableGraph.Create("Flinger");
            v.graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            v.mixer = AnimationMixerPlayable.Create(v.graph, 6);
            var list = new[] { art.idle, art.roll, art.windup, art.throwClip, art.reload, art.disabled };
            v.clips = new AnimationClipPlayable[6];
            for (int i = 0; i < 6; i++)
            {
                v.clips[i] = AnimationClipPlayable.Create(v.graph, list[i]);
                v.clips[i].SetApplyFootIK(false);
                v.graph.Connect(v.clips[i], 0, v.mixer, i);
            }
            v.w[0] = 1;
            AnimationPlayableOutput.Create(v.graph, "Out", anim).SetSourcePlayable(v.mixer);
        }

        // no art: a rough red-brown block figure the right size, so the section still plays
        void MakeBlocks(View v)
        {
            var body = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.48f, 0.2f, 0.11f) };
            body.SetFloat("_Smoothness", 0.1f);
            var eye = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = Idle, name = "Sensor" };
            eye.EnableKeyword("_EMISSION"); v.sensors.Add(eye);
            v.model = new GameObject("Blocks").transform; v.model.SetParent(v.root, false);
            void Box(Vector3 p, Vector3 s, Material m)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(v.model, false); g.transform.localPosition = p; g.transform.localScale = s;
                g.GetComponent<Renderer>().sharedMaterial = m;
            }
            Box(new Vector3(0, 0.2f, 0), new Vector3(0.8f, 0.3f, 1.0f), body);
            Box(new Vector3(0, 0.65f, 0), new Vector3(0.5f, 0.4f, 0.45f), body);
            Box(new Vector3(0, 0.98f, 0), new Vector3(0.3f, 0.2f, 0.26f), body);
            Box(new Vector3(0, 0.98f, -0.14f), new Vector3(0.12f, 0.1f, 0.04f), eye);
            Box(new Vector3(-0.6f, 1.0f, 0.0f), new Vector3(0.1f, 0.1f, 0.8f), body);
        }

        // ---- event hooks from RivetGame
        public void OnThrow(RivetSim s)
        {
            if (!fx) return;
            foreach (var f in s.flingers)
                if (f.state == RivetSim.FlingerState.Throw && f.released && f.t - RivetSim.FLINGER_RELEASE < 0.02f)
                {
                    fx.Spray(RivetSpace.ToWorld(f.Scoop.x, f.Scoop.y, f.def.depth > 0 ? f.def.depth - 0.4f : -0.2f), 10, Dust, 0.4f, 1.6f, 0.9f);
                    fx.Spray(RivetSpace.ToWorld(f.x - f.dir * 40, f.def.y - 10, -0.3f), 10, Dust, 0.3f, 1.4f, 0.6f);   // the kick back
                }
        }

        public void OnBurst(RivetSim s)
        {
            if (!fx) return;
            foreach (var p in s.rubbleLandings)
            {
                var at = RivetSpace.ToWorld(p.x, p.y, -0.1f);
                fx.Crash(at, 0.8f);
                fx.Spray(at, 8, Rust, 0.5f, 2.2f, 1.1f);
            }
        }

        public void OnDestroyed(RivetSim s)
        {
            if (!fx) return;
            for (int i = 0; i < views.Count && i < s.flingers.Count; i++)
            {
                var f = s.flingers[i];
                if (!f.destroyed || views[i].wasDown) continue;
                views[i].shock.Strike(views[i].root);
                var at = RivetSpace.ToWorld(f.x, f.def.y - 80, -0.4f);
                fx.Sparks(at, 36, new Color(0.75f, 0.9f, 1f));
                fx.Spray(at, 24, Rust, 0.6f, 2.8f, 1.2f);
                fx.Spray(RivetSpace.ToWorld(f.x, f.def.y, -0.3f), 20, new Color(0.62f, 0.58f, 0.52f), 0.5f, 2.2f, 0.8f);
            }
        }

        void LateUpdate()
        {
            var s = sim(); if (s == null) return;
            float dt = Time.deltaTime;
            for (int i = 0; i < views.Count && i < s.flingers.Count; i++)
            {
                var v = views[i]; var f = s.flingers[i];
                v.root.localPosition = RivetSpace.ToWorld(f.x, f.def.y, v.depth);
                bool down = f.destroyed;
                if (!down) v.wasDown = false;

                // wrecked: rigid in a crackle for a moment (ShockOutline), then slumped dark, smouldering
                bool rigid = down && v.shock.Rigid;
                if (rigid)
                {
                    v.root.localPosition += (Vector3)(Random.insideUnitCircle * 0.008f);
                    var over = new Color(0.7f, 0.9f, 1f);
                    foreach (var m in v.sensors) m.SetColor("_EmissionColor", over * Random.Range(3f, 6f));
                    v.light.color = over; v.light.intensity = Random.Range(1.5f, 3f);
                    continue;
                }
                if (down) v.wasDown = true;

                // facing: profile (arm on the camera's side) while it works, a three-quarter turn while it patrols; mirrored for the left
                int want = f.dir >= 0 ? 1 : -1;
                bool working = f.state is RivetSim.FlingerState.Windup or RivetSim.FlingerState.Throw or RivetSim.FlingerState.Reload or RivetSim.FlingerState.Alert;
                float yawMag = down ? WatchYaw : v.depth > 0 ? BgYaw : working ? ProfileYaw : WatchYaw;   // the background one is turned toward the camera, enough to see the arm go round
                if (want != v.side)
                {
                    // turn through facing the camera, flip the mirror there, come out the other side
                    v.yaw = Mathf.MoveTowards(v.yaw, 0, TurnRate * dt);
                    if (Mathf.Abs(v.yaw) < 1) { v.side = want; v.yaw = 0.01f * -want; }
                }
                else v.yaw = Mathf.MoveTowards(v.yaw, -v.side * yawMag, TurnRate * dt);
                v.root.localRotation = Quaternion.Euler(0, v.yaw * v.side, 0);
                v.root.localScale = v.depth > 0 ? new Vector3(v.side, 1, 1) * BgScale : new Vector3(v.side, 1, 1);

                // eye: dim olive on patrol, flaring amber when it sees him, dark when wrecked
                float target = down ? 0 : f.Alert ? 1 : 0.2f;
                v.glow = Mathf.MoveTowards(v.glow, target, dt * (f.Alert ? 8 : 2));
                var col = Color.Lerp(Idle, Sensing, v.glow);
                float k = down ? 0.02f : Mathf.Lerp(0.8f, 4f, v.glow) * (0.9f + 0.1f * Mathf.Sin(Time.time * 9 + i));
                foreach (var m in v.sensors) m.SetColor("_EmissionColor", col * k);
                v.light.color = col; v.light.intensity = down ? 0 : Mathf.Lerp(0.5f, 2f, v.glow);
                v.light.range = Mathf.Lerp(1.4f, 2.4f, v.glow);
                v.slump = Mathf.MoveTowards(v.slump, down ? 1 : 0, dt * 2);
                if (v.model) v.model.localPosition = new Vector3(0, -0.02f * v.slump, 0);
                if (down && fx && Random.value < dt * 1.5f) fx.Sparks(RivetSpace.ToWorld(f.x + Random.Range(-30f, 30f), f.def.y - 70, -0.4f), 3, new Color(0.8f, 0.9f, 1f));

                if (!v.graph.IsValid()) continue;
                // which clip: idle, roll, windup, throw, reload, disabled
                int clip = down ? 5 : f.state switch
                {
                    RivetSim.FlingerState.Windup => 2,
                    RivetSim.FlingerState.Throw => 3,
                    RivetSim.FlingerState.Reload => 4,
                    RivetSim.FlingerState.Patrol => f.moving ? 1 : 0,
                    _ => 0,
                };
                for (int c = 0; c < 6; c++) v.w[c] = Mathf.MoveTowards(v.w[c], c == clip ? 1 : 0, dt * Fade);
                if (clip is 2 or 3 or 4) for (int c = 0; c < 6; c++) if (c != clip) v.w[c] = Mathf.Min(v.w[c], 1 - v.w[clip]);   // snap into the one-shots so timing holds
                float sum = 0; foreach (var x in v.w) sum += x;
                for (int c = 0; c < 6; c++) v.mixer.SetInputWeight(c, sum > 0 ? v.w[c] / sum : (c == 0 ? 1 : 0));

                v.clips[0].SetTime(Mathf.Repeat(f.idleClock, art.idle.length));
                v.clips[1].SetTime(Mathf.Repeat(f.rollDist / RivetSim.FLINGER_ROLL_SPEED, art.roll.length));
                v.clips[2].SetTime(f.state == RivetSim.FlingerState.Windup ? Mathf.Min(f.t, art.windup.length) : art.windup.length);
                v.clips[3].SetTime(f.state == RivetSim.FlingerState.Throw ? Mathf.Min(f.t, art.throwClip.length) : 0);
                v.clips[4].SetTime(f.state == RivetSim.FlingerState.Reload ? Mathf.Min(f.t, art.reload.length) : 0);
                v.clips[5].SetTime(Mathf.Repeat(Time.time, art.disabled.length));
                v.graph.Evaluate(0);
            }
            UpdateChunks(s);
        }

        // Lobbed rubble: a ragged lump tumbling along its arc, and a shadow on the street where it will land that darkens
        // and tightens as it comes down.
        void UpdateChunks(RivetSim s)
        {
            seen.Clear();
            foreach (var r in s.rubble)
            {
                seen.Add(r);
                if (!chunks.TryGetValue(r, out var c))
                {
                    c = new Chunk();
                    var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(g.GetComponent<Collider>());
                    c.t = g.transform; c.t.SetParent(transform, false);
                    c.t.localScale = new Vector3(0.38f, 0.30f, 0.32f);
                    var rr = g.GetComponent<Renderer>(); rr.sharedMaterial = rubbleMat; rr.shadowCastingMode = ShadowCastingMode.On;
                    var blot = CityVisuals.MakeShadowBlot(transform);
                    c.shadow = blot.transform; c.shadow.localRotation = Quaternion.Euler(90, 0, 0);
                    c.shadowMat = blot.GetComponent<Renderer>().sharedMaterial;
                    // the stone leaves the HAND (v0.13.3): start where the scoop bone is and ease onto the sim's arc, so there is no pop
                    var hv = r.from >= 0 && r.from < views.Count ? views[r.from] : null;
                    if (hv != null && hv.hand)
                    {
                        float zs = r.bg ? s.flingers[Mathf.Clamp(r.from, 0, s.flingers.Count - 1)].def.depth : -0.1f;
                        c.handOffset = transform.InverseTransformPoint(hv.hand.position) - RivetSpace.ToWorld(r.pos.x, r.pos.y, zs);
                    }
                    chunks[r] = c;
                }
                float kz = Mathf.SmoothStep(0, 1, Mathf.Clamp01(r.age / Mathf.Max(0.01f, r.flight)));
                float z0 = r.bg ? s.flingers[Mathf.Clamp(r.from, 0, s.flingers.Count - 1)].def.depth : -0.1f;
                float easeOff = Mathf.Pow(1 - Mathf.Clamp01(r.age / 0.3f), 2);
                c.t.localPosition = RivetSpace.ToWorld(r.pos.x, r.pos.y, Mathf.Lerp(z0, -0.1f, r.bg ? kz : 0)) + c.handOffset * easeOff;
                c.t.localScale = new Vector3(0.38f, 0.30f, 0.32f) * (r.bg ? Mathf.Lerp(1.7f, 1f, kz) : 1f);
                c.t.localRotation = Quaternion.Euler(r.spin * 0.7f, r.spin, r.spin * 0.4f);
                float k = Mathf.Clamp01(r.age / Mathf.Max(0.01f, r.flight));
                c.shadow.localPosition = RivetSpace.ToWorld(r.land.x, r.land.y - 2, 0);
                float size = Mathf.Lerp(1.5f, 0.95f, k) * (1 + 0.06f * Mathf.Sin(Time.time * 16));
                c.shadow.localScale = new Vector3(size, LevelBuilder.Depth * 0.95f, 1);
                c.shadowMat.SetColor("_BaseColor", new Color(0, 0, 0, Mathf.Lerp(0.55f, 0.95f, k)));
            }
            if (chunks.Count != seen.Count)
            {
                var gone = new List<RivetSim.Rubble>();
                foreach (var kv in chunks) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
                foreach (var r in gone) { Destroy(chunks[r].t.gameObject); Destroy(chunks[r].shadow.gameObject); chunks.Remove(r); }
            }
        }

        void OnDestroy()
        {
            foreach (var v in views) if (v.graph.IsValid()) v.graph.Destroy();
            foreach (var v in views) foreach (var m in v.sensors) if (m) Destroy(m);
        }
    }
}
