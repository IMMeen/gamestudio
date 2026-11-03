using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // How the test powers and their threats look (sandbox level): Rivet's shield bubble, glide ring and static-burst
    // lightning, plus zappers, turrets and their bolts, and patrol bots. Built with a level that has any of them, removed
    // with it; reads the sim each frame and never changes it.
    public class PowerVisuals : MonoBehaviour
    {
        static readonly Color ShieldBlue = new(0.45f, 0.8f, 1f), Static = new(0.75f, 0.9f, 1f), GlideBlue = new(0.43f, 0.75f, 1f);
        static readonly Color ArcWhite = new(0.7f, 0.9f, 1f), BoltRed = new(1f, 0.35f, 0.2f), BotRed = new(1f, 0.2f, 0.15f);

        System.Func<RivetSim> sim;
        Transform rivet;
        LevelEffects fx;

        Transform shield; Material shieldMat; float shieldFlash;
        LineRenderer glideRing;

        // Static Burst: forked lightning arcs that strike out to the 3 ft reach, a flash of light at Rivet and at each
        // arc's tip, and a glow round him. An arc goes to every enemy the burst disabled, one strikes out the way he
        // faces, and a couple more fork off elsewhere so the burst still reads as all round him.
        const float BurstTime = 0.35f, RestrikeEvery = 1 / 30f;
        const int ArcSlots = 6, ArcPoints = 17, ForkPoints = 9;   // 2^n + 1 points, for midpoint displacement
        static readonly Color BoltCore = new(2.6f, 3f, 3.6f), BoltGlow = new(0.35f, 0.65f, 1.6f);
        class Arc
        {
            public LineRenderer core, glow, fork, forkGlow; public Light tip;
            public Vector3 dir; public float len; public int bot = -1, loader = -1; public bool used, blink;
            // the current stroke's shape, kept between re-strikes so it follows Rivet as he moves
            public readonly float[] jag = new float[ArcPoints], forkJag = new float[ForkPoints];
            public int forkAt; public float forkTurn, forkLen, flick = 1;
        }
        readonly Arc[] arcs = new Arc[ArcSlots];
        readonly Vector3[] pts = new Vector3[ArcPoints];
        Light burstLight; Transform burstGlow; Material burstGlowMat;
        float burstAge = 99, restrikeT, facing = 1;

        class ZapperView { public ZapperDef def; public LineRenderer arc; public Light light, floorLight; public Material wallGlow; public bool was; }
        // Deep Storage lighting plan (set by RivetGame; Matt approved 2026-11-03): each live field flashes white-blue light
        // onto the floor and the wall behind it, so its rhythm reads from the light alone; SoftFlashes (the Well) keeps
        // them dimmer and briefer
        public static bool FieldFlashes, SoftFlashes;
        readonly List<ZapperView> zappers = new();
        readonly List<Light> turretFlash = new();
        readonly List<Transform> boltPool = new();
        Material boltMat;
        class BotView { public Transform t; public Material eye; public Light light; public bool drone, was; public int hits; public ShockOutline shock; }
        readonly List<BotView> bots = new();

        public static PowerVisuals Build(Transform parent, System.Func<RivetSim> sim, Transform rivet, LevelEffects fx)
        {
            var go = new GameObject("Power Visuals");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<PowerVisuals>();
            v.sim = sim; v.rivet = rivet; v.fx = fx;
            v.Make();
            return v;
        }

        static Material Lit(Color c, float metal = 0.3f, float smooth = 0.1f, Color? emit = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
            if (emit.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit.Value); }
            return m;
        }

        GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(t);
            Destroy(go.GetComponent<Collider>());
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        LineRenderer Line(string name, int points, float width, Color c)
        {
            var lr = new GameObject(name).AddComponent<LineRenderer>();
            lr.transform.SetParent(transform, false);
            lr.useWorldSpace = true; lr.positionCount = points; lr.widthMultiplier = width;
            lr.sharedMaterial = LevelEffects.Additive(); lr.sharedMaterial.SetColor("_BaseColor", c);
            lr.shadowCastingMode = ShadowCastingMode.Off; lr.enabled = false;
            return lr;
        }

        LineRenderer Bolt(string name, int points, float width) => Lightning.Line(transform, name, points, width);

        static Light PointLight(Transform parent, Vector3 pos, Color c, float range, float intensity)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(parent, false); l.transform.localPosition = pos;
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            return l;
        }

        void Make()
        {
            var s = sim(); var level = s.level;

            // Rivet's shield: a pale blue bubble a little bigger than he is
            shieldMat = LevelEffects.Additive();
            shield = Prim(PrimitiveType.Sphere, "Shield", transform, Vector3.zero, Vector3.one * 0.56f, shieldMat).transform;
            shield.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            shield.gameObject.SetActive(false);
            glideRing = Line("Glide Ring", 33, 0.02f, GlideBlue);
            glideRing.loop = true;
            for (int i = 0; i < ArcSlots; i++)
            {
                var a = arcs[i] = new Arc
                {
                    glow = Bolt("Burst Arc Glow", ArcPoints, 0.16f), core = Bolt("Burst Arc", ArcPoints, 0.035f),
                    forkGlow = Bolt("Burst Fork Glow", ForkPoints, 0.09f), fork = Bolt("Burst Fork", ForkPoints, 0.02f),
                };
                a.tip = PointLight(transform, Vector3.zero, new Color(0.6f, 0.8f, 1f), 1.8f, 0);
                a.tip.enabled = false;
            }
            burstLight = PointLight(transform, Vector3.zero, new Color(0.7f, 0.85f, 1f), 4.5f, 0);
            burstLight.enabled = false;
            burstGlowMat = LevelEffects.Additive();
            burstGlow = Prim(PrimitiveType.Quad, "Burst Glow", transform, Vector3.zero, Vector3.one, burstGlowMat).transform;
            burstGlow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            burstGlow.gameObject.SetActive(false);

            // zappers: an emitter at each end and an arc between them
            var housing = Lit(new Color(0.18f, 0.19f, 0.21f), 0.3f);
            var coil = Lit(new Color(0.3f, 0.5f, 0.6f), 0.2f, 0.1f, new Color(0.3f, 0.6f, 0.9f) * 0.6f);
            foreach (var z in level.zappers)
            {
                foreach (float y in new[] { z.yTop, z.yBottom })
                {
                    bool top = y == z.yTop;
                    Prim(PrimitiveType.Cube, "Zapper Housing", transform, RivetSpace.ToWorld(z.x, top ? y + 8 : y - 8, 0.1f), new Vector3(0.18f, 0.16f, 0.5f), housing);
                    Prim(PrimitiveType.Cylinder, "Zapper Coil", transform, RivetSpace.ToWorld(z.x, top ? y + 20 : y - 20, -0.05f), new Vector3(0.07f, 0.06f, 0.07f), coil);
                }
                var view = new ZapperView { def = z, arc = Line("Zapper Arc", 14, 0.03f, ArcWhite) };
                view.light = PointLight(transform, RivetSpace.ToWorld(z.x, (z.yTop + z.yBottom) / 2, -1.1f), new Color(0.55f, 0.8f, 1f), FieldFlashes ? 3.4f : 2.4f, 0);
                if (FieldFlashes)
                {
                    view.floorLight = PointLight(transform, RivetSpace.ToWorld(z.x, z.yBottom - 12, -1.0f), new Color(0.6f, 0.84f, 1f), 3f, 0);
                    var glow = Prim(PrimitiveType.Quad, "Field Wall Glow", transform, RivetSpace.ToWorld(z.x, (z.yTop + z.yBottom) / 2, LevelDressing.WallZ - 0.25f),
                                    new Vector3(1.8f, (z.yBottom - z.yTop) / 100f + 1.2f, 1), LevelEffects.Additive());
                    view.wallGlow = glow.GetComponent<Renderer>().sharedMaterial;
                    view.wallGlow.SetColor("_BaseColor", new Color(0.55f, 0.8f, 1f, 0));
                }
                zappers.Add(view);
            }

            // turrets: a wall-mounted box with a barrel, and a pool of glowing bolts
            var gun = Lit(new Color(0.22f, 0.22f, 0.24f), 0.4f);
            foreach (var t in level.turrets)
            {
                var root = new GameObject("Turret").transform; root.SetParent(transform, false);
                root.localPosition = RivetSpace.ToWorld(t.x, t.y, 0);
                Prim(PrimitiveType.Cube, "Body", root, new Vector3(t.dir * -0.04f, 0, 0), new Vector3(0.16f, 0.16f, 0.4f), gun);
                Prim(PrimitiveType.Cylinder, "Barrel", root, new Vector3(t.dir * 0.12f, 0, 0), new Vector3(0.05f, 0.08f, 0.05f), gun)
                    .transform.localRotation = Quaternion.Euler(0, 0, 90);
                Prim(PrimitiveType.Sphere, "Lens", root, new Vector3(t.dir * 0.03f, 0.04f, -0.2f), Vector3.one * 0.04f, Lit(BoltRed, 0, 0.1f, BoltRed * 2));
                turretFlash.Add(PointLight(root, new Vector3(t.dir * 0.22f, 0, -0.8f), BoltRed, 1.6f, 0));
            }
            boltMat = LevelEffects.Additive(); boltMat.SetColor("_BaseColor", new Color(1f, 0.45f, 0.25f, 1f));

            // patrol bots: a domed crawler on treads, or a hovering drone, each with a red eye
            var shell = Lit(new Color(0.24f, 0.25f, 0.27f), 0.3f);
            var tread = Lit(new Color(0.06f, 0.06f, 0.07f), 0.1f);
            foreach (var b in level.bots)
            {
                bool drone = Mathf.Abs(b.A.x - b.B.x) < 1;
                var root = new GameObject(drone ? "Drone" : "Crawler").transform; root.SetParent(transform, false);
                Prim(PrimitiveType.Sphere, "Shell", root, new Vector3(0, drone ? 0 : 0.02f, 0), drone ? new Vector3(0.28f, 0.2f, 0.28f) : new Vector3(0.3f, 0.2f, 0.3f), shell);
                if (drone) Prim(PrimitiveType.Cylinder, "Rotor", root, new Vector3(0, 0.12f, 0), new Vector3(0.34f, 0.01f, 0.34f), tread);
                else Prim(PrimitiveType.Cube, "Treads", root, new Vector3(0, -0.08f, 0), new Vector3(0.32f, 0.06f, 0.26f), tread);
                var eye = Lit(BotRed, 0, 0.1f, BotRed * 2.5f);
                Prim(PrimitiveType.Sphere, "Eye", root, new Vector3(0, 0.03f, -0.13f), Vector3.one * 0.07f, eye);
                bots.Add(new BotView { t = root, eye = eye, drone = drone, light = PointLight(root, new Vector3(0, 0, -0.6f), BotRed, 1.2f, 0.8f), shock = ShockOutline.Make(transform, fx) });
            }
        }

        // Event hooks from RivetGame
        public void OnBurst(Vector3 at)
        {
            var s = sim(); if (s == null || rivet == null) return;
            burstAge = 0; restrikeT = 0;
            foreach (var a in arcs) { a.used = false; a.blink = false; a.bot = -1; a.loader = -1; }
            float reach = (RivetSim.BURST_REACH + RivetSim.R) / 100f, justDown = RivetSim.BOT_DOWN_TIME - 0.1f;
            int n = 0;
            // an arc to each enemy this burst disabled (keeping two slots for the free strikes)
            for (int i = 0; i < s.bots.Count && n < ArcSlots - 2; i++)
                if (s.bots[i].downT > justDown) { arcs[n].bot = i; arcs[n++].used = true; }
            for (int i = 0; i < s.loaders.Count && n < ArcSlots - 2; i++)
                if (s.loaders[i].downT > justDown) { arcs[n].loader = i; arcs[n++].used = true; }
            // the main strike, the way he faces and a little upward, then forks off elsewhere, kept off the floor
            float tilt = Random.Range(-8f, 22f), main = facing > 0 ? tilt : 180 - tilt;
            int extra = n > 0 ? 1 : 2;
            Free(arcs[n++], main, reach);
            for (int k = 1; k <= extra; k++)
            {
                float u = main + k * (extra == 1 ? 180 : 120) * facing + Random.Range(-25f, 25f);
                Free(arcs[n++], u, reach * Random.Range(0.75f, 1f));
            }
            var c = Centre();
            foreach (var a in arcs) if (a.used && fx) fx.Spray(End(a, c, s), 8, ArcWhite, 0.6f, 2.2f, 0.3f);
            if (fx) fx.Spray(at, 14, Static, 1f, 2.6f, 0);
        }

        // The burst stays live while it shows, so enemies can be hit after the press (walking into it, or Rivet
        // rolling up to them): give each new one an arc, from a spare slot or by swinging a free strike onto it.
        void TargetNewHits(RivetSim s)
        {
            float justDown = RivetSim.BOT_DOWN_TIME - 0.1f;
            for (int i = 0; i < s.bots.Count; i++) if (s.bots[i].downT > justDown) Target(i, -1, s);
            for (int i = 0; i < s.loaders.Count; i++) if (s.loaders[i].downT > justDown) Target(-1, i, s);
        }

        void Target(int bot, int loader, RivetSim s)
        {
            Arc slot = null;
            foreach (var a in arcs)
            {
                if (a.used && a.bot == bot && a.loader == loader) return;   // already has one
                if (!a.used) slot ??= a;
            }
            if (slot == null) foreach (var a in arcs) if (a.bot < 0 && a.loader < 0) { slot = a; break; }
            if (slot == null) return;
            slot.used = true; slot.blink = false; slot.bot = bot; slot.loader = loader;
            if (fx) fx.Spray(End(slot, Centre(), s), 8, ArcWhite, 0.6f, 2.2f, 0.3f);
        }

        void Free(Arc a, float deg, float len)
        {
            var d = new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad), 0);
            if (d.y < -0.3f) d.y = -d.y * 0.5f;   // a strike aimed at the floor bends up off it instead
            a.dir = d.normalized; a.len = len; a.used = true;
        }

        Vector3 Centre() { var c = rivet.position; c.z = BoltZ; return c; }
        const float BoltZ = -0.9f;   // in front of the terrain faces, so the floor never hides a bolt

        // Where an arc ends: on the enemy it struck (the near side of a Loader's body), or out at its own reach.
        Vector3 End(Arc a, Vector3 c, RivetSim s)
        {
            if (a.bot >= 0 && a.bot < s.bots.Count) return RivetSpace.ToWorld(s.bots[a.bot].pos, BoltZ);
            if (a.loader >= 0 && a.loader < s.loaders.Count)
            {
                var l = s.loaders[a.loader];
                float x = Mathf.Clamp(s.x, l.x - RivetSim.LOADER_HW + 14, l.x + RivetSim.LOADER_HW - 14);
                float y = Mathf.Clamp(s.y, l.def.y - RivetSim.LOADER_H + 20, l.def.y - 25);
                return RivetSpace.ToWorld(x, y, BoltZ);
            }
            return c + a.dir * a.len;
        }

        // New random shape for an arc: a midpoint-displaced main stroke and one fork branching off it.
        static void Restrike(Arc a, float len)
        {
            Lightning.Jag(a.jag, len * 0.2f);
            a.forkAt = Random.Range(4, 11);
            a.forkTurn = Random.Range(25f, 55f) * (Random.value < 0.5f ? -1 : 1);
            a.forkLen = len * Random.Range(0.3f, 0.5f);
            Lightning.Jag(a.forkJag, a.forkLen * 0.25f);
            a.flick = Random.Range(0.65f, 1.15f);
        }

        void Stroke(LineRenderer core, LineRenderer glow, Vector3 from, Vector3 to, float[] jag)
        {
            var d = to - from; var side = new Vector3(-d.y, d.x, 0).normalized;
            for (int i = 0; i < jag.Length; i++) pts[i] = Vector3.Lerp(from, to, i / (jag.Length - 1f)) + side * jag[i];
            core.SetPositions(pts); glow.SetPositions(pts);
        }
        public void OnShieldBlock(Vector3 at) { shieldFlash = 1; if (fx) fx.Spray(at, 12, ShieldBlue, 0.6f, 2f); }
        public void OnBotDown(Vector3 at) { if (fx) fx.Spray(at, 16, Static, 0.5f, 1.8f); }
        public void OnTurretFire(int i) { if (i >= 0 && i < turretFlash.Count) turretFlash[i].intensity = 3; }

        void LateUpdate()
        {
            var s = sim(); if (s == null || rivet == null) return;
            var at = rivet.position;
            float dt = Time.deltaTime;

            // shield: pulses, flickers in its last half second, flashes when it blocks something
            bool on = s.ShieldOn && rivet.gameObject.activeSelf;
            shield.gameObject.SetActive(on);
            if (on)
            {
                shield.position = at + new Vector3(0, 0, -0.02f);
                shieldFlash = Mathf.Max(0, shieldFlash - dt * 4);
                float flicker = s.shieldT < 0.5f && Mathf.Sin(Time.time * 50) > 0 ? 0.4f : 1f;
                float a = (0.22f + 0.05f * Mathf.Sin(Time.time * 9) + 0.4f * shieldFlash) * flicker;
                shieldMat.SetColor("_BaseColor", new Color(ShieldBlue.r, ShieldBlue.g, ShieldBlue.b, a));
                shield.localScale = Vector3.one * (0.56f + 0.03f * Mathf.Sin(Time.time * 7));
            }

            // glide: a ring under Rivet that fades as the fuel runs down
            glideRing.enabled = s.gliding && rivet.gameObject.activeSelf;
            if (glideRing.enabled)
            {
                float f = s.glideFuel / RivetSim.GLIDE_TIME;
                var c = at + new Vector3(0, -(RivetSim.R + 7) / 100f, -0.05f);
                for (int i = 0; i < glideRing.positionCount; i++)
                {
                    float u = i * Mathf.PI * 2 / glideRing.positionCount;
                    glideRing.SetPosition(i, c + new Vector3(Mathf.Cos(u) * 0.24f, 0, Mathf.Sin(u) * 0.24f));
                }
                glideRing.sharedMaterial.SetColor("_BaseColor", new Color(GlideBlue.r, GlideBlue.g, GlideBlue.b, 0.3f + 0.7f * f));
                if (fx && Random.value < dt * 30) fx.Spray(c, 1, GlideBlue, 0.1f, 0.4f, 0.6f);
            }

            // static burst: the arcs re-strike 30 times a second, white-hot at first, then flicker out
            if (Mathf.Abs(s.vx) > 20) facing = Mathf.Sign(s.vx);
            burstAge += dt;
            bool bursting = burstAge < BurstTime && rivet.gameObject.activeSelf;
            float k = Mathf.Clamp01(burstAge / BurstTime), fade = 1 - k, punch = k < 0.15f ? 1.6f : 1f;
            restrikeT -= dt;
            bool restrike = bursting && restrikeT <= 0;
            if (restrike) restrikeT = RestrikeEvery;
            var rc = Centre();
            if (bursting) TargetNewHits(s);
            foreach (var a in arcs)
            {
                if (restrike && a.used) a.blink = k > 0.45f && Random.value < 0.35f;
                bool arcOn = bursting && a.used && !a.blink;
                a.core.enabled = a.glow.enabled = a.fork.enabled = a.forkGlow.enabled = arcOn;
                a.tip.enabled = arcOn;
                if (!arcOn) continue;
                var end = End(a, rc, s);
                var d = end - rc;
                var start = rc + d.normalized * (RivetSim.R / 100f);   // from his shell
                if (restrike) Restrike(a, d.magnitude);
                Stroke(a.core, a.glow, start, end, a.jag);
                var fFrom = pts[a.forkAt];
                var fDir = Quaternion.Euler(0, 0, a.forkTurn) * d.normalized;
                // keep the fork's tip inside the reach, so nothing it touches is out of the burst's range
                float fLen = a.forkLen, reach = (RivetSim.BURST_REACH + RivetSim.R) / 100f;
                while (fLen > 0.02f && Vector3.Distance(fFrom + fDir * fLen, rc) > reach) fLen *= 0.85f;
                Stroke(a.fork, a.forkGlow, fFrom, fFrom + fDir * fLen, a.forkJag);

                float b = Mathf.Sqrt(fade) * a.flick * punch;
                a.core.sharedMaterial.SetColor("_BaseColor", BoltCore * b);
                a.glow.sharedMaterial.SetColor("_BaseColor", BoltGlow * b);
                a.fork.sharedMaterial.SetColor("_BaseColor", BoltCore * b * 0.7f);
                a.forkGlow.sharedMaterial.SetColor("_BaseColor", BoltGlow * b * 0.7f);
                a.core.widthMultiplier = 0.035f * (1 - 0.4f * k);
                a.fork.widthMultiplier = 0.02f * (1 - 0.4f * k);
                a.tip.transform.position = new Vector3(end.x, end.y, -1.1f);   // gameplay lights sit in front of the walls
                a.tip.intensity = 4.5f * b;
            }
            // the flash: a burst of light round Rivet and a glow that swells and dies away
            burstLight.enabled = bursting;
            burstLight.intensity = 8 * fade * fade * punch;
            burstLight.transform.position = new Vector3(rc.x, rc.y, -1.2f);
            burstGlow.gameObject.SetActive(bursting);
            if (bursting)
            {
                burstGlow.position = new Vector3(rc.x, rc.y, BoltZ - 0.02f);
                burstGlow.localScale = Vector3.one * Mathf.Lerp(1f, 2.4f, Mathf.Sqrt(k));
                burstGlowMat.SetColor("_BaseColor", new Color(0.35f, 0.55f, 1f) * (fade * fade * punch));
            }

            // zappers: a jagged arc when on; a stutter of sparks just before switching on
            foreach (var z in zappers)
            {
                bool live = s.ZapperOn(z.def);
                z.arc.enabled = live;
                if (z.floorLight)
                {
                    // the flash: a jittering glare with the odd hard burst, gone the moment the field drops
                    float flash = live ? 0.6f + 0.4f * Mathf.PerlinNoise(Time.time * 25, z.def.x) + (Random.value < (SoftFlashes ? 0.03f : 0.08f) ? 1.4f : 0) : 0;
                    if (SoftFlashes) flash *= 0.5f;
                    z.light.intensity = 3.6f * flash;
                    z.floorLight.intensity = 4.2f * flash;
                    z.wallGlow.SetColor("_BaseColor", new Color(0.55f, 0.8f, 1f, 0.16f * flash));
                }
                else z.light.intensity = live ? 2.2f + Random.value : 0;
                if (live)
                {
                    var a = RivetSpace.ToWorld(z.def.x, z.def.yTop + 20, -0.05f); var b = RivetSpace.ToWorld(z.def.x, z.def.yBottom - 20, -0.05f);
                    for (int i = 0; i < z.arc.positionCount; i++)
                    {
                        var p = Vector3.Lerp(a, b, i / (z.arc.positionCount - 1f));
                        if (i > 0 && i < z.arc.positionCount - 1) p.x += Random.Range(-0.05f, 0.05f);
                        z.arc.SetPosition(i, p);
                    }
                    if (!z.was && fx) fx.Spray(a, 6, ArcWhite, 0.4f, 1.2f);
                }
                z.was = live;
            }

            // bolts
            while (boltPool.Count < s.bolts.Count)
            {
                var b = Prim(PrimitiveType.Sphere, "Bolt", transform, Vector3.zero, new Vector3(0.14f, 0.07f, 0.07f), boltMat);
                b.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                boltPool.Add(b.transform);
            }
            for (int i = 0; i < boltPool.Count; i++)
            {
                bool used = i < s.bolts.Count;
                boltPool[i].gameObject.SetActive(used);
                if (used) boltPool[i].localPosition = RivetSpace.ToWorld(s.bolts[i].pos, -0.05f);
            }
            foreach (var l in turretFlash) l.intensity = Mathf.Max(0, l.intensity - dt * 12);

            // bots: follow the sim. A burst locks a bot rigid in a crackle of lightning, its eye overloaded white,
            // then it slumps with its eye dark, sparking for a couple of seconds (ShockOutline)
            for (int i = 0; i < bots.Count && i < s.bots.Count; i++)
            {
                var v = bots[i]; var b = s.bots[i];
                bool down = b.Down;
                if (b.hits != v.hits) v.shock.Strike(v.t); else if (!down && v.was) v.shock.Stop();   // a hit, or struck again while down
                v.hits = b.hits;
                v.was = down;
                bool rigid = down && v.shock.Rigid, slumped = down && !rigid;
                v.t.localPosition = RivetSpace.ToWorld(b.pos, 0);
                if (rigid) v.t.localPosition += (Vector3)(Random.insideUnitCircle * 0.006f);   // a shiver, nothing more
                v.eye.SetColor("_EmissionColor", slumped ? Color.black : rigid ? ArcWhite * Random.Range(2.5f, 5f) : BotRed * (2f + 0.5f * Mathf.Sin(Time.time * 6 + i)));
                v.light.intensity = down ? 0 : 0.8f;
                v.t.localRotation = Quaternion.Euler(0, b.dir > 0 ? 25 : -25, slumped ? (v.drone ? 0 : 12) : 0);
                if (v.drone) v.t.localPosition += new Vector3(0, slumped ? -0.05f : rigid ? 0 : 0.01f * Mathf.Sin(Time.time * 8 + i), 0);
            }
        }
    }
}
