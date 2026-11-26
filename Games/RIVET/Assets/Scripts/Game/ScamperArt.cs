using UnityEngine;

namespace Rivet.Game
{
    // The Scamper's model and clips (Assets/Art/Models/CorruptedRobot_Scamper.fbx), kept as an asset in
    // Resources/RivetEnemies so the game can find them without a scene reference. Made by menu RIVET/Create Scamper Art.
    [CreateAssetMenu(menuName = "RIVET/Scamper Art")]
    public class ScamperArt : ScriptableObject
    {
        public const string ResourcePath = "RivetEnemies/ScamperArt";

        public GameObject model;
        public AnimationClip run, idle, leap, cling, tumble, flung;

        public bool Complete => model && run && idle && leap && cling && tumble && flung;
    }
}
