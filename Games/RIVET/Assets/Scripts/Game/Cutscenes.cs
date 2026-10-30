using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // The intro "The stasis beam" (spec section 22) and the rooftop scene (section 8). The prototype paints each "still" live (drifting dust, a glowing
    // core), so here each image is a small lit 3D set framed by a fixed camera, using the same Blender kit and
    // Rivet model as the game. Chrome: letterbox bars, progress dots, caption, amber next arrow, Skip.
    // Next: Right / Space / Enter / (A).  Skip: Esc / Start.
    public partial class Cutscenes : MonoBehaviour
    {
        public enum Scene { Intro, Rooftop, Teleporter }

        static readonly string[] IntroCaptions =
        {
            "Deep in a buried vault, Rivet hangs dormant in a stasis beam while the Watcher's lenses keep watch.",
            "A tremor shakes the vault. The beam's conduits spark and the lenses stutter.",
            "The beam gutters out, and Rivet drops.",
            "Rivet lies on the cracked floor in the settling dust.",
            "Rivet's eye flickers, and glows blue.",
        };
        static readonly string[] RoofCaptions =
        {
            "From the warehouse roof, Rivet saw the world outside for the first time.",
            "Far across the ruins, a beam of green light rose into the sky.",
            "Rivet’s eye flared green. Now there was somewhere to go.",
        };

        // how long each intro shot runs before it cuts to the next (the last one ends in Level 1)
        float flashT;

        static readonly string[] TeleCaptions =
        {
            "The Watcher lay wrecked. Across the well, the teleporter flickered into life.",
            "Rivet rolled onto the pad, and the light took him up.",
            "In a forgotten corner of a warehouse, a long-dead pad flared green.",
        };

        static readonly Vector3 IntroOrigin = new(0, 200, 0), RoofOrigin = new(0, 400, 0), TeleOrigin = new(0, 600, 0), ArrivalOffset = new(40, 0, 0);
        static readonly Color Amber = new(0.95f, 0.64f, 0.23f);

        Camera cam;
        PropKit kit;
        GameObject rivetModel;
        Action onEnd;
        Scene scene;
        string[] captions;
        int index;
        float shotTime, fade;
        Color savedBg; float savedFov, savedFar;

        GameObject setRoot;
        readonly List<GameObject> shotObjects = new();   // per-shot extras, rebuilt on each image
        Color coreBase = Color.white;
        Transform rivet; Material rivetCore, rivetAntenna; Light rivetLight; Transform rays; Material raysMat; Transform ring; Material ringMat;
        Light beaconLight; Transform beaconBeam;

        // chrome
        GameObject chrome;
        TextMeshProUGUI caption, nextLabel, skipLabel;
        readonly List<UnityEngine.UI.Image> dots = new();
        UnityEngine.UI.Image chromeFade;

        public bool Playing => chrome && chrome.activeSelf && barsOutT <= 0;
        RectTransform topBar, bottomBar; GameObject skipButton;
        float barsOutT, barsOutLength;

        // After the intro the letterbox stays up while Level 1 plays the roll-out, then slides away in its last 0.8 s.
        public void HoldBarsThenSlideOut(float seconds)
        {
            barsOutT = barsOutLength = seconds;
            chrome.SetActive(true);
            chromeFade.color = Color.clear;
            skipButton.SetActive(false);
        }

        RivetAudio audioFx;

        public static Cutscenes Create(Transform parent, Camera cam, PropKit kit, GameObject rivetModel, RivetAudio audioFx)
        {
            var go = new GameObject("Cutscenes");
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<Cutscenes>();
            c.cam = cam; c.kit = kit; c.rivetModel = rivetModel; c.audioFx = audioFx;
            c.BuildChrome();
            return c;
        }

        public void Play(Scene which, Action whenDone)
        {
            scene = which; onEnd = whenDone;
            captions = which == Scene.Intro ? IntroCaptions : which == Scene.Teleporter ? TeleCaptions : RoofCaptions;
            savedBg = cam.backgroundColor; savedFov = cam.fieldOfView; savedFar = cam.farClipPlane;
            cam.farClipPlane = which == Scene.Rooftop ? 260 : 40; // the rooftop city runs out to 160 units
            BuildSet();
            chrome.SetActive(true);
            skipLabel.text = which == Scene.Intro ? "Skip intro" : "Skip";
            skipButton.SetActive(!RivetUI.NoText);   // Jump or Esc still skips
            RebuildDots();
            // every cutscene plays out by itself as an in-engine animation (Matt): no advance button or progress dots, only Skip
            nextLabel.transform.parent.gameObject.SetActive(false);
            chrome.transform.Find("Top Bar/Dots").gameObject.SetActive(false);
            Skipped = false;
            caption.text = ""; flashT = 0;
            if (which == Scene.Intro) SetupIntroTimeline(); else if (which == Scene.Teleporter) SetupTeleTimeline(); else SetupRoofTimeline();
        }

        void Finish()
        {
            chrome.SetActive(false);
            if (setRoot) Destroy(setRoot);
            if (scene == Scene.Intro) FinishIntro();
            LevelLighting.SetAmbient(new Color(0.03f, 0.032f, 0.036f));
            cam.backgroundColor = savedBg; cam.fieldOfView = savedFov; cam.farClipPlane = savedFar;
            var done = onEnd; onEnd = null;
            done?.Invoke();
        }

        // ---------------- per frame ----------------
        void Update()
        {
            if (barsOutT > 0)
            {
                barsOutT -= Time.deltaTime;
                float k = Mathf.Clamp01(barsOutT / 0.8f);
                topBar.sizeDelta = bottomBar.sizeDelta = new Vector2(0, 64 * k * k);
                if (barsOutT <= 0) { chrome.SetActive(false); topBar.sizeDelta = bottomBar.sizeDelta = new Vector2(0, 64); skipButton.SetActive(!RivetUI.NoText); }
                return;
            }
            if (!Playing) return;
            float dt = Time.deltaTime;
            shotTime += dt;
            if (!(scene == Scene.Rooftop && introT > 18.2f)) fade = Mathf.Max(0, fade - dt * 1.25f);   // fades only at the start (and the rooftop's end)
            // a white flash covers set changes (the teleporter); otherwise black
            chromeFade.color = flashT > 0 ? new Color(1, 1, 1, flashT * 0.85f) : new Color(0, 0, 0, fade);

            bool next = false, skip = false;
            foreach (var d in InputSystem.devices)
                if (d is Keyboard k)
                {
                    next |= k.rightArrowKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
                    skip |= k.escapeKey.wasPressedThisFrame;
                }
            var pad = Gamepad.current;
            if (pad != null) { next |= pad.buttonSouth.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame; skip |= pad.startButton.wasPressedThisFrame; }
            if (skip) { Skipped = true; Finish(); return; }
            // every scene runs on one clock until its length, then ends (the intro and teleporter hand off into their levels)
            float length = scene == Scene.Intro ? IntroLength : scene == Scene.Teleporter ? TeleLength : RoofLength;
            if (introT >= length) { Finish(); return; }
            if (scene == Scene.Intro) AnimateIntroTimeline(dt); else if (scene == Scene.Teleporter) AnimateTeleTimeline(dt); else AnimateRoofTimeline(dt);
        }

        // ---------------- sets ----------------
        Material Lit(Color c, float metal = 0, float smooth = 0.2f, Color? emit = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
            if (emit.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit.Value); }
            return m;
        }

        static Material Unlit(Color c) => new(Shader.Find("Universal Render Pipeline/Unlit")) { color = c };

        GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material m, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = size; go.transform.localEulerAngles = euler ?? Vector3.zero;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        static Light AddLight(Transform parent, string name, LightType type, Vector3 pos, Color c, float intensity, float range, Vector3? lookAt = null, float angle = 40)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false); l.transform.localPosition = pos;
            l.type = type; l.color = c; l.intensity = intensity; l.range = range;
            if (type == LightType.Spot) { l.spotAngle = angle; l.innerSpotAngle = angle * 0.4f; }
            if (lookAt.HasValue) l.transform.rotation = Quaternion.LookRotation(parent.TransformPoint(lookAt.Value) - l.transform.position);
            return l;
        }

        GameObject Shot(GameObject go) { shotObjects.Add(go); return go; }

        void BuildSet()
        {
            if (setRoot) Destroy(setRoot);
            setRoot = new GameObject(scene + " Set");
            setRoot.transform.SetParent(transform, false);
            setRoot.transform.position = scene == Scene.Intro ? IntroOrigin : scene == Scene.Teleporter ? TeleOrigin : RoofOrigin;
            if (scene == Scene.Intro) BuildIntroSet(); else if (scene == Scene.Teleporter) BuildTeleSet(); else BuildRoofSet();
        }

        Transform SpawnRivet(Transform parent, Vector3 pos, bool dusty)
        {
            var holder = new GameObject("Rivet").transform;
            holder.SetParent(parent, false); holder.localPosition = pos;
            if (rivetModel)
            {
                var m = Instantiate(rivetModel, holder, false);
                foreach (var r in m.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (!mats[i]) continue;
                        var copy = new Material(mats[i]);
                        if (copy.name.StartsWith("Rivet_Core") && !copy.name.Contains("Rim")) { copy.EnableKeyword("_EMISSION"); rivetCore = copy; coreBase = copy.HasProperty("_BaseColor") ? copy.GetColor("_BaseColor") : Color.white; }
                        else if (copy.name.StartsWith("Rivet_Status")) { copy.EnableKeyword("_EMISSION"); rivetAntenna = copy; } // matches the eye
                        else if (dusty) { copy.color *= 0.55f; copy.SetFloat("_Smoothness", 0.15f); }
                        mats[i] = copy;
                    }
                    r.sharedMaterials = mats;
                }
            }
            rivetLight = AddLight(holder, "Core Light", LightType.Point, new Vector3(0, 0, -0.5f), RivetGame.EyeBlue, 0, 2.5f);
            return holder;
        }

        // power 0 is completely inactive: the eye and antenna go black (Matt)
        void SetCore(float power, Color color)
        {
            bool off = power <= 0;
            if (rivetCore)
            {
                rivetCore.SetColor("_EmissionColor", off ? Color.black : color * Mathf.Lerp(0.05f, 3.5f, Mathf.Clamp01(power)));
                if (rivetCore.HasProperty("_BaseColor")) rivetCore.SetColor("_BaseColor", off ? new Color(0.02f, 0.02f, 0.025f) : coreBase);
            }
            if (rivetAntenna) rivetAntenna.SetColor("_EmissionColor", off ? Color.black : color * Mathf.Lerp(0.3f, 3f, Mathf.Clamp01(power)));
            if (rivetLight) { rivetLight.color = color; rivetLight.intensity = power * 3f; rivetLight.range = 1.2f + power * 2.5f; }
        }

        static readonly Color Magenta = new(1f, 0.16f, 0.62f), BeamColor = new(0.72f, 0.9f, 1f), StripWhite = new(0.8f, 0.9f, 1f), Emergency = new(1f, 0.3f, 0.1f);
        Material plateMat;
        Vector3 camBasePos;

        GameObject MeshObj(Transform parent, string name, Mesh mesh, Vector3 pos, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false); go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        static Vector3[] Bezier(Vector3 a, Vector3 b, Vector3 c, int n)
        {
            var pts = new Vector3[n + 1];
            for (int i = 0; i <= n; i++) { float u = i / (float)n; pts[i] = (1 - u) * (1 - u) * a + 2 * u * (1 - u) * b + u * u * c; }
            return pts;
        }

        // A cable through the points, as cylinder segments under one parent.
        GameObject Cable(Transform parent, Vector3[] pts, float radius, Material m)
        {
            var root = new GameObject("Cable"); root.transform.SetParent(parent, false);
            for (int i = 0; i < pts.Length - 1; i++)
            {
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(seg.GetComponent<Collider>());
                seg.transform.SetParent(root.transform, false);
                var d = pts[i + 1] - pts[i];
                seg.transform.localPosition = (pts[i] + pts[i + 1]) / 2;
                seg.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d);
                seg.transform.localScale = new Vector3(radius * 2, d.magnitude / 2 + radius * 0.5f, radius * 2);
                seg.GetComponent<Renderer>().sharedMaterial = m;
            }
            return root;
        }

        void Sparks(Transform parent, Vector3 at, float probability)
        {
            var go = Shot(new GameObject("Sparks")); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.duration = 0.4f; main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.6f); main.gravityModifier = 0.9f; main.maxParticles = 60;
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f); main.startColor = new Color(1f, 0.78f, 0.45f, 1);
            var em = ps.emission; em.rateOverTime = 0;
            var burst = new ParticleSystem.Burst(0, 4, 10) { probability = probability };
            em.SetBursts(new[] { burst });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.02f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(mat);
            r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.04f; r.lengthScale = 2f;
            ps.Play();
        }

        // Bands of energy for the shaft: bright bars with soft gaps, fading out at the rings, repeating along it.
        static Texture2D bandsTex;
        static Texture2D EnergyBands()
        {
            if (bandsTex) return bandsTex;
            const int w = 32, h = 128;
            bandsTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, name = "Energy Bands" };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = y / (float)h, u = x / (float)w;
                    float band = 0.35f + 0.65f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin((v * 6 + 0.15f * Mathf.Sin(u * Mathf.PI * 4)) * Mathf.PI * 2), 3);
                    px[y * w + x] = new Color(1, 1, 1, band);
                }
            bandsTex.SetPixels(px); bandsTex.Apply();
            return bandsTex;
        }

        // A pointy-topped hexagonal plate of circumradius 1 and depth 1, front face at z = -0.5 (no back face).
        static Mesh hexMesh;
        internal static Mesh HexPrism()
        {
            if (hexMesh) return hexMesh;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tri = new List<int>();
            var c = new Vector3[6];
            for (int i = 0; i < 6; i++) { float a = (90 + i * 60) * Mathf.Deg2Rad; c[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0); }
            v.Add(new Vector3(0, 0, -0.5f)); n.Add(Vector3.back);
            for (int i = 0; i < 6; i++) { v.Add(c[i] + new Vector3(0, 0, -0.5f)); n.Add(Vector3.back); }
            for (int i = 0; i < 6; i++) { tri.Add(0); tri.Add(1 + (i + 1) % 6); tri.Add(1 + i); }
            for (int i = 0; i < 6; i++)
            {
                var a = c[i]; var b = c[(i + 1) % 6]; var nn = ((a + b) / 2).normalized;
                int k = v.Count;
                v.Add(a + new Vector3(0, 0, -0.5f)); v.Add(b + new Vector3(0, 0, -0.5f)); v.Add(b + new Vector3(0, 0, 0.5f)); v.Add(a + new Vector3(0, 0, 0.5f));
                for (int j = 0; j < 4; j++) n.Add(nn);
                tri.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
            }
            hexMesh = new Mesh { name = "Hex Plate" };
            hexMesh.SetVertices(v); hexMesh.SetNormals(n); hexMesh.SetTriangles(tri, 0); hexMesh.RecalculateBounds();
            return hexMesh;
        }

        // A ring lying flat in the XZ plane: radius R to the tube's centre, tube radius r.
        internal static Mesh Torus(float R, float r, int seg = 48, int sides = 10)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg; var c = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (int j = 0; j <= sides; j++)
                {
                    float b = j * Mathf.PI * 2 / sides; var nn = c * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    v.Add(c * R + nn * r); n.Add(nn);
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < sides; j++)
                {
                    int k = i * (sides + 1) + j;
                    tri.AddRange(new[] { k, k + 1, k + sides + 1, k + 1, k + sides + 2, k + sides + 1 });
                }
            var m = new Mesh { name = "Torus" };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(tri, 0); m.RecalculateBounds();
            return m;
        }

        Material Concrete(Color tint, float tiles)
        {
            var m = Lit(tint, 0, 0.1f);
            if (RivetGame.ConcreteAlbedo) { m.SetTexture("_BaseMap", RivetGame.ConcreteAlbedo); m.SetTextureScale("_BaseMap", new Vector2(tiles, tiles * 0.6f)); }
            RivetGame.DetailConcrete(m);
            m.SetTextureScale("_BaseMap", new Vector2(tiles, tiles * 0.6f));
            return m;
        }

        GameObject RaysQuad(Transform at, Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.name = "Core Rays"; go.transform.SetParent(at, false);
            go.transform.localPosition = new Vector3(0, 0, -0.25f); go.transform.localScale = Vector3.one * 0.9f;
            raysMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            LevelLighting.SetAdditive(raysMat); raysMat.SetTexture("_BaseMap", RaysTexture());
            raysMat.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0));
            go.GetComponent<Renderer>().sharedMaterial = raysMat;
            go.SetActive(false);
            return go;
        }

        static Texture2D raysTex;
        static Texture2D RaysTexture()
        {
            if (raysTex) return raysTex;
            const int n = 128;
            raysTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1;
                    float r = Mathf.Sqrt(u * u + v * v), a = Mathf.Atan2(v, u);
                    float spokes = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * 6)), 18);
                    float alpha = Mathf.Clamp01(1 - r) * (0.25f + spokes) * Mathf.Clamp01((r - 0.12f) * 6);
                    px[y * n + x] = new Color(1, 1, 1, alpha);
                }
            raysTex.SetPixels(px); raysTex.Apply();
            return raysTex;
        }

        void Motes(Transform parent, Vector3 center, Vector3 size, int count, float scale = 1)
        {
            var go = new GameObject("Motes"); go.transform.SetParent(parent, false); go.transform.localPosition = center;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.prewarm = true; main.startLifetime = 10; main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f * scale, 0.02f * scale); main.maxParticles = count;
            main.startColor = new Color(1, 1, 0.92f, 0.5f);
            var em = ps.emission; em.rateOverTime = count / 10f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = size;
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(-0.01f, 0.01f); vel.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.01f); vel.z = new ParticleSystem.MinMaxCurve(0, 0);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(mat);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            ps.Play();
        }

        void Dust(Transform parent, Vector3 at, int count)
        {
            var go = Shot(new GameObject("Dust")); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.startLifetime = 3; main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.002f, 0.007f); main.gravityModifier = 0.05f; main.maxParticles = count * 3;
            main.startColor = new Color(0.6f, 0.55f, 0.45f, 0.6f);
            var em = ps.emission; em.rateOverTime = count;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(1.6f, 0.1f, 0.6f);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(mat);
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            ps.Play();
        }

        void Frame(Vector3 localPos, Vector3 localLook, float fov)
        {
            var t = setRoot.transform;
            cam.transform.position = t.TransformPoint(localPos);
            cam.transform.rotation = Quaternion.LookRotation(t.TransformPoint(localLook) - cam.transform.position);
            cam.fieldOfView = fov;
            camBasePos = cam.transform.position;
        }

        // ---------- "The teleporter" (spec section 22) ----------
        // 1 The Watcher wrecked in its well, the teleporter's pylons and pad flickering on green across the floor;
        // 2 Rivet rolls onto the pad, arcs leap from both pylons into him, he stretches into a streak of green light and
        // is gone up the column; 3 a dusty corner of the warehouse, a long-dead pad flares green and he materialises in
        // sparks under the skylights. The arrival set sits beside the well's (ArrivalOffset).
        static readonly Color TeleGreen = new(0.4f, 1f, 0.55f);
        const float PadX = 2.5f;
        Material padGlow, arrivalGlow, arcMat, columnMat; Light padLight, arrivalLight; Transform column;
        readonly List<Material> pylonEmitters = new();
        readonly List<LineRenderer> arcs = new();
        readonly List<Transform> pylonTops = new();
        bool sparked;

        void BuildTeleSet()
        {
            var t = setRoot.transform;
            pylonEmitters.Clear(); pylonTops.Clear(); arcs.Clear();
            LevelLighting.SetAmbient(new Color(0.03f, 0.034f, 0.045f));
            cam.backgroundColor = new Color(0.004f, 0.005f, 0.007f);
            plateMat = Lit(new Color(0.2f, 0.21f, 0.23f), 0.5f, 0.3f);

            // the well: plate floor with a hazard edge, a wall of vault panels, a red emergency lamp
            Box("Floor", t, new Vector3(0.5f, -0.1f, 1), new Vector3(14, 0.2f, 6), plateMat);
            Box("Hazard", t, new Vector3(0.5f, 0.002f, -1.2f), new Vector3(14, 0.003f, 0.09f), Lit(new Color(0.75f, 0.55f, 0.08f), 0, 0.2f));
            var black = Lit(new Color(0.03f, 0.03f, 0.03f));
            for (int s = 0; s < 52; s++) Box("Hazard Bar", t, new Vector3(-6f + s * 0.25f, 0.003f, -1.2f), new Vector3(0.12f, 0.003f, 0.091f), black);
            VaultPanels(t, -6.5f, 7.5f, 0, 7, 2.6f, 77);
            Box("Emergency Lamp", t, new Vector3(-4.6f, 3.2f, 2.45f), new Vector3(0.14f, 0.2f, 0.08f), Lit(Color.black, 0, 0.5f, new Color(1f, 0.3f, 0.1f) * 3f));
            AddLight(t, "Emergency Glow", LightType.Point, new Vector3(-4.4f, 3.0f, 1.6f), new Color(1f, 0.3f, 0.1f), 2.2f, 5);
            AddLight(t, "Fill", LightType.Point, new Vector3(0, 3.5f, -4), new Color(0.45f, 0.5f, 0.6f), 1.4f, 12);

            // The Watcher, torn from its cables and lying wrecked, its eye dark
            var rig = teleRig = WatcherVisuals.BuildRig(t);
            rig.root.localPosition = new Vector3(-2.6f, 1.6f, 1.5f);
            rig.root.localRotation = Quaternion.Euler(0, 0, -64);
            foreach (var m in new[] { rig.eyeGlass, rig.irisMat, rig.pupilMat, rig.lensMat }) m.SetColor("_EmissionColor", Color.black);
            rig.pupil.gameObject.SetActive(false);
            float[] roots = { -2.1f, -1.3f, -0.5f, 0.5f, 1.3f, 2.1f };
            for (int i = 0; i < rig.tentacles.Count; i++)
            {
                rig.tentacleMats[i].SetColor("_EmissionColor", Color.black);
                var r = t.InverseTransformPoint(rig.root.TransformPoint(new Vector3(roots[i] * 0.55f, -1.1f, -0.4f)));
                var tip = new Vector3(r.x + 1.2f + i * 0.35f, 0.1f, -0.3f - i * 0.08f);
                WatcherVisuals.Lay(rig, i, WatcherVisuals.Curve(r, r + new Vector3(0.4f, -0.5f, 0), tip + new Vector3(-0.6f, 0.4f, 0), tip));
            }
            var key = AddLight(t, "Wreck Key", LightType.Spot, new Vector3(1.5f, 6.5f, -3.5f), new Color(0.7f, 0.78f, 0.9f), 70, 18, new Vector3(-2.4f, 1.2f, 1.2f), 40);
            key.shadows = LightShadows.Soft;
            WreckSmoke(t, new Vector3(-2.4f, 0.8f, 1.2f));
            WreckSmoke(t, new Vector3(-1.2f, 0.4f, 0.6f));

            // the teleporter across the well
            padGlow = Lit(new Color(0.06f, 0.1f, 0.08f), 0.2f, 0.1f, Color.black);
            Pad(t, new Vector3(PadX, 0, 0.3f), padGlow, out padLight);
            column = GameObject.CreatePrimitive(PrimitiveType.Quad).transform; Destroy(column.GetComponent<Collider>());
            column.gameObject.name = "Light Column"; column.SetParent(t, false);
            columnMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(columnMat);
            columnMat.SetTexture("_BaseMap", LevelLighting.BeamTexture());
            column.GetComponent<Renderer>().sharedMaterial = columnMat;
            arcMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(arcMat);
            Motes(t, new Vector3(0.5f, 1.6f, 0.6f), new Vector3(10, 3, 2), 70, 0.4f);

            // the warehouse corner, beside the well: concrete, crates, skylight shafts and a long-dead pad
            var a = new GameObject("Arrival").transform; a.SetParent(t, false); a.localPosition = ArrivalOffset;
            var concrete = Concrete(new Color(0.42f, 0.42f, 0.42f), 5);
            Box("Floor", a, new Vector3(0, -0.25f, 1.5f), new Vector3(12, 0.5f, 7), concrete);
            Box("Back Wall", a, new Vector3(0, 3.5f, 3.2f), new Vector3(12, 8, 0.4f), Concrete(new Color(0.34f, 0.34f, 0.34f), 4));
            foreach (float px in new[] { -2.8f, 2.9f }) Box("Pilaster", a, new Vector3(px, 3.5f, 2.9f), new Vector3(0.5f, 8, 0.3f), Concrete(new Color(0.3f, 0.3f, 0.3f), 4));
            foreach (var (x, y, s) in new[] { (1.65f, 0.4f, 0.8f), (2.45f, 0.4f, 0.8f), (2.05f, 1.2f, 0.8f) })
            {
                var crate = new GameObject("Crate"); crate.transform.SetParent(a, false); crate.transform.localPosition = new Vector3(x, y, 0.9f);
                if (!kit.Spawn("Crate", crate.transform, Vector3.zero, Vector3.one * s)) Box("Crate", crate.transform, Vector3.zero, Vector3.one * s, Lit(new Color(0.4f, 0.28f, 0.16f)));
            }
            arrivalGlow = Lit(new Color(0.08f, 0.1f, 0.08f), 0.2f, 0.1f, Color.black);
            Pad(a, new Vector3(0, 0, 0.3f), arrivalGlow, out arrivalLight, rusty: true);
            foreach (float sx in new[] { -1.6f, 0.9f }) SkylightShaft(a, sx);
            AddLight(a, "Fill", LightType.Point, new Vector3(0.5f, 2.5f, -2.5f), new Color(0.6f, 0.66f, 0.62f), 7f, 12);
            Motes(a, new Vector3(0, 2f, 0.6f), new Vector3(6, 4, 2), 60, 0.4f);
        }

        // a teleporter pad between two pylons (the exit's own pylons from the prop kit)
        void Pad(Transform parent, Vector3 at, Material glow, out Light light, bool rusty = false)
        {
            var root = new GameObject("Teleporter Pad").transform; root.SetParent(parent, false); root.localPosition = at;
            var rim = Lit(rusty ? new Color(0.3f, 0.2f, 0.14f) : new Color(0.32f, 0.34f, 0.36f), 0.8f, 0.4f); rim.SetFloat("_Cull", 0);
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(root, false); disc.transform.localPosition = new Vector3(0, 0.02f, 0); disc.transform.localScale = new Vector3(0.72f, 0.02f, 0.72f);
            glow.SetFloat("_Cull", 0);
            disc.GetComponent<Renderer>().sharedMaterial = glow;
            MeshObj(root, "Pad Ring", Torus(0.4f, 0.04f), new Vector3(0, 0.04f, 0), rim);
            foreach (float sx in new[] { -0.62f, 0.62f })
            {
                var p = kit.Spawn("Pylon", root, new Vector3(sx, 0, 0.1f));
                if (p)
                {
                    var m = PropKit.InstanceMaterial(p, "Pylon_Emitter");
                    if (m) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); if (!rusty) pylonEmitters.Add(m); }
                }
                else Box("Pylon", root, new Vector3(sx, 0.56f, 0.1f), new Vector3(0.08f, 1.12f, 0.3f), Lit(new Color(0.16f, 0.16f, 0.18f), 0.8f, 0.5f));
                var top = new GameObject("Pylon Top").transform; top.SetParent(root, false); top.localPosition = new Vector3(sx * 0.92f, 0.95f, 0);
                if (!rusty) pylonTops.Add(top);
            }
            light = AddLight(root, "Pad Light", LightType.Point, new Vector3(0, 0.6f, -1.2f), TeleGreen, 0, 4);
        }

        void SkylightShaft(Transform parent, float x)
        {
            var sky = AddLight(parent, "Skylight", LightType.Spot, new Vector3(x - 0.6f, 6f, -0.4f), new Color(0.82f, 0.95f, 0.86f), 40, 12, new Vector3(x + 0.4f, 0, 0.5f), 32);
            sky.shadows = LightShadows.Soft;
            var beam = new GameObject("Shaft"); beam.transform.SetParent(parent, false);
            var mesh = new Mesh();
            mesh.vertices = new[] { new Vector3(x - 1.1f, 6, 1.4f), new Vector3(x - 0.2f, 6, 1.4f), new Vector3(x + 1.0f, 0, 1.4f), new Vector3(x - 0.2f, 0, 1.4f) };
            mesh.uv = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            beam.AddComponent<MeshFilter>().sharedMesh = mesh;
            var bm = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            LevelLighting.SetAdditive(bm); bm.SetTexture("_BaseMap", LevelLighting.BeamTexture());
            bm.SetColor("_BaseColor", new Color(0.82f, 0.95f, 0.86f, 0.16f));
            beam.AddComponent<MeshRenderer>().sharedMaterial = bm;
        }

        // A wall of hexagonal vault panels from x0 to x1, y0 to y1, at depth z.
        void VaultPanels(Transform parent, float x0, float x1, float y0, float y1, float z, int seed)
        {
            var hex = HexPrism();
            var panel = Lit(new Color(0.15f, 0.16f, 0.18f), 0.45f, 0.28f); panel.SetFloat("_Cull", 0);
            var dusty = Lit(new Color(0.2f, 0.2f, 0.21f), 0.2f, 0.12f); dusty.SetFloat("_Cull", 0);
            Box("Vault Wall", parent, new Vector3((x0 + x1) / 2, (y0 + y1) / 2, z + 0.1f), new Vector3(x1 - x0, y1 - y0, 0.1f), Lit(new Color(0.08f, 0.085f, 0.1f), 0.5f, 0.3f));
            var rng = new System.Random(seed);
            const float r = 1.0f, w = r * 1.732f;
            int row = 0;
            for (float y = y0; y < y1; y += r * 1.5f, row++)
                for (float x = x0; x < x1; x += w)
                {
                    if (rng.NextDouble() < 0.04) continue;
                    var go = new GameObject("Vault Panel"); go.transform.SetParent(parent, false);
                    go.transform.localPosition = new Vector3(x + (row % 2) * w / 2, y, z);
                    float s = r * (0.945f + (float)rng.NextDouble() * 0.02f);
                    go.transform.localScale = new Vector3(s, s, 0.06f);
                    go.AddComponent<MeshFilter>().sharedMesh = hex;
                    go.AddComponent<MeshRenderer>().sharedMaterial = rng.NextDouble() < 0.3 ? dusty : panel;
                }
        }

        // ---- "The teleporter" as one continuous animation (Cutscenes_Cinematic_Review_v1.md, section 3) ----
        //  1 Aftermath   0.0-4.2  opens on the exit flash; the camera cranes up and back from the well as the green column
        //                         fades; the wreck twitches and the Watcher's last lens flickers and dies at 2.6
        //  2 Up          4.2-7.8  the camera tilts up the column as a green streak races up past it; a flash at the top
        //  3 Arrival     7.8-12.6 stillness in a warehouse corner; the dead pad flares, he condenses out of the streak,
        //                         his eye goes from green back to blue and he looks left, right, then up at the skylights
        // Then Level 6 itself plays the hand-off: he rolls off toward the dock-door light (RivetGame).
        public const float TeleLength = 12.6f;
        WatcherVisuals.WatcherRig teleRig;
        Transform streak; Material streakMat;
        bool teleArrived;

        void SetupTeleTimeline()
        {
            var t = setRoot.transform;
            introT = prevIntroT = 0; teleArrived = false; sparked = false;
            rivet = SpawnRivet(t, ArrivalOffset + new Vector3(0, 0.2f, 0.3f), dusty: false);
            rivet.localScale = Vector3.one * 0.001f;
            SetCore(0.8f, RivetGame.EyeBeacon);
            streak = GameObject.CreatePrimitive(PrimitiveType.Quad).transform; Destroy(streak.GetComponent<Collider>());
            streak.name = "Green Streak"; streak.SetParent(t, false);
            streakMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(streakMat);
            streakMat.SetTexture("_BaseMap", LevelLighting.BeamTexture());
            streak.GetComponent<Renderer>().sharedMaterial = streakMat;
            streak.gameObject.SetActive(false);
            // the wreck's tentacle tips are dead
            foreach (var tip in teleRig.tips) foreach (var r in tip.GetComponentsInChildren<Renderer>()) if (r.name == "Spark") r.gameObject.SetActive(false);
            column.gameObject.SetActive(true);
            fade = 0;
            FrameTele(0);
        }

        void FrameTele(float t)
        {
            Vector3 pos, look; float fov;
            if (t < 4.2f)
            {
                float k = Smoother(t / 4.0f);
                pos = Vector3.Lerp(new Vector3(1.4f, 1.0f, -4.6f), new Vector3(0.4f, 2.6f, -7.6f), k);
                look = Vector3.Lerp(new Vector3(PadX - 0.4f, 0.9f, 0.5f), new Vector3(0.2f, 1.1f, 0.5f), k);
                fov = 44;
            }
            else if (t < 7.8f)
            {
                float k = Smoother((t - 4.2f) / 3.4f);
                // right beside the pad, looking up the column as the streak races away (the wreck is out of this view)
                pos = new Vector3(PadX + 0.4f, 0.3f, -2.0f);   // the pad and its pylons along the bottom of the frame
                look = Vector3.Lerp(new Vector3(PadX, 1.0f, 0.3f), new Vector3(PadX, 5f, 0.3f), k);
                fov = Mathf.Lerp(42, 50, k);
            }
            else
            {
                float k = Smoother((t - 7.8f) / 4.8f);
                pos = ArrivalOffset + Vector3.Lerp(new Vector3(0.25f, 0.9f, -4.4f), new Vector3(0.2f, 0.75f, -3.6f), k);
                look = ArrivalOffset + new Vector3(0.15f, 0.7f, 0.5f);
                fov = 40;
            }
            cam.fieldOfView = fov;
            cam.transform.position = setRoot.transform.TransformPoint(pos);
            cam.transform.rotation = Quaternion.LookRotation(setRoot.transform.TransformPoint(look) - cam.transform.position)
                                   * Quaternion.Euler(0.15f * Mathf.Sin(t * 4.4f), 0.15f * Mathf.Sin(t * 3.1f + 1), 0);
        }

        void AnimateTeleTimeline(float dt)
        {
            prevIntroT = introT; introT += dt;
            float t = introT;
            if (At(0.01f) && audioFx) audioFx.Play("zapPop");
            if (At(0.3f) && audioFx) audioFx.Play("tele0");
            if (At(4.4f) && audioFx) audioFx.Play("tele1");
            if (At(7.9f) && audioFx) audioFx.Play("tele2");
            // the flash it opens on, and the white flash at the top of the column
            flashT = t < 0.35f ? 1 - t / 0.35f : t > 7.6f && t < 8.1f ? 1 - Mathf.Abs(t - 7.8f) / 0.3f : 0;

            // 1: the column fades, the wreck twitches, its last lens dies
            float col = Mathf.Clamp01(1 - t / 2.4f);
            column.localPosition = new Vector3(PadX, 2.6f, 0.32f); column.localScale = new Vector3(0.9f * (0.4f + 0.6f * col), 5.2f, 1);
            columnMat.SetColor("_BaseColor", new Color(TeleGreen.r, TeleGreen.g, TeleGreen.b, col));
            float lens = t < 2.6f ? (Mathf.PerlinNoise(t * 18, 4) > 0.45f ? 1.4f : 0.2f) * (1 - t / 2.6f) : 0;
            teleRig.lensMat.SetColor("_EmissionColor", Magenta * 3f * lens);
            teleRig.root.localRotation = Quaternion.Euler(0, 0, -64 + (t < 3f ? Mathf.Sin(t * 23) * 0.6f * Mathf.Exp(-t) : 0));
            float padOn = t < 4.2f ? 0.85f + 0.15f * Mathf.Sin(t * 5) : 1;
            padGlow.SetColor("_EmissionColor", TeleGreen * 3f * padOn);
            padLight.intensity = 5 * padOn;
            foreach (var m in pylonEmitters) m.SetColor("_EmissionColor", TeleGreen * 4f * padOn);

            // 2: a streak races up the column (the wreck's toppled mantle would fill this low angle: it's out of the shot)
            teleRig.root.gameObject.SetActive(t < 4.2f);
            bool up = t > 4.6f && t < 7.8f;
            streak.gameObject.SetActive(up);
            if (up)
            {
                float k = (t - 4.6f) / 1.4f;
                streak.localPosition = new Vector3(PadX, 0.5f + 7f * k * k, 0.2f);
                streak.localScale = new Vector3(0.22f, 1.6f + 1.5f * k, 1);
                streak.rotation = Quaternion.LookRotation(cam.transform.forward, Vector3.up);
                streakMat.SetColor("_BaseColor", new Color(TeleGreen.r, TeleGreen.g, TeleGreen.b, 1));
                columnMat.SetColor("_BaseColor", new Color(TeleGreen.r, TeleGreen.g, TeleGreen.b, 0.5f * Mathf.Clamp01(1 - (t - 4.6f) / 2f)));
            }

            // 3: arrival in the warehouse
            if (t >= 7.8f)
            {
                float flare = t < 8.3f ? 0 : t < 8.9f ? (t - 8.3f) / 0.6f : Mathf.Max(0.2f, 1 - (t - 8.9f) * 0.45f);
                arrivalGlow.SetColor("_EmissionColor", TeleGreen * 3.5f * flare * (UnityEngine.Random.value > 0.1f ? 1 : 0.4f));
                arrivalLight.intensity = 6 * flare;
                float form = Mathf.Clamp01((t - 8.6f) / 0.7f);
                float squash = form >= 1 ? 1 - 0.18f * Mathf.Sin(Mathf.Clamp01((t - 9.3f) / 0.3f) * Mathf.PI) : 1;
                rivet.localScale = form <= 0 ? Vector3.one * 0.001f : new Vector3(form / squash, (0.2f + 0.8f * form) * squash, form / squash);
                if (!teleArrived && t > 8.6f)
                {
                    teleArrived = true;
                    Sparks(setRoot.transform, ArrivalOffset + new Vector3(0, 0.3f, 0.2f), 1f); Sparks(setRoot.transform, ArrivalOffset + new Vector3(0, 0.5f, 0.2f), 1f);
                }
                if (form >= 1 && !sparked && t > 9.35f) { sparked = true; Dust(setRoot.transform, ArrivalOffset + new Vector3(0, 0.02f, 0.3f), 40); }
                // green while he's still in the energy, then back to blue as he takes in where he is
                SetCore(t < 11.0f ? 1.2f : 0.8f, t < 11.0f ? RivetGame.EyeBeacon : RivetGame.EyeBlue);
                float yaw = t < 11.2f ? 0 : t < 11.7f ? -28 * Smoother((t - 11.2f) / 0.3f) : t < 12.1f ? Mathf.Lerp(-28, 28, Smoother((t - 11.7f) / 0.3f)) : 28 * (1 - Smoother((t - 12.1f) / 0.3f));
                float pitch = t > 12.1f ? -14 * Smoother((t - 12.1f) / 0.3f) : 0;
                rivet.localRotation = Quaternion.Euler(pitch, yaw, 0);
            }
            FrameTele(t);
        }

        void WreckSmoke(Transform parent, Vector3 at)
        {
            var go = new GameObject("Wreck Smoke"); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.prewarm = true; main.startLifetime = 6; main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.2f); main.maxParticles = 90;
            main.startColor = new Color(0.16f, 0.16f, 0.17f, 0.4f);
            var em = ps.emission; em.rateOverTime = 12;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(1.6f, 0.2f, 0.6f);
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.02f, 0.12f); vel.y = new ParticleSystem.MinMaxCurve(0.25f, 0.45f); vel.z = new ParticleSystem.MinMaxCurve(0, 0);
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.6f, 1, 2.2f));
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 0); mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); mat.SetFloat("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetTexture("_BaseMap", SoftDot());
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            ps.Play();
        }

        // ---------- rooftop: the beacon ----------
        void BuildRoofSet()
        {
            var t = setRoot.transform;
            LevelLighting.SetAmbient(new Color(0.1f, 0.11f, 0.13f));
            cam.backgroundColor = new Color(0.07f, 0.075f, 0.09f);
            var roof = Lit(new Color(0.27f, 0.27f, 0.28f), 0, 0.1f);
            Box("Roof", t, new Vector3(0, -0.25f, 0), new Vector3(12, 0.5f, 8), roof);
            Box("Parapet", t, new Vector3(0, 0.12f, 3.9f), new Vector3(12, 0.25f, 0.25f), roof);
            Box("Stair House", t, new Vector3(-2.8f, 1.1f, -1.5f), new Vector3(1.8f, 2.2f, 1.8f), Lit(new Color(0.22f, 0.22f, 0.23f), 0, 0.05f));
            Box("Vent", t, new Vector3(2.4f, 0.35f, 1.2f), new Vector3(0.6f, 0.7f, 0.6f), Lit(new Color(0.3f, 0.3f, 0.32f), 0.7f, 0.3f));

            // hazy moonlight from behind the city
            var moon = AddLight(t, "Moon", LightType.Directional, Vector3.zero, new Color(0.55f, 0.6f, 0.72f), 0.55f, 0);
            moon.transform.rotation = Quaternion.Euler(25, 200, 0);
            moon.shadows = LightShadows.Soft; moon.shadowStrength = 0.7f;

            // sky: a vertical gradient far behind the skyline
            var sky = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(sky.GetComponent<Collider>());
            sky.name = "Sky"; sky.transform.SetParent(t, false);
            sky.transform.localPosition = new Vector3(0, 30, 160); sky.transform.localScale = new Vector3(420, 140, 1);
            var skyMat = Unlit(Color.white); skyMat.SetTexture("_BaseMap", SkyTexture());
            sky.GetComponent<Renderer>().sharedMaterial = skyMat;

            // ruined city: rows of dark, broken towers
            var rng = new System.Random(2077);
            var city = new GameObject("City").transform; city.SetParent(t, false);
            Material[] tones = { Lit(new Color(0.08f, 0.085f, 0.1f), 0, 0.05f), Lit(new Color(0.11f, 0.115f, 0.13f), 0, 0.05f), Lit(new Color(0.15f, 0.155f, 0.17f), 0, 0.05f) };
            // the warehouse roof is high above the street (base y -40), so towers top out around eye level
            const float street = -40;
            for (int row = 0; row < 3; row++)
            {
                float z = 45 + row * 35;
                for (float x = -130; x < 130; x += 8 + (float)rng.NextDouble() * 12)
                {
                    float w = 5 + (float)rng.NextDouble() * 9, h = 22 + (float)rng.NextDouble() * (22 + row * 12);
                    float zz = z + (float)rng.NextDouble() * 12;
                    Box("Tower", city, new Vector3(x, street + h / 2, zz), new Vector3(w, h, w), tones[2 - row]);
                    // broken tops and skeletal frames
                    if (rng.NextDouble() < 0.5)
                        Box("Ruin", city, new Vector3(x + w * 0.2f, street + h + 1.5f, zz), new Vector3(w * 0.5f, 4, w * 0.6f), tones[2 - row], new Vector3(0, 0, (float)rng.NextDouble() * 50 - 25));
                    if (rng.NextDouble() < 0.35)
                        for (int f = 0; f < 4; f++)
                            Box("Girder", city, new Vector3(x - w / 2 + f * w / 3, street + h + 4, zz), new Vector3(0.35f, 8, 0.35f), tones[2 - row], new Vector3(0, 0, (float)rng.NextDouble() * 16 - 8));
                }
            }
            // depth (art review item 13): haze between the rows of towers, a few lit windows and fires so the city
            // isn't uniformly dead
            for (int row = 0; row < 3; row++)
            {
                var haze = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(haze.GetComponent<Collider>());
                haze.name = "City Haze"; haze.transform.SetParent(t, false);
                haze.transform.localPosition = new Vector3(0, -10, 42 + row * 35); haze.transform.localScale = new Vector3(300, 70, 1);
                var hm = LevelEffects.AlphaBlend(); hm.SetTexture("_BaseMap", HazeTexture());
                hm.SetColor("_BaseColor", new Color(0.3f, 0.25f, 0.2f, 0.3f + row * 0.06f));
                haze.GetComponent<Renderer>().sharedMaterial = hm;
            }
            var windowMat = Unlit(new Color(1f, 0.7f, 0.35f));
            foreach (Transform tower in city)
            {
                if (tower.name != "Tower" || rng.NextDouble() > 0.35) continue;
                var s = tower.localScale; var p = tower.localPosition;
                int n = 1 + rng.Next(3);
                for (int w = 0; w < n; w++)
                    Box("Lit Window", city, new Vector3(p.x + ((float)rng.NextDouble() - 0.5f) * s.x * 0.7f, p.y + ((float)rng.NextDouble() - 0.2f) * s.y * 0.4f, p.z - s.z / 2 - 0.05f), new Vector3(0.7f, 0.9f, 0.05f), windowMat);
            }
            foreach (var f in new[] { new Vector3(-75, -36, 60), new Vector3(52, -36, 95) })
            {
                AddLight(t, "Fire Glow", LightType.Point, f + new Vector3(0, 4, -6), new Color(1f, 0.5f, 0.2f), 30, 40);
                Fire(t, f);
            }
            for (int s = 0; s < 4; s++) Smoke(t, new Vector3(-60 + s * 38 + (float)rng.NextDouble() * 10, -10, 70 + (float)rng.NextDouble() * 40));
            Ash(t);
        }

        // ---- Rooftop: "The beacon" as one continuous animation (Cutscenes_Cinematic_Review_v1.md, section 4) ----
        //  1 Out onto the roof  0.0-3.6   low tracking shot: he rolls out of the stair-house door into the wind
        //  2 The city           3.6-8.6   the camera cranes up over his shoulder to reveal the ruined city; he scans it
        //  3 The beacon         8.6-12.0  a green beacon punches up far off on the right; he turns toward it
        //  4 His eye            12.0-16.2 the reverse angle, lit green from the beacon: his eye flickers, then turns green
        //  5 He goes            16.2-19.0 wide: he rolls right toward the edge and the streets beyond; fade to black
        public const float RoofLength = 19f;
        static readonly Vector3 BeaconAt = new(34, 45, 150), RoofMark = new(0.4f, 0.18f, 3.2f), DoorOut = new(-1.85f, 0.18f, -1.0f);
        Light beaconKey;

        void SetupRoofTimeline()
        {
            var t = setRoot.transform;
            introT = prevIntroT = 0;
            rivet = SpawnRivet(t, DoorOut, dusty: false);
            SetCore(0.75f, RivetGame.EyeBlue);
            // the stair-house door he comes out of, with warm light behind it
            Box("Door Frame", t, new Vector3(-1.89f, 0.45f, -1.0f), new Vector3(0.04f, 0.9f, 0.7f), Lit(new Color(0.15f, 0.15f, 0.16f), 0.6f, 0.3f));
            Box("Doorway", t, new Vector3(-1.88f, 0.42f, -1.0f), new Vector3(0.02f, 0.8f, 0.58f), Lit(Color.black, 0, 0.1f, new Color(1f, 0.7f, 0.4f) * 0.6f));
            AddLight(t, "Doorway Light", LightType.Point, new Vector3(-1.6f, 0.5f, -1.0f), new Color(1f, 0.7f, 0.4f), 1.2f, 2f);
            // the green beacon far across the ruins, on the side he will travel toward
            var beam = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(beam.GetComponent<Collider>());
            beam.name = "Beacon"; beam.transform.SetParent(t, false);
            var bm = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(bm);
            bm.SetTexture("_BaseMap", LevelLighting.BeamTexture());
            bm.SetColor("_BaseColor", new Color(0.4f, 1f, 0.45f, 0.9f));
            beam.GetComponent<Renderer>().sharedMaterial = bm;
            beaconBeam = beam.transform; beaconBeam.gameObject.SetActive(false);
            beaconLight = AddLight(t, "Beacon Glow", LightType.Point, new Vector3(BeaconAt.x, -10, 145), new Color(0.4f, 1f, 0.45f), 0, 80);
            beaconKey = AddLight(t, "Beacon Key", LightType.Directional, Vector3.zero, new Color(0.45f, 1f, 0.55f), 0, 0);
            beaconKey.transform.rotation = Quaternion.LookRotation(-new Vector3(BeaconAt.x, 6, BeaconAt.z).normalized);
            rays = RaysQuad(rivet, new Color(0.45f, 1f, 0.5f)).transform;
            var ringGo = new GameObject("Pulse Ring"); ringGo.transform.SetParent(rivet, false); ringGo.transform.localPosition = new Vector3(0, 0, -0.22f);
            ringGo.AddComponent<MeshFilter>().sharedMesh = Ring(0.225f, 0.235f, 64);
            ringMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(ringMat);
            ringGo.AddComponent<MeshRenderer>().sharedMaterial = ringMat;
            ring = ringGo.transform; ring.gameObject.SetActive(false);
            fade = 1;
            FrameRoof(0);
        }

        void FrameRoof(float t)
        {
            Vector3 pos, look; float fov;
            var him = rivet.localPosition;
            if (t < 3.6f)
            {
                // low, tracking alongside as he rolls out
                pos = him + new Vector3(0.9f, 0.12f, -0.9f);
                look = him + new Vector3(0.1f, 0.05f, 0.4f);
                fov = 40;
            }
            else if (t < 8.6f)
            {
                float k = Smoother((t - 3.6f) / 4.5f);
                pos = Vector3.Lerp(RoofMark + new Vector3(0.5f, 0.25f, -1.0f), RoofMark + new Vector3(0.7f, 0.44f, -1.65f), k);
                look = Vector3.Lerp(RoofMark + new Vector3(0, 0.3f, 3), new Vector3(10f, -1f, 60f), k);
                fov = 44;
            }
            else if (t < 12f)
            {
                float k = Smoother((t - 8.6f) / 3f);
                pos = RoofMark + new Vector3(0.7f, 0.44f, -1.65f);
                look = Vector3.Lerp(new Vector3(10f, -1f, 60f), new Vector3(28f, 8f, 140f), k);   // the focus pulls to the beacon
                fov = 44;
            }
            else if (t < 16.2f)
            {
                // the reverse angle: his face, the beacon's green on him
                pos = RoofMark + new Vector3(0.12f, 0.2f, 0.62f);   // just inside the parapet, so it can't hide him
                look = RoofMark + new Vector3(0, 0.03f, 0);
                fov = 56 - (t - 12f) * 1.2f;
            }
            else
            {
                pos = RoofMark + new Vector3(-1.2f, 1.6f, -4.2f);
                look = RoofMark + new Vector3(2.0f, 0.2f, 1.5f);
                fov = 46;
            }
            cam.fieldOfView = fov;
            cam.transform.position = setRoot.transform.TransformPoint(pos);
            cam.transform.rotation = Quaternion.LookRotation(setRoot.transform.TransformPoint(look) - cam.transform.position)
                                   * Quaternion.Euler(0.15f * Mathf.Sin(t * 4.4f), 0.15f * Mathf.Sin(t * 3.1f + 1), 0);
        }

        void AnimateRoofTimeline(float dt)
        {
            prevIntroT = introT; introT += dt;
            float t = introT;
            if (At(0.01f) && audioFx) audioFx.Play("roof0");
            if (At(8.9f) && audioFx) audioFx.Play("roof1");
            if (At(12.4f) && audioFx) audioFx.Play("roof2");

            // he rolls out of the door to the parapet, scans the city, turns to the beacon, then rolls off right
            // (his front is the model's -Z: yaw 180 faces the city, -90 faces right)
            var d = (RoofMark - DoorOut).normalized;
            float travelYaw = Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg;
            if (t < 3.6f)
            {
                float k = Smoother(t / 3.4f);
                rivet.localPosition = Vector3.Lerp(DoorOut, RoofMark, k);
                float yaw = Mathf.LerpAngle(travelYaw, 180, Smoother((k - 0.7f) / 0.3f));
                rivet.localRotation = Quaternion.AngleAxis(k * 3.4f / 0.18f * Mathf.Rad2Deg * 0.9f, Vector3.Cross(Vector3.up, d)) * Quaternion.Euler(0, yaw, 0);
            }
            else if (t < 16.2f)
            {
                rivet.localPosition = RoofMark;
                float yaw = t < 9.4f ? 180 + Mathf.Sin((t - 3.6f) * 0.9f) * 18 * Mathf.Clamp01(9.0f - t) : 180 + 24 * Smoother((t - 9.4f) / 0.6f);
                float lean = t > 14.2f ? 6 * Smoother((t - 14.2f) / 0.6f) : 0;   // a small lean toward it
                rivet.localRotation = Quaternion.Euler(lean, yaw, 0);
            }
            else
            {
                float k = Smoother((t - 16.4f) / 2.4f);
                rivet.localPosition = RoofMark + new Vector3(4.5f * k, 0, 0.2f * k);
                float yaw = Mathf.LerpAngle(204, 270, Smoother((t - 16.2f) / 0.3f));
                rivet.localRotation = Quaternion.AngleAxis(-k * 4.5f / 0.18f * Mathf.Rad2Deg, Vector3.forward) * Quaternion.Euler(0, yaw, 0);
            }

            // the beacon punches up at 8.9 and stays, shimmering, facing the camera
            bool beacon = t > 8.9f;
            beaconBeam.gameObject.SetActive(beacon);
            if (beacon)
            {
                float rise = Mathf.Clamp01((t - 8.9f) * 1.6f);
                beaconBeam.localScale = new Vector3(7 + Mathf.Sin(t * 3) * 0.5f, 160 * rise, 1);
                beaconBeam.localPosition = new Vector3(BeaconAt.x, -40 + 80 * rise, BeaconAt.z);
                var fwd = cam.transform.forward; fwd.y = 0;
                beaconBeam.rotation = Quaternion.LookRotation(fwd);
                beaconLight.intensity = 60 * rise;
                beaconKey.intensity = 0.5f * rise;
            }

            // his eye: blue; from behind his core light is off (no hot spot on the parapet); green from 13.4
            bool front = t >= 12f && t < 16.2f;
            float pw = 0.75f; Color c = RivetGame.EyeBlue;
            if (t >= 12.6f && t < 13.4f) pw = Mathf.PerlinNoise(t * 14, 3) > 0.5f ? 0.9f : 0.2f;
            else if (t >= 13.4f) { pw = 0.9f; c = RivetGame.EyeBeacon; }
            SetCore(pw * (front ? 0.45f : 0.7f), c);
            if (rivetLight) rivetLight.intensity *= front ? 0.12f : t < 16.2f ? 0 : 1;   // no blowout in the close-up, no hot spot from behind
            rays.gameObject.SetActive(t > 13.4f && front);
            rays.localRotation = Quaternion.Euler(0, 0, t * 10);
            raysMat.SetColor("_BaseColor", new Color(0.45f, 1f, 0.5f, Mathf.Clamp01((t - 13.4f) * 0.8f) * 0.14f));
            // two small pulse rings at most
            bool pulse = front && t > 13.4f && t < 15.4f;
            ring.gameObject.SetActive(pulse);
            if (pulse)
            {
                float ph = ((t - 13.4f) * 1f) % 1f;
                ring.localScale = Vector3.one * (0.9f + ph * 0.5f);
                ringMat.SetColor("_BaseColor", new Color(0.45f, 1f, 0.5f, 0.5f * (1 - ph) * (1 - ph)));
            }
            // fade to black at the end
            if (t > 18.2f) fade = Mathf.Max(fade, Mathf.Clamp01((t - 18.2f) / 0.8f));
            FrameRoof(t);
        }

        static Texture2D skyTex;
        static Texture2D SkyTexture()
        {
            if (skyTex) return skyTex;
            const int h = 128;
            skyTex = new Texture2D(1, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
            {
                float v = y / (h - 1f);
                // smoky ochre haze at the horizon up to a dark blue-grey night
                skyTex.SetPixel(0, y, Color.Lerp(new Color(0.32f, 0.26f, 0.2f), new Color(0.05f, 0.06f, 0.09f), Mathf.Pow(v, 0.6f)));
            }
            skyTex.Apply();
            return skyTex;
        }

        void Smoke(Transform parent, Vector3 at)
        {
            var go = new GameObject("Smoke Pillar"); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.prewarm = true; main.startLifetime = 14; main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 3f);
            main.startSize = new ParticleSystem.MinMaxCurve(4f, 8f); main.maxParticles = 120;
            main.startColor = new Color(0.12f, 0.12f, 0.13f, 0.5f);
            var em = ps.emission; em.rateOverTime = 8;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 6; sh.radius = 1.5f;
            sh.rotation = new Vector3(-90, 0, 0);
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.5f, 1, 2.5f));
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.6f, 1.2f); vel.y = new ParticleSystem.MinMaxCurve(0, 0); vel.z = new ParticleSystem.MinMaxCurve(0, 0);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            mat.SetFloat("_Surface", 1); mat.SetFloat("_Blend", 0);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); mat.SetFloat("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetTexture("_BaseMap", SoftDot());
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            ps.Play();
        }

        void Fire(Transform parent, Vector3 at)
        {
            var go = new GameObject("Fire"); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.prewarm = true; main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f); main.startSize = new ParticleSystem.MinMaxCurve(1.5f, 3f); main.maxParticles = 80;
            main.startColor = new Color(1f, 0.5f, 0.15f, 0.8f);
            var em = ps.emission; em.rateOverTime = 40;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 10; sh.radius = 1.2f; sh.rotation = new Vector3(-90, 0, 0);
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0.2f));
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(mat);
            mat.SetTexture("_BaseMap", SoftDot());
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            ps.Play();
        }

        // haze band: densest at the bottom, fading upward
        static Texture2D hazeTex;
        static Texture2D HazeTexture()
        {
            if (hazeTex) return hazeTex;
            const int h = 64;
            hazeTex = new Texture2D(2, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++) { var c = new Color(1, 1, 1, Mathf.Pow(1 - y / (h - 1f), 1.5f)); hazeTex.SetPixel(0, y, c); hazeTex.SetPixel(1, y, c); }
            hazeTex.Apply();
            return hazeTex;
        }

        void Ash(Transform parent)
        {
            var go = new GameObject("Ash"); go.transform.SetParent(parent, false); go.transform.localPosition = new Vector3(0, 6, 8);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.prewarm = true; main.startLifetime = 12; main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f); main.maxParticles = 200;
            main.startColor = new Color(0.7f, 0.68f, 0.64f, 0.7f); main.gravityModifier = 0.01f;
            var em = ps.emission; em.rateOverTime = 25;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(14, 1, 12);
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.1f, 0.4f); vel.y = new ParticleSystem.MinMaxCurve(-0.4f, -0.2f); vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.3f; noise.frequency = 0.3f;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(mat);
            mat.SetColor("_BaseColor", new Color(0.6f, 0.58f, 0.55f, 0.5f));
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
            ps.Play();
        }

        static Texture2D softDot;
        static Texture2D SoftDot()
        {
            if (softDot) return softDot;
            const int n = 64;
            softDot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1;
                    softDot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - Mathf.Sqrt(u * u + v * v)), 2)));
                }
            softDot.Apply();
            return softDot;
        }

        static Mesh Ring(float inner, float outer, int segments)
        {
            var verts = new Vector3[segments * 2]; var tris = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                verts[i * 2] = dir * inner; verts[i * 2 + 1] = dir * outer;
                int n = (i + 1) % segments, t = i * 6;
                tris[t] = i * 2; tris[t + 1] = n * 2 + 1; tris[t + 2] = i * 2 + 1;
                tris[t + 3] = i * 2; tris[t + 4] = n * 2; tris[t + 5] = n * 2 + 1;
            }
            var m = new Mesh { vertices = verts, triangles = tris }; m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // ---------------- chrome ----------------
        void BuildChrome()
        {
            chrome = new GameObject("Cutscene UI", typeof(RectTransform));
            chrome.transform.SetParent(transform, false);
            var canvas = chrome.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 20;
            var scaler = chrome.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960, 540); scaler.matchWidthOrHeight = 0.5f;
            chrome.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            var root = (RectTransform)chrome.transform;

            chromeFade = RivetUI.Img("Fade", root, Color.black); RivetUI.Stretch(chromeFade.rectTransform);
            // letterbox: 64 px top and bottom (of 540), about 2.35:1
            var top = topBar = RivetUI.Img("Top Bar", root, Color.black).rectTransform;
            top.anchorMin = new Vector2(0, 1); top.anchorMax = new Vector2(1, 1); top.pivot = new Vector2(0.5f, 1); top.sizeDelta = new Vector2(0, 64); top.anchoredPosition = Vector2.zero;
            var bottom = bottomBar = RivetUI.Img("Bottom Bar", root, Color.black).rectTransform;
            bottom.anchorMin = new Vector2(0, 0); bottom.anchorMax = new Vector2(1, 0); bottom.pivot = new Vector2(0.5f, 0); bottom.sizeDelta = new Vector2(0, 64); bottom.anchoredPosition = Vector2.zero;

            var dotRow = new GameObject("Dots", typeof(RectTransform)).GetComponent<RectTransform>();
            dotRow.SetParent(top, false); RivetUI.Stretch(dotRow);
            var hl = dotRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleCenter; hl.spacing = 8; hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false;

            caption = RivetUI.Label(bottom, "", 19, new Color(0.78f, 0.83f, 0.74f), FontStyles.Normal, 78);
            RivetUI.Stretch(caption.rectTransform);
            caption.rectTransform.offsetMin = new Vector2(100, 0); caption.rectTransform.offsetMax = new Vector2(-205, 0);

            var next = RivetUI.MakeButton(bottom, "›", 26, 40, () => { });   // hidden: every cutscene plays out by itself
            var nrt = (RectTransform)next.transform;
            // small and semi-transparent, so it doesn't compete with images that have no captions (art review item 14)
            nrt.anchorMin = nrt.anchorMax = nrt.pivot = new Vector2(1, 0.5f); nrt.anchoredPosition = new Vector2(-20, 0); nrt.sizeDelta = new Vector2(64, 30);
            var colors = next.colors; colors.normalColor = new Color(0.6f, 0.38f, 0.1f, 0.45f); colors.highlightedColor = new Color(Amber.r, Amber.g, Amber.b, 0.75f); colors.selectedColor = new Color(Amber.r, Amber.g, Amber.b, 0.5f); next.colors = colors;
            nextLabel = next.GetComponentInChildren<TextMeshProUGUI>();

            var skip = RivetUI.MakeButton(top, "Skip", 13, 26, () => { Skipped = true; Finish(); });
            skipButton = skip.gameObject;
            var srt = (RectTransform)skip.transform;
            srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(1, 0.5f); srt.anchoredPosition = new Vector2(-16, 0); srt.sizeDelta = new Vector2(84, 22);
            var sc = skip.colors; sc.normalColor = new Color(0.13f, 0.13f, 0.14f, 0.5f); skip.colors = sc;
            skipLabel = skip.GetComponentInChildren<TextMeshProUGUI>();

            chrome.SetActive(false);
        }

        void RebuildDots()
        {
            var row = chrome.transform.Find("Top Bar/Dots");
            foreach (var d in dots) Destroy(d.gameObject);
            dots.Clear();
            for (int i = 0; i < captions.Length; i++)
            {
                var d = RivetUI.Img("Dot", row, Color.white);
                d.rectTransform.sizeDelta = new Vector2(10, 6);
                dots.Add(d);
            }
        }
    }
}
