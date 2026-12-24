using System.Collections.Generic;
using UnityEngine;

namespace Metalixo
{
    /// <summary>Keeps Unity objects in step with the scene graph of the game core and smooths between its steps.</summary>
    public class NodeSync
    {
        class Node
        {
            public Transform t; public MeshFilter mf; public MeshRenderer mr; public Mesh own;
            public Vector3 p0, p1, s1; public Quaternion q0, q1; public bool moving; public float at;
            public List<GameObject> copies;
        }

        readonly WorldRoot root;
        readonly Dictionary<int, Node> map = new Dictionary<int, Node>();
        readonly Dictionary<int, Material> mats = new Dictionary<int, Material>();
        readonly Dictionary<string, Material> named = new Dictionary<string, Material>();
        readonly List<Node> active = new List<Node>();
        readonly Dictionary<string, Transform> templates = new Dictionary<string, Transform>();
        public System.Func<string, string, Transform> joint;   // (person, bone) → where held things go
        public float step = .033f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Metallic = Shader.PropertyToID("_Metallic"), Smooth = Shader.PropertyToID("_Smoothness"), Emis = Shader.PropertyToID("_EmissionColor"), Cull = Shader.PropertyToID("_Cull");

        public NodeSync(WorldRoot w)
        {
            root = w;
            for (int i = 0; i < w.nodes.Length; i++) if (w.nodes[i]) map[i] = new Node { t = w.nodes[i], s1 = w.nodes[i].localScale };
            foreach (var m in w.materials) if (m) named[m.name] = m;
            foreach (var t in w.templates) templates[t.name] = t.source;
        }

        public Transform Get(int id) => map.TryGetValue(id, out var n) ? n.t : null;

        static float F(object o) => o is float f ? f : 0;

        public bool Handle(object[] e)
        {
            switch ((string)e[0])
            {
                case "node": Create((int)F(e[1]), (int)F(e[2]), (object[])e[3], (string)e[4]); return true;
                case "joint": { var t = joint?.Invoke((string)e[2], (string)e[3]); if (t) map[(int)F(e[1])] = new Node { t = t }; return true; }
                case "trs": Move((int)F(e[1]), (object[])e[2]); return true;
                case "parent":
                    if (map.TryGetValue((int)F(e[1]), out var c))
                    {
                        c.t.SetParent(Parent((int)F(e[2])), true); Apply(c, (object[])e[3], true);
                    }
                    return true;
                case "kill": Kill((int)F(e[1])); return true;
                case "hide": if (map.TryGetValue((int)F(e[1]), out var h)) h.t.gameObject.SetActive(false); return true;
                case "mat": MakeMaterial((int)F(e[1]), (Dictionary<string, object>)e[2]); return true;
                case "geo":
                    {
                        if (!map.TryGetValue((int)F(e[1]), out var n)) return true;
                        Renderer(n); n.mf.sharedMesh = PrimMesh.Get((string)e[2], (object[])e[3], (object[])e[4], F(e[5]), e[6] is object[]);
                        SetMats(n, e[6]); return true;
                    }
                case "mesh":
                    {
                        if (!map.TryGetValue((int)F(e[1]), out var n)) return true;
                        Renderer(n); if (!n.own) { n.own = new Mesh { name = "live" }; n.own.MarkDynamic(); }
                        var a = (object[])e[2]; PrimMesh.FromArrays(n.own, (float[])a[0], a[1] as float[], a[2] as float[], a[3] as int[], e[4] as object[]);
                        n.mf.sharedMesh = n.own; SetMats(n, e[3]); return true;
                    }
                case "inst": Instances((int)F(e[1]), (int)F(e[2]), (float[])e[3]); return true;
                case "tmpl": Template((int)F(e[1]), (string)e[2], e[3] as object[], e[4]); return true;
                case "light": return true;
            }
            return false;
        }

        Transform Parent(int id) => map.TryGetValue(id, out var p) ? p.t : root.transform;

        void Create(int id, int par, object[] trs, string name)
        {
            var n = new Node { t = new GameObject(string.IsNullOrEmpty(name) ? "part" : name).transform };
            n.t.SetParent(Parent(par), false); map[id] = n; Apply(n, trs, true);
        }

        void Apply(Node n, object[] v, bool now)
        {
            var p = PrimMesh.V(F(v[0]), F(v[1]), F(v[2])); var q = PrimMesh.Q(F(v[3]), F(v[4]), F(v[5]), F(v[6])); n.s1 = new Vector3(F(v[7]), F(v[8]), F(v[9]));
            bool vis = F(v[10]) > 0; bool was = n.t.gameObject.activeSelf;
            if (vis != was) n.t.gameObject.SetActive(vis);
            if (n.t.localScale != n.s1) n.t.localScale = n.s1;
            if (now || !was || (p - n.t.localPosition).sqrMagnitude > 1.2f) { n.t.localPosition = p; n.t.localRotation = q; n.moving = false; return; }
            n.p0 = n.t.localPosition; n.q0 = n.t.localRotation; n.p1 = p; n.q1 = q; n.at = 0;
            if (!n.moving) { n.moving = true; active.Add(n); }
        }

        void Move(int id, object[] v) { if (map.TryGetValue(id, out var n) && n.t) Apply(n, v, false); }

        void Kill(int id)
        {
            if (!map.TryGetValue(id, out var n)) return;
            map.Remove(id); if (n.own) Object.Destroy(n.own); if (n.t) Object.Destroy(n.t.gameObject);
        }

