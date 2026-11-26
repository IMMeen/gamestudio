using UnityEngine;

namespace Rivet.Game
{
    // The Flinger's model and clips (Assets/Art/Models/CorruptedRobot_Flinger.fbx), kept as an asset in
    // Resources/RivetEnemies so the game can find them without a scene reference. Made by menu RIVET/Create Flinger Art.
    [CreateAssetMenu(menuName = "RIVET/Flinger Art")]
    public class FlingerArt : ScriptableObject
    {
        public const string ResourcePath = "RivetEnemies/FlingerArt";

        public GameObject model;
        public AnimationClip idle, roll, windup, throwClip, reload, disabled;

        public bool Complete => model && idle && roll && windup && throwClip && reload && disabled;
    }
}
