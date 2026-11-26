using UnityEditor;
using UnityEngine;

namespace Rivet.EditorTools
{
    // Keeps the Destroyed Buildings and Debris Pack from bloating the player build (v0.6.1 to v0.8.2 shipped ~580 MB of
    // its textures). Caps the building textures at 2048 (they only ever show as background, so the 4096 top mip is never
    // sampled) and clears _SpecGlossMap on the pack's URP materials: they use the Metallic workflow, which never reads
    // it, but a filled slot still ships the texture. Re-run after re-importing or updating the pack.
    public static class CityRuinTextureSlim
    {
        const string Textures = "Assets/PostApocalypticBuildings/Textures/";
        const string Materials = "Assets/PostApocalypticBuildings/URP/Materials";
        const int MaxSize = 2048;

        [MenuItem("RIVET/Slim City Ruin Textures")]
        public static void Slim()
        {
            int capped = 0, cleared = 0;
            for (int i = 1; i <= 10; i++)
                foreach (var kind in new[] { "color", "normal", "roughness" })
                    if (Cap(Textures + $"building{i}_{kind}.png")) capped++;

            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { Materials }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (mat == null || !mat.HasProperty("_WorkflowMode") || !mat.HasProperty("_SpecGlossMap")) continue;
                if (mat.GetFloat("_WorkflowMode") != 1f || mat.GetTexture("_SpecGlossMap") == null) continue;
                mat.SetTexture("_SpecGlossMap", null);
                EditorUtility.SetDirty(mat);
                cleared++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"City ruin textures: capped {capped} at {MaxSize}, cleared {cleared} unused spec slots");
        }

        static bool Cap(string path)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter ti) return false;
            bool changed = false;
            if (ti.maxTextureSize > MaxSize) { ti.maxTextureSize = MaxSize; changed = true; }
            foreach (var platform in new[] { "Standalone", "Windows Store Apps", "iPhone", "Android", "Server" })
            {
                var s = ti.GetPlatformTextureSettings(platform);
                if (s.maxTextureSize <= MaxSize) continue;
                s.maxTextureSize = MaxSize;
                ti.SetPlatformTextureSettings(s);
                changed = true;
            }
            if (changed) ti.SaveAndReimport();
            return changed;
        }
    }
}
