using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

namespace Metalixo
{
    /// <summary>Draws the small SVG subset the game uses: order drawings, the bend section on the console, inventory icons.</summary>
    public class SvgView : VisualElement
    {
        class Tag { public string name; public Dictionary<string, string> a = new Dictionary<string, string>(); public List<Tag> kids = new List<Tag>(); public string text = ""; public Tag parent; }

        string source; Tag root; Rect box; readonly Dictionary<string, Dictionary<string, string>> css = new Dictionary<string, Dictionary<string, string>>();
        readonly List<Label> labels = new List<Label>(); readonly Dictionary<Label, float[]> place = new Dictionary<Label, float[]>();
        public static Font sans, mono, hand;

        public SvgView() { generateVisualContent += Paint; RegisterCallback<GeometryChangedEvent>(_ => Layout()); AddToClassList("x-svg"); pickingMode = PickingMode.Ignore; }

        public void Set(string svg)
        {
            if (svg == source) return; source = svg;
            css.Clear(); foreach (var l in labels) l.RemoveFromHierarchy(); labels.Clear(); place.Clear();
            root = Parse(svg); var v = Nums(Get(root, "viewBox")); if (v.Length < 4) v = new float[] { 0, 0, 100, 100 }; box = new Rect(v[0], v[1], v[2], v[3]);
            Texts(root); Layout(); MarkDirtyRepaint();
        }

        float Scale => Mathf.Min(contentRect.width / box.width, contentRect.height / box.height);
        Vector2 Org => new Vector2((contentRect.width - box.width * Scale) / 2, (contentRect.height - box.height * Scale) / 2);

        // ---- parsing ----
        static readonly Regex TagRx = new Regex(@"<(/?)([\w-]+)((?:\s+[\w:-]+\s*=\s*(?:""[^""]*""|'[^']*'))*)\s*(/?)>|([^<]+)", RegexOptions.Compiled);
        static readonly Regex AttrRx = new Regex(@"([\w:-]+)\s*=\s*(?:""([^""]*)""|'([^']*)')", RegexOptions.Compiled);
        static readonly Regex NumRx = new Regex(@"[-+]?(?:\d*\.\d+|\d+\.?)(?:[eE][-+]?\d+)?", RegexOptions.Compiled);

        Tag Parse(string s)
        {
            Tag top = null, cur = null;
            foreach (Match m in TagRx.Matches(s))
            {
                if (m.Groups[5].Success) { if (cur != null) { if (cur.name == "style") Css(m.Value); else if (cur.name == "text" || cur.name == "tspan") cur.text += m.Value; } continue; }
                if (m.Groups[1].Length > 0) { if (cur != null && cur.parent != null) cur = cur.parent; continue; }
                var t = new Tag { name = m.Groups[2].Value, parent = cur };
                foreach (Match a in AttrRx.Matches(m.Groups[3].Value)) t.a[a.Groups[1].Value] = a.Groups[2].Success ? a.Groups[2].Value : a.Groups[3].Value;
                if (t.a.TryGetValue("style", out var st)) foreach (var p in st.Split(';')) { int i = p.IndexOf(':'); if (i > 0) t.a[p.Substring(0, i).Trim()] = p.Substring(i + 1).Trim(); }
                if (cur != null) cur.kids.Add(t); else top = t;
                if (m.Groups[4].Length == 0) cur = t;
            }
            return top ?? new Tag { name = "svg" };
        }

        void Css(string s)
        {
            foreach (Match m in Regex.Matches(s, @"\.([\w-]+)\s*\{([^}]*)\}"))
            {
                if (!css.TryGetValue(m.Groups[1].Value, out var d)) css[m.Groups[1].Value] = d = new Dictionary<string, string>();
                foreach (var p in m.Groups[2].Value.Split(';')) { int i = p.IndexOf(':'); if (i > 0) d[p.Substring(0, i).Trim()] = p.Substring(i + 1).Trim(); }
            }
        }

        string Get(Tag t, string k)
        {
            for (var n = t; n != null; n = n.parent)
            {
                if (n.a.TryGetValue(k, out var v)) return v;
                if (n.a.TryGetValue("class", out var cl)) foreach (var c in cl.Split(' ')) if (css.TryGetValue(c, out var d) && d.TryGetValue(k, out v)) return v;
                if (k == "transform" || k == "x" || k == "y" || k == "opacity" || k == "viewBox") break;
            }
            return null;
        }

        static float Num(string s, float d = 0) { if (string.IsNullOrEmpty(s)) return d; var m = NumRx.Match(s); return m.Success ? float.Parse(m.Value, CultureInfo.InvariantCulture) : d; }
        static float[] Nums(string s) { if (s == null) return new float[0]; var m = NumRx.Matches(s); var r = new float[m.Count]; for (int i = 0; i < r.Length; i++) r[i] = float.Parse(m[i].Value, CultureInfo.InvariantCulture); return r; }
        float N(Tag t, string k, float d = 0) => Num(Get(t, k), d);

