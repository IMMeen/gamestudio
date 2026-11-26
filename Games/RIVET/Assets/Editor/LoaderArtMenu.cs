using System.Linq;
using Rivet.Game;
using UnityEditor;
using UnityEngine;

namespace Rivet.EditorTools
{
    // Builds Resources/RivetEnemies/LoaderArt.asset from the Heavy Loader FBX: its model and its four clips.
    // Re-run after re-exporting the FBX (Tools/Blender/build_corrupted_loader.py then anim_corrupted_loader.py).
    public static class LoaderArtMenu
    {
        const string Fbx = "Assets/Art/Models/CorruptedRobot_Loader.fbx";
        const string Dir = "Assets/Resources/RivetEnemies";
        const string AssetPath = Dir + "/LoaderArt.asset";

        [MenuItem("RIVET/Create Loader Art")]
        public static void Create()
        {
            // clips the FBX gained (the Mega Loader's Loader_Spin and Loader_Recal) join the importer's list, looping
            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            var have = imp.clipAnimations.ToList();
            bool added = false;
            foreach (var d in imp.defaultClipAnimations)
            {
                var name = d.name.Split('|').Last();
                if (have.Any(c => c.name == name)) continue;
                d.name = name; d.loopTime = name is "Loader_Spin" or "Loader_Recal"; have.Add(d); added = true;
            }
            if (added) { imp.clipAnimations = have.ToArray(); imp.SaveAndReimport(); }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var clips = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            AnimationClip Clip(string n) => clips.FirstOrDefault(c => c.name == n);

            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Resources", "RivetEnemies");
            var art = AssetDatabase.LoadAssetAtPath<LoaderArt>(AssetPath);
            if (!art) { art = ScriptableObject.CreateInstance<LoaderArt>(); AssetDatabase.CreateAsset(art, AssetPath); }
            art.model = model;
            art.wander = Clip("Loader_Wander"); art.idle = Clip("Loader_Idle");
            art.sense = Clip("Loader_Sense"); art.attack = Clip("Loader_Attack");
            art.spin = Clip("Loader_Spin"); art.recal = Clip("Loader_Recal");
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            if (art.Complete) Debug.Log($"RIVET: Loader art made ({string.Join(", ", clips.Select(c => c.name))})");
            else Debug.LogError($"RIVET: Loader art incomplete; clips found: {string.Join(", ", clips.Select(c => c.name))}");
        }
    }
}
