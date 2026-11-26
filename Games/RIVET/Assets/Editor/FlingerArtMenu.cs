using System.Linq;
using Rivet.Game;
using UnityEditor;
using UnityEngine;

namespace Rivet.EditorTools
{
    // Builds Resources/RivetEnemies/FlingerArt.asset from the Flinger FBX (Tools/Blender/build_flinger_rig.py): its two
    // materials (a textured body and the eye the game drives), loop flags on the looping clips, and the clip references.
    public static class FlingerArtMenu
    {
        const string Fbx = "Assets/Art/Models/CorruptedRobot_Flinger.fbx";
        const string Dir = "Assets/Resources/RivetEnemies";
        const string AssetPath = Dir + "/FlingerArt.asset";

        [MenuItem("RIVET/Create Flinger Art")]
        public static void Create()
        {
            // materials: found by name, made on first use, and mapped onto the FBX's slots
            var body = Mat("CorruptedRobot_Flinger", m =>
            {
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/CorruptedRobot_Flinger_Albedo.png"));
                m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.12f); m.SetFloat("_Metallic", 0.1f);
            });
            var eye = Mat("Flinger_Sensor", m =>
            {
                var c = new Color(0.557f, 0.62f, 0.212f);
                m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.3f);
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 1.5f);
            });
            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            imp.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "CorruptedRobot_Flinger"), body);
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Flinger_Sensor"), eye);
            // loops
            var clips = imp.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = c.name.Split('|').Last();   // Blender prefixes the action with the armature's name
                c.loopTime = c.name is "Flinger_Idle" or "Flinger_Roll" or "Flinger_Disabled";
            }
            imp.clipAnimations = clips;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.SaveAndReimport();

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var all = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            AnimationClip Clip(string n) => all.FirstOrDefault(c => c.name == n);

            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Resources", "RivetEnemies");
            var art = AssetDatabase.LoadAssetAtPath<FlingerArt>(AssetPath);
            if (!art) { art = ScriptableObject.CreateInstance<FlingerArt>(); AssetDatabase.CreateAsset(art, AssetPath); }
            art.model = model;
            art.idle = Clip("Flinger_Idle"); art.roll = Clip("Flinger_Roll"); art.windup = Clip("Flinger_Windup");
            art.throwClip = Clip("Flinger_Throw"); art.reload = Clip("Flinger_Reload"); art.disabled = Clip("Flinger_Disabled");
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            if (art.Complete) Debug.Log($"RIVET: Flinger art made ({string.Join(", ", all.Select(c => $"{c.name} {c.length:0.00}s"))})");
            else Debug.LogError($"RIVET: Flinger art incomplete; clips found: {string.Join(", ", all.Select(c => c.name))}");
        }

        static Material Mat(string name, System.Action<Material> setup)
        {
            string path = $"Assets/Art/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            setup(m);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
