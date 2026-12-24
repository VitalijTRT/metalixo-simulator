using UnityEngine;

namespace Metalixo
{
    /// <summary>A work glove that follows a controller and closes its fingers with the buttons.</summary>
    public class HandView
    {
        public readonly Transform root; readonly Transform[] bones; readonly Quaternion[] rest; readonly SkinnedMeshRenderer skin; float index, fist, thumb;
        public HandView(SkinnedMeshRenderer s, Transform[] b) { skin = s; bones = b; root = s ? s.transform.parent : null; rest = new Quaternion[b.Length]; for (int i = 0; i < b.Length; i++) rest[i] = b[i].localRotation; }
        public void Show(bool v) { if (root && root.gameObject.activeSelf != v) root.gameObject.SetActive(v); }

        public void Pose(Vector3 p, Quaternion q, float trigger, float grip, bool thumbDown, float dt)
        {
            if (!root) return; root.SetPositionAndRotation(p, q); float k = 1 - Mathf.Exp(-dt * 18); index = Mathf.Lerp(index, Mathf.Max(trigger, grip * .25f), k); fist = Mathf.Lerp(fist, grip, k); thumb = Mathf.Lerp(thumb, thumbDown || grip > .5f ? 1 : 0, k);
            for (int i = 0; i < bones.Length; i++)
            {
                string n = bones[i].name; if (n.EndsWith("tip") || n.Contains("metacarpal") && !n.StartsWith("thumb") || n == "wrist") continue;
                float c = n.StartsWith("index") ? index : n.StartsWith("thumb") ? thumb * .45f : fist; float a = n.StartsWith("thumb") ? 40 : n.Contains("proximal") ? 62 : n.Contains("intermediate") ? 82 : 52;
                bones[i].localRotation = rest[i] * Quaternion.Euler(8 + c * a, 0, 0);
            }
        }
    }
}
