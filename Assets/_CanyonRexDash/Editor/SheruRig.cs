using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CanyonRexDash.EditorTools
{
    /// <summary>
    /// Gives Sheru's skeleton the joints a body needs to look alive: a second spine joint, collar bones, wrists and
    /// toes. Only the skin weights and the bone tree change. Every vertex stays where it was in the rest pose, so
    /// face, proportions, clothes and materials are untouched. Can be run again at any time.
    /// </summary>
    public static class SheruRig
    {
        const string Root = "Assets/_CanyonRexDash", ScenePath = Root + "/Scenes/Game.unity";
        // 0 Torso, 1 Neck, 2 Arm_L, 3 Forearm_L, 4 Arm_R, 5 Forearm_R, 6 Leg_L, 7 Knee_L, 8 Leg_R, 9 Knee_R, 10 Ankle_L, 11 Ankle_R, 12 Chest, then:
        const int Spine = 13, ShoulderL = 14, HandL = 16, ToeL = 18, Count = 20;

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>Joints in the rest pose, metres; -Z is his left.</summary>
        static readonly Vector3[] Rest =
        {
            V(0f, 0.68f, 0f), V(-0.008f, 1.264f, 0f), V(-0.004f, 1.19f, -0.212f), V(0f, 0.94f, -0.302f), V(-0.004f, 1.19f, 0.212f), V(0f, 0.94f, 0.302f),
            V(0f, 0.664f, -0.1f), V(0.005f, 0.376f, -0.136f), V(0f, 0.664f, 0.1f), V(0.005f, 0.376f, 0.136f), V(0f, 0.12f, -0.152f), V(0f, 0.12f, 0.152f), V(0f, 1f, 0f),
            V(0f, 0.8f, 0f), V(0f, 1.2f, -0.07f), V(0f, 1.2f, 0.07f), V(0.04f, 0.725f, -0.278f), V(0.04f, 0.725f, 0.278f), V(0.085f, 0.035f, -0.17f), V(0.085f, 0.035f, 0.17f),
        };

        [MenuItem("Tools/Sheru Bhai Royal Run/Character/Upgrade Skeleton")]
        public static void Upgrade()
        {
            UpgradeAssets();
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var menu = UnityEngine.Object.FindAnyObjectByType<HomeShowcase>(FindObjectsInactive.Include);
            if (menu && menu.hero) Bones(menu.hero.gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>The meshes and the prefab, without the scene.</summary>
        public static void UpgradeAssets()
        {
            foreach (var name in new[] { "Sheru_Hi", "Sheru_Lo" }) Weights(AssetDatabase.LoadAssetAtPath<Mesh>($"{Root}/Art/Meshes/{name}.asset"));
            var root = PrefabUtility.LoadPrefabContents(SheruBuilder.PrefabPath);
            try { Bones(root); PrefabUtility.SaveAsPrefabAsset(root, SheruBuilder.PrefabPath); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }

        static float Ramp(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

        static void Weights(Mesh m)
        {
            var v = m.vertices; var all = m.boneWeights;
            var w = new float[Count]; var order = new int[Count];
            for (int i = 0; i < v.Length; i++)
            {
                Array.Clear(w, 0, Count);
                var b = all[i];
                w[b.boneIndex0] += b.weight0; w[b.boneIndex1] += b.weight1; w[b.boneIndex2] += b.weight2; w[b.boneIndex3] += b.weight3;
                // back to the plain limbs first, so that running this twice changes nothing
                w[0] += w[12] + w[Spine] + w[ShoulderL] + w[ShoulderL + 1]; w[12] = w[Spine] = w[ShoulderL] = w[ShoulderL + 1] = 0f;
                for (int s = 0; s < 2; s++) { w[3 + s * 2] += w[HandL + s]; w[HandL + s] = 0f; w[10 + s] += w[ToeL + s]; w[ToeL + s] = 0f; }

                float x = v[i].x, y = v[i].y, z = v[i].z, trunk = w[0];
                float upper = Ramp(0.86f, 1.1f, y), above = Ramp(0.68f, 0.88f, y);
                float cap = upper * Ramp(0.08f, 0.2f, Mathf.Abs(z)) * Ramp(1f, 1.16f, y) * 0.85f; // moves with the shoulder
                w[0] = trunk * (1f - above); w[Spine] = trunk * (above - upper * above); w[12] = trunk * (upper * above - cap);
                w[ShoulderL + (z < 0f ? 0 : 1)] = trunk * cap;
                for (int s = 0; s < 2; s++)
                {
                    float hand = w[3 + s * 2] * Ramp(0.75f, 0.7f, y); w[HandL + s] = hand; w[3 + s * 2] -= hand;
                    float toe = w[10 + s] * Ramp(0.055f, 0.115f, x); w[ToeL + s] = toe; w[10 + s] -= toe;
                }
                for (int k = 0; k < Count; k++) order[k] = k;
                Array.Sort(order, (p, q) => w[q] != w[p] ? w[q].CompareTo(w[p]) : p.CompareTo(q));
                float sum = w[order[0]] + w[order[1]] + w[order[2]] + w[order[3]];
                all[i] = new BoneWeight
                {
                    boneIndex0 = order[0], boneIndex1 = order[1], boneIndex2 = order[2], boneIndex3 = order[3],
                    weight0 = w[order[0]] / sum, weight1 = w[order[1]] / sum, weight2 = w[order[2]] / sum, weight3 = w[order[3]] / sum,
                };
            }
            m.boneWeights = all;
            m.bindposes = Rest.Select(p => Matrix4x4.Translate(-p)).ToArray();
            m.UploadMeshData(false);
            EditorUtility.SetDirty(m);
        }

        static void Bones(GameObject root)
        {
            var skin = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == "Skin");
            var old = skin.bones;
            var b = new Transform[Count];
            Array.Copy(old, b, Mathf.Min(old.Length, Count));
            Transform Joint(int i, string name, Transform parent, int parentBone)
            {
                if (!b[i]) { b[i] = new GameObject(name).transform; b[i].gameObject.layer = parent.gameObject.layer; }
                b[i].SetParent(parent, false);
                b[i].localPosition = Rest[i] - Rest[parentBone];
                return b[i];
            }
            void Under(Transform child, int at, Transform parent, int parentBone) { child.SetParent(parent, false); child.localPosition = Rest[at] - Rest[parentBone]; }

            var chest = b[12];
            if (!b[Spine])
            {
                var body = chest.parent;
                var spine = Joint(Spine, "Spine", body, 0);
                var shift = chest.localPosition + Rest[0] - Rest[12]; // the chest joint moves up to the ribs; what hangs on it stays put
                foreach (Transform c in chest) c.localPosition += shift;
                Under(chest, 12, spine, Spine);
            }
            for (int s = 0; s < 2; s++)
            {
                string side = s == 0 ? "_L" : "_R";
                Under(b[2 + s * 2], 2 + s * 2, Joint(ShoulderL + s, "Shoulder" + side, chest, 12), ShoulderL + s);
                bool fresh = !b[HandL + s];
                var fore = b[3 + s * 2];
                var held = fresh ? fore.Cast<Transform>().ToArray() : new Transform[0];
                var hand = Joint(HandL + s, "Hand" + side, fore, 3 + s * 2);
                foreach (var h in held) { var at = h.localPosition; h.SetParent(hand, false); h.localPosition = at - hand.localPosition; } // what he holds goes with the wrist
                Joint(ToeL + s, "Toe" + side, b[10 + s], 10 + s);
            }
            skin.bones = b;
            var human = root.GetComponent<HumanRunAnimator>();
            if (!human) return; // the menu poses its own copy
            human.spine = b[Spine]; human.shoulderL = b[ShoulderL]; human.shoulderR = b[ShoulderL + 1];
            human.handL = b[HandL]; human.handR = b[HandL + 1]; human.toeL = b[ToeL]; human.toeR = b[ToeL + 1];
        }
    }
}
