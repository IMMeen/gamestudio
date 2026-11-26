using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Rivet.EditorTools
{
    // Creates (or resets) the level colour grade: Assets/Resources/RivetLevelVolume.asset, loaded by LevelLighting.
    // These are starting values from the art review (item 3); tune the asset in the Inspector, no rebuild of code needed.
    // Also writes the bloom lens-dirt texture, Assets/Art/Textures/LensDirt.png.
    public static class RivetPostProfile
    {
        const string ProfilePath = "Assets/Resources/RivetLevelVolume.asset";
        const string DirtPath = "Assets/Art/Textures/LensDirt.png";

        [MenuItem("RIVET/Reset Level Grade Profile")]
        public static void Create()
        {
            var dirt = MakeLensDirt();
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            foreach (var c in profile.components.ToArray()) { profile.Remove(c.GetType()); Object.DestroyImmediate(c, true); }

            var tone = Add<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = Add<Bloom>(profile);
            bloom.threshold.Override(1.0f); bloom.intensity.Override(1.25f); bloom.scatter.Override(0.7f);
            bloom.dirtTexture.Override(dirt); bloom.dirtIntensity.Override(1.5f);

            var vignette = Add<Vignette>(profile);
            vignette.intensity.Override(0.38f); vignette.smoothness.Override(0.45f);

            // cold teal-grey shadows, warm sodium highlights: ties the green skylight to the amber lamps
            var split = Add<SplitToning>(profile);
            // URP blends these in soft light, so mid grey is neutral: these are the review's #2A3A3C and #C89A5A
            // hues lifted to mid value, otherwise the dark shadow colour crushes the whole low end
            split.shadows.Override(new Color(0.40f, 0.53f, 0.55f));
            split.highlights.Override(new Color(0.64f, 0.53f, 0.39f));
            split.balance.Override(-30f);

            // lift the shadows a touch toward green-cyan so near-black isn't dead black
            var smh = Add<ShadowsMidtonesHighlights>(profile);
            smh.shadows.Override(new Vector4(0.96f, 1.02f, 1.02f, 0.015f));

            var adjust = Add<ColorAdjustments>(profile);
            adjust.saturation.Override(-10f); adjust.contrast.Override(8f); adjust.postExposure.Override(0.9f); // ACES darkens: lift back to the old mid-greys

            var grain = Add<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Thin1); grain.intensity.Override(0.18f); grain.response.Override(0.8f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            Debug.Log("RIVET: level grade profile written to " + ProfilePath);
        }

        static T Add<T>(VolumeProfile p) where T : VolumeComponent
        {
            var c = p.Add<T>(true);
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, p);
            return c;
        }

        // Soft smudges and a few hair-fine streaks, mostly toward the edges (bloom multiplies it into bright areas).
        static Texture2D MakeLensDirt()
        {
            const int n = 512;
            var tex = new Texture2D(n, n, TextureFormat.RGB24, false);
            var px = new Color[n * n];
            var rng = new System.Random(77);
            for (int s = 0; s < 70; s++)
            {
                float cx = (float)rng.NextDouble() * n, cy = (float)rng.NextDouble() * n;
                float r = 12 + (float)rng.NextDouble() * 60, a = 0.08f + (float)rng.NextDouble() * 0.25f;
                float edge = Mathf.Clamp01(Vector2.Distance(new Vector2(cx, cy), new Vector2(n / 2f, n / 2f)) / (n * 0.5f));
                a *= 0.35f + 0.65f * edge; // cleaner in the middle of the lens
                int x0 = Mathf.Max(0, (int)(cx - r)), x1 = Mathf.Min(n - 1, (int)(cx + r)), y0 = Mathf.Max(0, (int)(cy - r)), y1 = Mathf.Min(n - 1, (int)(cy + r));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
                        if (d < 1) px[y * n + x] += Color.white * a * (1 - d * d);
                    }
            }
            for (int s = 0; s < 12; s++)
            {
                float x = (float)rng.NextDouble() * n, y = (float)rng.NextDouble() * n, ang = (float)rng.NextDouble() * Mathf.PI;
                float len = 40 + (float)rng.NextDouble() * 120;
                for (float t = 0; t < len; t += 0.5f)
                {
                    int ix = (int)(x + Mathf.Cos(ang) * t), iy = (int)(y + Mathf.Sin(ang) * t);
                    if (ix >= 0 && iy >= 0 && ix < n && iy < n) px[iy * n + ix] += Color.white * 0.25f;
                }
            }
            for (int i = 0; i < px.Length; i++) { var c = px[i]; c.r = c.g = c.b = Mathf.Clamp01(c.r); c.a = 1; px[i] = c; }
            tex.SetPixels(px); tex.Apply();
            File.WriteAllBytes(DirtPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(DirtPath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(DirtPath);
        }
    }
}
