using System.Collections.Generic;
using Rivet.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Rivet.Game
{
    // The warehouse is dark (spec section 10): near-black ambient, and every light comes from a source in the
    // level - skylight beams, hanging lamps, acid, Rivet's own core. Skylights and lamps cast soft shadows (at most
    // MaxShadowed per level, skylights first). The colour grade (ACES, split toning, bloom with lens dirt, grain) is the
    // tunable asset Resources/RivetLevelVolume (menu RIVET/Reset Level Grade Profile). Built per level under the level root.
    public class LevelLighting : MonoBehaviour
    {
        static readonly Color Skylight = new(0.82f, 0.95f, 0.86f);
        static readonly Color LampColor = new(1f, 0.8f, 0.52f);

        class Beam { public Light spot; public Material mat, pool; public float baseIntensity, baseAlpha, poolAlpha, seed; }
        class Lamp { public Light light, cone; public Transform shade; public float baseIntensity, coneIntensity, seed; }

        const int MaxShadowed = 8;   // shadow-casting lights per level (performance budget)
        int shadowed;

        readonly List<Beam> beams = new();
        readonly List<Lamp> lamps = new();

        static Material beamTemplate, moteTemplate;

        LevelLook look;

        // Acid and toxic waste sit on their own rendering layer: the skylights and lamps (the shadow casters) skip it, so
        // no shadow or window pattern ever lands on an acid pool; it glows on its own.
        public const uint AcidLayer = 1u << 3;

        public static LevelLighting Build(LevelDef def, Transform parent, GameObject lampModel, LevelLook look = null)
        {
            var go = new GameObject("Lighting");
            go.transform.SetParent(parent, false);
            var lighting = go.AddComponent<LevelLighting>();
            lighting.look = look ?? new LevelLook();

            RenderSettings.ambientMode = AmbientMode.Flat;
            LevelLighting.SetAmbient(new Color(0.03f, 0.032f, 0.036f) * lighting.look.ambientScale);
            RenderSettings.fog = false;
            foreach (var l in FindObjectsByType<Light>())
                if (l.type == LightType.Directional) l.enabled = false;

            lighting.BuildPostProcessing();
            lighting.BuildKeyLight(def);   // first, so it gets the shadow budget
            lighting.BuildSkylights(def);
            lighting.BuildLamps(def, lampModel);
            lighting.BuildAcidGlow(def);
            lighting.look.AddGradeVolume(go);
            lighting.look.AddSignatureLights(def, go.transform);
            return lighting;
        }

        // URP lights objects from the ambient probe, which isn't refreshed when ambientLight changes at runtime,
        // so set both.
        public static void SetAmbient(Color c)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = c;
            var sh = new SphericalHarmonicsL2(); sh.AddAmbientLight(c);
            RenderSettings.ambientProbe = sh;
        }

        void BuildPostProcessing()
        {
            var vol = gameObject.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 10;
            var graded = Resources.Load<VolumeProfile>("RivetLevelVolume");
            if (graded) { vol.sharedProfile = graded; return; }
            // fallback when the asset is missing: the original bloom + vignette look
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.9f); bloom.intensity.Override(1.1f); bloom.scatter.Override(0.7f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.38f); vignette.smoothness.Override(0.45f);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            vol.sharedProfile = profile;
        }

        // ---------- key light: one motivated source per level, the level's recognisable light (key-light preview v1) ----------
        // DockShaft: warm sodium light slanting in from a high roller door. Pendant: one big work lamp with a hard cone.
        // RoofBreach: a wide, cold shaft through a collapsed roof, thick with dust. Each is a visible lit-air volume plus a
        // shadow-casting spot, so girders and catwalks cut it.
        void BuildKeyLight(LevelDef def)
        {
            if (look.key == LevelLook.KeyKind.None || def.vertical) return;
            float x = look.keyX, top = def.roof, bottom = 860;
            Color col; float w0, w1, lean, spotAngle, intensity, headY = top;
            switch (look.key)
            {
                case LevelLook.KeyKind.DockShaft: col = new Color(1f, 0.7f, 0.38f); w0 = 150; w1 = 520; lean = -150; spotAngle = 44; intensity = 120; break;
                case LevelLook.KeyKind.Pendant:   col = new Color(1f, 0.86f, 0.6f); w0 = 50; w1 = 380; lean = 0; spotAngle = 52; intensity = 100; headY = top + 150; break;
                case LevelLook.KeyKind.GantryFlood: col = new Color(0.78f, 1f, 0.86f); w0 = 60; w1 = 330; lean = 40; spotAngle = 40; intensity = 130; headY = top + 120; break;
                case LevelLook.KeyKind.WindowShaft: col = new Color(0.82f, 0.9f, 1f); w0 = 120; w1 = 380; lean = -170; spotAngle = 34; intensity = 95; break;
                case LevelLook.KeyKind.VatLamp:     col = new Color(0.8f, 1f, 0.45f); w0 = 90; w1 = 440; lean = 0; spotAngle = 38; intensity = 95; headY = top + 170; break;
                case LevelLook.KeyKind.PipeSpill:   col = new Color(0.5f, 1f, 0.55f); w0 = 70; w1 = 300; lean = 30; spotAngle = 36; intensity = 120; break;
                case LevelLook.KeyKind.CollapseShaft: col = new Color(0.72f, 0.95f, 0.9f); w0 = 220; w1 = 600; lean = -120; spotAngle = 50; intensity = 95; break;
                default:                          col = new Color(0.62f, 0.8f, 1f); w0 = 260; w1 = 620; lean = 90; spotAngle = 48; intensity = 80; break;
            }
            float h = bottom - headY;
            var root = new GameObject("Key Light (" + look.key + ")").transform; root.SetParent(transform, false);

            // the volume: a trapezoid in the XY plane, leaning by `lean` px over its height (object space, see RivetLightCone)
            var vol = new GameObject("Key Volume"); vol.transform.SetParent(root, false);
            vol.transform.localPosition = RivetSpace.ToWorld(x, headY, 0.9f);
            vol.transform.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(lean, h) * Mathf.Rad2Deg);
            float wh0 = w0 / 100f, wh1 = w1 / 100f, hh = h / 100f;
            var mesh = new Mesh { name = "Key Volume" };
            mesh.vertices = new[] { new Vector3(-wh0 / 2, 0, 0), new Vector3(wh0 / 2, 0, 0), new Vector3(wh1 / 2, -hh, 0), new Vector3(-wh1 / 2, -hh, 0) };
            mesh.uv = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 }; mesh.RecalculateBounds();
            vol.AddComponent<MeshFilter>().sharedMesh = mesh;
            var m = new Material(Resources.Load<Shader>("RivetShaders/RivetLightCone")) { name = "Key Volume" };
            m.SetColor("_Color", col); m.SetFloat("_Intensity", look.key == LevelLook.KeyKind.RoofBreach ? 0.2f : 0.34f); m.SetFloat("_NoiseAmount", 0.45f); m.SetFloat("_EdgeSoft", 0.6f);
            m.SetFloat("_W0", wh0); m.SetFloat("_W1", wh1); m.SetFloat("_H", hh);
            m.SetTexture("_NoiseTex", KeyNoise()); m.SetTextureScale("_NoiseTex", new Vector2(0.45f, 0.3f));
            vol.AddComponent<MeshRenderer>().sharedMaterial = m;

            // the light: a spot down the same axis
            var spot = new GameObject("Key Spot").AddComponent<Light>(); spot.transform.SetParent(root, false);
            spot.transform.localPosition = RivetSpace.ToWorld(x, headY + 30, -1.4f);
            spot.transform.rotation = Quaternion.LookRotation(RivetSpace.ToWorld(x + lean, bottom, 0.2f) - spot.transform.localPosition);
            spot.type = LightType.Spot; spot.spotAngle = spotAngle; spot.innerSpotAngle = spotAngle * 0.4f;
            spot.range = h / 100f + 3; spot.color = col; spot.intensity = intensity;
            spot.GetUniversalAdditionalLightData().renderingLayers = ~AcidLayer;
            Shadows(spot, 0.85f, UnityEngine.Rendering.LightShadowResolution.High);

            // a soft pool where it lands
            float floorY = LevelDressing.TopBelow(def, x + lean * 0.8f, headY + 60);
            if (floorY < bottom)
            {
                float fx = x + lean * (floorY - headY) / h;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
                q.name = "Key Pool"; q.transform.SetParent(root, false);
                q.transform.localPosition = RivetSpace.ToWorld(fx, floorY, 0.1f) + new Vector3(0, 0.008f, 0);
                q.transform.localRotation = Quaternion.Euler(90, 0, 0);
                q.transform.localScale = new Vector3(w1 * 0.8f / 100f, 1.8f, 1);
                var pm = LevelEffects.Additive(); pm.SetColor("_BaseColor", new Color(col.r, col.g, col.b, 0.2f));
                q.GetComponent<Renderer>().sharedMaterial = pm; q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // the fixture: the pendant's lamp head, or the dock door's / breach's glowing opening at the roof
            var headPos = RivetSpace.ToWorld(x, headY, 0.3f);
            bool pendant = look.key == LevelLook.KeyKind.Pendant || look.key == LevelLook.KeyKind.GantryFlood || look.key == LevelLook.KeyKind.VatLamp;
            var head = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(head.GetComponent<Collider>());
            head.name = "Key Source"; head.transform.SetParent(root, false); head.transform.localPosition = headPos;
            head.transform.localScale = pendant ? new Vector3(1.4f, 1.4f, 1) : new Vector3(w0 / 100f * 1.4f, 0.9f, 1);
            var hm = LevelEffects.Additive(); hm.SetColor("_BaseColor", new Color(col.r, col.g, col.b, pendant ? 0.75f : 0.35f));
            head.GetComponent<Renderer>().sharedMaterial = hm; head.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (pendant)
            {
                var cord = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(cord.GetComponent<Collider>());
                cord.name = "Key Cord"; cord.transform.SetParent(root, false);
                float cl = (headY - top) / 100f + 0.2f;
                cord.transform.localPosition = RivetSpace.ToWorld(x, top - 20, 0.3f) + new Vector3(0, -cl / 2, 0); cord.transform.localScale = new Vector3(0.02f, cl / 2, 0.02f);
                cord.GetComponent<Renderer>().sharedMaterial = DarkMat();
                var shade = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(shade.GetComponent<Collider>());
                shade.name = "Key Shade"; shade.transform.SetParent(root, false); shade.transform.localPosition = headPos + new Vector3(0, 0.12f, 0.05f);
                shade.transform.localScale = new Vector3(0.7f, 0.3f, 0.7f); shade.GetComponent<Renderer>().sharedMaterial = DarkMat();
            }
        }

        static Texture2D keyNoise;
        static Texture2D KeyNoise()
        {
            if (keyNoise) return keyNoise;
            const int n = 128, g = 8;
            var rng = new System.Random(11);
            var lat = new float[g, g];
            for (int y = 0; y < g; y++) for (int x = 0; x < g; x++) lat[x, y] = (float)rng.NextDouble();
            keyNoise = new Texture2D(n, n, TextureFormat.Alpha8, false) { wrapMode = TextureWrapMode.Repeat, name = "Key Noise" };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float fx = x * g / (float)n, fy = y * g / (float)n;
                    int x0 = (int)fx, y0 = (int)fy; float tx = Mathf.SmoothStep(0, 1, fx - x0), ty = Mathf.SmoothStep(0, 1, fy - y0);
                    float v = Mathf.Lerp(Mathf.Lerp(lat[x0, y0], lat[(x0 + 1) % g, y0], tx), Mathf.Lerp(lat[x0, (y0 + 1) % g], lat[(x0 + 1) % g, (y0 + 1) % g], tx), ty);
                    keyNoise.SetPixel(x, y, new Color(1, 1, 1, 0.35f + 0.65f * v));
                }
            keyNoise.Apply();
            return keyNoise;
        }

        // ---------- skylights: a slanted shaft of pale light from a broken or grimy roof window ----------
        void BuildSkylights(LevelDef def)
        {
            const float w = 110, skew = 120;
            float top = def.roof;                     // skylights sit in the roof
            float bottom = def.vertical ? 460 : 860;
            for (int k = 0; k < def.skylights.Count; k++)
            {
                var s = def.skylights[k];
                if (look.thinSkylights && (k * 3 + 1) % 5 > 2) continue;   // uneven gaps: the dark between beams is the point (warehouse lighting plan)
                bool broken = s.y != 0;
                float x = s.x;

                // visible shaft: additive trapezoid from the roof to the floor, leaning by `skew`
                var beamGo = new GameObject(broken ? "Skylight Beam (broken)" : "Skylight Beam");
                beamGo.transform.SetParent(transform, false);
                beamGo.transform.localPosition = new Vector3(0, 0, 0.9f);
                var mesh = new Mesh { name = "Beam" };
                Vector3 V(float px, float py) => RivetSpace.ToWorld(px, py);
                mesh.vertices = new[] { V(x - w / 2, top), V(x + w / 2, top), V(x + skew + w * 0.8f, bottom), V(x + skew - w * 0.8f, bottom) };
                // the fade toward the floor is in the vertex colours; the texture carries the shaft's structure
                // (feathered sides, mullion streaks, slow drifting grime) and scrolls along it
                mesh.colors = new[] { Color.white, Color.white, new Color(1, 1, 1, 0), new Color(1, 1, 1, 0) };
                float len = (bottom - top) / 100f;
                mesh.uv = new[] { new Vector2(0, len / 3), new Vector2(1, len / 3), new Vector2(1, 0), new Vector2(0, 0) };
                mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                mesh.RecalculateBounds();
                beamGo.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mat = new Material(ShaftTemplate());
                float alpha = broken ? 0.16f : 0.09f;
                mat.SetColor("_BaseColor", new Color(Skylight.r, Skylight.g, Skylight.b, alpha));
                beamGo.AddComponent<MeshRenderer>().sharedMaterial = mat;

                // the light itself: a spot from the window down along the shaft
                var spot = new GameObject("Skylight").AddComponent<Light>();
                spot.transform.SetParent(transform, false);
                // just under the roof slab, or the (now shadow-casting) roof would block its own window
                spot.transform.localPosition = RivetSpace.ToWorld(x + skew * 0.1f, top + 45, -1.4f);
                var target = RivetSpace.ToWorld(x + skew, bottom, 0.2f);
                spot.transform.rotation = Quaternion.LookRotation(target - spot.transform.localPosition);
                spot.type = LightType.Spot; spot.spotAngle = 26; spot.innerSpotAngle = 10;
                spot.GetUniversalAdditionalLightData().renderingLayers = ~AcidLayer;   // never on the acid (Matt: no shadows on it)
                spot.range = (bottom - top) / 100f + 3; spot.color = Skylight;
                // the window's panes projected onto the floor and back wall (two panes out in a broken window)
                spot.cookie = WindowCookie(broken);
                // strong enough to still pool on the floor and wall 6-8 units below the window
                float intensity = (broken ? 60 : 38) * look.skyScale;
                spot.intensity = intensity;
                // the window's light is cut by girders, catwalks and Rivet
                Shadows(spot, 0.85f, UnityEngine.Rendering.LightShadowResolution.High);

                // where the shaft lands: a soft pool of light on the floor
                float floorY = LevelDressing.TopBelow(def, x + skew * 0.8f, top + 60);
                Material pool = null; float poolAlpha = broken ? 0.22f : 0.14f;
                if (floorY < bottom)
                {
                    float fx = x + skew * (floorY - top) / (bottom - top);
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
                    q.name = "Floor Pool"; q.transform.SetParent(transform, false);
                    q.transform.localPosition = RivetSpace.ToWorld(fx, floorY, 0.1f) + new Vector3(0, 0.008f, 0);
                    q.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    q.transform.localScale = new Vector3(w * 2.2f / 100f, 1.5f, 1);
                    pool = LevelEffects.Additive();
                    q.GetComponent<Renderer>().sharedMaterial = pool;
                    q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }

                beams.Add(new Beam { spot = spot, mat = mat, pool = pool, baseIntensity = intensity, baseAlpha = alpha, poolAlpha = poolAlpha, seed = k * 1.7f });
                BuildMotes(beamGo.transform, x, top, bottom, skew, w);
            }
        }

        // Dust motes hanging in a beam: about one per 11 px of beam length (spec section 10).
        void BuildMotes(Transform parent, float x, float top, float bottom, float skew, float w)
        {
            var go = new GameObject("Dust Motes");
            go.transform.SetParent(parent, false);
            float midX = x + skew / 2, midY = (top + bottom) / 2, len = bottom - top;
            go.transform.localPosition = RivetSpace.ToWorld(midX, midY) - new Vector3(0, 0, 0.9f) + new Vector3(0, 0, -0.2f);
            // lean with the shaft: its local up runs from the floor end back up to the window
            go.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(skew, len) * Mathf.Rad2Deg);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.prewarm = true; main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6, 12);
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.018f);
            main.startColor = new Color(1f, 1f, 0.92f, 0.35f);
            main.maxParticles = Mathf.RoundToInt(len / 11f * look.moteScale);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = ps.emission; emission.rateOverTime = main.maxParticles / 9f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(w * 0.7f / 100f, len / 100f, 0.6f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.04f; noise.frequency = 0.25f; noise.scrollSpeed = 0.05f;
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            // all three axes must use the same curve mode
            vel.x = new ParticleSystem.MinMaxCurve(-0.006f, 0.006f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.01f, 0.012f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.002f, 0.002f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                         new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) });
            col.color = grad;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = MoteTemplate();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play();

            // one in ten motes catches the light: bigger, brighter, twinkling
            var glints = Instantiate(go, parent, true); glints.name = "Glints";
            var gp = glints.GetComponent<ParticleSystem>();
            gp.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var gm = gp.main; gm.maxParticles = Mathf.Max(2, main.maxParticles / 10);
            gm.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.035f); gm.startColor = new Color(1f, 1f, 0.95f, 0.8f);
            gm.startLifetime = new ParticleSystem.MinMaxCurve(3, 6);
            var ge = gp.emission; ge.rateOverTime = gm.maxParticles / 4.5f;
            var sol = gp.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.2f), new Keyframe(0.3f, 1), new Keyframe(0.4f, 0.3f), new Keyframe(0.7f, 1), new Keyframe(1, 0)));
            gp.Play();
        }

        // ---------- hanging lamps: sway and flicker ----------
        void BuildLamps(LevelDef def, GameObject lampModel)
        {
            for (int k = 0; k < def.lamps.Count; k++)
            {
                var p = def.lamps[k];
                var pivot = new GameObject("Hanging Lamp").transform;
                pivot.SetParent(transform, false);
                // cord from the roof
                float roofY = def.vertical ? p.y - 120 : def.roof + 40;
                pivot.localPosition = RivetSpace.ToWorld(p.x, roofY, 0.2f);
                float cord = (p.y - roofY) / 100f;
                var cordGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(cordGo.GetComponent<Collider>());
                cordGo.name = "Cord"; cordGo.transform.SetParent(pivot, false);
                cordGo.transform.localPosition = new Vector3(0, -cord / 2, 0); cordGo.transform.localScale = new Vector3(0.012f, cord / 2, 0.012f);
                cordGo.GetComponent<Renderer>().sharedMaterial = DarkMat();

                Transform shade;
                if (lampModel) { shade = Instantiate(lampModel, pivot, false).transform; shade.name = "Lamp"; }
                else
                {
                    var s = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(s.GetComponent<Collider>());
                    s.GetComponent<Renderer>().sharedMaterial = DarkMat(); shade = s.transform; shade.SetParent(pivot, false);
                    shade.localScale = new Vector3(0.22f, 0.1f, 0.22f);
                }
                shade.localPosition = new Vector3(0, -cord, 0);

                var l = new GameObject("Lamp Light").AddComponent<Light>();
                l.transform.SetParent(pivot, false); l.transform.localPosition = new Vector3(0, -cord - 0.12f, -1.4f);
                l.type = LightType.Point; l.range = 6; l.intensity = 4 * look.lampScale; l.color = look.lamp;
                l.GetUniversalAdditionalLightData().renderingLayers = ~AcidLayer;
                // the shade throws a cone down onto the floor and the back wall; it carries the lamp's shadow
                // (a spot shadow is one atlas slice, a point light's is six) and sways with it: free motion
                var cone = new GameObject("Lamp Cone").AddComponent<Light>();
                cone.transform.SetParent(pivot, false); cone.transform.localPosition = new Vector3(0, -cord - 0.1f, -1.4f);
                cone.transform.localRotation = Quaternion.LookRotation(new Vector3(0, -1, 0.55f));
                cone.type = LightType.Spot; cone.spotAngle = 80; cone.innerSpotAngle = 35; cone.range = 9; cone.intensity = 26 * look.lampScale; cone.color = look.lamp;
                cone.GetUniversalAdditionalLightData().renderingLayers = ~AcidLayer;
                Shadows(cone, 0.7f, UnityEngine.Rendering.LightShadowResolution.Medium);
                lamps.Add(new Lamp { light = l, cone = cone, shade = pivot, baseIntensity = 4 * look.lampScale, coneIntensity = 26 * look.lampScale, seed = k * 3.1f + 0.7f });
            }
        }

        // Soft shadows on a light, while the level's shadow budget lasts.
        void Shadows(Light l, float strength, UnityEngine.Rendering.LightShadowResolution res)
        {
            if (shadowed >= MaxShadowed) return;
            shadowed++;
            l.shadows = LightShadows.Soft; l.shadowStrength = strength;
            l.shadowBias = 0.05f; l.shadowNormalBias = 0.4f;
            var data = l.GetComponent<UniversalAdditionalLightData>() ?? l.gameObject.AddComponent<UniversalAdditionalLightData>();
            data.usePipelineSettings = false;
            data.additionalLightsShadowResolutionTier = res == UnityEngine.Rendering.LightShadowResolution.High ? UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh : UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
        }

        void BuildAcidGlow(LevelDef def)
        {
            foreach (var a in def.toxic)
            {
                float x0 = a.x, x1 = a.y, surf = a.z;
                int n = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 420f));
                for (int i = 0; i < n; i++)
                {
                    float x = Mathf.Lerp(x0, x1, (i + 0.5f) / n);
                    var l = new GameObject("Acid Glow").AddComponent<Light>();
                    l.transform.SetParent(transform, false); l.transform.localPosition = RivetSpace.ToWorld(x, surf - 50, -1.3f);
                    l.type = LightType.Point; l.range = 4f * Mathf.Sqrt(look.acidScale); l.intensity = 1.7f * look.acidScale; l.color = new Color(0.45f, 1f, 0.3f); // half of v0.2.7: chains must read against it
                }
            }
        }

        void Update()
        {
            float t = Time.time;
            foreach (var b in beams)
            {
                // slow cloud dimming
                float cloud = 0.65f + 0.35f * Mathf.PerlinNoise(t * 0.07f, b.seed);
                b.spot.intensity = b.baseIntensity * cloud;
                var c = b.mat.GetColor("_BaseColor"); c.a = b.baseAlpha * cloud; b.mat.SetColor("_BaseColor", c);
                b.mat.SetTextureOffset("_BaseMap", new Vector2(0, t * 0.018f + b.seed));
                if (b.pool) b.pool.SetColor("_BaseColor", new Color(Skylight.r, Skylight.g, Skylight.b, b.poolAlpha * cloud));
            }
            foreach (var l in lamps)
            {
                // gentle sway and an occasional flicker
                l.shade.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 0.9f + l.seed) * 4f);
                float n = Mathf.PerlinNoise(t * 9f, l.seed);
                float flicker = n < 0.18f ? 0.25f : 0.9f + 0.1f * n;
                l.light.intensity = l.baseIntensity * flicker;
                if (l.cone) l.cone.intensity = l.coneIntensity * flicker;
            }
        }

        // ---------- materials ----------
        static Material shaftTemplate;
        static Material ShaftTemplate()
        {
            if (shaftTemplate) return shaftTemplate;
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            SetAdditive(m);
            m.SetTexture("_BaseMap", ShaftTexture());
            return shaftTemplate = m;
        }

        // Skylight shaft structure: feathered sides (u, clamped), three faint mullion streaks from the window frame,
        // and soft grime blotches that tile along the shaft (v, repeating) so scrolling v drifts them slowly.
        static Texture2D shaftTexture;
        static Texture2D ShaftTexture()
        {
            if (shaftTexture) return shaftTexture;
            const int w = 64, h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapModeU = TextureWrapMode.Clamp, wrapModeV = TextureWrapMode.Repeat, name = "Shaft" };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (w - 1f), v = y / (float)h;
                    float across = Mathf.Sin(u * Mathf.PI); across *= across;
                    float mull = 1;
                    foreach (float m in new[] { 0.25f, 0.5f, 0.75f }) mull -= 0.35f * Mathf.Exp(-Mathf.Pow((u - m) / 0.025f, 2));
                    // tileable blotches along v (sin sums with whole periods), a little variation across u
                    float g = 0.5f + 0.18f * Mathf.Sin(v * Mathf.PI * 2 * 2 + u * 3) + 0.14f * Mathf.Sin(v * Mathf.PI * 2 * 5 + u * 7 + 1.3f)
                              + 0.1f * Mathf.Sin(v * Mathf.PI * 2 * 9 - u * 11 + 0.4f);
                    float grime = Mathf.Lerp(0.55f, 1.15f, Mathf.Clamp01(g));
                    px[y * w + x] = new Color(1, 1, 1, Mathf.Clamp01(across * mull * grime));
                }
            tex.SetPixels(px); tex.Apply();
            return shaftTexture = tex;
        }

        // Spot cookie: a 4 x 5 grid of panes with black mullions; grimy panes pass 65%, missing panes (broken) 100%.
        static Texture2D cookieWhole, cookieBroken;
        static Texture2D WindowCookie(bool broken)
        {
            if (broken ? cookieBroken : cookieWhole) return broken ? cookieBroken : cookieWhole;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = broken ? "Window Broken" : "Window" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    // window occupies the middle 80%, the cone's edge fades the rest
                    float wu = (u - 0.1f) / 0.8f, wv = (v - 0.1f) / 0.8f;
                    float c = 0;
                    if (wu > 0 && wu < 1 && wv > 0 && wv < 1)
                    {
                        float pu = wu * 4, pv = wv * 5;
                        int cu = (int)pu, cv = (int)pv;
                        float fu = pu - cu, fv = pv - cv;
                        bool mullion = fu < 0.08f || fu > 0.92f || fv < 0.08f || fv > 0.92f;
                        bool missing = broken && ((cu == 1 && cv == 2) || (cu == 2 && cv == 3));
                        c = mullion ? 0.04f : missing ? 1f : 0.62f + 0.06f * ((cu * 7 + cv * 3) % 3);
                    }
                    px[y * n + x] = new Color(c, c, c, c);
                }
            tex.SetPixels(px); tex.Apply();
            if (broken) cookieBroken = tex; else cookieWhole = tex;
            return tex;
        }

        static Material BeamTemplate()
        {
            if (beamTemplate) return beamTemplate;
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            SetAdditive(m);
            m.SetTexture("_BaseMap", BeamTexture());
            return beamTemplate = m;
        }

        // Soft shaft: bright at the window (v = 1), fading toward the floor, with feathered sides.
        static Texture2D beamTexture;
        public static Texture2D BeamTexture()
        {
            if (beamTexture) return beamTexture;
            const int w = 32, h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Beam" };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float v = y / (h - 1f), u = x / (w - 1f);
                    float along = Mathf.Pow(v, 1.4f) * 0.85f + 0.15f * v;
                    float across = Mathf.Sin(u * Mathf.PI);
                    px[y * w + x] = new Color(1, 1, 1, along * across * across);
                }
            tex.SetPixels(px); tex.Apply();
            return beamTexture = tex;
        }

        static Material MoteTemplate()
        {
            if (moteTemplate) return moteTemplate;
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            SetAdditive(m);
            m.SetColor("_BaseColor", new Color(1f, 1f, 0.9f, 0.8f));
            return moteTemplate = m;
        }

        // Additive transparent blending for the URP particle shader, set up the way its material inspector does.
        public static void SetAdditive(Material m)
        {
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", 2); // additive
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        static Material darkMat;
        static Material DarkMat()
        {
            if (darkMat) return darkMat;
            darkMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.12f, 0.12f, 0.13f) };
            return darkMat;
        }
    }
}
