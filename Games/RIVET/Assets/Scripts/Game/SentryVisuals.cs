using System;
using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;

namespace Rivet.Game
{
    // The Watcher's sentries as the sentries concept sheet v0.1 draws them (Docs/DeepStorage_Sentries_Concept_v0.1.png),
    // built from primitives: ceramic white over graphite, dusty, each looking through a magenta lens. The Roller: a
    // squat black metal dome (Matt) on a tracked chassis with two fat wheels and twin emitters; its charge flares the
    // lens and the emitters, then it spits a short magenta bolt that flies until it hits something. The Sparker: a ceramic ball with one lens, two ion pods and
    // a capacitor belly that glows white-blue as it arms; while it locks on, a magenta ring marks the floor where it
    // will dive; its EMP is a white-blue sphere. Wall docks are housings on the walls with a magenta light.
    public class SentryVisuals : MonoBehaviour
    {
        static readonly Color Magenta = DeepStorageVisuals.Magenta, Emp = new(0.6f, 0.8f, 1f);

        Func<RivetSim> sim;
        LevelEffects fx;
        static Material blackDome, ceramic, graphite, slate, tyre, chevron, chevronDark, beamMat, sightMat, ringMat, burstMat, thruster;

        class RollerView
        {
            public RivetSim.Roller r; public Transform root, dome, wheelF, wheelB; public Material lens; public Light lensLight;
            public Light beamLight; public bool wrecked; public float spin;
        }
        class SparkerView
        {
            public Transform root, ring; public Material lens, belly; public Light light; public Vector2 last; public float t;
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
            MakeMaterials();
            var s = sim();
            foreach (var r in s.rollers) v.rollers.Add(v.BuildRoller(r));
            foreach (var d in s.level.docks) v.BuildDock(d);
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
            return v;
        }

