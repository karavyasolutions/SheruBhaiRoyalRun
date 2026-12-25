using UnityEngine;

namespace CanyonRexDash
{
    /// <summary>
    /// Secondary motion for tails, scarves and crests. Each bone lags behind the rotation
    /// its parent would give it, and the whole chain can be bent (side-view Z axis) by the
    /// animator. Runs in LateUpdate after the primary pose is set. No allocations per frame.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class SpringChain : MonoBehaviour
    {
        [Tooltip("Bones from root to tip. Each must be a child (direct or indirect) of the previous.")]
        public Transform[] bones;
        [Tooltip("Higher = stiffer (follows the parent faster).")]
        [Min(0.1f)] public float stiffness = 14f;
        [Tooltip("Tip bones get this many times less stiffness than the root bone.")]
        [Min(1f)] public float tipLooseness = 2.2f;
        [Tooltip("How much each successive bone receives of the bend (root..tip).")]
        public AnimationCurve bendWeight = AnimationCurve.Linear(0f, 1f, 1f, 0.6f);

        /// <summary>Extra bend in degrees around local Z, set by the animator every frame.</summary>
        [System.NonSerialized] public float bendDegrees;

        Quaternion[] _rest;
        Quaternion[] _world;
        bool _initialised;

        void OnEnable() => Snap();

        /// <summary>Re-capture rest pose and remove lag (call after teleporting/resetting).</summary>
        public void Snap()
        {
            if (bones == null || bones.Length == 0) return;
            if (!_initialised)
            {
                _rest = new Quaternion[bones.Length];
                _world = new Quaternion[bones.Length];
                for (int i = 0; i < bones.Length; i++) _rest[i] = bones[i].localRotation;
                _initialised = true;
            }
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].localRotation = _rest[i];
                _world[i] = bones[i].rotation;
            }
        }

        void LateUpdate()
        {
            if (!_initialised) return;
            float dt = Time.deltaTime;
            int n = bones.Length;
            for (int i = 0; i < n; i++)
            {
                var bone = bones[i];
                float t01 = n > 1 ? (float)i / (n - 1) : 0f;
                var targetLocal = _rest[i] * Quaternion.Euler(0f, 0f, bendDegrees * bendWeight.Evaluate(t01));
                var parent = bone.parent;
                var targetWorld = parent ? parent.rotation * targetLocal : targetLocal;

                float k = stiffness / Mathf.Lerp(1f, tipLooseness, t01);
                float a = 1f - Mathf.Exp(-k * dt);
                _world[i] = Quaternion.Slerp(_world[i], targetWorld, a);
                bone.rotation = _world[i];
            }
        }
    }
}