        static bool Col(string s, float op, out Color c)
        {
            c = Color.black; if (s == null) return true; if (s == "none") return false; if (!ColorUtility.TryParseHtmlString(s, out c)) c = Color.black; c.a *= op; return c.a > 0;
        }

        // ---- shapes ----
        void Paint(MeshGenerationContext ctx) { if (root != null && contentRect.width > 1) Draw(ctx.painter2D, root); }

        void Draw(Painter2D p, Tag t)
        {
            float s = Scale; var o = Org; Vector2 P(float x, float y) => o + new Vector2(x - box.x, y - box.y) * s;
            float op = N(t, "opacity", 1); bool fill = Col(Get(t, "fill"), op, out var fc); string ss = Get(t, "stroke"); Color sc = Color.clear; bool stroke = ss != null && Col(ss, op, out sc);
            p.fillColor = fc; p.strokeColor = sc; p.lineWidth = N(t, "stroke-width", 1) * s; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Butt;
            var dash = Nums(Get(t, "stroke-dasharray"));
            switch (t.name)
            {
                case "rect":
                    {
                        float x = N(t, "x"), y = N(t, "y"), w = N(t, "width"), h = N(t, "height"), r = Mathf.Min(N(t, "rx"), Mathf.Min(w, h) / 2); p.BeginPath();
                        if (r <= 0) { p.MoveTo(P(x, y)); p.LineTo(P(x + w, y)); p.LineTo(P(x + w, y + h)); p.LineTo(P(x, y + h)); }
                        else { p.MoveTo(P(x + r, y)); p.ArcTo(P(x + w, y), P(x + w, y + h), r * s); p.ArcTo(P(x + w, y + h), P(x, y + h), r * s); p.ArcTo(P(x, y + h), P(x, y), r * s); p.ArcTo(P(x, y), P(x + w, y), r * s); }
                        p.ClosePath(); if (fill) p.Fill(); if (stroke) p.Stroke(); break;
                    }
                case "circle":
                case "ellipse":
                    {
                        float cx = N(t, "cx"), cy = N(t, "cy"), rx = N(t, "rx", N(t, "r")), ry = N(t, "ry", N(t, "r")); p.BeginPath();
                        for (int i = 0; i < 40; i++) { float a = i / 40f * Mathf.PI * 2; var q = P(cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry); if (i == 0) p.MoveTo(q); else p.LineTo(q); }
                        p.ClosePath(); if (fill) p.Fill(); if (stroke) p.Stroke(); break;
                    }
                case "line": if (stroke) Poly(p, new[] { P(N(t, "x1"), N(t, "y1")), P(N(t, "x2"), N(t, "y2")) }, dash, s); break;
                case "polyline":
                    {
                        var n = Nums(Get(t, "points")); var v = new Vector2[n.Length / 2]; for (int i = 0; i < v.Length; i++) v[i] = P(n[i * 2], n[i * 2 + 1]);
                        if (stroke && v.Length > 1) Poly(p, v, dash, s); break;
                    }
                case "path": p.BeginPath(); Path(p, Get(t, "d"), P); if (fill) p.Fill(); if (stroke) p.Stroke(); break;
            }
            foreach (var k in t.kids) Draw(p, k);
        }

        static void Poly(Painter2D p, Vector2[] v, float[] dash, float s)
        {
            p.BeginPath();
            if (dash.Length < 2) { p.MoveTo(v[0]); for (int i = 1; i < v.Length; i++) p.LineTo(v[i]); p.Stroke(); return; }
            float left = dash[0] * s; bool on = true; p.MoveTo(v[0]);
            for (int i = 1; i < v.Length; i++)
            {
                var a = v[i - 1]; var d = v[i] - a; float len = d.magnitude, at = 0; if (len < .01f) continue; d /= len;
                while (len - at > left) { at += left; var q = a + d * at; if (on) p.LineTo(q); else p.MoveTo(q); on = !on; left = Mathf.Max(.5f, dash[on ? 0 : 1] * s); }
                left -= len - at; if (on) p.LineTo(v[i]);
            }
            p.Stroke();
        }

