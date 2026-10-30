using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rivet.EditorTools
{
    // The intro's tunable timeline asset, and the template a build needs for the intro's lit, alpha-blended grit.
    public static class IntroTools
    {
        const string TimelinePath = "Assets/Resources/RivetIntro/IntroTimeline.asset";
        const string LitAlphaPath = "Assets/Resources/RivetMaterials/ParticlesLitAlpha.mat";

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

        // A URP Particles/Lit material set up for alpha blending, so builds keep that shader variant.
        [MenuItem("RIVET/Create Lit Particle Template")]
        public static void CreateLitAlpha()
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Lit")) { name = "ParticlesLitAlpha" };
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent;
            AssetDatabase.DeleteAsset(LitAlphaPath);
            AssetDatabase.CreateAsset(m, LitAlphaPath);
            AssetDatabase.SaveAssets();
        }
    }
}
