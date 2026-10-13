using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // How the test powers and their threats look (sandbox level): Rivet's shield bubble, glide ring and static-burst
    // ring, plus zappers, turrets and their bolts, and patrol bots. Built with a level that has any of them, removed
    // with it; reads the sim each frame and never changes it.
    public class PowerVisuals : MonoBehaviour
    {
        static readonly Color ShieldBlue = new(0.45f, 0.8f, 1f), Static = new(0.75f, 0.9f, 1f), GlideBlue = new(0.43f, 0.75f, 1f);
        static readonly Color ArcWhite = new(0.7f, 0.9f, 1f), BoltRed = new(1f, 0.35f, 0.2f), BotRed = new(1f, 0.2f, 0.15f);

        System.Func<RivetSim> sim;
        Transform rivet;
        LevelEffects fx;

        Transform shield; Material shieldMat; float shieldFlash;
        LineRenderer glideRing, burstRing; float burstAge = 99; Vector3 burstAt;

        class ZapperView { public ZapperDef def; public LineRenderer arc; public Light light; public bool was; }
        readonly List<ZapperView> zappers = new();
        readonly List<Light> turretFlash = new();
        readonly List<Transform> boltPool = new();
        Material boltMat;
        class BotView { public Transform t; public Material eye; public Light light; public bool drone; }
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
            burstRing = Line("Static Burst", 49, 0.05f, Static);
            burstRing.loop = true;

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
                view.light = PointLight(transform, RivetSpace.ToWorld(z.x, (z.yTop + z.yBottom) / 2, -1.1f), new Color(0.55f, 0.8f, 1f), 2.4f, 0);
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
                bots.Add(new BotView { t = root, eye = eye, drone = drone, light = PointLight(root, new Vector3(0, 0, -0.6f), BotRed, 1.2f, 0.8f) });
            }
        }

        // Event hooks from RivetGame
        public void OnBurst(Vector3 at) { burstAge = 0; burstAt = at; if (fx) fx.Spray(at, 30, Static, 1.2f, 3f, 0); }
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

            // static burst: a ring racing out to the 3 ft reach and fading
            burstAge += dt;
            burstRing.enabled = burstAge < 0.35f;
            if (burstRing.enabled)
            {
                float k = burstAge / 0.35f, r = Mathf.Lerp(0.2f, (RivetSim.BURST_REACH + RivetSim.R) / 100f, Mathf.Sqrt(k));
                for (int i = 0; i < burstRing.positionCount; i++)
                {
                    float u = i * Mathf.PI * 2 / burstRing.positionCount;
                    float jag = 1 + 0.06f * Mathf.Sin(u * 7 + Time.time * 40);
                    burstRing.SetPosition(i, new Vector3(burstAt.x + Mathf.Cos(u) * r * jag, burstAt.y + Mathf.Sin(u) * r * jag, -0.9f)); // in front of the terrain faces, so the floor never hides its lower half
                }
                burstRing.sharedMaterial.SetColor("_BaseColor", new Color(Static.r, Static.g, Static.b, 1 - k));
                burstRing.widthMultiplier = Mathf.Lerp(0.12f, 0.03f, k);
            }

            // zappers: a jagged arc when on; a stutter of sparks just before switching on
            foreach (var z in zappers)
            {
                bool live = s.ZapperOn(z.def);
                z.arc.enabled = live;
                z.light.intensity = live ? 2.2f + Random.value : 0;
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

            // bots: follow the sim; a disabled bot slumps, its eye goes dark and it spits the odd spark
            for (int i = 0; i < bots.Count && i < s.bots.Count; i++)
            {
                var v = bots[i]; var b = s.bots[i];
                v.t.localPosition = RivetSpace.ToWorld(b.pos, 0);
                bool down = b.Down;
                v.eye.SetColor("_EmissionColor", down ? Color.black : BotRed * (2f + 0.5f * Mathf.Sin(Time.time * 6 + i)));
                v.light.intensity = down ? 0 : 0.8f;
                v.t.localRotation = Quaternion.Euler(0, b.dir > 0 ? 25 : -25, down ? (v.drone ? 0 : 12) : 0);
                if (v.drone) v.t.localPosition += new Vector3(0, down ? -0.05f : 0.01f * Mathf.Sin(Time.time * 8 + i), 0);
                if (down && fx && Random.value < dt * 2) fx.Spray(v.t.position + new Vector3(0, 0.08f, -0.1f), 3, Static, 0.2f, 0.8f);
            }
        }
    }
}
