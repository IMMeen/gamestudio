using UnityEditor;
using UnityEngine;

namespace Rivet.EditorTools
{
    // The cutscenes' tunable timeline assets (Resources/RivetIntro).
    public static class IntroTools
    {
        const string TimelinePath = "Assets/Resources/RivetIntro/IntroTimeline.asset";
        
        // Writes Resources/RivetIntro/IntroTimeline.asset from IntroTimeline.Default() (asks before replacing one).
        [MenuItem("RIVET/Create Intro Timeline")]
        public static void CreateTimeline()
        {
            if (AssetDatabase.LoadAssetAtPath<Rivet.Game.IntroTimeline>(TimelinePath) &&
                !EditorUtility.DisplayDialog("Intro timeline", "Replace the tuned intro timeline with the defaults?", "Replace", "Cancel")) return;
            WriteTimeline();
        }

        public static void WriteTimeline()
        {
            var tl = Rivet.Game.IntroTimeline.Default();
            tl.name = "IntroTimeline";
            AssetDatabase.DeleteAsset(TimelinePath);
            AssetDatabase.CreateAsset(tl, TimelinePath);
            AssetDatabase.SaveAssets();
            Selection.activeObject = tl;
        }

        // The teleporter's and the rooftop's timelines (the same class: their cuts and every event time)
        [MenuItem("RIVET/Create Teleporter and Rooftop Timelines")]
        public static void CreateOtherTimelines()
        {
            if ((AssetDatabase.LoadAssetAtPath<Rivet.Game.IntroTimeline>("Assets/Resources/RivetIntro/TeleporterTimeline.asset") ||
                 AssetDatabase.LoadAssetAtPath<Rivet.Game.IntroTimeline>("Assets/Resources/RivetIntro/RooftopTimeline.asset")) &&
                !EditorUtility.DisplayDialog("Cutscene timelines", "Replace the tuned teleporter and rooftop timelines with the defaults?", "Replace", "Cancel")) return;
            WriteOtherTimelines();
        }

        public static void WriteOtherTimelines()
        {
            foreach (var (name, tl) in new[] { ("TeleporterTimeline", Rivet.Game.IntroTimeline.TeleporterDefault()), ("RooftopTimeline", Rivet.Game.IntroTimeline.RooftopDefault()) })
            {
                var path = $"Assets/Resources/RivetIntro/{name}.asset";
                tl.name = name;
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(tl, path);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
