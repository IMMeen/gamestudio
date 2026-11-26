using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Rivet.EditorTools
{
    // The shared City2_ palette of the city kit v2 and the underground kit (Tools/Blender/kit_common.py): one URP Lit material per name
    // in Assets/Art/Materials/City2, mapped onto both kit FBXs, so every piece draws from the same few materials. The values
    // below are generated from kit_common.PAL (sRGB), so the sheets and the game agree.
    public static class CityPaletteMenu
    {
        static readonly Dictionary<string, (float r, float g, float b, float metal, float rough, Color? emit)> Palette = new()
        {
            ["City2_Concrete"] = (0.36f, 0.35f, 0.34f, 0.0f, 0.9f, null),
            ["City2_ConcreteDark"] = (0.2f, 0.2f, 0.2f, 0.0f, 0.9f, null),
            ["City2_Asphalt"] = (0.08f, 0.08f, 0.09f, 0.0f, 0.95f, null),
            ["City2_Steel"] = (0.42f, 0.44f, 0.47f, 0.8f, 0.5f, null),
            ["City2_SteelDark"] = (0.12f, 0.13f, 0.15f, 0.7f, 0.55f, null),
            ["City2_Rust"] = (0.3f, 0.13f, 0.07f, 0.4f, 0.8f, null),
            ["City2_PaintWhite"] = (0.62f, 0.62f, 0.6f, 0.1f, 0.6f, null),
            ["City2_PaintRed"] = (0.45f, 0.08f, 0.06f, 0.1f, 0.6f, null),
            ["City2_PaintBlue"] = (0.07f, 0.14f, 0.32f, 0.1f, 0.6f, null),
            ["City2_PaintYellow"] = (0.62f, 0.45f, 0.07f, 0.1f, 0.6f, null),
            ["City2_PaintGreen"] = (0.08f, 0.28f, 0.14f, 0.1f, 0.6f, null),
            ["City2_PaintGrey"] = (0.25f, 0.27f, 0.29f, 0.1f, 0.65f, null),
            ["City2_Glass"] = (0.05f, 0.08f, 0.09f, 0.0f, 0.15f, null),
            ["City2_Rubber"] = (0.03f, 0.03f, 0.035f, 0.0f, 0.95f, null),
            ["City2_Hazard"] = (0.7f, 0.5f, 0.05f, 0.0f, 0.7f, null),
            ["City2_HazardBlack"] = (0.02f, 0.02f, 0.02f, 0.0f, 0.8f, null),
            ["City2_Tile"] = (0.45f, 0.5f, 0.47f, 0.0f, 0.45f, null),
            ["City2_TileDark"] = (0.12f, 0.2f, 0.17f, 0.0f, 0.5f, null),
            ["City2_Cable"] = (0.02f, 0.02f, 0.025f, 0.0f, 0.8f, null),
            ["City2_Copper"] = (0.55f, 0.28f, 0.12f, 0.9f, 0.45f, null),
            ["City2_Wood"] = (0.28f, 0.18f, 0.1f, 0.0f, 0.85f, null),
            ["City2_Fabric"] = (0.2f, 0.12f, 0.1f, 0.0f, 0.95f, null),
            ["City2_LampRed"] = (0.8f, 0.05f, 0.03f, 0.0f, 0.3f, new Color(1.0f, 0.1f, 0.05f)),
            ["City2_LampAmber"] = (0.8f, 0.45f, 0.05f, 0.0f, 0.3f, new Color(1.0f, 0.6f, 0.1f)),
            ["City2_LampGreen"] = (0.2f, 0.8f, 0.4f, 0.0f, 0.3f, new Color(0.4f, 1.0f, 0.6f)),
            ["City2_LampBlue"] = (0.1f, 0.2f, 0.9f, 0.0f, 0.3f, new Color(0.2f, 0.3f, 1.0f)),
            ["City2_Tube"] = (0.6f, 0.9f, 0.75f, 0.0f, 0.3f, new Color(0.55f, 1.0f, 0.72f)),
        };
        static readonly string[] Fbxs = { "Assets/Resources/RivetCity/CityKit2.fbx", "Assets/Resources/RivetCity/UndergroundKit.fbx" };
        const string Dir = "Assets/Art/Materials/City2";

        [MenuItem("RIVET/Create City2 Palette")]
        public static void Create()
        {
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Art/Materials", "City2");
            var made = new Dictionary<string, Material>();
            foreach (var kv in Palette)
            {
                string path = $"{Dir}/{kv.Key}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
                var c = new Color(kv.Value.r, kv.Value.g, kv.Value.b).linear.gamma;   // the values are sRGB already
                m.SetColor("_BaseColor", new Color(kv.Value.r, kv.Value.g, kv.Value.b));
                m.SetFloat("_Metallic", kv.Value.metal); m.SetFloat("_Smoothness", 1f - kv.Value.rough);
                if (kv.Value.emit.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", kv.Value.emit.Value * 2.5f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
                EditorUtility.SetDirty(m);
                made[kv.Key] = m;
            }
            AssetDatabase.SaveAssets();
            foreach (var fbx in Fbxs)
            {
                var imp = AssetImporter.GetAtPath(fbx) as ModelImporter; if (!imp) continue;
                foreach (var kv in made) imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
                imp.SaveAndReimport();
            }
            Debug.Log($"RIVET: City2 palette made ({made.Count} materials) and mapped onto the kit FBXs");
        }
    }
}
