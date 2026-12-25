using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>Root of one stage's scenery: parallax layers, light shafts, ambient particles, ground.</summary>
    public sealed class StageEnvironment : MonoBehaviour
    {
        public StageId id;
        public Renderer[] lightShafts;
        [Tooltip("Dust motes, pollen or embers.")]
        public ParticleSystem ambientParticles;
        public GroundDeformer ground;
    }
}
