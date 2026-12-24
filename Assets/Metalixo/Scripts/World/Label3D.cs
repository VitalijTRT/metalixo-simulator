using UnityEngine;

namespace Metalixo
{
    /// <summary>Text that floats in the world and turns to the viewer.</summary>
    public class Label3D
    {
        public readonly Transform t; readonly TextMesh text; readonly MeshRenderer mr; string last; bool shown = true;
        public Label3D(Transform parent, Font f, Material m, Color c, float size)
        {
            var g = new GameObject("label"); t = g.transform; t.SetParent(parent, false); text = g.AddComponent<TextMesh>(); mr = g.GetComponent<MeshRenderer>(); text.font = f; text.fontSize = 72; text.characterSize = size * .14f; text.anchor = TextAnchor.LowerCenter; text.alignment = TextAlignment.Center; text.color = c;
            mr.sharedMaterial = f ? f.material : m; if (m && f) { var k = new Material(m) { mainTexture = f.material.mainTexture }; mr.sharedMaterial = k; Font.textureRebuilt += x => { if (x == f && k) k.mainTexture = f.material.mainTexture; }; }
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; Show(false);
        }
        public void Show(bool v) { if (v != shown) { shown = v; t.gameObject.SetActive(v); } }
        public void Set(string s, Vector3 p, Vector3 eye) { if (s != last) text.text = last = s; Show(true); t.position = p; var d = p - eye; if (d.sqrMagnitude > .001f) t.rotation = Quaternion.LookRotation(d); }
        public Color Color { set => text.color = value; }

        public static string Wrap(string s, int w)
        {
            var sb = new System.Text.StringBuilder(); int n = 0; foreach (var x in s.Split(' ')) { if (n > 0 && n + x.Length > w) { sb.Append('\n'); n = 0; } else if (n > 0) { sb.Append(' '); n++; } sb.Append(x); n += x.Length; } return sb.ToString();
        }
    }
}