        void UpdateRoller(RollerView v, float dt)
        {
            var r = v.r;
            v.root.localPosition = RivetSpace.ToWorld(r.x, r.y, -0.05f);
            v.root.localScale = new Vector3(r.dir, 1, 1);
            bool dead = r.state == RivetSim.RollerState.Destroyed;
            if (dead && !v.wrecked)
            {
                // slammed or shorted out: the dome caves, the lens dies, sparks and smoke
                v.wrecked = true;
                v.dome.localRotation = Quaternion.Euler(0, 0, -16); v.dome.localScale = new Vector3(1.05f, 0.62f, 1); v.dome.localPosition += new Vector3(0, -0.07f, 0);
                v.lens.SetColor("_EmissionColor", Color.black); v.lensLight.enabled = false;
                if (fx) { var at = RivetSpace.ToWorld(r.x, r.y - 30, -0.4f); fx.Sparks(at, 30, new Color(1f, 0.7f, 0.4f)); fx.Spray(at, 16, new Color(0.35f, 0.35f, 0.38f), 0.5f, 2.2f, 1.0f); }
            }
            else if (!dead && v.wrecked)
            {
                // put back (resume after game over)
                v.wrecked = false; v.dome.localRotation = Quaternion.identity; v.dome.localScale = Vector3.one; v.dome.localPosition = new Vector3(-0.02f, 0.33f, 0);
                v.lensLight.enabled = true;
            }
            if (dead) { v.beamLight.intensity = 0; return; }

            bool moving = r.state is RivetSim.RollerState.Patrol or RivetSim.RollerState.Pursue;
            v.spin += (moving ? (r.state == RivetSim.RollerState.Pursue ? RivetSim.ROLLER_CHASE : RivetSim.ROLLER_PATROL) : 0) * dt / 16f * Mathf.Rad2Deg;
            v.wheelF.localRotation = Quaternion.Euler(90, 0, 0) * Quaternion.Euler(0, -v.spin, 0);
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
            v.lensLight.intensity = 0.25f * glow;

            // the charge: the emitters glow up at the muzzle (the bolt itself is drawn in UpdateBolts)
            bool charging = r.state == RivetSim.RollerState.Charge, firing = r.state == RivetSim.RollerState.Fire;
            float k = charging ? r.t / RivetSim.ROLLER_CHARGE : firing ? 1 : 0;
            v.beamLight.transform.localPosition = RivetSpace.ToWorld(r.Muzzle, r.BeamY, -1.0f);
            v.beamLight.range = 1.8f;
            v.beamLight.intensity = firing ? 7 : 2.5f * k * k;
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
        // 0.30 u across, built around its centre
        SparkerView BuildSparker()
        {
            var v = new SparkerView();
            v.root = new GameObject("Sparker").transform;
            v.root.SetParent(transform, false);
            Part(PrimitiveType.Sphere, "Shell", v.root, Vector3.zero, Vector3.one * 0.3f, ceramic);
            v.belly = Lit("Sparker Belly", new Color(0.2f, 0.22f, 0.26f), 0, 0.1f, Emp * 0.3f);
            Part(PrimitiveType.Sphere, "Belly", v.root, new Vector3(0, -0.06f, -0.01f), new Vector3(0.26f, 0.18f, 0.26f), v.belly);
            v.lens = Lit("Sparker Lens", Color.black, 0, 0.1f, Magenta * 2.5f);
            Part(PrimitiveType.Sphere, "Lens", v.root, new Vector3(0.0f, 0.02f, -0.13f), new Vector3(0.11f, 0.11f, 0.06f), v.lens);
            foreach (float sx in new[] { -0.2f, 0.2f })
            {
                Part(PrimitiveType.Cylinder, "Ion Pod", v.root, new Vector3(sx, 0, 0), new Vector3(0.1f, 0.07f, 0.1f), graphite);
                Part(PrimitiveType.Cylinder, "Thruster", v.root, new Vector3(sx, -0.075f, 0), new Vector3(0.07f, 0.008f, 0.07f), thruster);
            }
            Part(PrimitiveType.Cylinder, "Antenna", v.root, new Vector3(0, 0.2f, 0), new Vector3(0.01f, 0.06f, 0.01f), slate);
            Part(PrimitiveType.Sphere, "Antenna Tip", v.root, new Vector3(0, 0.27f, 0), Vector3.one * 0.025f, v.lens);
            v.light = new GameObject("Sparker Light").AddComponent<Light>();
            v.light.transform.SetParent(v.root, false); v.light.transform.localPosition = new Vector3(0, 0, -0.8f);
            v.light.type = LightType.Point; v.light.color = Magenta; v.light.range = 1.2f; v.light.intensity = 0.5f;
            // the lock-on ring on the floor (75 px: the burst's reach)
            var ring = new GameObject("Lock Ring");
            ring.transform.SetParent(transform, false);
            ring.AddComponent<MeshFilter>().sharedMesh = Cutscenes.Torus(0.75f, 0.018f, 64, 6);
            ring.AddComponent<MeshRenderer>().sharedMaterial = ringMat;
            v.ring = ring.transform; ring.SetActive(false);
            return v;
        }

        void UpdateSparker(RivetSim.Sparker s, SparkerView v, float dt)
        {
            v.t += dt;
            v.last = new Vector2(s.x, s.y);
            v.root.localPosition = RivetSpace.ToWorld(s.x, s.y, -0.1f);
            bool locking = s.state == RivetSim.SparkerState.Lock, diving = s.state == RivetSim.SparkerState.Dive;
            // it leans into its patrol, and points its lens down the dive
            var tilt = diving ? Quaternion.LookRotation(Vector3.forward, -(RivetSpace.ToWorld(s.target) - RivetSpace.ToWorld(s.x, s.y)).normalized) * Quaternion.Euler(0, 0, 180)
                              : Quaternion.Euler(0, s.dir * -10, -s.dir * 8);
            v.root.localRotation = Quaternion.Slerp(v.root.localRotation, tilt, 1 - Mathf.Exp(-dt * 12));
            float arm = locking ? s.t / RivetSim.SPARKER_LOCK : diving ? 1 : 0;
            v.belly.SetColor("_EmissionColor", Emp * (0.3f + 4f * arm * (0.7f + 0.3f * Mathf.Sin(Time.time * (20 + 40 * arm)))));
            v.lens.SetColor("_EmissionColor", Magenta * (locking || diving ? 6 : 2.5f));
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

        // ---------------- docks ----------------
        void BuildDock(DockDef d)
        {
            var root = new GameObject("Sparker Dock").transform;
            root.SetParent(transform, false);
            root.localPosition = RivetSpace.ToWorld(d.x + d.dir * 6, d.y, 0.1f);
            Part(PrimitiveType.Cube, "Housing", root, Vector3.zero, new Vector3(0.22f, 0.52f, 0.7f), graphite);
            Part(PrimitiveType.Cube, "Slot", root, new Vector3(d.dir * 0.09f, -0.02f, -0.1f), new Vector3(0.06f, 0.3f, 0.36f), tyre);
            var lamp = Lit("Dock Light", Color.black, 0, 0.1f, Magenta * 3f);
            Part(PrimitiveType.Cube, "Status", root, new Vector3(d.dir * 0.11f, 0.2f, -0.2f), new Vector3(0.02f, 0.05f, 0.12f), lamp);
            var l = new GameObject("Dock Glow").AddComponent<Light>();
            l.transform.SetParent(root, false); l.transform.localPosition = new Vector3(d.dir * 0.5f, 0.2f, -1.1f);
            l.type = LightType.Point; l.color = Magenta; l.range = 1.6f; l.intensity = 1.2f;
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
