using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rivet.EditorTools
{
    // The game makes many materials in code (light shafts, glows, the ghost, cutscene effects). A player build only
    // compiles shader variants that some material asset in the build uses, so these template assets in Resources
    // carry the transparent / additive / opaque variants the runtime materials need. Re-run after shader changes.
    public static class RivetBuildMaterials
    {
        const string Dir = "Assets/Resources/RivetMaterials";

        [MenuItem("RIVET/Create Runtime Material Templates")]
        public static void Create()
        {
            Directory.CreateDirectory(Dir);
            var particles = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");

            Save(new Material(particles), "ParticlesOpaque");
            var add = new Material(particles); Transparent(add, additive: true); Save(add, "ParticlesAdditive");
            var alpha = new Material(particles); Transparent(alpha, additive: false); Save(alpha, "ParticlesAlpha");
            Save(new Material(unlit), "UnlitOpaque");
            // Lit keyword combinations the art pass enables at runtime (concrete normal + gloss maps, emissive signs)
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var ln = new Material(lit); ln.EnableKeyword("_NORMALMAP"); Save(ln, "LitNormal");
            var lng = new Material(lit); lng.EnableKeyword("_NORMALMAP"); lng.EnableKeyword("_METALLICSPECGLOSSMAP"); Save(lng, "LitNormalGloss");
            var le = new Material(lit); le.EnableKeyword("_EMISSION"); le.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; Save(le, "LitEmission");
            AssetDatabase.SaveAssets();
            Debug.Log("RIVET: runtime material templates written to " + Dir);
        }

        static void Transparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", additive ? 2 : 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        static void Save(Material m, string name)
        {
            var path = $"{Dir}/{name}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path)) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
        }
    }
}