        static void Path(Painter2D p, string d, System.Func<float, float, Vector2> P)
        {
            if (d == null) return; float x = 0, y = 0, sx = 0, sy = 0, cx = 0, cy = 0;
            foreach (Match m in Regex.Matches(d, @"([MmLlHhVvCcSsQqAaZz])([^MmLlHhVvCcSsQqAaZz]*)"))
            {
                char c = m.Groups[1].Value[0]; bool rel = char.IsLower(c); char u = char.ToUpperInvariant(c); var n = Nums(m.Groups[2].Value); int i = 0;
                if (u == 'Z') { p.ClosePath(); x = sx; y = sy; continue; }
                do
                {
                    float ox = rel ? x : 0, oy = rel ? y : 0;
                    if (u == 'M' && i + 1 < n.Length) { x = ox + n[i]; y = oy + n[i + 1]; if (i == 0) { p.MoveTo(P(x, y)); sx = x; sy = y; } else p.LineTo(P(x, y)); i += 2; }
                    else if (u == 'L' && i + 1 < n.Length) { x = ox + n[i]; y = oy + n[i + 1]; p.LineTo(P(x, y)); i += 2; }
                    else if (u == 'H' && i < n.Length) { x = ox + n[i++]; p.LineTo(P(x, y)); }
                    else if (u == 'V' && i < n.Length) { y = oy + n[i++]; p.LineTo(P(x, y)); }
                    else if (u == 'C' && i + 5 < n.Length) { p.BezierCurveTo(P(ox + n[i], oy + n[i + 1]), P(ox + n[i + 2], oy + n[i + 3]), P(ox + n[i + 4], oy + n[i + 5])); cx = ox + n[i + 2]; cy = oy + n[i + 3]; x = ox + n[i + 4]; y = oy + n[i + 5]; i += 6; }
                    else if (u == 'S' && i + 3 < n.Length) { p.BezierCurveTo(P(2 * x - cx, 2 * y - cy), P(ox + n[i], oy + n[i + 1]), P(ox + n[i + 2], oy + n[i + 3])); cx = ox + n[i]; cy = oy + n[i + 1]; x = ox + n[i + 2]; y = oy + n[i + 3]; i += 4; }
                    else if (u == 'Q' && i + 3 < n.Length) { p.QuadraticCurveTo(P(ox + n[i], oy + n[i + 1]), P(ox + n[i + 2], oy + n[i + 3])); x = ox + n[i + 2]; y = oy + n[i + 3]; i += 4; }
                    else if (u == 'A' && i + 6 < n.Length)
                    {
                        // small rounded corners only: a quadratic through the corner is close enough
                        float ex = ox + n[i + 5], ey = oy + n[i + 6]; bool sweep = n[i + 4] > .5f; var mid = new Vector2((x + ex) / 2, (y + ey) / 2); var dir = new Vector2(ex - x, ey - y); var nor = sweep ? new Vector2(dir.y, -dir.x) : new Vector2(-dir.y, dir.x);
                        var k = mid + nor * .5f; p.QuadraticCurveTo(P(k.x, k.y), P(ex, ey)); x = ex; y = ey; i += 7;
                    }
                    else break;
                } while (i < n.Length);
            }
        }

        // ---- text ----
        void Texts(Tag t)
        {
            if (t.name == "text")
            {
                float x = N(t, "x"), y = N(t, "y");
                if (t.kids.Count == 0) AddText(t, t.text, x, y);
                else foreach (var k in t.kids) { x = Num(k.a.TryGetValue("x", out var kx) ? kx : null, x); y += Num(k.a.TryGetValue("dy", out var dy) ? dy : null); AddText(k, k.text, x, y); }
                return;
            }
            foreach (var k in t.kids) Texts(k);
        }

        void AddText(Tag t, string text, float x, float y)
        {
            text = text.Replace("&amp;", "&").Replace("&lt;", "‹").Replace("&gt;", "›").Replace("&quot;", "\"").Trim(); if (text.Length == 0) return;
            string font = Get(t, "font") ?? "", fam = Get(t, "font-family") ?? font; float size = Num(Get(t, "font-size"), 0); if (size <= 0) { var m = Regex.Match(font, @"(\d+(?:\.\d+)?)px"); size = m.Success ? Num(m.Groups[1].Value) : 12; }
            bool hw = fam.Contains("Segoe") || fam.Contains("Comic"), mn = fam.Contains("Courier"), bold = font.Contains("600") || font.Contains("700") || (Get(t, "font-weight") ?? "").StartsWith("7");
            var l = new Label(text) { pickingMode = PickingMode.Ignore }; l.style.position = Position.Absolute; l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0; l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0; l.style.whiteSpace = WhiteSpace.NoWrap;
            Col(Get(t, "fill"), 1, out var c); l.style.color = c; var f = hw ? hand : mn ? mono : sans; if (f) l.style.unityFontDefinition = FontDefinition.FromFont(f); if (bold && !hw) l.style.unityFontStyleAndWeight = FontStyle.Bold;
            string an = Get(t, "text-anchor"); float ax = an == "middle" ? -50 : an == "end" ? -100 : 0; l.style.translate = new Translate(Length.Percent(ax), Length.Percent(-78));
            var tr = Nums(Get(t, "transform")); if (tr.Length > 0) { l.style.rotate = new Rotate(tr[0]); l.style.transformOrigin = new TransformOrigin(Length.Percent(-ax), Length.Percent(78)); }
            if ((Get(t, "text-decoration") ?? "") == "underline") l.text = "<u>" + text + "</u>";
            labels.Add(l); place[l] = new[] { x, y, size * (hw ? 1.32f : 1) }; Add(l);
        }

        void Layout()
        {
            if (root == null || contentRect.width < 2) return; float s = Scale; var o = Org;
            foreach (var l in labels) { var a = place[l]; l.style.left = o.x + (a[0] - box.x) * s; l.style.top = o.y + (a[1] - box.y) * s; l.style.fontSize = a[2] * s; }
        }
    }
}
