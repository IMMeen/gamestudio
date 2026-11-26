using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // How the Heavy Loaders look: the Blender model (LoaderArt), its four clips driven straight from the sim's state
    // through a small playable mixer, a sensor optic that brightens when it senses energy, and a light at its head.
    // Clip times come from the sim (walk distance, sense and attack timers) so feet stay planted and the smash lands
    // on the sim's impact frame. Reads the sim; never changes it. Falls back to a block figure if the art is missing.
    public class LoaderVisuals : MonoBehaviour
    {
        static readonly Color Idle = new(0.557f, 0.62f, 0.212f), Sensing = new(0.788f, 0.855f, 0.333f);   // #8E9E36, #C9DA55
        static readonly Color Dust = new(0.45f, 0.4f, 0.33f), Rust = new(0.55f, 0.24f, 0.09f), SpinRed = new(1f, 0.12f, 0.07f);
        const float Yaw = 60, TurnRate = 220, Fade = 6;   // degrees off facing the camera, deg/s, crossfade speed

        System.Func<RivetSim> sim;
        LevelEffects fx;

        class View
        {
            public Transform root, model;
            public PlayableGraph graph; public AnimationMixerPlayable mixer; public AnimationClipPlayable[] clips;
            public float[] w = new float[6];
            public float spinAngle; public Transform lane; public Material laneMat;
            public List<Material> sensors = new();
            public Light light;
            public float yaw, glow, slump;
            public ShockOutline shock; public bool was; public int hits;
        }
        readonly List<View> views = new();
        LoaderArt art;

        public static LoaderVisuals Build(Transform parent, System.Func<RivetSim> sim, LevelEffects fx)
        {
            var go = new GameObject("Loaders");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<LoaderVisuals>();
            v.sim = sim; v.fx = fx;
            v.Make();
            return v;
        }

        void Make()
        {
            art = Resources.Load<LoaderArt>(LoaderArt.ResourcePath);
            if (art && !art.Complete) { Debug.LogWarning("RIVET: Loader art is incomplete (menu RIVET/Create Loader Art); using blocks."); art = null; }
            foreach (var l in sim().loaders)
            {
                var v = new View { root = new GameObject("Heavy Loader").transform };
                v.root.SetParent(transform, false);
                if (art) MakeModel(v); else MakeBlocks(v);
                v.light = new GameObject("Sensor Light").AddComponent<Light>();
                v.light.transform.SetParent(v.root, false);
                v.light.transform.localPosition = new Vector3(0, 1.2f, -1.0f);   // in front of the terrain faces so it lights the wall
                v.light.type = LightType.Point; v.light.color = Idle; v.light.range = 1.6f; v.light.intensity = 0.6f; v.light.shadows = LightShadows.None;
                v.yaw = -Yaw * (l.def.dir >= 0 ? 1 : -1);
                if (l.def.mega)   // 50% larger, with a red lane on the floor that shows where the spin slash will go
                {
                    v.root.localScale = Vector3.one * RivetSim.MEGA_SCALE;
                    var blot = CityVisuals.MakeShadowBlot(transform);
                    v.lane = blot.transform; v.lane.localRotation = Quaternion.Euler(90, 0, 0);
                    v.laneMat = blot.GetComponent<Renderer>().sharedMaterial; v.lane.gameObject.SetActive(false);
                }
                v.shock = ShockOutline.Make(transform, fx);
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
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;   // bounds follow the swing, so it doesn't pop out at screen edges
                var mats = r.materials;   // instances, so each robot's optic glows on its own
                foreach (var mat in mats) if (mat.name.Contains("Sensor")) { mat.EnableKeyword("_EMISSION"); v.sensors.Add(mat); }
            }
            var anim = m.GetComponentInChildren<Animator>();
            if (!anim) anim = m.AddComponent<Animator>();
            anim.applyRootMotion = false;
            v.graph = PlayableGraph.Create("Heavy Loader");
            v.graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            v.mixer = AnimationMixerPlayable.Create(v.graph, 6);
            var list = new[] { art.wander, art.idle, art.sense, art.attack, art.HasMega ? art.spin : art.idle, art.HasMega ? art.recal : art.idle };
            v.clips = new AnimationClipPlayable[6];
            for (int i = 0; i < 6; i++)
            {
                v.clips[i] = AnimationClipPlayable.Create(v.graph, list[i]);
                v.clips[i].SetApplyFootIK(false);
                v.graph.Connect(v.clips[i], 0, v.mixer, i);
            }
            v.w[1] = 1;
            AnimationPlayableOutput.Create(v.graph, "Out", anim).SetSourcePlayable(v.mixer);
        }

        // no art: a rough yellow block figure the right size, so the section still plays
        void MakeBlocks(View v)
        {
            var body = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.73f, 0.54f, 0.18f) };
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
            Box(new Vector3(0, 0.95f, 0), new Vector3(0.9f, 0.6f, 0.55f), body);
            Box(new Vector3(-0.25f, 0.35f, 0), new Vector3(0.22f, 0.7f, 0.25f), body);
            Box(new Vector3(0.25f, 0.35f, 0), new Vector3(0.22f, 0.7f, 0.25f), body);
            Box(new Vector3(0, 1.2f, -0.29f), new Vector3(0.12f, 0.08f, 0.04f), eye);
        }

        // Event hooks from RivetGame
        public void OnSmash(RivetSim s)
        {
            if (!fx) return;
            foreach (var l in s.loaders)
                if (l.state == RivetSim.LoaderState.Attack && l.struck && l.t - RivetSim.LOADER_IMPACT_T < 0.02f)
                {
                    var at = RivetSpace.ToWorld(l.x + l.dir * 80, l.def.y, -0.3f);
                    fx.Spray(at, 22, Dust, 0.5f, 2.2f, 0.8f);
                    fx.Spray(at, 8, Rust, 0.6f, 2.6f, 1.2f);
                }
        }
        public void OnMegaHit(RivetSim s)
        {
            if (!fx) return;
            foreach (var l in s.loaders)
                if (l.def.mega && l.downT > 0 && l.downT <= RivetSim.MEGA_JOLT + 0.02f)
                {
                    var at = RivetSpace.ToWorld(l.x, l.def.y - l.H, -0.4f);
                    fx.Sparks(at, 30, new Color(1f, 0.6f, 0.4f)); fx.Spray(at, 18, Dust, 0.6f, 2.6f, 0.9f); fx.Spray(at, 8, Rust, 0.6f, 2.6f, 1.2f);
                }
        }
        public void OnOrbSmashed(Vector3 at) { if (fx) { fx.Spray(at, 18, new Color(0.5f, 0.9f, 1f), 0.6f, 2.4f, 0.3f); } }
        public void OnDown(RivetSim s)
        {
            if (!fx) return;
            foreach (var l in s.loaders) if (l.downT > RivetSim.BOT_DOWN_TIME - 0.02f) fx.Spray(RivetSpace.ToWorld(l.x, l.def.y - 120, -0.4f), 18, new Color(0.75f, 0.9f, 1f), 0.5f, 1.8f);
        }

        void LateUpdate()
        {
            var s = sim(); if (s == null) return;
            float dt = Time.deltaTime;
            for (int i = 0; i < views.Count && i < s.loaders.Count; i++)
            {
                var v = views[i]; var l = s.loaders[i];
                v.root.localPosition = RivetSpace.ToWorld(l.x, l.def.y, 0);

                // hit by a burst: it locks rigid mid-pose in a crackle of lightning, its optic overloaded, then slumps
                // dark and sparks for a couple of seconds (ShockOutline)
                if (l.hits != v.hits) v.shock.Strike(v.root); else if (!l.Down && v.was) v.shock.Stop();   // a hit, or struck again while down
                v.hits = l.hits;
                v.was = l.Down;
                bool rigid = l.Down && v.shock.Rigid;
                if (rigid)
                {
                    v.root.localPosition += (Vector3)(Random.insideUnitCircle * 0.008f);   // a shiver, nothing more
                    var over = new Color(0.7f, 0.9f, 1f);
                    foreach (var m in v.sensors) m.SetColor("_EmissionColor", over * Random.Range(3f, 6f));
                    v.light.color = over; v.light.intensity = Random.Range(1.5f, 3f);
                    continue;   // pose, turn and slump all hold
                }

                // turn towards where it's heading (60 degrees, so the optic still reads), slowly: it's heavy
                bool spinning = l.state is RivetSim.LoaderState.SpinWind or RivetSim.LoaderState.SpinRush;
                float yawTo = -Yaw * l.dir;
                v.yaw = Mathf.MoveTowards(v.yaw, yawTo, TurnRate * dt);
                // destroyed (out of red hexagons): it keels right over into a dead wreck that smoulders with sparks
                v.slump = Mathf.MoveTowards(v.slump, l.destroyed ? 2.4f : l.Down ? 1 : 0, dt * (l.Down ? 4 : 1.5f));
                if (l.destroyed && fx && Random.value < dt * 1.5f) fx.Sparks(RivetSpace.ToWorld(l.x + Random.Range(-30f, 30f), l.def.y - 70, -0.4f), 3, new Color(0.8f, 0.9f, 1f));
                v.root.localRotation = Quaternion.Euler(0, v.yaw, 0);
                v.spinAngle = spinning ? (v.spinAngle + l.spin * 1080 * dt) % 360 : Mathf.MoveTowardsAngle(v.spinAngle, 0, 540 * dt);   // up to three turns a second
                if (v.model) v.model.localRotation = Quaternion.Euler(v.slump * 12, v.spinAngle, 0);
                if (spinning && fx && Random.value < dt * 40 * l.spin) fx.Sparks(RivetSpace.ToWorld(l.x + Random.Range(-1f, 1f) * RivetSim.SPIN_REACH, l.def.y - Random.Range(RivetSim.SPIN_ARMS_LO, RivetSim.SPIN_ARMS_HI), -0.4f), 2, new Color(1f, 0.5f, 0.3f));
                if (v.lane)
                {
                    v.lane.gameObject.SetActive(spinning);
                    if (spinning)
                    {
                        float end = l.spinDir > 0 ? l.def.x1 : l.def.x0;
                        float len = Mathf.Abs(end - l.x) + 140;
                        v.lane.localPosition = RivetSpace.ToWorld((end + l.x) / 2 + l.spinDir * 60, l.def.y - 3, 0);
                        v.lane.localScale = new Vector3(len / 100f, LevelBuilder.Depth * 0.9f, 1);
                        float a = l.state == RivetSim.LoaderState.SpinWind ? 0.35f + 0.3f * Mathf.Sin(Time.time * 20) : 0.6f;
                        v.laneMat.SetColor("_BaseColor", new Color(1f, 0.1f, 0.05f, a));
                    }
                }
                if (v.model) v.model.localPosition = new Vector3(0, -0.04f * v.slump - (l.destroyed ? 0.12f * (v.slump - 1) : 0), 0);

                // optic: dim olive wandering, flaring yellow-green when it senses energy, dark when disabled
                float target = l.Down ? 0 : l.Alert ? 1 : 0.25f;
                v.glow = Mathf.MoveTowards(v.glow, target, dt * (l.Alert ? 8 : 2));
                var col = Color.Lerp(Idle, Sensing, v.glow);
                if (spinning) col = Color.Lerp(Sensing, SpinRed, Mathf.Clamp01(l.spin * 1.5f));
                else if (l.state == RivetSim.LoaderState.Recal && !l.Down) col = Color.Lerp(Idle, SpinRed, 0.5f + 0.5f * Mathf.Sin(Time.time * 14));   // stuttering while it recalibrates
                float flick = l.Down && Random.value < 0.05f ? 0.6f : 1;
                float k = l.Down ? 0.02f : Mathf.Lerp(0.8f, 4f, v.glow) * (0.9f + 0.1f * Mathf.Sin(Time.time * 9 + i));
                foreach (var m in v.sensors) m.SetColor("_EmissionColor", col * k * flick);
                v.light.color = col; v.light.intensity = l.Down ? 0 : Mathf.Lerp(0.6f, 2.2f, v.glow);
                v.light.range = Mathf.Lerp(1.6f, 2.6f, v.glow);

                if (!v.graph.IsValid()) continue;
                // which clip: walking (wander/converge while moving), idle (standing, disabled), sense, attack
                int want = l.Down ? 1 : l.state switch
                {
                    RivetSim.LoaderState.Sense => 2,
                    RivetSim.LoaderState.Attack => 3,
                    RivetSim.LoaderState.Idle => 1,
                    RivetSim.LoaderState.SpinWind or RivetSim.LoaderState.SpinRush => art.HasMega ? 4 : 1,
                    RivetSim.LoaderState.Recal => art.HasMega ? 5 : 1,
                    _ => l.moving ? 0 : 1,
                };
                for (int c = 0; c < 6; c++) v.w[c] = Mathf.MoveTowards(v.w[c], c == want ? 1 : 0, dt * Fade);
                if (want is 2 or 3) for (int c = 0; c < 6; c++) if (c != want) v.w[c] = Mathf.Min(v.w[c], 1 - v.w[want]);   // snap into the one-shots so timing holds
                float sum = 0; foreach (var x in v.w) sum += x;
                for (int c = 0; c < 6; c++) v.mixer.SetInputWeight(c, sum > 0 ? v.w[c] / sum : (c == 1 ? 1 : 0));

                v.clips[0].SetTime(Mathf.Repeat(l.walkDist / RivetSim.LOADER_WALK, art.wander.length));
                v.clips[1].SetTime(Mathf.Repeat(l.idleClock, art.idle.length));
                v.clips[2].SetTime(l.state == RivetSim.LoaderState.Sense ? Mathf.Min(l.t, art.sense.length) : art.sense.length);
                v.clips[3].SetTime(l.state == RivetSim.LoaderState.Attack ? Mathf.Min(l.t, art.attack.length) : 0);
                if (art.HasMega) { v.clips[4].SetTime(Mathf.Repeat(Time.time, art.spin.length)); v.clips[5].SetTime(Mathf.Repeat(l.t, art.recal.length)); }
                v.graph.Evaluate(0);
            }
        }

        void OnDestroy()
        {
            foreach (var v in views) if (v.graph.IsValid()) v.graph.Destroy();
            foreach (var v in views) foreach (var m in v.sensors) if (m) Destroy(m);
        }
    }
}
