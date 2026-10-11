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

        class Beam { public Light spot; public Material mat; public float baseIntensity, baseAlpha, seed; }
        class Lamp { public Light light; public Transform shade; public float baseIntensity, seed; }

        const int MaxShadowed = 8;   // shadow-casting lights per level (performance budget)
        int shadowed;

        readonly List<Beam> beams = new();
        readonly List<Lamp> lamps = new();

        static Material beamTemplate, moteTemplate;

        public static LevelLighting Build(LevelDef def, Transform parent, GameObject lampModel)
        {
            var go = new GameObject("Lighting");
            go.transform.SetParent(parent, false);
            var lighting = go.AddComponent<LevelLighting>();

            RenderSettings.ambientMode = AmbientMode.Flat;
            LevelLighting.SetAmbient(new Color(0.03f, 0.032f, 0.036f));
            RenderSettings.fog = false;
            foreach (var l in FindObjectsByType<Light>())
                if (l.type == LightType.Directional) l.enabled = false;

            lighting.BuildPostProcessing();
            lighting.BuildSkylights(def);
            lighting.BuildLamps(def, lampModel);
            lighting.BuildAcidGlow(def);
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

        // ---------- skylights: a slanted shaft of pale light from a broken or grimy roof window ----------
        void BuildSkylights(LevelDef def)
        {
            const float w = 110, skew = 120;
            float top = def.roof;                     // skylights sit in the roof
            float bottom = def.vertical ? 460 : 860;
            for (int k = 0; k < def.skylights.Count; k++)
            {
                var s = def.skylights[k];
                bool broken = s.y != 0;
                float x = s.x;

                // visible shaft: additive trapezoid from the roof to the floor, leaning by `skew`
                var beamGo = new GameObject(broken ? "Skylight Beam (broken)" : "Skylight Beam");
                beamGo.transform.SetParent(transform, false);
                beamGo.transform.localPosition = new Vector3(0, 0, 0.9f);
                var mesh = new Mesh { name = "Beam" };
                Vector3 V(float px, float py) => RivetSpace.ToWorld(px, py);
                mesh.vertices = new[] { V(x - w / 2, top), V(x + w / 2, top), V(x + skew + w * 0.8f, bottom), V(x + skew - w * 0.8f, bottom) };
                mesh.colors = new[] { Color.white, Color.white, new Color(1, 1, 1, 0), new Color(1, 1, 1, 0) };
                mesh.uv = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
                mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                mesh.RecalculateBounds();
                beamGo.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mat = new Material(BeamTemplate());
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
                spot.type = LightType.Spot; spot.spotAngle = 22; spot.innerSpotAngle = 8;
                spot.range = (bottom - top) / 100f + 3; spot.color = Skylight;
                float intensity = broken ? 14 : 8;
                spot.intensity = intensity;
                // the window's light is cut by girders, catwalks and Rivet
                Shadows(spot, 0.85f, UnityEngine.Rendering.LightShadowResolution.High);

                beams.Add(new Beam { spot = spot, mat = mat, baseIntensity = intensity, baseAlpha = alpha, seed = k * 1.7f });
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
            main.maxParticles = Mathf.RoundToInt(len / 11f);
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
                l.type = LightType.Point; l.range = 6; l.intensity = 5; l.color = LampColor;
                Shadows(l, 0.7f, UnityEngine.Rendering.LightShadowResolution.Medium); // swaying shadows: free motion
                lamps.Add(new Lamp { light = l, shade = pivot, baseIntensity = 5, seed = k * 3.1f + 0.7f });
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
                    l.type = LightType.Point; l.range = 4f; l.intensity = 3.4f; l.color = new Color(0.45f, 1f, 0.3f);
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
            }
            foreach (var l in lamps)
            {
                // gentle sway and an occasional flicker
                l.shade.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 0.9f + l.seed) * 4f);
                float n = Mathf.PerlinNoise(t * 9f, l.seed);
                float flicker = n < 0.18f ? 0.25f : 0.9f + 0.1f * n;
                l.light.intensity = l.baseIntensity * flicker;
            }
        }

        // ---------- materials ----------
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
