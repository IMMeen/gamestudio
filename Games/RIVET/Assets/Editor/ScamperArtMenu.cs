using System.Linq;
using Rivet.Game;
using UnityEditor;
using UnityEngine;

namespace Rivet.EditorTools
{
    // Builds Resources/RivetEnemies/ScamperArt.asset from the Scamper FBX: its model and its six clips.
    // Re-run after re-exporting the FBX (Tools/Blender/build_corrupted_scamper.py then anim_corrupted_scamper.py).
    public static class ScamperArtMenu
    {
        const string Fbx = "Assets/Art/Models/CorruptedRobot_Scamper.fbx";
        const string Dir = "Assets/Resources/RivetEnemies";
        const string AssetPath = Dir + "/ScamperArt.asset";

        [MenuItem("RIVET/Create Scamper Art")]
        public static void Create()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var clips = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            AnimationClip Clip(string n) => clips.FirstOrDefault(c => c.name == n);

            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Resources", "RivetEnemies");
            var art = AssetDatabase.LoadAssetAtPath<ScamperArt>(AssetPath);
            if (!art) { art = ScriptableObject.CreateInstance<ScamperArt>(); AssetDatabase.CreateAsset(art, AssetPath); }
            art.model = model;
            art.run = Clip("Scamper_Run"); art.idle = Clip("Scamper_Idle"); art.leap = Clip("Scamper_Leap");
            art.cling = Clip("Scamper_Cling"); art.tumble = Clip("Scamper_Tumble"); art.flung = Clip("Scamper_Flung");
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            if (art.Complete) Debug.Log($"RIVET: Scamper art made ({string.Join(", ", clips.Select(c => c.name))})");
            else Debug.LogError($"RIVET: Scamper art incomplete; clips found: {string.Join(", ", clips.Select(c => c.name))}");
        }
    }
}
