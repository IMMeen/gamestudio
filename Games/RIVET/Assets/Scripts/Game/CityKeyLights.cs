using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // City lighting plan v1 (Matt, 2026-11-09; approved after the Level 28, 32, 36 and 40 tests): one motivated key light per level,
    // always in frame, none casting shadows, all in front of the terrain (z <= -1.0), so the frame falls to black between them and the
    // landing targets (tremor and Flinger shadows, the spin-slash lane) stay the darkest, clearest thing on the street.
    //   Streets (27-31):      dying street lamps: a visible lamp head, a cold white spot, a real pool of light on the street, a stutter.
    //   Underground (32-35):  32 daylight down the stairs; 33 platform-edge strip lights; 34 red emergency pulses with a cyan wash (the
    //                         flooded tunnel); 35 a single swaying work lamp. The tubes stay the ambient light (CityUnderground).
    //   Rooftops (36-39):     fire glow from below, warming the sky band too.
    //   Beacon (40-41):       40 a red aircraft-warning pulse on a mast; 41 the portal's steady green.
    public class CityKeyLights : MonoBehaviour
    {
        public const int Streets = 1, Underground = 2, Rooftops = 3, Beacon = 4;
        public static int Kind(int i) => i >= 26 && i <= 30 ? Streets : i >= 31 && i <= 34 ? Underground : i >= 35 && i <= 38 ? Rooftops : i >= 39 && i <= 40 ? Beacon : 0;
        public static float HoldPhase = -1;   // captures: freeze the beacon in its pulse (seconds into the 1.4 s cycle)

        enum Mode { StreetFlicker, Steady, Fire, Beacon, Emergency, Work }
        class Lamp { public Light light; public Mode mode; public float seed, baseI; public Material cardMat, poolMat; public Color col; public float cardK = 0.8f, poolK = 0.9f; public Transform sway; public Vector3 swayHome; }
        readonly List<Lamp> lamps = new();
        Transform uplight; Material upMat, skyMat; Camera cam;
        static Material dark;

        public static CityKeyLights Build(LevelDef def, Transform parent, int kind, int index)
        {
            var go = new GameObject("City Key Lights");
            go.transform.SetParent(parent, false);
            var k = go.AddComponent<CityKeyLights>();
            k.cam = Camera.main;
            dark = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.02f, 0.022f, 0.025f) };
            dark.SetFloat("_Smoothness", 0.1f);
            switch (kind)
            {
                case Streets: k.StreetLamps(def); break;
                case Underground: k.UndergroundKey(def, index); break;
                case Rooftops: k.FireUplight(); break;
                case Beacon: if (index == 39) k.BeaconMast(def); else k.PortalGreen(def); break;
            }
            return k;
        }

        Light MakeLight(string name, Vector3 pos, LightType type, Color col, float intensity, float range, float angle = 100, Transform parent = null)
        {
            var g = new GameObject(name); g.transform.SetParent(parent ? parent : transform, false); g.transform.localPosition = pos;
            var l = g.AddComponent<Light>(); l.type = type; l.color = col; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            if (type == LightType.Spot) { l.spotAngle = angle; l.innerSpotAngle = angle * 0.55f; g.transform.localRotation = Quaternion.Euler(90, 0, 0); }
            return l;
        }

        Renderer Card(string name, Vector3 pos, Vector2 size, Color col, Texture2D tex, out Material mat, Transform parent = null, bool flat = false)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
            q.name = name; q.transform.SetParent(parent ? parent : transform, false); q.transform.localPosition = pos; q.transform.localScale = new Vector3(size.x, size.y, 1);
            if (flat) q.transform.localRotation = Quaternion.Euler(90, 0, 0);
            mat = LevelEffects.Additive(); mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", col);
            var r = q.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return r;
        }

        GameObject Box(string name, Vector3 pos, Vector3 size, Material m, Transform parent = null)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(b.GetComponent<Collider>());
            b.name = name; b.transform.SetParent(parent ? parent : transform, false); b.transform.localPosition = pos; b.transform.localScale = size;
            var r = b.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
            return b;
        }

        // A hanging lamp head: a thin pole from the top of the frame, a dark housing and a bright bulb; the glow card sits on the bulb
        void LampHead(Lamp l, float x, float yPx, Color col, float scale = 1f, Transform parent = null)
        {
            var bulb = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = col * 1.6f };
            Box("Lamp Pole", RivetSpace.ToWorld(x, yPx - 150, -0.97f), new Vector3(0.07f, 3.0f * scale, 0.07f), dark, parent);
            Box("Lamp Housing", RivetSpace.ToWorld(x, yPx - 6, -0.97f), new Vector3(0.62f * scale, 0.14f * scale, 0.3f), dark, parent);
            Box("Lamp Bulb", RivetSpace.ToWorld(x, yPx + 4, -0.97f), new Vector3(0.4f * scale, 0.06f * scale, 0.2f), bulb, parent);
        }

        // ---------------- Streets ----------------
        void StreetLamps(LevelDef def)
        {
            var rng = new System.Random(28);
            for (float x = 1450; x < def.xMax - 600; x += 1300 + (float)rng.NextDouble() * 400)
            {
                var col = new Color(0.78f, 0.9f, 1f);
                var l = new Lamp { seed = (float)rng.NextDouble() * 40, baseI = 24f, mode = Mode.StreetFlicker, col = col, cardK = 0.55f, poolK = 1.0f };
                LampHead(l, x, 205, col);
                l.light = MakeLight("Street Lamp Light", RivetSpace.ToWorld(x, 215, -1.8f), LightType.Spot, col, l.baseI, 11f, 115);
                Card("Lamp Glow", RivetSpace.ToWorld(x, 218, -0.9f), new Vector2(0.7f, 0.7f), col * l.cardK, CityAtmosphere.SoftDot(), out l.cardMat);
                // the pool on the street: a flat soft ellipse of cold light where the cone lands
                Card("Lamp Pool", RivetSpace.ToWorld(x, 458, 0f), new Vector2(5.2f, LevelBuilder.Depth * 0.95f), col * l.poolK * 0.7f, CityAtmosphere.SoftDot(), out l.poolMat, null, true);
                lamps.Add(l);
            }
        }

        // ---------------- Underground ----------------
        void UndergroundKey(LevelDef def, int index)
        {
            switch (index)
            {
                case 31:   // 32 Subway Stairs: daylight down the stairs, softer than the first test
                {
                    float x = def.xMax * 0.45f + 190; var col = new Color(0.8f, 1f, 0.92f);
                    var l = new Lamp { seed = 3, baseI = 34f, mode = Mode.Steady, col = col, cardK = 0.28f };
                    l.light = MakeLight("Stair Shaft Light", RivetSpace.ToWorld(x, 170, -1.7f), LightType.Spot, col, l.baseI, 11f, 85);
                    Card("Stair Shaft", RivetSpace.ToWorld(x - 30, 290, -0.95f), new Vector2(2.6f, 5.6f), col * l.cardK, CityAtmosphere.SoftDot(), out l.cardMat);
                    Card("Stair Shaft Pool", RivetSpace.ToWorld(x - 20, 458, 0f), new Vector2(3.6f, LevelBuilder.Depth * 0.95f), col * 0.35f, CityAtmosphere.SoftDot(), out l.poolMat, null, true);
                    lamps.Add(l); break;
                }
                case 32:   // 33 The Platform: a row of cold strip lights along the platform edge
                    for (float x = 700; x < def.xMax - 400; x += 520)
                    {
                        var col = new Color(0.6f, 1f, 0.8f);
                        var l = new Lamp { seed = x * 0.01f, baseI = 16f, mode = Mode.StreetFlicker, col = col, cardK = 0.6f, poolK = 0.8f };
                        l.light = MakeLight("Platform Strip Light", RivetSpace.ToWorld(x, 330, -1.7f), LightType.Spot, col, l.baseI, 7f, 95);
                        Card("Strip Glow", RivetSpace.ToWorld(x, 330, -0.9f), new Vector2(1.9f, 0.18f), col * l.cardK, CityAtmosphere.SoftDot(), out l.cardMat);
                        Card("Strip Pool", RivetSpace.ToWorld(x, 458, 0f), new Vector2(4.0f, LevelBuilder.Depth * 0.9f), col * 0.45f, CityAtmosphere.SoftDot(), out l.poolMat, null, true);
                        lamps.Add(l);
                    }
                    break;
                case 33:   // 34 The Flooded Tunnel: red emergency pulses over a cyan wash
                    for (float x = 600; x < def.xMax - 400; x += 760)
                    {
                        var red = new Color(1f, 0.1f, 0.06f);
                        var l = new Lamp { seed = x * 0.002f, baseI = 18f, mode = Mode.Emergency, col = red, cardK = 1f };
                        l.light = MakeLight("Emergency Light", RivetSpace.ToWorld(x, 200, -1.7f), LightType.Spot, red, l.baseI, 9f, 105);
                        Card("Emergency Glow", RivetSpace.ToWorld(x, 200, -0.9f), new Vector2(1.5f, 1.5f), red, CityAtmosphere.SoftDot(), out l.cardMat);
                        lamps.Add(l);
                        var cyan = new Lamp { baseI = 5f, mode = Mode.Steady, col = new Color(0.2f, 0.8f, 1f) };
                        cyan.light = MakeLight("Flood Wash", RivetSpace.ToWorld(x + 380, 440, -1.4f), LightType.Point, cyan.col, cyan.baseI, 7f);
                        Card("Flood Sheen", RivetSpace.ToWorld(x + 380, 458, 0f), new Vector2(4.5f, LevelBuilder.Depth * 0.9f), cyan.col * 0.35f, CityAtmosphere.SoftDot(), out cyan.poolMat, null, true);
                        lamps.Add(cyan);
                    }
                    break;
                default:   // 35 The Maintenance Crawl: a single swaying work lamp on a cable
                {
                    float x = def.xMax * 0.4f; var col = new Color(1f, 0.72f, 0.38f);
                    var l = new Lamp { seed = 5, baseI = 28f, mode = Mode.Work, col = col, cardK = 0.5f, poolK = 0.9f };
                    var hang = new GameObject("Work Lamp"); hang.transform.SetParent(transform, false); hang.transform.localPosition = RivetSpace.ToWorld(x, 200, 0); l.sway = hang.transform; l.swayHome = hang.transform.localPosition;
                    var bulb = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = col * 1.8f };
                    Box("Cable", new Vector3(0, 1.6f, -0.97f), new Vector3(0.03f, 3.2f, 0.03f), dark, hang.transform);
                    Box("Cage", new Vector3(0, 0.0f, -0.97f), new Vector3(0.34f, 0.22f, 0.22f), bulb, hang.transform);
                    l.light = MakeLight("Work Lamp Light", new Vector3(0, -0.1f, -1.7f), LightType.Spot, col, l.baseI, 10f, 115, hang.transform);
                    Card("Work Glow", new Vector3(0, 0, -0.9f), new Vector2(1.1f, 1.1f), col * l.cardK, CityAtmosphere.SoftDot(), out l.cardMat, hang.transform);
                    Card("Work Pool", RivetSpace.ToWorld(x, 458, 0f), new Vector2(5.0f, LevelBuilder.Depth * 0.95f), col * 0.6f, CityAtmosphere.SoftDot(), out l.poolMat, null, true);
                    lamps.Add(l); break;
                }
            }
        }

        // ---------------- Rooftops ----------------
        void FireUplight()
        {
            var g = new GameObject("Fire Uplight"); g.transform.SetParent(transform, false); uplight = g.transform;
            var q = Card("Uplight Card", Vector3.zero, new Vector2(30f, 9f), new Color(1f, 0.42f, 0.12f) * 1.1f, CityAtmosphere.HazeGradient(), out upMat, uplight);
            q.transform.localPosition = new Vector3(0, -3.4f, 12f);
            // and the sky band: a broad warm glow along the horizon behind the skyline, so the fire lights the smoke above it too
            var sky = Card("Sky Band Warmth", Vector3.zero, new Vector2(70f, 9f), new Color(1f, 0.4f, 0.1f) * 0.6f, CityAtmosphere.SoftDot(), out skyMat, uplight);
            sky.transform.localPosition = new Vector3(0, 0.6f, 34f);
            var l = new Lamp { seed = 7, baseI = 16f, mode = Mode.Fire, col = new Color(1f, 0.5f, 0.2f) };
            l.light = MakeLight("Uplight Fill", new Vector3(0, -3.0f, -1.6f), LightType.Point, l.col, l.baseI, 14f, 100, uplight);
            lamps.Add(l);
        }

        // ---------------- Beacon ----------------
        void BeaconMast(LevelDef def)
        {
            float x = 1900;
            Box("Beacon Mast", RivetSpace.ToWorld(x, 250, 2.5f), new Vector3(0.18f, 7.2f, 0.18f), dark);
            var col = new Color(1f, 0.1f, 0.06f);
            var l = new Lamp { seed = 0, baseI = 45f, mode = Mode.Beacon, col = col, cardK = 1f };
            l.light = MakeLight("Beacon Light", RivetSpace.ToWorld(x, 90, -1.6f), LightType.Point, col, 0, 17f);
            Card("Beacon Glow", RivetSpace.ToWorld(x, 60, -0.9f), new Vector2(3.6f, 3.6f), col, CityAtmosphere.SoftDot(), out l.cardMat);
            lamps.Add(l);
        }

        void PortalGreen(LevelDef def)   // Level 41: the portal's steady green, nothing else
        {
            var col = new Color(0.3f, 1f, 0.5f);
            var l = new Lamp { seed = 1, baseI = 26f, mode = Mode.Steady, col = col, cardK = 0.5f };
            l.light = MakeLight("Portal Light", RivetSpace.ToWorld(def.exit.x + 20, def.exit.y - 130, -1.7f), LightType.Point, col, l.baseI, 15f);
            Card("Portal Glow", RivetSpace.ToWorld(def.exit.x + 20, def.exit.y - 130, -0.9f), new Vector2(4.0f, 4.0f), col * l.cardK, CityAtmosphere.SoftDot(), out l.cardMat);
            lamps.Add(l);
        }

        void LateUpdate()
        {
            if (!cam) cam = Camera.main;
            float t = Time.time;
            if (uplight && cam) uplight.position = new Vector3(cam.transform.position.x, cam.transform.position.y, 0);
            foreach (var l in lamps)
            {
                float f;
                switch (l.mode)
                {
                    case Mode.StreetFlicker: f = Mathf.PerlinNoise(t * 7f, l.seed) > 0.18f ? 1f : (Mathf.PerlinNoise(t * 31f, l.seed) > 0.5f ? 0.5f : 0.1f); break;
                    case Mode.Fire: f = 0.75f + 0.45f * Mathf.PerlinNoise(t * 2.2f, l.seed) + 0.15f * Mathf.Sin(t * 9f); break;
                    case Mode.Emergency: f = Mathf.Max(0.05f, 0.5f + 0.5f * Mathf.Sin(t * 2.8f + l.seed)); break;
                    case Mode.Work:
                        f = Mathf.PerlinNoise(t * 5f, l.seed) > 0.12f ? 1f : 0.35f;
                        if (l.sway) l.sway.localPosition = l.swayHome + new Vector3(Mathf.Sin(t * 0.9f) * 0.12f, 0, 0);
                        break;
                    case Mode.Beacon: { float p = HoldPhase >= 0 ? HoldPhase : Mathf.Repeat(t, 1.4f); f = p < 0.18f ? Mathf.Sin(p / 0.18f * Mathf.PI) : 0.04f; break; }
                    default: f = 0.93f + 0.07f * Mathf.PerlinNoise(t * 1.5f, l.seed); break;
                }
                if (l.light) l.light.intensity = l.baseI * f;
                if (l.cardMat) l.cardMat.SetColor("_BaseColor", l.col * (l.cardK * f));
                if (l.poolMat) l.poolMat.SetColor("_BaseColor", l.col * (l.poolK * 0.7f * f));
            }
            float fire = 0.75f + 0.45f * Mathf.PerlinNoise(t * 2.2f, 7f);
            if (upMat) upMat.SetColor("_BaseColor", new Color(1f, 0.42f, 0.12f) * (1.1f * fire));
            if (skyMat) skyMat.SetColor("_BaseColor", new Color(1f, 0.4f, 0.1f) * (0.6f * fire));
        }

        void OnDestroy() { foreach (var l in lamps) { if (l.cardMat) Destroy(l.cardMat); if (l.poolMat) Destroy(l.poolMat); } if (upMat) Destroy(upMat); if (skyMat) Destroy(skyMat); }
    }
}
