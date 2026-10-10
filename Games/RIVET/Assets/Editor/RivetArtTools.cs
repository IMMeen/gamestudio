using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Rivet.EditorTools
{
    // Blender → Unity material pipeline.
    // FBX can't carry URP material settings (metallic, emission strength), so every material a model uses
    // gets a URP Lit asset in Assets/Art/Materials with the same name, and the FBX importer is remapped to it.
    // Re-run "RIVET/Remap Model Materials" after exporting a model with new material names.
    public static class RivetArtTools
    {
        const string ModelsDir = "Assets/Art/Models";
        const string MaterialsDir = "Assets/Art/Materials";

        struct Look
        {
            public Color color; public float metallic, smoothness; public Color emission;
            public Look(Color c, float m, float s, Color? e = null) { color = c; metallic = m; smoothness = s; emission = e ?? Color.black; }
        }

        // Starting values for materials created by the Blender scripts (Tools/Blender). After creation the
        // .mat asset is the source of truth; this table is only used when a material doesn't exist yet.
        static readonly Dictionary<string, Look> Looks = new()
        {
            ["Rivet_Steel"] = new(new Color(0.72f, 0.74f, 0.78f), 1f, 0.78f),
            ["Rivet_BandBlack"] = new(new Color(0.03f, 0.03f, 0.03f), 0.2f, 0.55f),
            ["Rivet_BandOrange"] = new(new Color(0.95f, 0.42f, 0.05f), 0.1f, 0.6f),
            ["Rivet_DarkSteel"] = new(new Color(0.18f, 0.18f, 0.2f), 1f, 0.65f),
            ["Rivet_Core"] = new(new Color(1f, 0.62f, 0.25f), 0f, 0.9f, new Color(1f, 0.55f, 0.2f) * 2f),
            ["Rivet_CoreRim"] = new(new Color(0.08f, 0.08f, 0.09f), 1f, 0.7f),
        };

        [MenuItem("RIVET/Remap Model Materials")]
        public static void RemapAll()
        {
            Directory.CreateDirectory(MaterialsDir);
            int remapped = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelsDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                bool changed = false;
                foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (obj is not Material embedded) continue;
                    var mat = GetOrCreate(embedded);
                    var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name);
                    importer.AddRemap(id, mat);
                    changed = true; remapped++;
                }
                if (changed) importer.SaveAndReimport();
            }
            Debug.Log($"RIVET: remapped {remapped} model materials to {MaterialsDir}");
        }

        static Material GetOrCreate(Material embedded)
        {
            var path = $"{MaterialsDir}/{embedded.name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing) return existing;

            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = embedded.name };
            if (Looks.TryGetValue(embedded.name, out var look))
            {
                mat.SetColor("_BaseColor", look.color);
                mat.SetFloat("_Metallic", look.metallic);
                mat.SetFloat("_Smoothness", look.smoothness);
                if (look.emission.maxColorComponent > 0)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", look.emission);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
            }
            else if (embedded.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", embedded.GetColor("_BaseColor"));
            else if (embedded.HasProperty("_Color")) mat.SetColor("_BaseColor", embedded.GetColor("_Color"));

            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }
    }
}
