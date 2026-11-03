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
        const string CityModelsDir = "Assets/Resources/RivetCity";   // Act Two kit, loaded at runtime with Resources.Load
        const string IntroModelsDir = "Assets/Resources/RivetIntro"; // the intro's vault kit (Tools/Blender/build_intro_set.py)
        const string WatcherModelsDir = "Assets/Resources/RivetWatcher"; // The Watcher (Tools/Blender/build_watcher_ceramic.py)
        const string SentryModelsDir = "Assets/Resources/RivetSentries"; // the Roller (Tools/Blender/build_roller.py)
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
            ["Rivet_Core"] = new(new Color(0.3f, 0.72f, 1f), 0f, 0.9f, new Color(0.3f, 0.72f, 1f) * 2f),
            ["Rivet_CoreRim"] = new(new Color(0.08f, 0.08f, 0.09f), 1f, 0.7f),
            // Rivet concept v2 (Docs/Rivet_Model_Sheet.png palette)
            ["Rivet_Shell"] = new(new Color(0.62f, 0.64f, 0.66f), 1f, 0.68f),
            ["Rivet_Seam"] = new(new Color(0.1f, 0.105f, 0.115f), 0.6f, 0.35f),
            ["Rivet_HazardYellow"] = new(new Color(0.95f, 0.62f, 0.1f), 0.1f, 0.5f),
            ["Rivet_HazardBlack"] = new(new Color(0.06f, 0.055f, 0.05f), 0.1f, 0.45f),
            ["Rivet_FacePlate"] = new(new Color(0.36f, 0.38f, 0.41f), 0.85f, 0.6f),
            ["Rivet_Bezel"] = new(new Color(0.07f, 0.075f, 0.08f), 0.8f, 0.75f),
            ["Rivet_Copper"] = new(new Color(0.78f, 0.42f, 0.22f), 1f, 0.65f),
            ["Rivet_Status"] = new(new Color(0.3f, 0.72f, 1f), 0f, 0.7f, new Color(0.3f, 0.72f, 1f) * 3f),
            ["Rivet_Port"] = new(new Color(0.44f, 0.89f, 1f), 0f, 0.7f, new Color(0.44f, 0.89f, 1f) * 2f),
            ["Rivet_Aperture"] = new(new Color(0.16f, 0.17f, 0.19f), 0.85f, 0.55f),   // the lens's six aperture blades (model sheet v3.2)
            // the warehouse roof's dressing for the rooftop scene (Tools/Blender/build_roof_props.py -> Assets/Resources/RivetCity/RoofProps.fbx)
            ["Roof_Concrete"] = new(new Color(0.3f, 0.29f, 0.28f), 0f, 0.1f),
            ["Roof_Tar"] = new(new Color(0.08f, 0.08f, 0.085f), 0.1f, 0.2f),
            ["Roof_Steel"] = new(new Color(0.32f, 0.33f, 0.35f), 0.8f, 0.5f),
            ["Roof_Rust"] = new(new Color(0.32f, 0.15f, 0.08f), 0.4f, 0.1f),
            ["Roof_Dark"] = new(new Color(0.02f, 0.02f, 0.02f), 0f, 0.1f),
            // The Watcher's hull, concept v0.3 (Tools/Blender/build_watcher.py -> Assets/Resources/RivetWatcher/Watcher.fbx)
            ["Watcher_Ceramic"] = new(new Color(0.55f, 0.56f, 0.57f), 0.05f, 0.3f),
            ["Watcher_Armour"] = new(new Color(0.12f, 0.13f, 0.15f), 0.6f, 0.45f),
            ["Watcher_Slate"] = new(new Color(0.2f, 0.2f, 0.23f), 0.4f, 0.4f),
            ["Watcher_Steel"] = new(new Color(0.4f, 0.41f, 0.44f), 0.85f, 0.55f),
            ["Watcher_Rust"] = new(new Color(0.33f, 0.14f, 0.06f), 0.3f, 0.1f),
            ["Watcher_Oil"] = new(new Color(0.02f, 0.02f, 0.025f), 0.2f, 0.75f),
            ["Watcher_Vent"] = new(new Color(0.03f, 0.03f, 0.035f), 0.3f, 0.2f),
            ["Watcher_HazardYellow"] = new(new Color(0.7f, 0.5f, 0.08f), 0.1f, 0.3f),
            ["Watcher_Cable"] = new(new Color(0.05f, 0.05f, 0.06f), 0.2f, 0.3f),
            // The Watcher, concept v0.5 (Tools/Blender/build_watcher_ceramic.py -> Assets/Resources/RivetWatcher/WatcherCeramic.fbx);
            // the eye glass, pupil, iris glow, side lenses, veins and weak points are driven per rig by WatcherVisuals
            ["WC_Ceramic"] = new(new Color(0.66f, 0.67f, 0.68f), 0.05f, 0.55f),
            ["WC_CeramicGrime"] = new(new Color(0.52f, 0.52f, 0.51f), 0.05f, 0.3f),
            ["WC_Seam"] = new(new Color(0.05f, 0.05f, 0.06f), 0.3f, 0.3f),
            ["WC_Graphite"] = new(new Color(0.14f, 0.145f, 0.16f), 0.6f, 0.5f),
            ["WC_Steel"] = new(new Color(0.45f, 0.46f, 0.49f), 0.9f, 0.6f),
            ["WC_Bolt"] = new(new Color(0.32f, 0.33f, 0.35f), 0.9f, 0.55f),
            ["WC_HazardYellow"] = new(new Color(0.75f, 0.55f, 0.08f), 0f, 0.35f),
            ["WC_HazardBlack"] = new(new Color(0.03f, 0.03f, 0.03f), 0f, 0.3f),
            ["WC_Stencil"] = new(new Color(0.16f, 0.16f, 0.17f), 0f, 0.3f),
            ["WC_Crack"] = new(new Color(0.02f, 0.02f, 0.02f), 0f, 0.2f),
            ["WC_Brass"] = new(new Color(0.72f, 0.52f, 0.22f), 1f, 0.6f),
            ["WC_Cable"] = new(new Color(0.04f, 0.04f, 0.045f), 0.2f, 0.5f),
            ["WC_Copper"] = new(new Color(0.8f, 0.42f, 0.2f), 1f, 0.6f, new Color(1f, 0.5f, 0.15f) * 1.5f),
            ["WC_EyeGlass"] = new(new Color(0.08f, 0.02f, 0.06f), 0f, 0.95f),
            ["WC_Pupil"] = new(new Color(1f, 0.3f, 0.7f), 0f, 0.7f, new Color(1f, 0.16f, 0.62f) * 6f),
            ["WC_IrisGlow"] = new(new Color(0.3f, 0.02f, 0.15f), 0f, 0.5f, new Color(1f, 0.16f, 0.62f) * 2f),
            ["WC_IrisBlade"] = new(new Color(0.025f, 0.022f, 0.028f), 0.3f, 0.45f),
            ["WC_SideLensGlass"] = new(new Color(0.2f, 0.02f, 0.1f), 0f, 0.9f, new Color(1f, 0.16f, 0.62f) * 3f),
            ["WC_SideLensDead"] = new(new Color(0.03f, 0.02f, 0.03f), 0f, 0.85f),
            ["WC_WeakPoint"] = new(new Color(0.7f, 0.85f, 1f), 0f, 0.7f, new Color(0.6f, 0.82f, 1f) * 2f),
            ["WC_Electrode"] = new(new Color(0.7f, 0.85f, 1f), 0f, 0.7f, new Color(0.55f, 0.8f, 1f) * 3f),
            ["WC_Socket"] = new(new Color(0.25f, 0.35f, 0.45f), 0.6f, 0.7f, new Color(0.3f, 0.55f, 0.9f) * 0.4f),
            ["WC_VeinHot"] = new(new Color(0.45f, 0.02f, 0.18f), 0f, 0.6f, new Color(0.87f, 0.045f, 0.35f) * 4f),
            ["WC_Vein"] = new(new Color(0.3f, 0.02f, 0.12f), 0f, 0.6f, new Color(0.87f, 0.045f, 0.35f) * 2.2f),
            ["WC_VeinDim"] = new(new Color(0.15f, 0.01f, 0.06f), 0f, 0.5f, new Color(0.87f, 0.045f, 0.35f) * 1f),
            ["WC_GlassCrack"] = new(new Color(0.9f, 0.9f, 0.95f), 0f, 0.8f, new Color(1f, 0.8f, 0.9f) * 1.2f),
            // The Roller (Tools/Blender/build_roller.py -> Assets/Resources/RivetSentries/Roller.fbx), the concept's sRGB palette;
            // the lens, emitter glow and status LED are driven per Roller by SentryVisuals
            ["RL_Ceramic"] = new(new Color(0.73f, 0.75f, 0.77f), 0.05f, 0.4f),
            ["RL_Dust"] = new(new Color(0.79f, 0.76f, 0.71f), 0f, 0.05f),
            ["RL_Graphite"] = new(new Color(0.24f, 0.26f, 0.29f), 0.5f, 0.45f),
            ["RL_Slate"] = new(new Color(0.16f, 0.18f, 0.2f), 0.4f, 0.45f),
            ["RL_Soot"] = new(new Color(0.06f, 0.055f, 0.05f), 0f, 0.05f),
            ["RL_Tyre"] = new(new Color(0.08f, 0.08f, 0.09f), 0f, 0.15f),
            ["RL_Steel"] = new(new Color(0.4f, 0.41f, 0.44f), 0.9f, 0.6f),
            ["RL_Bolt"] = new(new Color(0.3f, 0.31f, 0.33f), 0.9f, 0.55f),
            ["RL_ChevronBlack"] = new(new Color(0.1f, 0.11f, 0.125f), 0f, 0.3f),
            ["RL_Seam"] = new(new Color(0.04f, 0.04f, 0.045f), 0.2f, 0.3f),
            ["RL_Stencil"] = new(new Color(0.12f, 0.125f, 0.135f), 0f, 0.3f),
            ["RL_Lens"] = new(new Color(0.2f, 0.01f, 0.1f), 0f, 0.9f, new Color(1f, 0.16f, 0.62f) * 2f),
            ["RL_LensBack"] = new(new Color(0.01f, 0.01f, 0.012f), 0f, 0.7f),
            ["RL_EmitterGlow"] = new(new Color(0.4f, 0.05f, 0.25f), 0f, 0.7f, new Color(1f, 0.16f, 0.62f) * 0.4f),
            ["RL_StatusLED"] = new(new Color(1f, 0.08f, 0.04f), 0f, 0.7f, new Color(1f, 0.08f, 0.04f) * 4f),
            // the intro's stasis vault kit (Tools/Blender/build_intro_set.py -> Assets/Resources/RivetIntro/IntroSet.fbx)
            ["Intro_Graphite"] = new(new Color(0.1f, 0.105f, 0.12f), 0.55f, 0.35f),
            ["Intro_Ceramic"] = new(new Color(0.62f, 0.63f, 0.64f), 0.1f, 0.35f),
            ["Intro_Panel"] = new(new Color(0.15f, 0.16f, 0.18f), 0.45f, 0.28f),
            ["Intro_PanelRecess"] = new(new Color(0.07f, 0.075f, 0.085f), 0.4f, 0.2f),
            ["Intro_Bolt"] = new(new Color(0.32f, 0.33f, 0.35f), 0.9f, 0.55f),
            ["Intro_RingMetal"] = new(new Color(0.45f, 0.47f, 0.5f), 0.85f, 0.55f),
            ["Intro_RingGlow"] = new(new Color(0.1f, 0.12f, 0.14f), 0f, 0.5f, new Color(0.72f, 0.9f, 1f) * 2f),
            ["Intro_HazardYellow"] = new(new Color(0.75f, 0.55f, 0.08f), 0f, 0.2f),
            ["Intro_HazardBlack"] = new(new Color(0.03f, 0.03f, 0.03f), 0f, 0.2f),
            ["Intro_LensGlass"] = new(Color.black, 0f, 0.9f, new Color(1f, 0.16f, 0.62f) * 3f),
            ["Intro_Rubber"] = new(new Color(0.05f, 0.05f, 0.055f), 0.1f, 0.3f),
            ["Intro_Copper"] = new(new Color(0.6f, 0.33f, 0.18f), 0.9f, 0.5f),
            // prop kit (Tools/Blender/build_props.py)
            ["Crate_Wood"] = new(new Color(0.42f, 0.29f, 0.17f), 0f, 0.15f),
            ["Crate_WoodDark"] = new(new Color(0.26f, 0.17f, 0.1f), 0f, 0.1f),
            ["Kit_Steel"] = new(new Color(0.42f, 0.44f, 0.47f), 0.85f, 0.55f),
            ["Kit_DarkSteel"] = new(new Color(0.12f, 0.12f, 0.13f), 0.8f, 0.5f),
            ["Kit_Rust"] = new(new Color(0.38f, 0.16f, 0.07f), 0.4f, 0.15f),
            ["Kit_RustDark"] = new(new Color(0.22f, 0.09f, 0.05f), 0.3f, 0.1f),
            ["Kit_HazardYellow"] = new(new Color(0.85f, 0.62f, 0.08f), 0f, 0.4f),
            ["Kit_HazardBlack"] = new(new Color(0.03f, 0.03f, 0.03f), 0f, 0.4f),
            ["Drum_Green"] = new(new Color(0.17f, 0.27f, 0.1f), 0.5f, 0.45f, new Color(0.1f, 0.25f, 0.03f) * 0.3f),
            ["Lantern_Glass"] = new(new Color(1f, 0.72f, 0.4f), 0f, 0.9f, new Color(1f, 0.6f, 0.25f) * 3f),
            ["Pylon_Emitter"] = new(new Color(0.4f, 1f, 0.6f), 0f, 0.8f, new Color(0.3f, 1f, 0.5f) * 4f),
            ["Bay_Glow"] = new(new Color(0.5f, 0.95f, 1f), 0f, 0.8f, new Color(0.5f, 0.95f, 1f) * 3f),
            ["Hook_Glow"] = new(new Color(0.6f, 0.55f, 1f), 0f, 0.7f, new Color(0.5f, 0.45f, 1f) * 1.2f),
            ["Orb_Glow"] = new(new Color(0.25f, 0.6f, 0.72f), 0f, 0.9f, new Color(0.35f, 0.8f, 1f) * 1.3f),
            ["Lamp_Bulb"] = new(new Color(1f, 0.85f, 0.6f), 0f, 0.9f, new Color(1f, 0.8f, 0.5f) * 6f),
            // Deep Storage vault kit (build_props.py, Act One art pass): hex panels, sockets, the column member
            ["Vault_Panel"] = new(new Color(0.2f, 0.215f, 0.24f), 0.25f, 0.3f),
            ["Vault_PanelPlate"] = new(new Color(0.15f, 0.16f, 0.18f), 0.2f, 0.25f),
            ["Vault_Dust"] = new(new Color(0.46f, 0.44f, 0.4f), 0f, 0.05f),
            ["Vault_Socket"] = new(new Color(0.02f, 0.02f, 0.025f), 0.2f, 0.2f),
            ["Vault_BrokenEdge"] = new(new Color(0.36f, 0.37f, 0.39f), 0.3f, 0.4f),
            ["Vault_Bolt"] = new(new Color(0.32f, 0.33f, 0.35f), 0.9f, 0.55f),
            ["Vault_Fin"] = new(new Color(0.28f, 0.29f, 0.31f), 0.85f, 0.6f),
            ["Vault_Conduit"] = new(new Color(0.06f, 0.06f, 0.065f), 0.3f, 0.4f),
            ["Vault_LED"] = new(new Color(1f, 0.25f, 0.08f), 0f, 0.6f, new Color(1f, 0.25f, 0.08f) * 3f),
            ["Vault_Column"] = new(new Color(0.11f, 0.115f, 0.13f), 0.55f, 0.4f),
            ["Vault_HazardYellow"] = new(new Color(0.72f, 0.54f, 0.08f), 0f, 0.25f),
            ["Vault_HazardBlack"] = new(new Color(0.03f, 0.03f, 0.03f), 0f, 0.2f),
            ["Vault_EmergencyLens"] = new(new Color(0.4f, 0.05f, 0.02f), 0f, 0.6f, new Color(1f, 0.2f, 0.05f) * 1.6f),
            // Act Two city kit (Tools/Blender/build_city_props.py -> Assets/Resources/RivetCity/CityProps.fbx)
            ["City_Concrete"] = new(new Color(0.22f, 0.215f, 0.2f), 0f, 0.05f),
            ["City_ConcreteBurnt"] = new(new Color(0.105f, 0.1f, 0.094f), 0f, 0.05f),
            ["City_Soot"] = new(new Color(0.035f, 0.032f, 0.03f), 0f, 0f),
            ["City_Rebar"] = new(new Color(0.17f, 0.075f, 0.035f), 0.5f, 0.15f),
            ["City_Rust"] = new(new Color(0.2f, 0.085f, 0.04f), 0.35f, 0.1f),
            ["City_RustDark"] = new(new Color(0.085f, 0.042f, 0.028f), 0.3f, 0.1f),
            ["City_Char"] = new(new Color(0.032f, 0.03f, 0.029f), 0.4f, 0.2f),
            ["City_PaintFaded"] = new(new Color(0.075f, 0.08f, 0.075f), 0.2f, 0.15f),
            ["City_PaintStripe"] = new(new Color(0.2f, 0.14f, 0.065f), 0.1f, 0.15f),
            ["City_SteelDark"] = new(new Color(0.09f, 0.09f, 0.095f), 0.8f, 0.4f),
            ["City_Interior"] = new(new Color(0.015f, 0.014f, 0.013f), 0f, 0f),
            ["City_Glass"] = new(new Color(0.12f, 0.14f, 0.14f), 0f, 0.85f),
            ["City_Ember"] = new(new Color(0.6f, 0.18f, 0.04f), 0f, 0.2f, new Color(1f, 0.32f, 0.06f) * 2f),
            // Corrupted Robot Scamper (Tools/Blender/build_corrupted_scamper.py): body is white under its baked albedo
            // (assign Assets/Art/Textures/CorruptedRobot_Scamper_Albedo.png as _BaseMap); the eye is driven by the game
            ["Scamper_Body"] = new(Color.white, 0.1f, 0.1f),
            ["Scamper_Sensor"] = new(new Color(0.76f, 0.12f, 0.07f), 0f, 0.12f, new Color(0.76f, 0.12f, 0.07f) * 1.6f),   // red (Matt, 2026-10-20)
            // the head cords' emitter tips (concept v0.5): green glow, its own slot so the game can pulse it; the cords
            // themselves are in the baked albedo under Scamper_Body
            ["Scamper_CableSpark"] = new(new Color(0.55f, 1f, 0.25f), 0f, 0.3f, new Color(0.55f, 1f, 0.25f) * 4f),
        };

        [MenuItem("RIVET/Remap Model Materials")]
        public static void RemapAll()
        {
            Directory.CreateDirectory(MaterialsDir);
            int remapped = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelsDir, CityModelsDir, IntroModelsDir, WatcherModelsDir, SentryModelsDir }))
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
