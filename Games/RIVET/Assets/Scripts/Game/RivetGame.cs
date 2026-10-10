using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Rivet.Game
{
    // Runs one level: fixed-step RivetSim, greybox visuals, follow camera and a temporary IMGUI HUD.
    // Drop this on an empty GameObject in a scene; everything else is built at runtime.
    public class RivetGame : MonoBehaviour
    {
        const float W = 960, H = 540;

        [SerializeField] int levelIndex = 0;
        [SerializeField] int startingWallet = 0;
        [Tooltip("Assets/Art/Models/Rivet.fbx: needs child meshes Rivet_Body (rolls) and Rivet_Core (stays facing the camera). Falls back to primitives if empty.")]
        [SerializeField] GameObject rivetModel;

        RivetSim sim;
        float acc, prevX, prevY;
        float camX = -100, camY, shake;
        bool levelDone;

        Camera cam;
        Transform rivetRoot, rivetBody, rivetCore;
        Light rivetLight;
        Material coreMat, exitMat;
        readonly List<GameObject> orbObjs = new();
        readonly List<(Renderer lamp, Light light)> checkpointObjs = new();
        TextMesh bayPlate;
        GameObject levelRoot;

        Material concreteMat, panelMat, crateMat, steelMat, darkSteelMat, orbMat, amberMat, amberOffMat;

        readonly List<(Transform t, RivetSim.Catwalk cw)> catwalkObjs = new();
        readonly List<(Transform t, RivetSim.Lift lift, Renderer beacon)> liftObjs = new();
        readonly List<(Transform pivot, Transform link, Transform hook, RivetSim.Chain ch)> chainObjs = new();
        Transform magnetRing; Light magnetLight; Material chainMat, hookMat, magnetMat;
        Material rustMat, catwalkMat, acidMat, beaconMat, beaconRedMat, barrelMat;

        void Start()
        {
            MakeMaterials();
            LoadLevel(levelIndex, startingWallet);
        }

        // Picking a level directly tops the wallet up to that level's bay cost, as the prototype does,
        // so no level can start unwinnable.
        void SelectLevel(int i)
        {
            int wallet = sim != null ? sim.wallet : startingWallet;
            var c = Levels.Get(i).cubby;
            if (c != null && wallet < c.cost) wallet = c.cost;
            LoadLevel(i, wallet);
        }

        void LoadLevel(int i, int wallet)
        {
            if (levelRoot) Destroy(levelRoot);
            orbObjs.Clear(); checkpointObjs.Clear(); catwalkObjs.Clear(); liftObjs.Clear(); chainObjs.Clear();
            levelDone = false;
            levelIndex = i;

            var def = Levels.Get(i);
            var (magnet, dbl) = Levels.PowersBefore(i);
            sim = new RivetSim(def, wallet, magnet, dbl);
            prevX = sim.x; prevY = sim.y;

            levelRoot = new GameObject("Level");
            LevelBuilder.Build(def, levelRoot.transform, concreteMat, panelMat, crateMat);
            BuildProps(def);
            BuildRivet();
            SetupCameraAndLights();

            camX = def.vertical ? Mathf.Clamp(sim.x - W * 0.5f, -140, def.xMax - W) : Mathf.Clamp(sim.x - W * 0.42f, -140, def.xMax - W);
            camY = def.vertical ? Mathf.Clamp(sim.y - H * 0.58f, def.roof - 60, 40) : Mathf.Clamp(sim.y - 420, def.camMin, 300);
        }

        // ---------------- materials ----------------
        static Shader LitShader => Shader.Find("Universal Render Pipeline/Lit");

        static Material Mat(Color c, float metal = 0, float smooth = 0.3f, Color? emit = null)
        {
            var m = new Material(LitShader) { color = c };
            m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
            if (emit.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emit.Value); }
            return m;
        }

        void MakeMaterials()
        {
            concreteMat = Mat(new Color(0.36f, 0.36f, 0.35f), 0, 0.15f);
            panelMat = Mat(new Color(0.55f, 0.6f, 0.66f), 0.7f, 0.45f);
            crateMat = Mat(new Color(0.45f, 0.32f, 0.2f), 0, 0.2f);
            steelMat = Mat(new Color(0.72f, 0.74f, 0.78f), 0.9f, 0.75f);
            darkSteelMat = Mat(new Color(0.2f, 0.2f, 0.22f), 0.8f, 0.5f);
            orbMat = Mat(new Color(0.5f, 0.9f, 1f), 0, 0.8f, new Color(0.5f, 0.9f, 1f) * 3f);
            amberMat = Mat(new Color(1f, 0.75f, 0.43f), 0, 0.5f, new Color(1f, 0.6f, 0.25f) * 4f);
            amberOffMat = Mat(new Color(0.3f, 0.22f, 0.15f), 0, 0.5f);
            coreMat = Mat(new Color(1f, 0.65f, 0.3f), 0, 0.9f, new Color(1f, 0.55f, 0.2f));
            exitMat = Mat(new Color(0.4f, 1f, 0.6f, 0.35f), 0, 0.9f, new Color(0.3f, 1f, 0.5f) * 2f);
            MakeTransparent(exitMat);
            catwalkMat = Mat(new Color(0.4f, 0.42f, 0.45f), 0.8f, 0.4f);
            rustMat = Mat(new Color(0.45f, 0.2f, 0.1f), 0.5f, 0.2f);
            acidMat = Mat(new Color(0.35f, 0.9f, 0.2f), 0, 0.9f, new Color(0.35f, 1f, 0.2f) * 1.6f);
            beaconMat = Mat(new Color(1f, 0.7f, 0.2f), 0, 0.6f, new Color(1f, 0.6f, 0.1f) * 3f);
            beaconRedMat = Mat(new Color(1f, 0.2f, 0.15f), 0, 0.6f, new Color(1f, 0.15f, 0.1f) * 3f);
            barrelMat = Mat(new Color(0.25f, 0.35f, 0.15f), 0.3f, 0.3f);
            chainMat = Mat(new Color(0.3f, 0.3f, 0.32f), 0.9f, 0.4f);
            hookMat = Mat(new Color(0.55f, 0.5f, 0.75f), 0.8f, 0.5f, new Color(0.5f, 0.45f, 1f) * 0.8f);
            // unlit, so Rivet's own core light can't wash the violet out to white
            magnetMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(0.62f, 0.45f, 1f) };
        }

        static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        // ---------------- props ----------------
        void BuildProps(LevelDef def)
        {
            var props = new GameObject("Props").transform; props.SetParent(levelRoot.transform, false);

            foreach (var c in def.cells)
            {
                var o = Prim(PrimitiveType.Cylinder, "Orb", props, RivetSpace.ToWorld(c), new Vector3(0.18f, 0.03f, 0.18f), orbMat);
                o.transform.localRotation = Quaternion.Euler(90, 0, 0);
                orbObjs.Add(o);
            }

            foreach (var c in def.checkpoints)
            {
                var post = Prim(PrimitiveType.Cylinder, "Checkpoint", props, RivetSpace.ToWorld(c.x, c.y - 30, 0.4f), new Vector3(0.05f, 0.3f, 0.05f), darkSteelMat);
                var lamp = Prim(PrimitiveType.Sphere, "Lantern", post.transform.parent, RivetSpace.ToWorld(c.x, c.y - 64, 0.4f), Vector3.one * 0.12f, amberOffMat);
                var l = new GameObject("Lantern Light").AddComponent<Light>();
                l.transform.SetParent(lamp.transform, false); l.type = LightType.Point; l.range = 2.5f; l.intensity = 0; l.color = new Color(1f, 0.7f, 0.4f);
                checkpointObjs.Add((lamp.GetComponent<Renderer>(), l));
            }

            // exit: two pylons and an energy curtain
            {
                float ex = def.exit.x, ey = def.exit.y;
                var exitRoot = new GameObject("Exit").transform; exitRoot.SetParent(props, false);
                Prim(PrimitiveType.Cube, "Pylon L", exitRoot, RivetSpace.ToWorld(ex + 4, ey - RivetSim.EXIT_H / 2), new Vector3(0.08f, RivetSim.EXIT_H / 100f, 0.3f), darkSteelMat);
                Prim(PrimitiveType.Cube, "Pylon R", exitRoot, RivetSpace.ToWorld(ex + RivetSim.EXIT_W - 4, ey - RivetSim.EXIT_H / 2), new Vector3(0.08f, RivetSim.EXIT_H / 100f, 0.3f), darkSteelMat);
                Prim(PrimitiveType.Cube, "Field", exitRoot, RivetSpace.ToWorld(ex + RivetSim.EXIT_W / 2, ey - RivetSim.EXIT_H / 2), new Vector3((RivetSim.EXIT_W - 8) / 100f, RivetSim.EXIT_H / 100f, 0.05f), exitMat);
                var el = new GameObject("Exit Light").AddComponent<Light>();
                el.transform.SetParent(exitRoot, false); el.transform.localPosition = RivetSpace.ToWorld(ex + RivetSim.EXIT_W / 2, ey - RivetSim.EXIT_H / 2, -0.5f);
                el.type = LightType.Point; el.range = 3; el.intensity = 2; el.color = new Color(0.4f, 1f, 0.6f);
            }

            // charging bay plate
            if (def.cubby != null)
            {
                var cb = def.cubby;
                var plateGo = new GameObject("Bay Plate");
                plateGo.transform.SetParent(props, false);
                plateGo.transform.localPosition = RivetSpace.ToWorld((cb.x0 + cb.x1) / 2, cb.top - 18, -0.85f);
                bayPlate = plateGo.AddComponent<TextMesh>();
                bayPlate.text = $"⬢ {cb.cost}"; bayPlate.anchor = TextAnchor.MiddleCenter; bayPlate.characterSize = 0.05f; bayPlate.fontSize = 48;
                var bl = new GameObject("Bay Light").AddComponent<Light>();
                bl.transform.SetParent(props, false); bl.transform.localPosition = RivetSpace.ToWorld((cb.x0 + cb.x1) / 2, (cb.top + cb.floor) / 2, -0.4f);
                bl.type = LightType.Point; bl.range = 2f; bl.intensity = 3; bl.color = new Color(0.5f, 0.95f, 1f);
            }

            foreach (var s in def.signs)
            {
                var go = new GameObject("Sign");
                go.transform.SetParent(props, false);
                go.transform.localPosition = RivetSpace.ToWorld(s.x, s.y, 0.75f);
                var tm = go.AddComponent<TextMesh>();
                tm.text = s.text; tm.anchor = TextAnchor.MiddleCenter; tm.characterSize = 0.045f; tm.fontSize = 48;
                tm.color = new Color(0.85f, 0.75f, 0.35f);
                if (s.afterCharging) go.SetActive(false);
                go.name = s.afterCharging ? "Sign (after charging)" : "Sign";
            }

            for (int k = 0; k < sim.catwalks.Count; k++)
            {
                var cw = sim.catwalks[k];
                // pivot at the catwalk's centre so collapse rotation looks right; deck top sits on cw.y
                var pivot = new GameObject(cw.rotting ? "Rotting Catwalk" : "Catwalk").transform;
                pivot.SetParent(props, false);
                pivot.localPosition = RivetSpace.ToWorld(cw.x + cw.w / 2, cw.y);
                Prim(PrimitiveType.Cube, "Deck", pivot, new Vector3(0, -0.04f, 0), new Vector3(cw.w / 100f, 0.08f, 1.0f), cw.rotting ? rustMat : catwalkMat);
                Prim(PrimitiveType.Cube, "Rail", pivot, new Vector3(0, 0.22f, 0.45f), new Vector3(cw.w / 100f, 0.03f, 0.03f), cw.rotting ? rustMat : catwalkMat);
                catwalkObjs.Add((pivot, cw));
            }

            foreach (var lift in sim.lifts)
            {
                var t = new GameObject("Freight Lift").transform;
                t.SetParent(props, false);
                Prim(PrimitiveType.Cube, "Deck", t, new Vector3(0, -0.06f, 0), new Vector3(lift.w / 100f, 0.12f, 1.1f), darkSteelMat);
                Prim(PrimitiveType.Cube, "Cage L", t, new Vector3(-lift.w / 200f + 0.03f, 0.35f, 0.45f), new Vector3(0.04f, 0.7f, 0.04f), darkSteelMat);
                Prim(PrimitiveType.Cube, "Cage R", t, new Vector3(lift.w / 200f - 0.03f, 0.35f, 0.45f), new Vector3(0.04f, 0.7f, 0.04f), darkSteelMat);
                Prim(PrimitiveType.Cube, "Cage Top", t, new Vector3(0, 0.7f, 0.45f), new Vector3(lift.w / 100f, 0.04f, 0.04f), darkSteelMat);
                var beacon = Prim(PrimitiveType.Sphere, "Beacon", t, new Vector3(lift.w / 200f - 0.03f, 0.76f, 0.45f), Vector3.one * 0.07f, beaconMat).GetComponent<Renderer>();
                // cable up to the roof
                float top = Mathf.Min(lift.def.y0, lift.def.y1);
                Prim(PrimitiveType.Cylinder, "Cable", props, RivetSpace.ToWorld(lift.x + lift.w / 2, top / 2, 0.45f), new Vector3(0.015f, top / 200f, 0.015f), darkSteelMat);
                liftObjs.Add((t, lift, beacon));
            }

            foreach (var a in def.toxic)
            {
                float x0 = a.x, x1 = a.y, surf = a.z;
                Prim(PrimitiveType.Cube, "Acid", props, RivetSpace.ToWorld((x0 + x1) / 2, (surf + 700) / 2), new Vector3((x1 - x0) / 100f, (700 - surf) / 100f, LevelBuilder.Depth), acidMat);
                var l = new GameObject("Acid Glow").AddComponent<Light>();
                l.transform.SetParent(props, false); l.transform.localPosition = RivetSpace.ToWorld((x0 + x1) / 2, surf - 40, -0.6f);
                l.type = LightType.Point; l.range = Mathf.Clamp((x1 - x0) / 100f, 2f, 8f); l.intensity = 2.5f; l.color = new Color(0.4f, 1f, 0.3f);
            }

            if (sim.chains.Count > 0)
            {
                // roof truss the chains hang from (Rivet bonks on it, see RivetSim roof clamp)
                float beamY = def.roof + 40;
                Prim(PrimitiveType.Cube, "Roof Truss", props, RivetSpace.ToWorld(def.xMax / 2, beamY - 10), new Vector3(def.xMax / 100f + 6, 0.2f, 0.4f), darkSteelMat);
            }
            // in shafts, chains hang mid-air: give each one a short beam unless a gantry already holds it
            if (def.vertical)
                foreach (var ch in sim.chains)
                {
                    bool underGantry = sim.catwalks.Exists(c => Mathf.Abs(c.y - ch.ay) < 30 && ch.x > c.x && ch.x < c.x + c.w);
                    if (!underGantry && ch.ay > def.roof + 60)
                        Prim(PrimitiveType.Cube, "Chain Beam", props, RivetSpace.ToWorld(ch.x, ch.ay - 12), new Vector3(0.92f, 0.12f, 0.5f), darkSteelMat);
                }
            foreach (var ch in sim.chains)
            {
                var pivot = new GameObject("Chain").transform;
                pivot.SetParent(props, false);
                pivot.localPosition = RivetSpace.ToWorld(ch.x, ch.ay);
                var link = Prim(PrimitiveType.Cylinder, "Links", pivot, Vector3.zero, Vector3.one, chainMat).transform;
                var hook = Prim(PrimitiveType.Sphere, "Hook", pivot, Vector3.zero, Vector3.one * 0.12f, hookMat).transform;
                chainObjs.Add((pivot, link, hook, ch));
            }

            foreach (var b in def.barrels)
                Prim(PrimitiveType.Cylinder, "Barrel", props, RivetSpace.ToWorld(b.x, b.y - 26, 0.45f), new Vector3(0.36f, 0.26f, 0.36f), barrelMat);

            foreach (var lp in def.lamps)
            {
                var l = new GameObject("Hanging Lamp").AddComponent<Light>();
                l.transform.SetParent(props, false); l.transform.localPosition = RivetSpace.ToWorld(lp.x, lp.y, -0.3f);
                l.type = LightType.Point; l.range = 6; l.intensity = 3; l.color = new Color(1f, 0.85f, 0.6f);
            }
        }

        void BuildRivet()
        {
            rivetRoot = new GameObject("Rivet").transform; rivetRoot.SetParent(levelRoot.transform, false);
            if (rivetModel && BuildRivetFromModel()) { AddCoreLight(); return; }
            rivetBody = Prim(PrimitiveType.Sphere, "Body", rivetRoot, Vector3.zero, Vector3.one * 0.36f, steelMat).transform;
            // eight rivets around the rim so the roll reads
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4;
                Prim(PrimitiveType.Sphere, "Rivet Head", rivetBody, new Vector3(Mathf.Cos(a) * 0.42f, Mathf.Sin(a) * 0.42f, -0.12f), Vector3.one * 0.08f, darkSteelMat);
            }
            // core stays facing the camera like an eye
            rivetCore = Prim(PrimitiveType.Sphere, "Core", rivetRoot, new Vector3(0, 0, -0.16f), Vector3.one * 0.12f, coreMat).transform;
            AddCoreLight();
        }

        // The model's body rolls with the sim; its core is re-parented to the root so the eye never turns.
        bool BuildRivetFromModel()
        {
            var model = Instantiate(rivetModel, rivetRoot, false);
            model.name = "Rivet Model";
            var body = model.transform.Find("Rivet_Body");
            var core = model.transform.Find("Rivet_Core");
            if (!body || !core) { Debug.LogWarning("RIVET: model is missing Rivet_Body or Rivet_Core; using primitives."); Destroy(model); return false; }

            rivetBody = body;
            rivetCore = core;
            core.SetParent(rivetRoot, true);
            // instance the glowing core material so its emission can follow Rivet's power
            var mr = core.GetComponent<MeshRenderer>();
            var mats = mr.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] && mats[i].name.StartsWith("Rivet_Core") && !mats[i].name.Contains("Rim"))
                {
                    coreMat = new Material(mats[i]);
                    coreMat.EnableKeyword("_EMISSION");
                    mats[i] = coreMat;
                }
            mr.sharedMaterials = mats;
            bodyBaseScale = 1f;
            return true;
        }

        float bodyBaseScale = 0.36f;

        void AddCoreLight()
        {
            magnetRing = new GameObject("Magnet Field").transform;
            magnetRing.SetParent(rivetRoot, false);
            magnetRing.localPosition = new Vector3(0, 0, -0.05f);
            magnetRing.gameObject.AddComponent<MeshFilter>().sharedMesh = RingMesh(0.22f, 0.26f, 48);
            magnetRing.gameObject.AddComponent<MeshRenderer>().sharedMaterial = magnetMat;
            magnetLight = new GameObject("Magnet Light").AddComponent<Light>();
            magnetLight.transform.SetParent(rivetRoot, false); magnetLight.transform.localPosition = new Vector3(0, 0, -0.5f);
            magnetLight.type = LightType.Point; magnetLight.range = 2f; magnetLight.intensity = 2f; magnetLight.color = new Color(0.65f, 0.55f, 1f);
            rivetLight = new GameObject("Core Light").AddComponent<Light>();
            rivetLight.transform.SetParent(rivetRoot, false); rivetLight.transform.localPosition = new Vector3(0, 0, -0.6f);
            rivetLight.type = LightType.Point; rivetLight.color = new Color(1f, 0.7f, 0.4f);
        }

        // Flat annulus facing the camera (-Z).
        static Mesh RingMesh(float inner, float outer, int segments)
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
            var m = new Mesh { name = "Ring", vertices = verts, triangles = tris };
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        void SetupCameraAndLights()
        {
            cam = Camera.main;
            if (!cam) { cam = new GameObject("Main Camera").AddComponent<Camera>(); cam.tag = "MainCamera"; }
            cam.orthographic = false; cam.fieldOfView = 30;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.04f, 0.045f, 0.05f);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 100;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.17f, 0.18f);
            foreach (var l in FindObjectsByType<Light>())
                if (l.type == LightType.Directional) { l.intensity = 0.6f; l.color = new Color(0.75f, 0.85f, 0.8f); l.transform.rotation = Quaternion.Euler(50, -20, 0); }

            // backdrop wall so the space reads as a warehouse
            // back wall from below the floor up past the roof (shafts are tall)
            float topPx = Mathf.Min(-450, sim.level.roof - 500), botPx = 950;
            Prim(PrimitiveType.Quad, "Back Wall", levelRoot.transform,
                new Vector3(sim.level.xMax / 200f, -(topPx + botPx) / 200f, 3f),
                new Vector3(sim.level.xMax / 100f + 20, (botPx - topPx) / 100f, 1), Mat(new Color(0.14f, 0.14f, 0.15f), 0, 0.1f));
        }

        // ---------------- loop ----------------
        void Update()
        {
            var kb = Keyboard.current; var pad = Gamepad.current;
            int move = 0;
            bool left = (kb != null && (kb.leftArrowKey.isPressed || kb.aKey.isPressed)) || (pad != null && (pad.dpad.left.isPressed || pad.leftStick.x.ReadValue() < -0.4f));
            bool right = (kb != null && (kb.rightArrowKey.isPressed || kb.dKey.isPressed)) || (pad != null && (pad.dpad.right.isPressed || pad.leftStick.x.ReadValue() > 0.4f));
            if (right) move++; if (left) move--;
            bool upKey = kb != null && (kb.upArrowKey.isPressed || kb.wKey.isPressed);
            bool up = upKey || (pad != null && (pad.dpad.up.isPressed || pad.leftStick.y.ReadValue() > 0.5f));
            bool down = (kb != null && (kb.downArrowKey.isPressed || kb.sKey.isPressed)) || (pad != null && (pad.dpad.down.isPressed || pad.leftStick.y.ReadValue() < -0.5f));
            bool jumpKey = kb != null && (kb.spaceKey.isPressed || kb.zKey.isPressed);
            bool jumpKeyDown = kb != null && (kb.spaceKey.wasPressedThisFrame || kb.zKey.wasPressedThisFrame);
            bool upKeyDown = kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame);
            bool padADown = pad != null && pad.buttonSouth.wasPressedThisFrame;
            bool magKey = kb != null && (kb.xKey.isPressed || kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            bool magDown = (kb != null && (kb.xKey.wasPressedThisFrame || kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame)) || (pad != null && pad.buttonWest.wasPressedThisFrame);
            bool jumpDown = jumpKeyDown || upKeyDown || padADown;

            // temporary level select until the title screen exists
            if (kb != null)
                for (int n = 0; n < Levels.Count; n++)
                    if (kb[Key.Digit1 + n].wasPressedThisFrame) { SelectLevel(n); return; }

            if (levelDone)
            {
                if (jumpDown || (kb != null && kb.enterKey.wasPressedThisFrame))
                {
                    if (levelIndex + 1 < Levels.Count) LoadLevel(levelIndex + 1, sim.wallet);
                    else LoadLevel(0, 0);
                }
                return;
            }
            if ((kb != null && kb.rKey.wasPressedThisFrame) || (pad != null && pad.selectButton.wasPressedThisFrame)) sim.Restart();
            if (jumpKeyDown) sim.PressJump(JumpSource.Key);
            if (upKeyDown) sim.PressJump(JumpSource.Up);
            if (padADown) sim.PressJump(JumpSource.PadA);
            if (magDown) sim.PressMagnet();

            acc = Mathf.Min(acc + Time.deltaTime, 0.25f);
            var inp = new SimInput
            {
                move = move, climb = (down ? 1 : 0) - (up ? 1 : 0),
                jumpHeld = jumpKey, upHeld = upKey, padAHeld = pad != null && pad.buttonSouth.isPressed,
                magKeyHeld = magKey, padXHeld = pad != null && pad.buttonWest.isPressed,
            };
            while (acc >= RivetSim.STEP)
            {
                prevX = sim.x; prevY = sim.y;
                sim.Step(RivetSim.STEP, inp);
                acc -= RivetSim.STEP;
            }
            HandleEvents();
            UpdateCamera(Time.deltaTime);
            UpdateVisuals();
        }

        void HandleEvents()
        {
            foreach (var e in sim.events)
            {
                switch (e)
                {
                    case SimEvent.HardLand: shake = 6; break;
                    case SimEvent.ExitStart: shake = 5; break;
                    case SimEvent.SkillUnlocked: shake = 4; RevealAfterChargingSigns(); break;
                    case SimEvent.LevelDone: levelDone = true; break;
                }
            }
            sim.events.Clear();
        }

        void RevealAfterChargingSigns()
        {
            foreach (Transform t in levelRoot.GetComponentsInChildren<Transform>(true))
                if (t.name == "Sign (after charging)") t.gameObject.SetActive(true);
        }

        void UpdateCamera(float dt)
        {
            var L = sim.level;
            float look = Mathf.Clamp(sim.vx * 0.35f, -140, 140);
            // vertical shafts centre Rivet and look ahead in the direction of falling, clamped roof to floor
            float tx = L.vertical ? Mathf.Clamp(sim.x - W * 0.5f, -140, L.xMax - W) : Mathf.Clamp(sim.x - W * 0.42f + look, -140, L.xMax - W);
            float ty = L.vertical ? Mathf.Clamp(sim.y - H * 0.58f + Mathf.Clamp(sim.vy * 0.12f, -60, 90), L.roof - 60, 40) : Mathf.Clamp(sim.y - 420, L.camMin, 300);
            camX = Mathf.Lerp(camX, tx, 1 - Mathf.Exp(-dt * 5));
            camY = Mathf.Lerp(camY, ty, 1 - Mathf.Exp(-dt * 4));
            shake = Mathf.Max(0, shake - dt * 20);
            float sx = (Random.value - 0.5f) * shake * 2, sy = (Random.value - 0.5f) * shake * 2;
            float dist = (H / 2 / RivetSpace.PxPerUnit) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            cam.transform.position = RivetSpace.ToWorld(camX + W / 2 + sx, camY + H / 2 + sy, -dist);
            cam.transform.rotation = Quaternion.identity;
        }

        void UpdateVisuals()
        {
            float t = acc / RivetSim.STEP;
            float x = Mathf.Lerp(prevX, sim.x, t), y = Mathf.Lerp(prevY, sim.y, t);
            rivetRoot.gameObject.SetActive(!sim.gone);
            rivetRoot.localPosition = RivetSpace.ToWorld(x, y);
            float sq = sim.squash * 0.18f;
            rivetBody.localScale = new Vector3(bodyBaseScale * (1 + sq), bodyBaseScale * (1 - sq), bodyBaseScale);
            rivetBody.localRotation = Quaternion.Euler(0, 0, -sim.angle * Mathf.Rad2Deg);

            float pw = sim.power;
            var coreCol = sim.exiting > 0 ? new Color(0.4f, 1f, 0.55f) : new Color(1f, 0.55f, 0.2f);
            coreMat.SetColor("_EmissionColor", coreCol * Mathf.Lerp(0.6f, 6f, Mathf.Clamp01(pw / 1.6f)));
            rivetLight.color = sim.exiting > 0 ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.7f, 0.4f);
            rivetLight.intensity = 1.5f + pw * 4f;
            rivetLight.range = 1.5f + pw * 2.5f;

            for (int i = 0; i < orbObjs.Count; i++)
            {
                bool got = sim.orbs[i].got;
                if (orbObjs[i].activeSelf == got) orbObjs[i].SetActive(!got);
                if (!got) orbObjs[i].transform.localRotation = Quaternion.Euler(90, Time.time * 60 + i * 30, 0);
            }
            for (int i = 0; i < checkpointObjs.Count; i++)
            {
                bool on = sim.checkpoints[i].active;
                checkpointObjs[i].lamp.sharedMaterial = on ? amberMat : amberOffMat;
                checkpointObjs[i].light.intensity = on ? 2f : 0f;
            }
            foreach (var (pivot, link, hook, ch) in chainObjs)
            {
                // the held chain is drawn to Rivet; free chains show their full length to the hook
                float len = ch == sim.chain ? ch.d : ch.len;
                pivot.localRotation = Quaternion.Euler(0, 0, ch.theta * Mathf.Rad2Deg);
                link.localPosition = new Vector3(0, -len / 200f, 0);
                link.localScale = new Vector3(0.025f, len / 200f, 0.025f);
                hook.localPosition = new Vector3(0, -ch.len / 100f, 0);
            }
            bool magnetized = sim.MagnetOn || sim.chain != null;
            magnetRing.gameObject.SetActive(magnetized);
            magnetLight.enabled = magnetized;
            if (magnetized) magnetRing.localScale = Vector3.one * (1 + 0.06f * Mathf.Sin(Time.time * 20));

            foreach (var (cwT, cw) in catwalkObjs)
            {
                bool visible = cw.state != RivetSim.CatwalkState.Gone;
                if (cwT.gameObject.activeSelf != visible) cwT.gameObject.SetActive(visible);
                float shakeX = cw.state == RivetSim.CatwalkState.Shaking ? Mathf.Sin(Time.time * 70) * 1.5f : 0;
                cwT.localPosition = RivetSpace.ToWorld(cw.x + cw.w / 2 + shakeX, cw.y + cw.dy);
                cwT.localRotation = Quaternion.Euler(0, 0, -cw.rot * Mathf.Rad2Deg);
            }
            foreach (var (liftT, lift, beacon) in liftObjs)
            {
                float ly = Mathf.Lerp(lift.prevY, lift.y, t);
                liftT.localPosition = RivetSpace.ToWorld(lift.x + lift.w / 2, ly);
                // sinking lifts strobe red while descending; others blink amber
                bool sinkingDown = lift.Dips && lift.dy > 0;
                bool on = sinkingDown ? (Time.time * 8 % 1) < 0.5f : (Time.time * 1.5f % 1) < 0.6f;
                beacon.sharedMaterial = sinkingDown ? beaconRedMat : beaconMat;
                beacon.enabled = on;
            }
            if (bayPlate && sim.level.cubby != null)
                bayPlate.color = sim.cubbyUsed ? new Color(1f, 0.7f, 0.3f) : sim.wallet >= sim.level.cubby.cost ? new Color(0.4f, 1f, 0.5f) : new Color(1f, 0.35f, 0.3f);
            var exitCol = sim.ExitLocked ? new Color(1f, 0.3f, 0.25f, 0.35f) : new Color(0.4f, 1f, 0.6f, 0.35f);
            exitMat.color = exitCol;
            exitMat.SetColor("_EmissionColor", new Color(exitCol.r, exitCol.g, exitCol.b) * 2f);
        }

        // Height meter on the right edge for shafts: progress from the floor (y 460) to the exit, with checkpoint ticks.
        void DrawHeightMeter()
        {
            float top = sim.level.exit.y;
            float Frac(float y) => Mathf.Clamp01((460 - y) / (460 - top));
            float s = Screen.height / H;
            float x = Screen.width - 22 * s, y0 = Screen.height - 70 * s, y1 = 90 * s;
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, 0.25f);
            GUI.DrawTexture(new Rect(x - 2 * s, y1, 4 * s, y0 - y1), Texture2D.whiteTexture);
            foreach (var c in sim.checkpoints)
            {
                float ty = Mathf.Lerp(y0, y1, Frac(c.pos.y));
                GUI.color = c.active ? new Color(1f, 0.75f, 0.43f) : new Color(1, 1, 1, 0.4f);
                GUI.DrawTexture(new Rect(x - 7 * s, ty - 1.5f * s, 14 * s, 3 * s), Texture2D.whiteTexture);
            }
            GUI.color = new Color(0.43f, 1f, 0.63f);
            GUI.DrawTexture(new Rect(x - 7 * s, y1 - 2 * s, 14 * s, 4 * s), Texture2D.whiteTexture);
            float py = Mathf.Lerp(y0, y1, Frac(sim.y));
            GUI.color = new Color(1f, 0.6f, 0.25f);
            GUI.DrawTexture(new Rect(x - 5 * s, py - 5 * s, 10 * s, 10 * s), Texture2D.whiteTexture);
            GUI.color = old;
        }

        // ---------------- temporary HUD ----------------
        GUIStyle big, small;

        void OnGUI()
        {
            if (sim == null) return;
            big ??= new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            small ??= new GUIStyle(GUI.skin.label) { fontSize = 18 };
            big.normal.textColor = new Color(1f, 0.8f, 0.4f);
            small.normal.textColor = new Color(0.9f, 0.85f, 0.75f);

            GUI.Label(new Rect(16, 12, 600, 28), $"Level {levelIndex + 1}: {sim.level.name}", small);
            GUI.Label(new Rect(16, 38, 300, 28), $"⬢ Orbs: {sim.wallet}", small);
            if (!sim.canJump) GUI.Label(new Rect(16, 64, 300, 28), "Jump: offline", small);

            if (sim.level.vertical) DrawHeightMeter();

            var mid = new Rect(0, Screen.height * 0.25f, Screen.width, 50);
            if (sim.bayMsg > 0 && sim.level.cubby != null)
                GUI.Label(mid, $"NOT ENOUGH ORBS  ({sim.wallet} / {sim.level.cubby.cost})", big);
            else if (sim.infuse > 0)
                GUI.Label(mid, "CHARGING...", big);
            else if (sim.skillMsg > 0)
                GUI.Label(mid, sim.skillName switch
                {
                    "jump" => "JUMP ONLINE  —  Space / Up / W / (A)",
                    "magnet" => "MAGNETISM ONLINE  —  X / Shift / (X) in mid-air",
                    "double" => "DOUBLE JUMP ONLINE  —  jump again in mid-air",
                    _ => $"{sim.skillName.ToUpper()} ONLINE",
                }, big);

            if (levelDone)
            {
                var r = new Rect(Screen.width / 2 - 220, Screen.height / 2 - 110, 440, 220);
                GUI.Box(r, GUIContent.none);
                GUI.Label(new Rect(r.x, r.y + 20, r.width, 40), "CLEARED", big);
                GUI.Label(new Rect(r.x + 40, r.y + 80, r.width, 28), $"Time  {sim.runTime:0.00} s", small);
                GUI.Label(new Rect(r.x + 40, r.y + 106, r.width, 28), $"Orbs carried  {sim.wallet}", small);
                GUI.Label(new Rect(r.x + 40, r.y + 132, r.width, 28), $"Falls  {sim.deaths}", small);
                GUI.Label(new Rect(r.x + 40, r.y + 172, r.width, 28), "Press Jump or Enter to replay", small);
            }
        }
    }
}
