using Rivet.Game;
using UnityEditor;
using UnityEngine;

namespace Rivet.EditorTools
{
    // Builds Resources/RivetCity/CityRuinArt.asset: the Destroyed Buildings and Debris Pack prefabs Act Two uses, which
    // band of the street each one dresses, and their measured bounds. Re-run after changing the list or the pack.
    public static class CityRuinArtMenu
    {
        const string Pack = "Assets/PostApocalypticBuildings/URP/Prefabs/";
        const string AssetPath = "Assets/Resources/RivetCity/CityRuinArt.asset";

        // name, band, yaw, weight. Street: rubble, wall stubs, pillars and rebar along the back edge of the play strip.
        // Near: low gutted blocks behind it. Far: the big ruined towers further back. Debris: the tremor chunks.
        // yaw -1: any quarter turn (CityVisuals picks one per placement)
        static readonly (string name, CityRuinArt.Band band, float yaw, float weight)[] List =
        {
            ("rubble1", CityRuinArt.Band.Street, 0, 2), ("rubble2", CityRuinArt.Band.Street, 0, 1), ("rubble3", CityRuinArt.Band.Street, 0, 2),
            ("broken-pillar1", CityRuinArt.Band.Street, 0, 1.5f), ("broken-wall1", CityRuinArt.Band.Street, 0, 1), ("broken-wall2", CityRuinArt.Band.Street, 0, 1),
            ("broken-wall10", CityRuinArt.Band.Street, 0, 1), ("broken-wall12", CityRuinArt.Band.Street, 0, 1),
            ("concrete2", CityRuinArt.Band.Street, 0, 1), ("concrete3", CityRuinArt.Band.Street, 0, 1.5f), ("eletric-box", CityRuinArt.Band.Street, 0, 0.5f),

            // only the pack's destroyed variants (its plain buildings are whole); yaw -1 = any quarter turn, since every side is broken
            ("building1-variant1", CityRuinArt.Band.Near, -1, 1), ("building3-variant1", CityRuinArt.Band.Near, -1, 1), ("building4-variant1", CityRuinArt.Band.Near, -1, 1),
            ("building4-variant2", CityRuinArt.Band.Near, -1, 1), ("building4-variant3", CityRuinArt.Band.Near, -1, 1), ("building5-variant1", CityRuinArt.Band.Near, -1, 1),
            ("building6-varian1", CityRuinArt.Band.Near, -1, 1), ("building7-variant1", CityRuinArt.Band.Near, -1, 1), ("building2-variant2", CityRuinArt.Band.Near, -1, 1.5f),
            ("building5-variant2", CityRuinArt.Band.Near, -1, 1),

            ("building9", CityRuinArt.Band.Far, -1, 1.2f), ("building9-variation1", CityRuinArt.Band.Far, -1, 1.2f), ("building8", CityRuinArt.Band.Far, -1, 1),
            ("building8-variation1", CityRuinArt.Band.Far, -1, 1), ("building8-variation2", CityRuinArt.Band.Far, -1, 0.7f), ("building2-variant1", CityRuinArt.Band.Far, -1, 0.8f),
            ("building10", CityRuinArt.Band.Far, -1, 0.3f), ("building10-variant1", CityRuinArt.Band.Far, -1, 0.3f),

            ("concrete3", CityRuinArt.Band.Debris, 0, 1), ("concrete2", CityRuinArt.Band.Debris, 0, 1), ("broken-wall11", CityRuinArt.Band.Debris, 0, 1),
        };

        [MenuItem("RIVET/Create City Ruin Art")]
        public static void Create()
        {
            var art = AssetDatabase.LoadAssetAtPath<CityRuinArt>(AssetPath);
            if (!art) { art = ScriptableObject.CreateInstance<CityRuinArt>(); AssetDatabase.CreateAsset(art, AssetPath); }
            art.pieces.Clear();
            int missing = 0;
            foreach (var (name, band, yaw, weight) in List)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Pack + name + ".prefab");
                if (!prefab) { Debug.LogError($"RIVET: city ruin piece missing: {name}"); missing++; continue; }
                art.pieces.Add(new CityRuinArt.Piece { name = name, prefab = prefab, band = band, yaw = yaw, weight = weight, bounds = Measure(prefab) });
            }
            art.ground = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/PostApocalypticBuildings/Textures/T_ground1_color.png");
            art.groundNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/PostApocalypticBuildings/Textures/T_ground1_normal.png");
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            Debug.Log($"RIVET: city ruin art made, {art.pieces.Count} pieces ({missing} missing)");
        }

        // bounds of the highest-detail renderers, in the prefab's own space
        static Bounds Measure(GameObject prefab)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            Renderer[] rs;
            var lod = go.GetComponent<LODGroup>();
            rs = lod && lod.lodCount > 0 ? lod.GetLODs()[0].renderers : go.GetComponentsInChildren<Renderer>();
            var b = new Bounds();
            bool any = false;
            foreach (var r in rs)
            {
                if (!r) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            Object.DestroyImmediate(go);
            return b;
        }
    }
}
