using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// What Sheru wears and holds. Only the cloth material changes with the stage; the model, jewellery and
    /// rig stay the same. Also holds the gun that is fixed to his near hand (hidden until he has it).
    /// </summary>
    public sealed class SheruOutfit : MonoBehaviour
    {
        [System.Serializable]
        public struct StageSuit { public StageId stage; public Material material; }

        public Renderer body;
        [Tooltip("Worn in every stage that is not listed below.")]
        public Material usual;
        public StageSuit[] suits;
        [Header("Gun power-up")]
        public Transform gun;
        public Transform muzzle;
        [Tooltip("Kicks back with every shot.")]
        public Transform slide;
        [Header("Hoverboard power-up")]
        public Transform board;

        public void Wear(StageId stage)
        {
            if (!body || !usual) return;
            var m = usual;
            if (suits != null) foreach (var s in suits) if (s.stage == stage && s.material) m = s.material;
            var all = body.sharedMaterials; // slot 0 is the cloth, 1 the jewellery
            if (all.Length == 0 || all[0] == m) return;
            all[0] = m;
            body.sharedMaterials = all;
        }
    }
}
