using System.IO;
using UnityEditor;
using UnityEngine;

namespace Rivet.EditorTools
{
    // Generates the surface detail maps the runtime loads from Resources/RivetTextures (art review item 9):
    //  ConcreteNormal  - normal map from the concrete albedo's luminance (pits and seams catch grazing light)
    //  ConcreteMask    - URP metallic/smoothness map: smoothness varies with the albedo (worn patches shinier)
    //  RustMask        - tiling rust/paint-wear mask, multiplied into catwalk, gantry and lift steel
    //  WoodGrain       - tiling plank grain for the crates
    //  Grime           - drip stains under every walkable lip, darkening further down the terrain face (alpha)
    // Re-run after changing Assets/Art/Textures/Concrete.png.
    public static class RivetSurfaceTextures
    {
        const string Dir = "Assets/Resources/RivetTextures";

        [MenuItem("RIVET/Build Surface Textures")]
        public static void Build()
        {
            Directory.CreateDirectory(Dir);
            var src = new Texture2D(2, 2);
            src.LoadImage(File.ReadAllBytes("Assets/Art/Textures/Concrete.png"));
            int w = src.width, h = src.height;
            var px = src.GetPixels();
            var lum = new float[w * h];
            for (int i = 0; i < px.Length; i++) lum[i] = px[i].grayscale;
            float L(int x, int y) => lum[((y % h + h) % h) * w + ((x % w + w) % w)];

            // normal map: Sobel on luminance, wrapping so it still tiles
            var nrm = new Color[w * h]; var mask = new Color[w * h];
            const float strength = 3.5f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (L(x + 1, y - 1) + 2 * L(x + 1, y) + L(x + 1, y + 1)) - (L(x - 1, y - 1) + 2 * L(x - 1, y) + L(x - 1, y + 1));
                    float dy = (L(x - 1, y + 1) + 2 * L(x, y + 1) + L(x + 1, y + 1)) - (L(x - 1, y - 1) + 2 * L(x, y - 1) + L(x + 1, y - 1));
                    var n = new Vector3(-dx * strength, -dy * strength, 1).normalized;
                    nrm[y * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1);
                    // metallic 0 in R; smoothness in A: rough overall, smoother on the lighter worn patches
                    float sm = Mathf.Lerp(0.05f, 0.32f, Mathf.SmoothStep(0.35f, 0.75f, L(x, y)));
                    mask[y * w + x] = new Color(0, 0, 0, sm);
                }
            Save("ConcreteNormal", w, h, nrm, normal: true);
            Save("ConcreteMask", w, h, mask, normal: false, linear: true);

            // rust mask: layered value noise; white = clean steel, dark = rust (multiplied into the albedo)
            const int r = 256;
            var rust = new Color[r * r];
            for (int y = 0; y < r; y++)
                for (int x = 0; x < r; x++)
                {
                    float u = x / (float)r, v = y / (float)r;
                    float n = 0.55f * Tile(u, v, 4, 1) + 0.3f * Tile(u, v, 11, 2) + 0.15f * Tile(u, v, 29, 3);
                    float streak = 0.2f * Tile(u * 0.25f, v * 3f, 7, 4);           // vertical run-off streaks
                    float k = Mathf.SmoothStep(0.45f, 0.75f, n + streak - 0.1f);
                    var c = Color.Lerp(Color.white, new Color(0.62f, 0.38f, 0.24f), k);
                    rust[y * r + x] = c;
                }
            Save("RustMask", r, r, rust, normal: false);

