using System.Collections.Generic;
using UnityEngine;

namespace Rivet.Game
{
    // The Destroyed Buildings and Debris Pack pieces Act Two dresses its streets with (Assets/PostApocalypticBuildings,
    // URP prefabs), kept as an asset in Resources/RivetCity so the game can find them without a scene reference and a
    // build carries only the pieces listed here. Made by menu RIVET/Create City Ruin Art, which also measures each
    // prefab's bounds (pack units are metres; CityVisuals scales them down to the street).
    [CreateAssetMenu(menuName = "RIVET/City Ruin Art")]
    public class CityRuinArt : ScriptableObject
    {
        public const string ResourcePath = "RivetCity/CityRuinArt";

        public enum Band { Street, Near, Far, Debris }

        [System.Serializable]
        public class Piece
        {
            public string name;
            public GameObject prefab;
            public Band band;
            public float yaw;          // turns the piece so its broken face looks at the camera; -1 = any quarter turn
            public float weight = 1;
            public Bounds bounds;      // local bounds of the prefab at scale 1, yaw 0 (metres)
        }

        public List<Piece> pieces = new();
        public Texture2D ground, groundNormal;   // the pack's broken dirt-and-asphalt ground, for the city streets

        public bool Complete => pieces.Count > 0 && pieces.TrueForAll(p => p.prefab);

        public List<Piece> InBand(Band b) => pieces.FindAll(p => p.band == b && p.prefab);
    }
}
