using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Rivet.Game
{
    // The two Act 1 cutscenes (spec section 8). The prototype paints each "still" live (drifting dust, a glowing
    // core), so here each image is a small lit 3D set framed by a fixed camera, using the same Blender kit and
    // Rivet model as the game. Chrome: letterbox bars, progress dots, caption, amber next arrow, Skip.
    // Next: Right / Space / Enter / (A).  Skip: Esc / Start.
    public class Cutscenes : MonoBehaviour
    {
        public enum Scene { Intro, Rooftop }

        static readonly string[] IntroCaptions =
        {
            "In a warehouse nobody remembers, one crate has sat untouched for a very long time.",
            "Then, one night, the rotten catwalk overhead finally gave way.",
            "Inside the broken crate lay something unexpected.",
            "Rivet is awake. Now it needs a way out.",
        };
        static readonly string[] RoofCaptions =
        {
            "From the warehouse roof, Rivet saw the world outside for the first time.",
            "Far across the ruins, a beam of green light rose into the sky.",
            "Rivet’s eye flared green. Now there was somewhere to go.",
        };

        static readonly Vector3 IntroOrigin = new(0, 200, 0), RoofOrigin = new(0, 400, 0);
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
        Transform rivet; Material rivetCore, rivetAntenna; Light rivetLight; Transform rays; Material raysMat; Transform ring; Material ringMat;
        Transform fallingBeam; Light beaconLight; Transform beaconBeam;

        // chrome
        GameObject chrome;
        TextMeshProUGUI caption, nextLabel, skipLabel;
        readonly List<UnityEngine.UI.Image> dots = new();
        UnityEngine.UI.Image chromeFade;

        public bool Playing => chrome && chrome.activeSelf;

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
            captions = which == Scene.Intro ? IntroCaptions : RoofCaptions;
            savedBg = cam.backgroundColor; savedFov = cam.fieldOfView; savedFar = cam.farClipPlane;
            cam.farClipPlane = which == Scene.Intro ? 40 : 260; // the rooftop city runs out to 160 units
            BuildSet();
            chrome.SetActive(true);
            skipLabel.text = which == Scene.Intro ? "Skip intro" : "Skip";
            RebuildDots();
            ShowImage(0);
        }

        void Finish()
        {
            chrome.SetActive(false);
            if (setRoot) Destroy(setRoot);
            LevelLighting.SetAmbient(new Color(0.03f, 0.032f, 0.036f));
            cam.backgroundColor = savedBg; cam.fieldOfView = savedFov; cam.farClipPlane = savedFar;
            var done = onEnd; onEnd = null;
            done?.Invoke();
        }

        void Next()
        {
            if (index < captions.Length - 1) ShowImage(index + 1);
            else Finish();
        }

        void ShowImage(int i)
        {
            index = i; shotTime = 0; fade = 1;
            // no captions: the images tell the story (the caption strings are kept as the shot list and for reference)
            caption.text = "";
            nextLabel.text = "<size=200%>›</size>";
            for (int d = 0; d < dots.Count; d++) dots[d].color = d == i ? Amber : new Color(0.78f, 0.83f, 0.74f, 0.3f);
            foreach (var o in shotObjects) if (o) Destroy(o);
            shotObjects.Clear();
            // each image has its own sound (prototype csSound / roofSound; the first intro image is silent)
            if (audioFx)
            {
                if (scene == Scene.Intro && i > 0) audioFx.Play("intro" + i);
                else if (scene == Scene.Rooftop) audioFx.Play("roof" + i);
            }
            if (scene == Scene.Intro) SetupIntroShot(i); else SetupRoofShot(i);
        }

        // ---------------- per frame ----------------
        void Update()
        {
            if (!Playing) return;
            float dt = Time.deltaTime;
            shotTime += dt;
            fade = Mathf.Max(0, fade - dt * 2.5f);
            chromeFade.color = new Color(0, 0, 0, fade);

            bool next = false, skip = false;
            foreach (var d in InputSystem.devices)
                if (d is Keyboard k)
                {
                    next |= k.rightArrowKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
                    skip |= k.escapeKey.wasPressedThisFrame;
                }
            var pad = Gamepad.current;
            if (pad != null) { next |= pad.buttonSouth.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame; skip |= pad.startButton.wasPressedThisFrame; }
            if (skip) { Finish(); return; }
            if (next && shotTime > 0.15f) { Next(); return; }

            if (scene == Scene.Intro) AnimateIntro(); else AnimateRoof();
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
            setRoot = new GameObject(scene == Scene.Intro ? "Intro Set" : "Rooftop Set");
            setRoot.transform.SetParent(transform, false);
            setRoot.transform.position = scene == Scene.Intro ? IntroOrigin : RoofOrigin;
            if (scene == Scene.Intro) BuildIntroSet(); else BuildRoofSet();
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
                        if (copy.name.StartsWith("Rivet_Core") && !copy.name.Contains("Rim")) { copy.EnableKeyword("_EMISSION"); rivetCore = copy; }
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

        void SetCore(float power, Color color)
        {
            if (rivetCore) rivetCore.SetColor("_EmissionColor", color * Mathf.Lerp(0.05f, 3.5f, Mathf.Clamp01(power)));
            if (rivetAntenna) rivetAntenna.SetColor("_EmissionColor", color * Mathf.Lerp(0.3f, 3f, Mathf.Clamp01(power)));
            if (rivetLight) { rivetLight.color = color; rivetLight.intensity = power * 3f; rivetLight.range = 1.2f + power * 2.5f; }
        }

        // ---------- intro: the crate ----------
        Material wood, rust, concrete;

        void BuildIntroSet()
        {
            var t = setRoot.transform;
            LevelLighting.SetAmbient(new Color(0.02f, 0.022f, 0.026f));
            cam.backgroundColor = new Color(0.005f, 0.006f, 0.008f);
            // textured concrete room (art review item 13): the same concrete as the levels, with its normal map
            concrete = Concrete(new Color(0.42f, 0.42f, 0.42f), 5);
            var wallConcrete = Concrete(new Color(0.34f, 0.34f, 0.34f), 4);
            wood = Lit(new Color(0.4f, 0.28f, 0.16f), 0, 0.12f);
            var grain = Resources.Load<Texture2D>("RivetTextures/WoodGrain");
            if (grain) wood.SetTexture("_BaseMap", grain);
            rust = Lit(new Color(0.36f, 0.15f, 0.07f), 0.4f, 0.15f);
            var rustMask = Resources.Load<Texture2D>("RivetTextures/RustMask");
            if (rustMask) rust.SetTexture("_BaseMap", rustMask);
            Box("Floor", t, new Vector3(0, -0.25f, 2), new Vector3(14, 0.5f, 10), concrete);
            Box("Back Wall", t, new Vector3(0, 3, 4), new Vector3(14, 8, 0.4f), wallConcrete);
            // pilasters and a pipe run so the wall has shape in the dark
            foreach (float px in new[] { -3.4f, 3.2f }) Box("Pilaster", t, new Vector3(px, 3, 3.7f), new Vector3(0.5f, 8, 0.3f), wallConcrete);
            Box("Pipe", t, new Vector3(0, 2.2f, 3.72f), new Vector3(14, 0.12f, 0.12f), rust);

            // skylight shaft onto the crate
            var sky = AddLight(t, "Skylight", LightType.Spot, new Vector3(-0.8f, 5.5f, -0.5f), new Color(0.82f, 0.95f, 0.86f), 26, 12, new Vector3(0.2f, 0, 0.3f), 30);
            sky.shadows = LightShadows.Soft; sky.shadowStrength = 0.85f;
            var beam = new GameObject("Shaft"); beam.transform.SetParent(t, false);
            var mesh = new Mesh();
            mesh.vertices = new[] { new Vector3(-1.5f, 5, 1), new Vector3(-0.2f, 5, 1), new Vector3(1.5f, 0, 1), new Vector3(-0.9f, 0, 1) };
            mesh.uv = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            beam.AddComponent<MeshFilter>().sharedMesh = mesh;
            var bm = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            LevelLighting.SetAdditive(bm); bm.SetTexture("_BaseMap", LevelLighting.BeamTexture());
            bm.SetColor("_BaseColor", new Color(0.82f, 0.95f, 0.86f, 0.22f));
            beam.AddComponent<MeshRenderer>().sharedMaterial = bm;
            Motes(t, new Vector3(0, 2.4f, 0.6f), new Vector3(2f, 4.6f, 1f), 60);
            AddLight(t, "Fill", LightType.Point, new Vector3(2.5f, 1.5f, -2.5f), new Color(0.5f, 0.55f, 0.6f), 1.6f, 9);
        }

        void SetupIntroShot(int i)
        {
            var t = setRoot.transform;
            fallingBeam = null; rivet = null; rivetCore = null; rivetLight = null;

            // the catwalk overhead: whole, then split
            if (i == 0) Shot(Catwalk(t, -2.2f, 2.2f, 2.6f, 0));
            else
            {
                Shot(Catwalk(t, -2.2f, -0.3f, 2.6f, -24, pivotRight: true));
                Shot(Catwalk(t, 0.5f, 2.2f, 2.6f, 18, pivotRight: false));
            }

            if (i <= 1)
            {
                var crate = Shot(new GameObject("Crate"));
                crate.transform.SetParent(t, false); crate.transform.localPosition = new Vector3(0, 0.55f, 0.3f);
                if (!kit.Spawn("Crate", crate.transform, Vector3.zero, new Vector3(1.5f, 1.1f, 1.1f)))
                    Box("Crate", crate.transform, Vector3.zero, new Vector3(1.5f, 1.1f, 1.1f), wood);
                // no words on the crate: the hazard stripe and the warning sign below carry the danger
                WarningSign(crate.transform, new Vector3(0, 0.12f, -0.57f));
                // hazard stripe along the base
                for (int s = 0; s < 10; s++)
                    Box("Stripe", crate.transform, new Vector3(-0.675f + s * 0.15f, -0.45f, -0.565f), new Vector3(0.075f, 0.1f, 0.01f), Lit(s % 2 == 0 ? new Color(0.8f, 0.6f, 0.08f) : new Color(0.04f, 0.04f, 0.04f)));
            }
            if (i == 1)
            {
                // a rusted beam dropping toward the crate (it falls slowly during the shot)
                fallingBeam = Shot(Box("Falling Beam", t, new Vector3(0.1f, 2.3f, 0.2f), new Vector3(1.9f, 0.16f, 0.16f), rust, new Vector3(0, 0, -22))).transform;
                Dust(t, new Vector3(0.1f, 2.6f, 0.3f), 40);
                beamLanded = false;
            }
            if (i >= 2)
            {
                // smashed crate: boards splayed out, straw, the beam lying across, and a dormant Rivet in the middle
                var wreck = Shot(new GameObject("Wreck")).transform; wreck.SetParent(t, false);
                var rng = new System.Random(5);
                for (int b = 0; b < 14; b++)
                {
                    float a = (float)rng.NextDouble() * 360;
                    var pos = new Vector3((float)(rng.NextDouble() * 2.4 - 1.2), 0.05f + (float)rng.NextDouble() * 0.15f, (float)(rng.NextDouble() * 1.2 - 0.2));
                    Box("Board", wreck, pos, new Vector3(0.12f, 0.03f, 0.6f + (float)rng.NextDouble() * 0.5f), wood, new Vector3((float)rng.NextDouble() * 30, a, (float)rng.NextDouble() * 40 - 20));
                }
                // warm straw, so it still reads as straw (not glass) under the blue eye light
                var straw = Lit(new Color(0.8f, 0.38f, 0.09f), 0, 0.05f);
                for (int s = 0; s < 90; s++)
                {
                    var pos = new Vector3((float)(rng.NextDouble() * 1.4 - 0.7), 0.02f, (float)(rng.NextDouble() * 1.0 - 0.2));
                    Box("Straw", wreck, pos, new Vector3(0.012f, 0.012f, 0.18f), straw, new Vector3(0, (float)rng.NextDouble() * 180, (float)rng.NextDouble() * 20));
                }
                Box("Beam", wreck, new Vector3(0.9f, 0.1f, 0.6f), new Vector3(1.9f, 0.16f, 0.16f), rust, new Vector3(0, 25, 8));
                rivet = SpawnRivet(wreck, new Vector3(0, 0.18f, 0.1f), dusty: true);
                SetCore(0, RivetGame.EyeBlue);
            }
            if (i == 3)
            {
                rays = Shot(RaysQuad(rivet, new Color(1f, 0.7f, 0.35f))).transform;
            }

            // framing
            if (i < 3) Frame(new Vector3(0, 1.55f, -6.2f), new Vector3(0, 1.3f, 0.3f), 40);
            else Frame(new Vector3(0.3f, 0.5f, -2.0f), new Vector3(0, 0.25f, 0.1f), 30);
        }

        void AnimateIntro()
        {
            float t = shotTime;
            // slow push-in on every image
            cam.transform.position += cam.transform.forward * Time.deltaTime * 0.04f;
            if (fallingBeam)
            {
                fallingBeam.localPosition = new Vector3(0.1f, Mathf.Max(1.35f, 2.3f - t * 0.12f), 0.2f);
                // when it strikes the crate lid: a puff of dust and splinters
                if (!beamLanded && 2.3f - t * 0.12f <= 1.35f) { beamLanded = true; Splinters(setRoot.transform, new Vector3(0.1f, 1.15f, 0.2f)); }
            }
            if (index == 3 && rivet)
            {
                // the eye flickers, then glows steady blue
                float p = t < 1.2f ? (Mathf.PerlinNoise(t * 12, 0) > 0.55f ? 0.5f : 0.08f) : Mathf.Min(1f, 0.5f + (t - 1.2f) * 0.5f);
                SetCore(p, RivetGame.EyeBlue);
                if (rays) { rays.gameObject.SetActive(t > 1.6f); rays.localRotation = Quaternion.Euler(0, 0, t * 8); raysMat.SetColor("_BaseColor", new Color(RivetGame.EyeBlue.r, RivetGame.EyeBlue.g, RivetGame.EyeBlue.b, Mathf.Clamp01((t - 1.6f) * 0.6f) * 0.28f)); }
            }
        }

        bool beamLanded;

        Material Concrete(Color tint, float tiles)
        {
            var m = Lit(tint, 0, 0.1f);
            if (RivetGame.ConcreteAlbedo) { m.SetTexture("_BaseMap", RivetGame.ConcreteAlbedo); m.SetTextureScale("_BaseMap", new Vector2(tiles, tiles * 0.6f)); }
            RivetGame.DetailConcrete(m);
            m.SetTextureScale("_BaseMap", new Vector2(tiles, tiles * 0.6f));
            return m;
        }

        void Splinters(Transform parent, Vector3 at)
        {
            var go = Shot(new GameObject("Impact")); go.transform.SetParent(parent, false); go.transform.localPosition = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = false; main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f); main.gravityModifier = 0.6f; main.maxParticles = 80;
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f); main.startColor = new Color(0.55f, 0.42f, 0.26f, 1);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0, 50) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.2f; sh.rotation = new Vector3(-90, 0, 0);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = LevelEffects.AlphaBlend();
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.05f; r.lengthScale = 2.5f;
            ps.Play();
            Dust(parent, at + new Vector3(0, 0.05f, 0), 60);
        }

        GameObject Catwalk(Transform parent, float x0, float x1, float y, float tilt, bool pivotRight = false)
        {
            var root = new GameObject("Catwalk");
            root.transform.SetParent(parent, false);
            float pivotX = pivotRight ? x1 : x0;
            root.transform.localPosition = new Vector3(pivotX, y, 0.3f);
            root.transform.localEulerAngles = new Vector3(0, 0, tilt);
            int n = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 0.4f));
            for (int s = 0; s < n; s++)
            {
                float lx = (pivotRight ? -(x1 - x0) : 0) + s * 0.4f;
                if (!kit.Spawn(s % 3 == 1 ? "GantrySegRot2" : "GantrySegRot", root.transform, new Vector3(lx, 0, 0)))
                    Box("Deck", root.transform, new Vector3(lx + 0.2f, -0.03f, 0), new Vector3(0.4f, 0.06f, 1f), rust);
            }
            return root;
        }

        // A painted hazard pictogram (yellow warning triangle with an exclamation mark) in place of stencilled words.
        void WarningSign(Transform parent, Vector3 pos)
        {
            var root = new GameObject("Warning Sign").transform;
            root.SetParent(parent, false); root.localPosition = pos;
            Triangle(root, 0.21f, 0f, Lit(new Color(0.85f, 0.62f, 0.08f)));
            Triangle(root, 0.15f, -0.002f, Lit(new Color(0.05f, 0.05f, 0.05f)), -0.02f);
            Triangle(root, 0.11f, -0.004f, Lit(new Color(0.85f, 0.62f, 0.08f)), -0.032f);
            var mark = Lit(new Color(0.05f, 0.05f, 0.05f));
            Box("Mark", root, new Vector3(0, 0.0f, -0.006f), new Vector3(0.014f, 0.05f, 0.004f), mark);
            Box("Dot", root, new Vector3(0, -0.045f, -0.006f), new Vector3(0.014f, 0.014f, 0.004f), mark);
        }

        // An upward-pointing triangle facing the camera, side length `side`, centred on the triangle's centroid
        // (shifted down by `dy`).
        void Triangle(Transform parent, float side, float z, Material m, float dy = 0)
        {
            float h = side * 0.866f;
            var mesh = new Mesh();
            mesh.vertices = new[] { new Vector3(-side / 2, -h / 3 + dy, z), new Vector3(0, 2 * h / 3 + dy, z), new Vector3(side / 2, -h / 3 + dy, z) };
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Triangle");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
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

        void Motes(Transform parent, Vector3 center, Vector3 size, int count)
        {
            var go = new GameObject("Motes"); go.transform.SetParent(parent, false); go.transform.localPosition = center;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.prewarm = true; main.startLifetime = 10; main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f); main.maxParticles = count;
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
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.022f); main.gravityModifier = 0.05f; main.maxParticles = count * 3;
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

        void SetupRoofShot(int i)
        {
            var t = setRoot.transform;
            rivet = SpawnRivet(Shot(new GameObject("Rivet Mark")).transform, Vector3.zero, dusty: false);
            rivet.parent.SetParent(t, false); rivet.parent.localPosition = new Vector3(0.4f, 0.18f, 3.2f);
            beaconBeam = null; beaconLight = null; ring = null; rays = null;
            SetCore(0.75f, RivetGame.EyeBlue);

            if (i >= 1)
            {
                // the green beacon far across the ruins
                var beam = Shot(GameObject.CreatePrimitive(PrimitiveType.Quad)); Destroy(beam.GetComponent<Collider>());
                beam.name = "Beacon"; beam.transform.SetParent(t, false);
                beam.transform.localPosition = new Vector3(-38, 45, 150); beam.transform.localScale = new Vector3(7, 160, 1);
                var bm = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(bm);
                bm.SetTexture("_BaseMap", LevelLighting.BeamTexture());
                bm.SetColor("_BaseColor", new Color(0.4f, 1f, 0.45f, 0.9f));
                beam.GetComponent<Renderer>().sharedMaterial = bm;
                beaconBeam = beam.transform;
                beaconLight = AddLight(t, "Beacon Glow", LightType.Point, new Vector3(-38, -10, 145), new Color(0.4f, 1f, 0.45f), 60, 80);
                Shot(beaconLight.gameObject);
            }

            switch (i)
            {
                case 0: // over Rivet's shoulder: it faces the city
                    rivet.localRotation = Quaternion.Euler(0, 180, 0);
                    Frame(new Vector3(1.1f, 0.62f, 1.55f), new Vector3(-4f, -1f, 60f), 44);
                    break;
                case 1: // Rivet turns toward the beam
                    rivet.localRotation = Quaternion.Euler(0, 205, 0);
                    Frame(new Vector3(1.4f, 0.65f, 1.6f), new Vector3(-30f, 6f, 140f), 44);
                    break;
                case 2: // front view: the core flares green
                    rivet.localRotation = Quaternion.identity;
                    Frame(new Vector3(0.55f, 0.42f, 1.4f), new Vector3(0.4f, 0.24f, 3.2f), 32);
                    rays = Shot(RaysQuad(rivet, new Color(0.45f, 1f, 0.5f))).transform;
                    var ringGo = Shot(new GameObject("Pulse Ring")); ringGo.transform.SetParent(rivet, false); ringGo.transform.localPosition = new Vector3(0, 0, -0.22f);
                    // a thin additive ring with soft edges that expands and fades (it no longer covers Rivet)
                    ringGo.AddComponent<MeshFilter>().sharedMesh = Ring(0.225f, 0.235f, 64);
                    ringMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                    LevelLighting.SetAdditive(ringMat);
                    ringGo.AddComponent<MeshRenderer>().sharedMaterial = ringMat;
                    ring = ringGo.transform;
                    break;
            }
        }

        void AnimateRoof()
        {
            float t = shotTime;
            cam.transform.position += cam.transform.forward * Time.deltaTime * 0.03f;
            if (beaconBeam)
            {
                // the beam rises, then shimmers; it always faces the camera
                float rise = Mathf.Clamp01(t * 0.5f);
                beaconBeam.localScale = new Vector3(7 + Mathf.Sin(t * 3) * 0.5f, 160 * rise, 1);
                beaconBeam.localPosition = new Vector3(-38, -40 + 80 * rise, 150);
                var fwd = cam.transform.forward; fwd.y = 0;
                beaconBeam.rotation = Quaternion.LookRotation(fwd);
                if (beaconLight) beaconLight.intensity = 60 * rise;
            }
            if (index == 2 && rivet)
            {
                // flicker, then flare green with rays and a pulsing ring
                bool flare = t > 1.0f;
                float p = flare ? 1.2f : (Mathf.PerlinNoise(t * 14, 3) > 0.5f ? 0.9f : 0.2f);
                SetCore(p, flare ? RivetGame.EyeBeacon : RivetGame.EyeBlue);
                if (rays) { rays.gameObject.SetActive(flare); rays.localRotation = Quaternion.Euler(0, 0, t * 10); raysMat.SetColor("_BaseColor", new Color(0.45f, 1f, 0.5f, Mathf.Clamp01((t - 1f) * 0.8f) * 0.3f)); }
                if (ring)
                {
                    float ph = (t * 0.8f) % 1f;
                    ring.gameObject.SetActive(flare);
                    ring.localScale = Vector3.one * (1.1f + ph * 2.2f);
                    ringMat.SetColor("_BaseColor", new Color(0.45f, 1f, 0.5f, 0.7f * (1 - ph) * (1 - ph)));
                }
            }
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
            // letterbox: 44 px top, 78 px bottom (of 540)
            var top = RivetUI.Img("Top Bar", root, Color.black).rectTransform;
            top.anchorMin = new Vector2(0, 1); top.anchorMax = new Vector2(1, 1); top.pivot = new Vector2(0.5f, 1); top.sizeDelta = new Vector2(0, 44); top.anchoredPosition = Vector2.zero;
            var bottom = RivetUI.Img("Bottom Bar", root, Color.black).rectTransform;
            bottom.anchorMin = new Vector2(0, 0); bottom.anchorMax = new Vector2(1, 0); bottom.pivot = new Vector2(0.5f, 0); bottom.sizeDelta = new Vector2(0, 78); bottom.anchoredPosition = Vector2.zero;

            var dotRow = new GameObject("Dots", typeof(RectTransform)).GetComponent<RectTransform>();
            dotRow.SetParent(top, false); RivetUI.Stretch(dotRow);
            var hl = dotRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleCenter; hl.spacing = 8; hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false;

            caption = RivetUI.Label(bottom, "", 19, new Color(0.78f, 0.83f, 0.74f), FontStyles.Normal, 78);
            RivetUI.Stretch(caption.rectTransform);
            caption.rectTransform.offsetMin = new Vector2(100, 0); caption.rectTransform.offsetMax = new Vector2(-205, 0);

            var next = RivetUI.MakeButton(bottom, "›", 26, 40, Next);
            var nrt = (RectTransform)next.transform;
            // small and semi-transparent, so it doesn't compete with images that have no captions (art review item 14)
            nrt.anchorMin = nrt.anchorMax = nrt.pivot = new Vector2(1, 0.5f); nrt.anchoredPosition = new Vector2(-20, 0); nrt.sizeDelta = new Vector2(64, 30);
            var colors = next.colors; colors.normalColor = new Color(0.6f, 0.38f, 0.1f, 0.45f); colors.highlightedColor = new Color(Amber.r, Amber.g, Amber.b, 0.75f); colors.selectedColor = new Color(Amber.r, Amber.g, Amber.b, 0.5f); next.colors = colors;
            nextLabel = next.GetComponentInChildren<TextMeshProUGUI>();

            var skip = RivetUI.MakeButton(top, "Skip", 13, 26, Finish);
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