        /// <summary>Every rendered frame: glide to the newest known place.</summary>
        public void Glide(float dt)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var n = active[i];
                if (!n.t || !n.moving) { active.RemoveAt(i); n.moving = false; continue; }
                n.at += dt / Mathf.Max(.012f, step);
                float k = Mathf.Min(1, n.at);
                n.t.localPosition = Vector3.LerpUnclamped(n.p0, n.p1, k); n.t.localRotation = Quaternion.Slerp(n.q0, n.q1, k);
                if (n.at >= 1) { n.moving = false; active.RemoveAt(i); }
            }
        }

        void Renderer(Node n)
        {
            if (n.mf) return;
            n.mf = n.t.gameObject.AddComponent<MeshFilter>(); n.mr = n.t.gameObject.AddComponent<MeshRenderer>();
        }

        void SetMats(Node n, object ids)
        {
            if (ids is object[] l) { var a = new Material[l.Length]; for (int i = 0; i < a.Length; i++) a[i] = Mat((int)F(l[i])); n.mr.sharedMaterials = a; }
            else n.mr.sharedMaterial = Mat((int)F(ids));
        }

        Material Mat(int id) => mats.TryGetValue(id, out var m) ? m : root.litOpaque;

        void MakeMaterial(int id, Dictionary<string, object> d)
        {
            string name = d["n"] as string; Color c = Hex(d["c"] as string);
            if (!string.IsNullOrEmpty(name) && named.TryGetValue(name, out var have)) { mats[id] = have; return; }
            float a = F(d["a"]), ei = F(d["ei"]); Color e = Hex(d["e"] as string); bool glow = ei > 0 && e.maxColorComponent > .01f;
            var m = new Material(a < .99f ? root.litGlass : glow ? root.litGlow : root.litOpaque) { name = string.IsNullOrEmpty(name) ? "live" + id : name };
            c.a = a; m.SetColor(BaseColor, c); m.SetFloat(Metallic, F(d["m"])); m.SetFloat(Smooth, Mathf.Clamp01(1 - F(d["r"])));
            if (glow) m.SetColor(Emis, e.linear * ei);
            m.SetFloat(Cull, F(d["two"]) > 0 ? 0 : 2);
            mats[id] = m;
        }

        public static Color Hex(string s) => ColorUtility.TryParseHtmlString("#" + s, out var c) ? c : Color.white;

        void Instances(int id, int count, float[] m)
        {
            if (!map.TryGetValue(id, out var n) || !n.mf) return;
            n.mr.enabled = false; if (n.copies == null) n.copies = new List<GameObject>();
            for (int i = 0; i < count; i++)
            {
                if (n.copies.Count <= i)
                {
                    var g = new GameObject("blank"); g.transform.SetParent(n.t, false); g.AddComponent<MeshFilter>().sharedMesh = n.mf.sharedMesh; g.AddComponent<MeshRenderer>().sharedMaterials = n.mr.sharedMaterials; n.copies.Add(g);
                }
                var o = n.copies[i]; o.SetActive(true); o.GetComponent<MeshRenderer>().sharedMaterials = n.mr.sharedMaterials;
                int k = i * 16; o.transform.localPosition = new Vector3(m[k + 12], m[k + 13], -m[k + 14]); o.transform.localScale = new Vector3(new Vector3(m[k], m[k + 1], m[k + 2]).magnitude, new Vector3(m[k + 4], m[k + 5], m[k + 6]).magnitude, new Vector3(m[k + 8], m[k + 9], m[k + 10]).magnitude);
            }
            for (int i = count; i < n.copies.Count; i++) n.copies[i].SetActive(false);
        }

        void Template(int id, string name, object[] arg, object tint)
        {
            if (!map.TryGetValue(id, out var n) || !templates.TryGetValue(name, out var src) || !src) return;
            var c = Object.Instantiate(src.gameObject, n.t); c.SetActive(true); c.transform.localPosition = Vector3.zero; c.transform.localRotation = Quaternion.identity;
            if (arg != null && arg.Length >= 2)
            {
                // a coil: match width and diameter
                var b = new Bounds(); bool any = false;
                foreach (var r in c.GetComponentsInChildren<MeshFilter>()) { var mb = r.sharedMesh.bounds; var ctr = c.transform.InverseTransformPoint(r.transform.TransformPoint(mb.center)); var sz = mb.size; if (!any) { b = new Bounds(ctr, sz); any = true; } else b.Encapsulate(new Bounds(ctr, sz)); }
                float w = F(arg[0]) + .001f, od = F(arg[1]); if (any && b.size.x > .001f) c.transform.localScale = new Vector3(w / b.size.x, od / b.size.y, od / b.size.z);
            }
            if (tint != null)
            {
                Color col = tint is string s ? (s.StartsWith("#") ? Hex(s.Substring(1)) : Color.white) : Num(F(tint)); var m = new Material(root.litOpaque); m.SetColor(BaseColor, col); m.SetFloat(Metallic, .25f); m.SetFloat(Smooth, .6f);
                foreach (var r in c.GetComponentsInChildren<MeshRenderer>()) { var a = r.sharedMaterials; for (int i = 0; i < a.Length; i++) if (a[i] && a[i].name.StartsWith("coilOuter")) a[i] = m; r.sharedMaterials = a; }
            }
        }

        static Color Num(float f) { int i = (int)f; return new Color(((i >> 16) & 255) / 255f, ((i >> 8) & 255) / 255f, (i & 255) / 255f); }
    }
}