            // wood: planks across v, wavy grain along u, a few knots
            var wood = new Color[r * r];
            for (int y = 0; y < r; y++)
                for (int x = 0; x < r; x++)
                {
                    float u = x / (float)r, v = y / (float)r;
                    int plank = (int)(v * 4);
                    float pv = v * 4 - plank;
                    float warp = 0.08f * Tile(u, v, 3, 10 + plank);
                    float grain = 0.5f + 0.5f * Mathf.Sin((pv + warp) * Mathf.PI * 2 * 9 + Tile(u, v, 6, 20 + plank) * 6);
                    float k = 0.78f + 0.12f * grain + 0.1f * Tile(u, v, 8, 30 + plank) - (pv < 0.04f || pv > 0.96f ? 0.45f : 0);
                    k *= 0.92f + 0.16f * Tile(u * 0.5f, v * 0.5f, 2, 40 + plank); // plank-to-plank tone
                    wood[y * r + x] = new Color(k, k * 0.97f, k * 0.92f, 1);
                }
            Save("WoodGrain", r, r, wood, normal: false);

            // grime: v = 1 at the lip, 0 at the bottom of the strip. Drip streaks hang from the lip and the face darkens
            // toward the bottom; the bottom row is a flat 0.5 so a plain quad can continue it downward.
            const int gw = 128, gh = 128;
            var grime = new Color[gw * gh];
            var rng = new System.Random(31);
            var dripLen = new float[gw]; var dripA = new float[gw];
            for (int x = 0; x < gw; x++) { dripLen[x] = 0; dripA[x] = 0; }
            for (int d = 0; d < 26; d++)
            {
                int cx = rng.Next(gw), dw = 1 + rng.Next(3); float len = 0.15f + (float)rng.NextDouble() * 0.5f, a = 0.25f + (float)rng.NextDouble() * 0.35f;
                for (int o = 0; o < dw; o++) { int x = (cx + o) % gw; dripLen[x] = Mathf.Max(dripLen[x], len); dripA[x] = Mathf.Max(dripA[x], a); }
            }
            for (int y = 0; y < gh; y++)
                for (int x = 0; x < gw; x++)
                {
                    float v = y / (gh - 1f), fromLip = 1 - v;
                    float drip = fromLip < dripLen[x] ? dripA[x] * (1 - fromLip / dripLen[x]) : 0;
                    float stainBand = fromLip < 0.06f ? 0.3f * (1 - fromLip / 0.06f) : 0;      // dark wet line just under the lip
                    float ramp = 0.5f * Mathf.SmoothStep(0.35f, 1f, fromLip);
                    float blotch = 0.12f * Tile(x / (float)gw, v, 5, 50);
                    grime[y * gw + x] = new Color(1, 1, 1, Mathf.Clamp01(Mathf.Max(drip, stainBand) + ramp + blotch * (0.2f + fromLip)));
                }
            for (int x = 0; x < gw; x++) grime[x] = new Color(1, 1, 1, 0.5f); // bottom row: flat, continues below
            Save("Grime", gw, gh, grime, normal: false, clampV: true);
            Object.DestroyImmediate(src);
            AssetDatabase.Refresh();
            Debug.Log("RIVET: surface textures written to " + Dir);
        }

        // tileable value noise with `cells` cells per tile
        static float Tile(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            float H(int i, int j)
            {
                i = ((i % cells) + cells) % cells; j = ((j % cells) + cells) % cells;
                uint s = (uint)(i * 73856093 ^ j * 19349663 ^ seed * 83492791);
                s ^= s >> 13; s *= 0x5bd1e995; s ^= s >> 15;
                return (s & 0xffff) / 65535f;
            }
            return Mathf.Lerp(Mathf.Lerp(H(x0, y0), H(x0 + 1, y0), fx), Mathf.Lerp(H(x0, y0 + 1), H(x0 + 1, y0 + 1), fx), fy);
        }

        static void Save(string name, int w, int h, Color[] px, bool normal, bool linear = false, bool clampV = false)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px); tex.Apply();
            var path = $"{Dir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.sRGBTexture = !normal && !linear;
            imp.wrapMode = TextureWrapMode.Repeat;
            if (clampV) imp.wrapModeV = TextureWrapMode.Clamp;
            imp.alphaIsTransparency = name == "Grime";
            imp.mipmapEnabled = true; imp.anisoLevel = 4;
            imp.SaveAndReimport();
        }
    }
}
