using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Metalixo
{
    /// <summary>Builds the simple parametric shapes the game spawns at run time (stacks, boxes, tools in hands).</summary>
    public static class PrimMesh
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();
        static readonly List<Vector3> P = new List<Vector3>(), N = new List<Vector3>();
        static readonly List<Vector2> T = new List<Vector2>();
        static readonly List<List<int>> I = new List<List<int>>();

        public static Vector3 V(float x, float y, float z) => new Vector3(x, y, -z);           // game → Unity
        public static Quaternion Q(float x, float y, float z, float w) => new Quaternion(-x, -y, z, w);

        static float A(object[] a, int i, float d) => i < a.Length && a[i] is float f ? f : d;

        public static Mesh Get(string type, object[] a, object[] ops, float worldUv, bool split)
        {
            var sb = new StringBuilder(type).Append(split ? '6' : '1').Append(worldUv);
            Key(sb, a); Key(sb, ops);
            var key = sb.ToString();
            if (cache.TryGetValue(key, out var m) && m) return m;
            P.Clear(); N.Clear(); T.Clear(); I.Clear(); I.Add(new List<int>());
            switch (type)
            {
                case "NV": Box(A(a, 0, 1), A(a, 1, 1), A(a, 2, 1), 1, 0, split); break;
                case "Oi": Box(A(a, 0, 1), A(a, 1, 1), A(a, 2, 1), (int)Mathf.Max(1, A(a, 3, 2)) * 2 + 1, A(a, 4, .1f), split); break;
                case "Dq": Plane(A(a, 0, 1), A(a, 1, 1)); break;
                case "wV": Cylinder(A(a, 0, 1), A(a, 1, 1), A(a, 2, 1), (int)A(a, 3, 32), a.Length > 5 && a[5] is bool o && o, A(a, 6, 0), A(a, 7, Mathf.PI * 2)); break;
                case "js": Cylinder(0, A(a, 0, 1), A(a, 1, 1), (int)A(a, 2, 32), a.Length > 4 && a[4] is bool c && c, 0, Mathf.PI * 2); break;
                case "jq": Sphere(A(a, 0, 1), (int)A(a, 1, 32), (int)A(a, 2, 16), A(a, 3, 0), A(a, 4, Mathf.PI * 2), A(a, 5, 0), A(a, 6, Mathf.PI)); break;
                case "CA": Disc(A(a, 0, 1), (int)A(a, 1, 32), 0, 1, true, 0, Mathf.PI * 2, true); break;
                case "tV": Torus(A(a, 0, 1), A(a, 1, .4f), (int)A(a, 2, 12), (int)A(a, 3, 48), A(a, 4, Mathf.PI * 2)); break;
                case "qA": Capsule(A(a, 0, 1), A(a, 1, 1), (int)A(a, 2, 4), (int)A(a, 3, 8)); break;
                case "$0": Lathe(a.Length > 0 ? a[0] as object[] : null, (int)A(a, 1, 12), A(a, 2, 0), A(a, 3, Mathf.PI * 2)); break;
                default: Box(.1f, .1f, .1f, 1, 0, false); break;
            }
            if (ops != null) foreach (object[] o in ops) Op((string)o[0], A(o, 1, 0), A(o, 2, 0), A(o, 3, 0));
            if (worldUv > 0)
                for (int i = 0; i < P.Count; i++)
                {
                    var n = N[i]; var p = P[i]; float x = Mathf.Abs(n.x), y = Mathf.Abs(n.y), z = Mathf.Abs(n.z);
                    T[i] = (x >= y && x >= z ? new Vector2(p.z, p.y) : y >= z ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y)) / worldUv;
                }
            m = Finish(type);
            cache[key] = m;
            return m;
        }

        static void Key(StringBuilder sb, object[] a)
        {
            if (a == null) return;
            foreach (var x in a) { sb.Append('|'); if (x is object[] n) Key(sb, n); else sb.Append(x); }
        }

        static Mesh Finish(string name)
        {
            var m = new Mesh { name = name };
            if (P.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            for (int i = 0; i < P.Count; i++) { var p = P[i]; p.z = -p.z; P[i] = p; var n = N[i]; n.z = -n.z; N[i] = n; }
            m.SetVertices(P); m.SetNormals(N); m.SetUVs(0, T); m.subMeshCount = I.Count;
            for (int s = 0; s < I.Count; s++) { var t = I[s]; for (int i = 0; i + 2 < t.Count; i += 3) { int k = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = k; } m.SetTriangles(t, s); }
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        /// <summary>A mesh whose vertices the game calculated itself (the bent sheet).</summary>
        public static void FromArrays(Mesh m, float[] p, float[] n, float[] uv, int[] idx, object[] groups)
        {
            int c = p.Length / 3; var v = new Vector3[c]; for (int i = 0; i < c; i++) v[i] = new Vector3(p[i * 3], p[i * 3 + 1], -p[i * 3 + 2]);
            m.Clear(); if (c > 65000) m.indexFormat = IndexFormat.UInt32;
            m.vertices = v;
            if (n != null) { var q = new Vector3[c]; for (int i = 0; i < c; i++) q[i] = new Vector3(n[i * 3], n[i * 3 + 1], -n[i * 3 + 2]); m.normals = q; }
            if (uv != null) { var q = new Vector2[c]; for (int i = 0; i < c; i++) q[i] = new Vector2(uv[i * 2], uv[i * 2 + 1]); m.uv = q; }
            int len = idx != null ? idx.Length : c; var t = new int[len / 3 * 3];
            for (int i = 0; i + 2 < len; i += 3) { t[i] = idx != null ? idx[i] : i; t[i + 1] = idx != null ? idx[i + 2] : i + 2; t[i + 2] = idx != null ? idx[i + 1] : i + 1; }
            if (groups == null) m.triangles = t;
            else
            {
                int subs = 0; foreach (object[] g in groups) subs = Mathf.Max(subs, (int)(float)g[2] + 1);
                m.subMeshCount = subs; var l = new List<int>[subs]; for (int i = 0; i < subs; i++) l[i] = new List<int>();
                foreach (object[] g in groups) { int s = (int)(float)g[0], e = g[1] is float f && f < 1e8f ? s + (int)f : t.Length; for (int i = s; i < e && i < t.Length; i++) l[(int)(float)g[2]].Add(t[i]); }
                for (int i = 0; i < subs; i++) m.SetTriangles(l[i], i);
            }
            if (n == null) m.RecalculateNormals();
            m.RecalculateBounds();
        }

        static void Op(string k, float x, float y, float z)
        {
            var q = k == "rotateX" ? Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right) : k == "rotateY" ? Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.up) : k == "rotateZ" ? Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.forward) : Quaternion.identity;
            for (int i = 0; i < P.Count; i++)
            {
                if (k == "translate") P[i] += new Vector3(x, y, z);
                else if (k == "scale") { P[i] = Vector3.Scale(P[i], new Vector3(x, y, z)); N[i] = Vector3.Scale(N[i], new Vector3(1 / x, 1 / y, 1 / z)).normalized; }
                else { P[i] = q * P[i]; N[i] = q * N[i]; }
            }
        }

        static int Add(Vector3 p, Vector3 n, float u, float v) { P.Add(p); N.Add(n); T.Add(new Vector2(u, v)); return P.Count - 1; }

        // all shapes below are in the game's right-handed space with counter-clockwise faces, like three.js
        static void Box(float w, float h, float d, int seg, float r, bool split)
        {
            r = Mathf.Min(r, Mathf.Min(w, Mathf.Min(h, d)) / 2);
            Vector3 half = new Vector3(w, h, d) / 2, core = half - Vector3.one * r;
            Vector3[] n = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            Vector3[] u = { Vector3.back, Vector3.forward, Vector3.right, Vector3.right, Vector3.right, Vector3.left };
            Vector3[] v = { Vector3.up, Vector3.up, Vector3.back, Vector3.forward, Vector3.up, Vector3.up };
            for (int f = 0; f < 6; f++)
            {
                if (split && f > 0) I.Add(new List<int>());
                var t = I[I.Count - 1]; int b = P.Count;
                for (int y = 0; y <= seg; y++)
                    for (int x = 0; x <= seg; x++)
                    {
                        float a = x / (float)seg * 2 - 1, c = y / (float)seg * 2 - 1;
                        var dir = n[f] + u[f] * a + v[f] * c;
                        if (r <= 0) Add(Vector3.Scale(dir, half), n[f], a * .5f + .5f, c * .5f + .5f);
                        else
                        {
                            // squash the grid so that the inner cells stay flat and the outer ring is the rounding
                            int mid = seg / 2; float Sg(int i) => i <= mid ? -1 : 1;
                            float Fr(int i) => mid == 0 ? 0 : i <= mid ? 1 - i / (float)mid : (i - mid - 1) / (float)mid;
                            var rd = (n[f] + u[f] * Sg(x) * Fr(x) + v[f] * Sg(y) * Fr(y)).normalized;
                            var cn = Vector3.Scale(n[f] + u[f] * Sg(x) + v[f] * Sg(y), core);
                            var p = cn + rd * r;
                            Add(p, rd, Vector3.Dot(p, u[f]) / Mathf.Abs(Vector3.Dot(half, u[f])) * .5f + .5f, Vector3.Dot(p, v[f]) / Mathf.Abs(Vector3.Dot(half, v[f])) * .5f + .5f);
                        }
                    }
                Grid(t, b, seg, seg);
            }
        }

        static void Grid(List<int> t, int b, int nx, int ny)
        {
            for (int y = 0; y < ny; y++)
                for (int x = 0; x < nx; x++) { int a = b + y * (nx + 1) + x, c = a + nx + 1; t.Add(a); t.Add(a + 1); t.Add(c + 1); t.Add(a); t.Add(c + 1); t.Add(c); }
        }

        static void Plane(float w, float h)
        {
            var n = Vector3.forward;
            for (int y = 0; y < 2; y++) for (int x = 0; x < 2; x++) Add(new Vector3((x - .5f) * w, (y - .5f) * h, 0), n, x, y);
            Grid(I[0], 0, 1, 1);
        }

        static void Disc(float r, int seg, float y, int dir, bool zUp, float s, float l, bool uv)
        {
            int b = P.Count; var n = zUp ? Vector3.forward : Vector3.up * dir;
            Add(zUp ? Vector3.zero : new Vector3(0, y, 0), n, .5f, .5f);
            for (int i = 0; i <= seg; i++)
            {
                float a = s + l * i / seg, c = Mathf.Cos(a), q = Mathf.Sin(a);
                Add(zUp ? new Vector3(c * r, q * r, 0) : new Vector3(q * r, y, c * r), n, c * .5f + .5f, q * .5f * (zUp ? 1 : dir) + .5f);
            }
            for (int i = 1; i <= seg; i++) { I[0].Add(b); if (zUp || dir > 0) { I[0].Add(b + i); I[0].Add(b + i + 1); } else { I[0].Add(b + i + 1); I[0].Add(b + i); } }
        }

        static void Cylinder(float rt, float rb, float h, int seg, bool open, float s, float l)
        {
            float sl = (rb - rt) / h;
            for (int y = 0; y < 2; y++)
                for (int i = 0; i <= seg; i++) { float a = s + l * i / seg, r = y == 1 ? rt : rb; Add(new Vector3(r * Mathf.Sin(a), (y - .5f) * h, r * Mathf.Cos(a)), new Vector3(Mathf.Sin(a), sl, Mathf.Cos(a)).normalized, i / (float)seg, y); }
            Grid(I[0], 0, seg, 1);
            if (!open) { if (rt > 0) Disc(rt, seg, h / 2, 1, false, s, l, true); if (rb > 0) Disc(rb, seg, -h / 2, -1, false, s, l, true); }
        }

        static void Sphere(float r, int ws, int hs, float ps, float pl, float ts, float tl)
        {
            ws = Mathf.Max(3, ws); hs = Mathf.Max(2, hs); pl = Mathf.Min(pl, Mathf.PI * 2); int b = P.Count;
            for (int y = hs; y >= 0; y--)
                for (int x = 0; x <= ws; x++)
                {
                    float u = x / (float)ws, v = y / (float)hs, st = Mathf.Sin(ts + v * tl);
                    var n = new Vector3(-Mathf.Cos(ps + u * pl) * st, Mathf.Cos(ts + v * tl), Mathf.Sin(ps + u * pl) * st);
                    Add(n * r, n, u, 1 - v);
                }
            Grid(I[0], b, ws, hs);
        }

        static void Capsule(float r, float len, int cap, int seg)
        {
            var pts = new List<Vector2>(); cap = Mathf.Max(2, cap);
            for (int i = 0; i <= cap; i++) { float a = -Mathf.PI / 2 + Mathf.PI / 2 * i / cap; pts.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r - len / 2)); }
            for (int i = 0; i <= cap; i++) { float a = Mathf.PI / 2 * i / cap; pts.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r + len / 2)); }
            LathePts(pts, seg, 0, Mathf.PI * 2);
        }

        static void Lathe(object[] flat, int seg, float s, float l)
        {
            var pts = new List<Vector2>();
            if (flat != null) for (int i = 0; i + 1 < flat.Length; i += 2) pts.Add(new Vector2((float)flat[i], (float)flat[i + 1]));
            if (pts.Count > 1) LathePts(pts, seg, s, l);
        }

        static void LathePts(List<Vector2> pts, int seg, float s, float l)
        {
            int b = P.Count, n = pts.Count;
            for (int j = 0; j < n; j++)
            {
                // smooth normals, but keep sharp corners sharp enough by averaging only neighbours
                var d0 = (j > 0 ? pts[j] - pts[j - 1] : pts[1] - pts[0]).normalized; var d1 = (j < n - 1 ? pts[j + 1] - pts[j] : pts[n - 1] - pts[n - 2]).normalized; var d = (d0 + d1).normalized;
                if (d == Vector2.zero) d = d0;
                for (int i = 0; i <= seg; i++) { float a = s + l * i / seg; Add(new Vector3(pts[j].x * Mathf.Sin(a), pts[j].y, pts[j].x * Mathf.Cos(a)), new Vector3(d.y * Mathf.Sin(a), -d.x, d.y * Mathf.Cos(a)), i / (float)seg, j / (n - 1f)); }
            }
            Grid(I[0], b, seg, n - 1);
        }

        static void Torus(float R, float r, int rs, int ts, float arc)
        {
            int b = P.Count;
            for (int j = 0; j <= rs; j++)
                for (int i = 0; i <= ts; i++)
                {
                    float u = i / (float)ts * arc, v = j / (float)rs * Mathf.PI * 2;
                    var p = new Vector3((R + r * Mathf.Cos(v)) * Mathf.Cos(u), (R + r * Mathf.Cos(v)) * Mathf.Sin(u), r * Mathf.Sin(v));
                    Add(p, (p - new Vector3(R * Mathf.Cos(u), R * Mathf.Sin(u), 0)).normalized, i / (float)ts, j / (float)rs);
                }
            Grid(I[0], b, ts, rs);
        }
    }
}
