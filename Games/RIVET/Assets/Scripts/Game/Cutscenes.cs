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
    public class Cutscenes : MonoBehaviour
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
        static readonly float[] IntroShotLength = { 4.0f, 3.4f, 2.6f, 2.6f, 4.2f };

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
            captions = which == Scene.Intro ? IntroCaptions : which == Scene.Teleporter ? TeleCaptions : RoofCaptions;
            savedBg = cam.backgroundColor; savedFov = cam.fieldOfView; savedFar = cam.farClipPlane;
            cam.farClipPlane = which == Scene.Rooftop ? 260 : 40; // the rooftop city runs out to 160 units
            BuildSet();
            chrome.SetActive(true);
            skipLabel.text = which == Scene.Intro ? "Skip intro" : "Skip";
            RebuildDots();
            // the intro plays out by itself as one animation (Matt): no advance button or progress dots, only Skip
            nextLabel.transform.parent.gameObject.SetActive(which != Scene.Intro);
            chrome.transform.Find("Top Bar/Dots").gameObject.SetActive(which != Scene.Intro);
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
            index = i; shotTime = 0; fade = scene == Scene.Intro && i > 0 ? 0.35f : 1;   // the intro cuts between shots
            // no captions: the images tell the story (the caption strings are kept as the shot list and for reference)
            caption.text = "";
            nextLabel.text = "<size=200%>›</size>";
            for (int d = 0; d < dots.Count; d++) dots[d].color = d == i ? Amber : new Color(0.78f, 0.83f, 0.74f, 0.3f);
            foreach (var o in shotObjects) if (o) Destroy(o);
            shotObjects.Clear();
            // each image has its own sound (the stasis beam's five, the prototype's roofSound)
            if (audioFx)
            {
                if (scene == Scene.Intro) audioFx.Play("stasis" + i);
                else if (scene == Scene.Rooftop) audioFx.Play("roof" + i);
                else audioFx.Play("tele" + i);
            }
            if (scene == Scene.Intro) SetupIntroShot(i); else if (scene == Scene.Teleporter) SetupTeleShot(i); else SetupRoofShot(i);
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
            if (scene == Scene.Intro) { if (shotTime >= IntroShotLength[index]) { Next(); return; } }
            else if (next && shotTime > 0.15f) { Next(); return; }

            if (scene == Scene.Intro) AnimateIntro(); else if (scene == Scene.Teleporter) AnimateTele(); else AnimateRoof();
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

        // ---------- intro: the stasis beam (spec section 22) ----------
        // Deep Storage's deepest vault: hexagonal vault panels, ribbed bulkheads, a pale stasis beam between two
        // emitter rings, and the Watcher's magenta lenses in the dark. Rivet is 0.36 u across, so the set is built
        // small around him. 1 hanging, 2 the tremor, 3 the beam fails and he drops, 4 on the floor, 5 his eye wakes.
        static readonly Color Magenta = new(1f, 0.16f, 0.62f), BeamColor = new(0.72f, 0.9f, 1f), StripWhite = new(0.8f, 0.9f, 1f), Emergency = new(1f, 0.3f, 0.1f);
        const float BeamTop = 2.05f, BeamBottom = 0.17f, HangY = 1.15f, DaisTop = 0.12f, HangTilt = 10f;
        static readonly Vector3 FloorSpot = new(0.38f, 0.18f, -0.98f); // where Rivet lies after rolling off the dais

        Material shaftMat, coreMatBeam;
        Material plateMat, beamMat, beamGlowMat, ringGlowMat, stripMat;
        Light beamLight, stripSpot, emergencyLight, sparkLight;
        readonly List<Material> lensMats = new();
        readonly List<Light> lensLights = new();
        Vector3 camBasePos;
        bool clanged;

        void BuildIntroSet()
        {
            var t = setRoot.transform;
            lensMats.Clear(); lensLights.Clear();
            LevelLighting.SetAmbient(new Color(0.012f, 0.014f, 0.02f));
            cam.backgroundColor = new Color(0.003f, 0.004f, 0.006f);
            var graphite = Lit(new Color(0.1f, 0.105f, 0.12f), 0.55f, 0.35f);
            var panel = Lit(new Color(0.15f, 0.16f, 0.18f), 0.45f, 0.28f); panel.SetFloat("_Cull", 0);
            var panelDusty = Lit(new Color(0.2f, 0.2f, 0.21f), 0.2f, 0.12f); panelDusty.SetFloat("_Cull", 0);
            var ceramic = Lit(new Color(0.62f, 0.63f, 0.64f), 0.1f, 0.35f);
            plateMat = Lit(new Color(0.19f, 0.195f, 0.21f), 0.5f, 0.3f);
            var seam = Lit(new Color(0.025f, 0.025f, 0.03f), 0, 0.1f);
            var ringMetal = Lit(new Color(0.45f, 0.47f, 0.5f), 0.85f, 0.55f); ringMetal.SetFloat("_Cull", 0);

            // floor plates with dark seams, and a hazard edge along the front of the vault floor
            Box("Floor", t, new Vector3(0, -0.1f, 1), new Vector3(10, 0.2f, 6), plateMat);
            for (float x = -4.5f; x <= 4.5f; x += 0.9f) Box("Seam", t, new Vector3(x, 0.001f, 1), new Vector3(0.015f, 0.002f, 6), seam);
            for (float z = -1.3f; z <= 3f; z += 0.9f) Box("Seam", t, new Vector3(0, 0.001f, z), new Vector3(10, 0.002f, 0.015f), seam);
            Box("Hazard", t, new Vector3(0, 0.002f, -1.05f), new Vector3(10, 0.003f, 0.09f), Lit(new Color(0.75f, 0.55f, 0.08f), 0, 0.2f));
            var black = Lit(new Color(0.03f, 0.03f, 0.03f));
            for (int s = 0; s < 40; s++) Box("Hazard Bar", t, new Vector3(-5f + s * 0.25f, 0.003f, -1.05f), new Vector3(0.12f, 0.003f, 0.091f), black);

            // back wall of hexagonal vault panels, some dustier, some cracked out by the tremors
            Box("Back Wall", t, new Vector3(0, 2.5f, 2.3f), new Vector3(10, 5, 0.2f), graphite);
            var hex = HexPrism();
            var rng = new System.Random(31);
            const float r = 0.3f, w = r * 1.732f;
            for (int row = 0; row < 11; row++)
                for (int col = -10; col <= 10; col++)
                {
                    if (rng.NextDouble() < 0.04) continue; // a panel fallen out
                    var go = new GameObject("Vault Panel");
                    go.transform.SetParent(t, false);
                    go.transform.localPosition = new Vector3(col * w + (row % 2) * w / 2, row * r * 1.5f, 2.17f);
                    float inset = 0.9f + (float)rng.NextDouble() * 0.04f;
                    go.transform.localScale = new Vector3(r * inset, r * inset, 0.05f + (float)rng.NextDouble() * 0.03f);
                    go.transform.localEulerAngles = new Vector3(0, 0, (float)rng.NextDouble() * 2 - 1);
                    go.AddComponent<MeshFilter>().sharedMesh = hex;
                    go.AddComponent<MeshRenderer>().sharedMaterial = rng.NextDouble() < 0.3 ? panelDusty : panel;
                }
            // ribbed bulkheads framing the vault
            foreach (float bx in new[] { -2.5f, 2.5f })
            {
                Box("Bulkhead", t, new Vector3(bx, 2, 1.9f), new Vector3(0.5f, 4, 0.5f), graphite);
                for (int k = 0; k < 14; k++) Box("Rib", t, new Vector3(bx, 0.2f + k * 0.28f, 1.62f), new Vector3(0.56f, 0.07f, 0.08f), plateMat);
            }

            // the stasis cradle: a low dais with the lower emitter ring, the upper housing with its ring
            Box("Dais", t, new Vector3(0, DaisTop / 2, 0), new Vector3(1.7f, DaisTop, 1.3f), graphite);
            Box("Dais Lip", t, new Vector3(0, DaisTop + 0.005f, 0), new Vector3(1.4f, 0.01f, 1.05f), ceramic);
            Box("Housing", t, new Vector3(0, 2.75f, 0), new Vector3(1.25f, 1.1f, 0.95f), ceramic);
            Box("Housing Band", t, new Vector3(0, 2.3f, 0), new Vector3(1.5f, 0.14f, 1.1f), graphite);
            Box("Housing Vent", t, new Vector3(0, 2.75f, -0.48f), new Vector3(0.7f, 0.5f, 0.02f), graphite);
            ringGlowMat = Lit(new Color(0.1f, 0.12f, 0.14f), 0, 0.5f, BeamColor * 2f); ringGlowMat.SetFloat("_Cull", 0);
            foreach (float ry in new[] { BeamBottom, BeamTop })
            {
                MeshObj(t, "Emitter Ring", Torus(0.5f, 0.045f), new Vector3(0, ry, 0), ringMetal);
                MeshObj(t, "Emitter Glow", Torus(0.44f, 0.016f), new Vector3(0, ry, 0), ringGlowMat);
            }
            // conduits from the housing into the wall
            var cableMat = Lit(new Color(0.06f, 0.06f, 0.065f), 0.2f, 0.3f);
            Cable(t, Bezier(new Vector3(0.62f, 2.55f, 0.1f), new Vector3(1.5f, 2.6f, 0.4f), new Vector3(2.1f, 1.9f, 1.5f), 14), 0.035f, cableMat);
            Cable(t, Bezier(new Vector3(-0.62f, 2.45f, 0.15f), new Vector3(-1.6f, 2.3f, 0.6f), new Vector3(-2.15f, 2.7f, 1.6f), 14), 0.03f, cableMat);
            Cable(t, Bezier(new Vector3(-0.5f, 2.7f, 0.3f), new Vector3(-1.2f, 3.2f, 0.9f), new Vector3(-2.2f, 3.0f, 1.7f), 12), 0.025f, cableMat);

            // the stasis beam: a pale column with a wider soft glow, both facing the camera
            beamMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(beamMat);
            beamMat.SetTexture("_BaseMap", StasisTexture());
            beamGlowMat = new Material(beamMat);
            // the column sits just behind Rivet so he reads against it; the soft glow is in front, so he's inside it
            // a solid shaft of energy (Matt): a dense column as wide as the emitter rings, a hot core, crawling bands of
            // energy, and a wide soft glow around it
            BeamQuad(t, "Stasis Beam", 0.95f, 0.22f, beamMat);
            BeamQuad(t, "Stasis Glow", 2.2f, -0.3f, beamGlowMat);
            shaftMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); LevelLighting.SetAdditive(shaftMat);
            shaftMat.SetTexture("_BaseMap", EnergyBands());
            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(shaft.GetComponent<Collider>());
            shaft.name = "Energy Shaft"; shaft.transform.SetParent(t, false);
            shaft.transform.localPosition = new Vector3(0, (BeamTop + BeamBottom) / 2, 0);
            shaft.transform.localScale = new Vector3(0.84f, (BeamTop - BeamBottom) / 2, 0.84f);
            shaft.GetComponent<Renderer>().sharedMaterial = shaftMat;
            coreMatBeam = new Material(shaftMat); coreMatBeam.SetTexture("_BaseMap", StasisTexture());
            BeamQuad(t, "Stasis Core", 0.4f, 0.2f, coreMatBeam);   // behind him, so his dark eye reads against it
            beamLight = AddLight(t, "Beam Light", LightType.Point, new Vector3(0, HangY, -0.8f), BeamColor, 1.6f, 2.5f);
            var down = AddLight(t, "Beam Wash", LightType.Spot, new Vector3(0, BeamTop - 0.05f, 0), BeamColor, 6, 3, new Vector3(0, 0, 0), 50);
            down.transform.SetParent(beamLight.transform, true); // dims with the beam (see SetBeam)

            // the Watcher's lenses, watching from the dark: a cluster high on the left, a pair on the right
            foreach (var p in new[] { new Vector3(-1.95f, 2.25f, 2.0f), new Vector3(-1.78f, 2.12f, 2.0f), new Vector3(-1.62f, 2.3f, 2.0f), new Vector3(1.7f, 2.45f, 2.0f), new Vector3(1.86f, 2.36f, 2.0f) })
            {
                Box("Lens Housing", t, p + new Vector3(0, 0, 0.04f), new Vector3(0.09f, 0.09f, 0.04f), graphite);
                var lm = Lit(Color.black, 0, 0.9f, Magenta * 3f);
                var lens = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(lens.GetComponent<Collider>());
                lens.name = "Watcher Lens"; lens.transform.SetParent(t, false); lens.transform.localPosition = p; lens.transform.localScale = Vector3.one * 0.05f;
                lens.GetComponent<Renderer>().sharedMaterial = lm;
                lensMats.Add(lm);
                lensLights.Add(AddLight(t, "Lens Glow", LightType.Point, p + new Vector3(0, 0, -0.12f), Magenta, 0.25f, 0.7f));
            }

            // a stuttering cold strip light high on the left wall, a dead one on the right, a red emergency lamp
            stripMat = Lit(Color.black, 0, 0.5f, StripWhite * 2f);
            Box("Strip Light", t, new Vector3(-1.2f, 3.3f, 1.2f), new Vector3(1.4f, 0.05f, 0.12f), stripMat);
            Box("Dead Strip", t, new Vector3(1.4f, 3.3f, 1.2f), new Vector3(1.4f, 0.05f, 0.12f), Lit(new Color(0.15f, 0.15f, 0.16f), 0, 0.6f));
            stripSpot = AddLight(t, "Strip Spot", LightType.Spot, new Vector3(-0.4f, 3.25f, -0.2f), StripWhite, 2.5f, 6, new Vector3(0.3f, 0, -0.5f), 60);
            stripSpot.shadows = LightShadows.Soft;
            Box("Emergency Lamp", t, new Vector3(-2.18f, 2.05f, 1.6f), new Vector3(0.1f, 0.16f, 0.06f), Lit(Color.black, 0, 0.5f, Emergency * 3f));
            emergencyLight = AddLight(t, "Emergency Glow", LightType.Point, new Vector3(-2.0f, 2.0f, 1.3f), Emergency, 1.4f, 3.2f);
            Motes(t, new Vector3(0, 1.3f, 0.2f), new Vector3(2.4f, 2.4f, 1.2f), 50, 0.25f);
        }

        void SetupIntroShot(int i)
        {
            var t = setRoot.transform;
            rivet = null; rivetCore = null; rivetLight = null; rays = null; sparkLight = null;
            clanged = false;
            bool fallen = i >= 3;

            rivet = SpawnRivet(Shot(new GameObject("Rivet Mark")).transform, Vector3.zero, dusty: fallen);
            rivet.parent.SetParent(t, false);
            rivet.parent.localPosition = i <= 2 ? new Vector3(0, HangY, 0) : FloorSpot;
            // suspended in the beam his face tilts 10 degrees upward (Matt); on the floor he lies askew
            rivet.localRotation = i == 3 ? Quaternion.Euler(6, 24, 16) : i <= 2 ? Quaternion.Euler(HangTilt, 0, 0) : Quaternion.identity;
            SetCore(0, RivetGame.EyeBlue);

            if (i >= 1)
            {
                // the tremor's damage: cracks across the floor and the vault panels, a conduit torn loose and sparking
                Crack(t, new Vector3(-0.6f, 0.003f, -0.5f), 1, 9, 3, wall: false);
                Crack(t, new Vector3(0.9f, 0.003f, 0.6f), -1, 7, 8, wall: false);
                Crack(t, new Vector3(-1.3f, 0.4f, 2.08f), 1, 8, 5, wall: true);
                var tip = new Vector3(0.95f, 1.55f, -0.05f);
                Shot(Cable(t, Bezier(new Vector3(0.6f, 2.35f, 0f), new Vector3(1.05f, 2.2f, -0.1f), tip, 10), 0.028f, Lit(new Color(0.06f, 0.06f, 0.065f), 0.2f, 0.3f)));
                var frayed = Lit(new Color(0.8f, 0.4f, 0.12f), 0.9f, 0.4f, new Color(1f, 0.45f, 0.1f) * 0.6f);
                for (int k = 0; k < 4; k++) Shot(Box("Frayed Wire", t, tip + new Vector3(-0.01f + k * 0.008f, -0.03f, 0), new Vector3(0.006f, 0.07f, 0.006f), frayed, new Vector3(0, 0, -25 + k * 16)));
                if (i <= 2)
                {
                    Sparks(t, tip + new Vector3(0, -0.06f, 0), 0.5f);
                    Sparks(t, new Vector3(-0.48f, BeamTop, -0.1f), 0.8f);
                    Sparks(t, new Vector3(0.5f, BeamTop, -0.1f), 0.65f);
                    sparkLight = AddLight(t, "Spark Flash", LightType.Point, new Vector3(0.6f, 1.9f, -0.3f), new Color(1f, 0.7f, 0.4f), 0, 2.5f);
                    Shot(sparkLight.gameObject);
                }
            }
            if (i == 1) FallingDust(t);
            if (i == 3)
            {
                Dust(t, FloorSpot + new Vector3(0, 0.02f, 0), 18);
                Shot(AddLight(t, "Rim", LightType.Point, FloorSpot + new Vector3(0.45f, 0.45f, 0.5f), StripWhite, 2f, 1.5f).gameObject);
            }
            if (i == 4) rays = Shot(RaysQuad(rivet, RivetGame.EyeBlue)).transform;

            switch (i)
            {
                case 0: case 1: Frame(new Vector3(0, 1.08f, -3.3f), new Vector3(0, 1.05f, 0.5f), 42); break;
                case 2: Frame(new Vector3(0, 0.98f, -3.3f), new Vector3(0, 0.9f, 0.5f), 42); break;
                case 3: Frame(new Vector3(-0.1f, 0.42f, -3.3f), new Vector3(0.3f, 0.24f, -0.8f), 30); break;
                default: Frame(FloorSpot + new Vector3(0, 0.03f, -0.95f), FloorSpot + new Vector3(0, -0.01f, 0), 28); break;
            }
            SetBeam(i == 0 ? 1 : i == 1 ? 0.8f : i == 2 ? 0.6f : 0);
        }

        void SetBeam(float p)
        {
            p = Mathf.Clamp01(p);
            beamMat.SetColor("_BaseColor", new Color(BeamColor.r, BeamColor.g, BeamColor.b, 0.85f * p));
            beamGlowMat.SetColor("_BaseColor", new Color(BeamColor.r, BeamColor.g, BeamColor.b, 0.07f * p));
            shaftMat.SetColor("_BaseColor", new Color(BeamColor.r, BeamColor.g, BeamColor.b, 0.22f * p));
            coreMatBeam.SetColor("_BaseColor", new Color(1, 1, 1, 0.7f * p));
            shaftMat.SetTextureOffset("_BaseMap", new Vector2(Time.time * 0.05f, -Time.time * 0.6f));   // energy crawling up the shaft
            ringGlowMat.SetColor("_EmissionColor", BeamColor * (0.05f + 2.2f * p));
            beamLight.intensity = 0.9f * p;
            foreach (var l in beamLight.GetComponentsInChildren<Light>()) if (l != beamLight) l.intensity = 6 * p;
        }

        void SetLenses(float p)
        {
            foreach (var m in lensMats) m.SetColor("_EmissionColor", Magenta * (0.1f + 3f * p));
            foreach (var l in lensLights) l.intensity = 0.25f * p;
        }

        void AnimateIntro()
        {
            float t = shotTime, dt = Time.deltaTime;
            var pos = camBasePos + cam.transform.forward * t * 0.035f; // a slow push-in on every image
            float strip = Mathf.PerlinNoise(t * 9, 1) > 0.42f ? 1 : 0.08f;   // the strip light stutters throughout
            float lens = 0.75f + 0.25f * Mathf.Sin(t * 1.3f);
            switch (index)
            {
                case 0:
                    SetBeam(0.92f + 0.08f * Mathf.Sin(t * 3.1f));
                    if (rivet) { rivet.parent.localPosition = new Vector3(0, HangY + Mathf.Sin(t * 0.9f) * 0.012f, 0); rivet.localRotation = Quaternion.Euler(HangTilt, Mathf.Sin(t * 0.4f) * 12, 0); }
                    break;
                case 1:
                {
                    // the tremor: the camera shakes, dust falls, the beam and the lenses stutter
                    float shake = 0.022f * Mathf.Clamp01(1.4f - t * 0.25f);
                    pos += new Vector3(Mathf.PerlinNoise(t * 22, 0) - 0.5f, Mathf.PerlinNoise(0, t * 25) - 0.5f, 0) * shake * 2;
                    SetBeam(Mathf.PerlinNoise(t * 14, 5) > 0.45f ? 0.75f : 0.3f);
                    lens = Mathf.PerlinNoise(t * 16, 9) > 0.5f ? 1 : 0.05f;
                    if (rivet) rivet.parent.localPosition = new Vector3(Mathf.Sin(t * 17) * 0.01f, HangY + Mathf.Sin(t * 11) * 0.015f, 0);
                    if (sparkLight) sparkLight.intensity = UnityEngine.Random.value < 0.25f ? 3 : 0;
                    break;
                }
                case 2:
                {
                    // the beam gutters out, then Rivet drops onto the dais with a heavy clang
                    SetBeam(t < 0.35f ? (Mathf.PerlinNoise(t * 30, 2) > 0.5f ? 0.6f : 0.15f) * (1 - t / 0.35f) : 0);
                    const float g = 9.8f, start = 0.4f, rest = DaisTop + 0.18f;
                    float ft = Mathf.Max(0, t - start), y = HangY - 0.5f * g * ft * ft;
                    if (y <= rest)
                    {
                        float since = ft - Mathf.Sqrt(2 * (HangY - rest) / g);
                        y = rest + Mathf.Abs(Mathf.Sin(since * 14)) * 0.05f * Mathf.Exp(-since * 7);
                        if (!clanged) { clanged = true; Dust(setRoot.transform, new Vector3(0, DaisTop + 0.02f, 0), 30); }
                        pos += new Vector3(0, Mathf.Sin(since * 60) * 0.012f * Mathf.Exp(-since * 9), 0);
                    }
                    float tumble = Mathf.Min(ft, 0.42f); // he stops turning when he lands
                    if (rivet) { rivet.parent.localPosition = new Vector3(0, y, 0); rivet.localRotation = Quaternion.Euler(HangTilt + tumble * 40, 0, tumble * 25); }
                    if (sparkLight) sparkLight.intensity = UnityEngine.Random.value < 0.15f ? 2.5f : 0;
                    lens = 1;
                    break;
                }
                case 3:
                    lens = 0.35f + 0.2f * Mathf.Sin(t * 0.8f);
                    break;
                case 4:
                    if (rivet)
                    {
                        // the eye flickers, then glows steady blue
                        float p = t < 1.2f ? (Mathf.PerlinNoise(t * 12, 0) > 0.55f ? 0.5f : 0.08f) : Mathf.Min(1f, 0.5f + (t - 1.2f) * 0.5f);
                        SetCore(p, RivetGame.EyeBlue);
                        if (rivetLight) rivetLight.intensity *= 0.15f; // the camera is close: keep the eye from blowing out
                        if (rays) { rays.gameObject.SetActive(t > 1.6f); rays.localRotation = Quaternion.Euler(0, 0, t * 8); raysMat.SetColor("_BaseColor", new Color(RivetGame.EyeBlue.r, RivetGame.EyeBlue.g, RivetGame.EyeBlue.b, Mathf.Clamp01((t - 1.6f) * 0.6f) * 0.28f)); }
                    }
                    break;
            }
            SetLenses(lens);
            stripMat.SetColor("_EmissionColor", StripWhite * 2f * strip);
            stripSpot.intensity = (index == 3 ? 3.2f : 1.2f) * strip;
            emergencyLight.intensity = 1.4f;
            cam.transform.position = pos;
        }

        void BeamQuad(Transform parent, string name, float width, float z, Material m)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
            q.name = name; q.transform.SetParent(parent, false);
            q.transform.localPosition = new Vector3(0, (BeamTop + BeamBottom) / 2, z);
            q.transform.localScale = new Vector3(width, BeamTop - BeamBottom, 1);
            q.GetComponent<Renderer>().sharedMaterial = m;
        }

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

        // A zig-zag crack of thin dark slivers on the floor (wall: false) or across the vault panels.
        void Crack(Transform parent, Vector3 start, int dir, int segments, int seed, bool wall)
        {
            var m = Lit(new Color(0.01f, 0.01f, 0.012f), 0, 0.05f);
            var rng = new System.Random(seed);
            var p = start;
            for (int s = 0; s < segments; s++)
            {
                float len = 0.12f + (float)rng.NextDouble() * 0.14f, ang = (float)(rng.NextDouble() * 70 - 35);
                var step = Quaternion.Euler(0, 0, ang) * new Vector3(dir * len, 0, 0);
                if (!wall) step = new Vector3(step.x, 0, step.y);
                var mid = p + step / 2;
                var euler = wall ? new Vector3(0, 0, Mathf.Atan2(step.y, step.x) * Mathf.Rad2Deg) : new Vector3(0, -Mathf.Atan2(step.z, step.x) * Mathf.Rad2Deg, 0);
                Shot(Box("Crack", parent, mid, new Vector3(len, wall ? 0.012f : 0.002f, wall ? 0.01f : 0.012f), m, euler));
                p += step;
            }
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

        // Grit shaken loose from the ceiling during the tremor, falling as fine streaks.
        void FallingDust(Transform parent)
        {
            var go = Shot(new GameObject("Falling Dust")); go.transform.SetParent(parent, false); go.transform.localPosition = new Vector3(0, 3.2f, 0.6f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.prewarm = true; main.startLifetime = 2.2f; main.startSpeed = 0.3f;
            main.gravityModifier = 0.12f; main.maxParticles = 400; main.startSize = new ParticleSystem.MinMaxCurve(0.002f, 0.005f);
            main.startColor = new Color(0.62f, 0.6f, 0.56f, 0.7f);
            var em = ps.emission; em.rateOverTime = 150;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(5f, 0.1f, 2.4f); sh.rotation = new Vector3(90, 0, 0);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = LevelEffects.AlphaBlend(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.06f; r.lengthScale = 3f;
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

        // The stasis beam: brightest down its centre with soft edges, faint bands, fading at both rings.
        static Texture2D stasisTex;
        static Texture2D StasisTexture()
        {
            if (stasisTex) return stasisTex;
            const int w = 64, h = 128;
            stasisTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Stasis Beam" };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w - 0.5f, v = (y + 0.5f) / h;
                    float across = Mathf.Exp(-u * u / 0.006f) * 0.6f + Mathf.Clamp01((0.47f - Mathf.Abs(u)) * 12) * 0.55f + Mathf.Exp(-Mathf.Pow((Mathf.Abs(u) - 0.42f) / 0.04f, 2)) * 0.4f;   // a dense column with bright edges
                    float ends = Mathf.Clamp01(v * 12) * Mathf.Clamp01((1 - v) * 12);
                    float bands = 0.82f + 0.18f * Mathf.Sin(v * 70);
                    px[y * w + x] = new Color(1, 1, 1, Mathf.Clamp01(across * ends * bands));
                }
            stasisTex.SetPixels(px); stasisTex.Apply();
            return stasisTex;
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
            var rig = WatcherVisuals.BuildRig(t);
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
            const float r = 0.3f, w = r * 1.732f;
            int row = 0;
            for (float y = y0; y < y1; y += r * 1.5f, row++)
                for (float x = x0; x < x1; x += w)
                {
                    if (rng.NextDouble() < 0.04) continue;
                    var go = new GameObject("Vault Panel"); go.transform.SetParent(parent, false);
                    go.transform.localPosition = new Vector3(x + (row % 2) * w / 2, y, z);
                    float s = r * (0.9f + (float)rng.NextDouble() * 0.04f);
                    go.transform.localScale = new Vector3(s, s, 0.06f);
                    go.AddComponent<MeshFilter>().sharedMesh = hex;
                    go.AddComponent<MeshRenderer>().sharedMaterial = rng.NextDouble() < 0.3 ? dusty : panel;
                }
        }

        void SetupTeleShot(int i)
        {
            var t = setRoot.transform;
            rivet = null; rivetCore = null; rivetLight = null; rays = null; sparked = false;
            foreach (var l in arcs) if (l) Destroy(l.gameObject);
            arcs.Clear();
            column.gameObject.SetActive(false);
            if (i == 1)
            {
                rivet = SpawnRivet(Shot(new GameObject("Rivet Mark")).transform, Vector3.zero, dusty: false);
                rivet.parent.SetParent(t, false); rivet.parent.localPosition = new Vector3(PadX - 1.7f, 0.18f, 0.3f);
                SetCore(0.8f, RivetGame.EyeBlue);
                foreach (var top in pylonTops)
                {
                    var lr = Shot(new GameObject("Arc")).AddComponent<LineRenderer>();
                    lr.transform.SetParent(t, false); lr.useWorldSpace = true; lr.positionCount = 10;
                    lr.widthMultiplier = 0.025f; lr.sharedMaterial = arcMat; lr.numCapVertices = 2;
                    lr.startColor = lr.endColor = new Color(0.75f, 1f, 0.8f, 1);
                    lr.enabled = false;
                    arcs.Add(lr);
                }
            }
            if (i == 2)
            {
                rivet = SpawnRivet(Shot(new GameObject("Rivet Mark")).transform, Vector3.zero, dusty: false);
                rivet.parent.SetParent(t, false); rivet.parent.localPosition = ArrivalOffset + new Vector3(0, 0.2f, 0.3f);
                rivet.localScale = Vector3.one * 0.001f;
                SetCore(0.8f, RivetGame.EyeBeacon);
            }
            switch (i)
            {
                case 0: Frame(new Vector3(0.2f, 1.7f, -7.2f), new Vector3(0.2f, 1.1f, 0.5f), 44); break;
                case 1: Frame(new Vector3(PadX - 0.3f, 0.95f, -3.4f), new Vector3(PadX - 0.2f, 0.85f, 0.3f), 42); break;
                default: Frame(ArrivalOffset + new Vector3(0.25f, 0.9f, -4.4f), ArrivalOffset + new Vector3(0.15f, 0.75f, 0.5f), 40); break;
            }
        }

        void AnimateTele()
        {
            float t = shotTime;
            cam.transform.position = camBasePos + cam.transform.forward * t * 0.035f;
            // the well's pad and pylons: dead, stuttering awake in the first image, live after
            float pad = index == 0 ? (t < 0.6f ? 0.02f : t < 2.0f ? (Mathf.PerlinNoise(t * 16, 1) > 0.5f ? 0.9f : 0.1f) : 0.85f + 0.15f * Mathf.Sin(t * 5)) : 1f;
            padGlow.SetColor("_EmissionColor", TeleGreen * 3f * pad);
            padLight.intensity = 5 * pad;
            foreach (var m in pylonEmitters) m.SetColor("_EmissionColor", TeleGreen * 4f * pad);
            if (index != 2) { arrivalGlow.SetColor("_EmissionColor", Color.black); arrivalLight.intensity = 0; }

            if (index == 1 && rivet)
            {
                // he rolls onto the pad, the arcs take him, he stretches into a streak and is gone up the column
                float roll = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 0.9f));
                var p = new Vector3(PadX - 1.7f + 1.7f * roll, 0.18f, 0.3f);
                rivet.localRotation = Quaternion.Euler(0, 0, -roll * 1.7f / 0.18f * Mathf.Rad2Deg);
                bool zap = t > 0.9f && t < 1.9f;
                for (int k = 0; k < arcs.Count; k++)
                {
                    arcs[k].enabled = zap && UnityEngine.Random.value > 0.15f;
                    if (!arcs[k].enabled) continue;
                    var a = pylonTops[k].position; var b = rivet.parent.position;
                    for (int s = 0; s < arcs[k].positionCount; s++)
                    {
                        float u = s / (arcs[k].positionCount - 1f);
                        var q = Vector3.Lerp(a, b, u) + (s == 0 || s == arcs[k].positionCount - 1 ? Vector3.zero : (Vector3)(UnityEngine.Random.insideUnitCircle * 0.08f));
                        arcs[k].SetPosition(s, q);
                    }
                }
                SetCore(zap ? 1.4f : 0.8f, zap ? RivetGame.EyeBeacon : RivetGame.EyeBlue);
                float up = Mathf.Clamp01((t - 1.7f) / 0.5f);
                rivet.localScale = new Vector3(1 - 0.8f * up, 1 + 5 * up, 1 - 0.8f * up);
                rivet.parent.localPosition = p + new Vector3(0, 4 * up * up, 0);
                if (up >= 1) rivet.gameObject.SetActive(false);
                column.gameObject.SetActive(t > 1.5f);
                if (column.gameObject.activeSelf)
                {
                    float c = Mathf.Clamp01((t - 1.5f) * 2) * (t > 2.4f ? Mathf.Clamp01(1 - (t - 2.4f) * 0.8f) : 1);
                    column.localPosition = new Vector3(PadX, 2.6f, 0.32f); column.localScale = new Vector3(0.9f, 5.2f, 1);
                    columnMat.SetColor("_BaseColor", new Color(TeleGreen.r, TeleGreen.g, TeleGreen.b, 1f * c));
                }
            }
            if (index == 2 && rivet)
            {
                // the dead pad flares and he materialises in a shower of sparks
                float flare = t < 0.3f ? 0 : t < 0.9f ? (t - 0.3f) / 0.6f : Mathf.Max(0.25f, 1 - (t - 0.9f) * 0.5f);
                arrivalGlow.SetColor("_EmissionColor", TeleGreen * 3.5f * flare * (UnityEngine.Random.value > 0.1f ? 1 : 0.4f));
                arrivalLight.intensity = 6 * flare;
                float form = Mathf.Clamp01((t - 0.5f) / 0.7f);
                rivet.localScale = form <= 0 ? Vector3.one * 0.001f : new Vector3(form, 0.2f + 0.8f * form, form);
                if (!sparked && t > 0.5f) { sparked = true; Sparks(setRoot.transform, ArrivalOffset + new Vector3(0, 0.3f, 0.2f), 1f); Sparks(setRoot.transform, ArrivalOffset + new Vector3(0, 0.5f, 0.2f), 1f); }
                SetCore(form < 1 ? 1.4f : Mathf.Lerp(1.4f, 0.8f, Mathf.Clamp01(t - 1.2f)), form < 1 || t < 1.8f ? RivetGame.EyeBeacon : RivetGame.EyeBlue);
            }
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
