using UnityEngine;

namespace Rivet.Game
{
    // The Heavy Loader's model and clips (Assets/Art/Models/CorruptedRobot_Loader.fbx), kept as an asset in
    // Resources/RivetEnemies so the game can find them without a scene reference. Made by menu RIVET/Create Loader Art.
    [CreateAssetMenu(menuName = "RIVET/Loader Art")]
    public class LoaderArt : ScriptableObject
    {
        public const string ResourcePath = "RivetEnemies/LoaderArt";

        public GameObject model;
        public AnimationClip wander, idle, sense, attack;
        public AnimationClip spin, recal;   // the Mega Loader's spin slash and its recalibration pause

        public bool Complete => model && wander && idle && sense && attack;
        public bool HasMega => spin && recal;
    }
}
