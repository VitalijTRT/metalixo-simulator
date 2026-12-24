using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Metalixo
{
    /// <summary>Mirrors the panels of the game core into UI Toolkit and turns pointer presses back into game clicks.</summary>
    public class UiView
    {
        class Dom { public int id; public string tag, cls = "", style, val; public Dictionary<string, object> data; public Action press; }

        public readonly VisualElement root;
        readonly GameCore core; readonly Dictionary<int, VisualElement> byId = new Dictionary<int, VisualElement>(); readonly List<int> order = new List<int>();
        readonly VisualElement host, subs; readonly Label cross; VisualElement hovered; int held = -1; public Action<string> click;
        readonly Dictionary<string, float> subUntil = new Dictionary<string, float>(); readonly Dictionary<string, Label> subLines = new Dictionary<string, Label>();

        public UiView(VisualElement panelRoot, GameCore c, StyleSheet sheet, Font font)
        {
            core = c; root = new VisualElement(); root.AddToClassList("root"); if (sheet) root.styleSheets.Add(sheet); if (font) root.style.unityFontDefinition = FontDefinition.FromFont(font);
            panelRoot.Add(root); host = new VisualElement(); host.style.position = Position.Absolute; host.style.left = host.style.top = host.style.right = host.style.bottom = 0; host.pickingMode = PickingMode.Ignore;
            subs = new VisualElement { pickingMode = PickingMode.Ignore }; subs.AddToClassList("subs"); cross = new Label { pickingMode = PickingMode.Ignore }; cross.AddToClassList("cross"); root.Add(cross); root.Add(subs); root.Add(host); root.pickingMode = PickingMode.Ignore;
        }

        public void Cross(bool on) => cross.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        // ---- subtitles ----
        public void Say(string who, string line, float sec)
        {
            if (!subLines.TryGetValue(who, out var l)) { l = new Label { pickingMode = PickingMode.Ignore, enableRichText = true }; l.AddToClassList("line"); l.AddToClassList("x-label"); subs.Add(l); subLines[who] = l; }
            l.text = $"<color=#e0b532>{who}:</color> {line.Replace("<", "‹")}"; l.style.display = DisplayStyle.Flex; subUntil[who] = Time.time + sec;
        }

        public void Tick() { foreach (var k in subLines) if (subUntil[k.Key] < Time.time && k.Value.style.display != DisplayStyle.None) k.Value.style.display = DisplayStyle.None; }

        // ---- building ----
        public void Roots(object[] ids)
        {
            order.Clear(); foreach (var o in ids) order.Add((int)(float)o);
            for (int i = host.childCount - 1; i >= 0; i--) if (!(host[i].userData is Dom d) || !order.Contains(d.id)) host.RemoveAt(i);
            Arrange();
        }

        void Arrange()
        {
            int n = 0; foreach (var id in order) if (byId.TryGetValue(id, out var v)) { if (v.parent != host || host.IndexOf(v) != n) { v.RemoveFromHierarchy(); host.Insert(Mathf.Min(n, host.childCount), v); } n++; }
        }

        public void Update(int id, string json)
        {
            var d = MiniJson.Obj(json); if (d == null) return;
            if (byId.TryGetValue(id, out var have) && Same(have, d)) { Patch(have, d); return; }
            var ve = Make(d); if (have != null && have.parent != null) { int i = have.parent.IndexOf(have); have.parent.Insert(i, ve); have.RemoveFromHierarchy(); }
            byId[id] = ve; Arrange();
        }

        static string Tag(Dictionary<string, object> d) => d.S("t") == "input" ? "input-" + d.S("y") : d.S("t") + (d.ContainsKey("x") ? "!" : "");
        static bool Same(VisualElement v, Dictionary<string, object> d) => v.userData is Dom m && m.tag == Tag(d) && (d.ContainsKey("ref") ? m.id == (int)d.F("i") : true);

        VisualElement Make(Dictionary<string, object> d)
        {
            int id = (int)d.F("i", -1);
            if (d.ContainsKey("ref")) { if (!byId.TryGetValue(id, out var r)) { r = new VisualElement { pickingMode = PickingMode.Ignore }; r.userData = new Dom { id = id, tag = "?" }; byId[id] = r; } return r; }
            string t = d.S("t"); VisualElement v; var dom = new Dom { id = id, tag = Tag(d), data = d };
            if (t == "svg") v = new SvgView();
            else if (t == "input" || t == "select") v = Control(d, dom);
            else if (d.ContainsKey("x")) { v = new Label { enableRichText = true }; v.AddToClassList("x-label"); }
            else if (HasClass(d.S("c"), "box") || HasClass(d.S("c"), "pm-inv")) v = new ScrollBox();
            else v = new VisualElement();
            v.userData = dom; v.AddToClassList(t == "label" ? "x-label2" : t == "#" ? "x-text" : "x-" + t);
            bool act = t == "button" || t == "input" || t == "select" || t == "tr" || HasClass(d.S("c"), "txt") || HasClass(d.S("c"), "pm-obj") || HasClass(d.S("c"), "sj");
            v.pickingMode = act || Solid(d.S("c")) || v is ScrollBox ? PickingMode.Position : PickingMode.Ignore;
            Patch(v, d); return v;
        }

        static bool Solid(string c) => HasClass(c, "pm-panel") || HasClass(c, "pp") || HasClass(c, "rp") || HasClass(c, "sc") || HasClass(c, "dk") || HasClass(c, "sj");
        static bool HasClass(string c, string n) { if (string.IsNullOrEmpty(c)) return false; foreach (var x in c.Split(' ')) if (x == n) return true; return false; }

        void Patch(VisualElement v, Dictionary<string, object> d)
        {
            var m = (Dom)v.userData; m.data = d; m.id = (int)d.F("i", -1); string c = d.S("c");
            if (m.cls != c) { foreach (var x in m.cls.Split(' ')) if (x.Length > 0) v.RemoveFromClassList(x); foreach (var x in c.Split(' ')) if (x.Length > 0) v.AddToClassList(x); m.cls = c; }
            v.EnableInClassList("disabled", d.B("d")); string st = d.S("s"); if (m.style != st) { if (!string.IsNullOrEmpty(m.style)) Clear(v); m.style = st; Style(v, st); }
            if (v is SvgView sv) { sv.Set(d.S("v")); return; }
            if (d.ContainsKey("x")) { ((Label)v).text = d.S("x"); return; }
            if (m.press != null) { m.press(); return; }
            var k = d.L("k"); if (k == null) return; var box = v.contentContainer ?? v;
            for (int i = 0; i < k.Count; i++)
            {
                var kd = (Dictionary<string, object>)k[i];
                if (i < box.childCount && Same(box[i], kd)) { if (!kd.ContainsKey("ref")) Patch(box[i], kd); }
                else { var n = Make(kd); n.RemoveFromHierarchy(); if (i < box.childCount) { box.Insert(i, n); if (i + 1 < box.childCount) box.RemoveAt(i + 1); } else box.Add(n); }
                if (c == "p" && i == 1) box[i].AddToClassList("c2");
            }
            while (box.childCount > k.Count) box.RemoveAt(box.childCount - 1);
        }

        // ---- inputs become big buttons that work with a laser ----
        VisualElement Control(Dictionary<string, object> d0, Dom dom)
        {
            var v = new VisualElement(); v.AddToClassList("x-ctl"); string t = d0.S("t"), y = d0.S("y");
            Label L(string cls, string txt, Action press) { var l = new Label(txt); l.AddToClassList(cls); l.AddToClassList("x-label"); if (press != null) l.userData = press; else l.pickingMode = PickingMode.Ignore; v.Add(l); return l; }
            void Send(string val) { if (!dom.data.B("d")) core.Command("ui", dom.id, "set", val); }
            string F(double x) => Math.Round(x, 3).ToString(CultureInfo.InvariantCulture); double Val() => double.TryParse(dom.data.S("v"), NumberStyles.Float, CultureInfo.InvariantCulture, out var q) ? q : 0;
            if (t == "select")
            {
                var l = L("x-v", "", () => { var o = dom.data.L("o"); int i = o.FindIndex(q => (string)((List<object>)q)[0] == dom.data.S("v")); Send((string)((List<object>)o[(i + 1) % o.Count])[0]); });
                dom.press = () => { foreach (List<object> o in dom.data.L("o")) if ((string)o[0] == dom.data.S("v")) l.text = (string)o[1] + " ▾"; };
            }
            else if (y == "checkbox") { var l = L("x-m", "", () => Send(dom.data.S("v") == "1" ? "" : "1")); dom.press = () => l.text = dom.data.S("v") == "1" ? "✓" : ""; }
            else
            {
                double Step() { double s = dom.data.F("step", 1); return y == "range" ? Math.Max(s, (dom.data.F("max", 1) - dom.data.F("min")) / 20) : dom.data.F("max", 0) > 170 && s < 1 ? (Fine ? s : 1) : s; }
                void Add(int k) => Send(F(Math.Min(dom.data.F("max", 1e6f), Math.Max(dom.data.F("min", -1e6f), Val() + k * Step()))));
                L("x-m", "−", () => Add(-1));
                if (y == "range") { var bar = new VisualElement { pickingMode = PickingMode.Ignore }; bar.AddToClassList("x-bar"); var fill = new VisualElement(); fill.AddToClassList("x-fill"); bar.Add(fill); v.Add(bar); dom.press = () => fill.style.width = Length.Percent(Mathf.Clamp01((float)(Val() - dom.data.F("min")) / Mathf.Max(.001f, dom.data.F("max", 1) - dom.data.F("min"))) * 100); }
                else { var l = L("x-v", "", () => Fine = !Fine); dom.press = () => l.text = dom.data.S("v"); }
                L("x-m", "+", () => Add(1));
            }
            return v;
        }
        /// <summary>Pressing the number itself switches the ± buttons between 1 and 0.1.</summary>
        static bool Fine;

        // ---- inline styles ----
        static void Clear(VisualElement v) { v.style.display = StyleKeyword.Null; v.style.width = StyleKeyword.Null; v.style.color = StyleKeyword.Null; v.style.opacity = StyleKeyword.Null; }

        static StyleLength Len(string s) { s = s.Trim(); if (s.EndsWith("%")) return Length.Percent(MiniJsonNum(s.Substring(0, s.Length - 1))); if (s == "auto") return StyleKeyword.Auto; return MiniJsonNum(s.Replace("px", "")) * 1.2f; }
        static float MiniJsonNum(string s) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : 0;

        static void Style(VisualElement v, string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            foreach (var p in s.Split(';'))
            {
                int i = p.IndexOf(':'); if (i < 1) continue; string k = p.Substring(0, i).Trim(), x = p.Substring(i + 1).Trim();
                if (x.Contains("min(") || x.Contains("calc") || x.Contains("var(") || x.Length == 0) continue;
                switch (k)
                {
                    case "display": v.style.display = x == "none" ? DisplayStyle.None : DisplayStyle.Flex; if (x == "flex") v.style.flexDirection = FlexDirection.Row; break;
                    case "width": v.style.width = Len(x); break;
                    case "opacity": v.style.opacity = MiniJsonNum(x); break;
                    case "color": if (ColorUtility.TryParseHtmlString(x, out var c)) v.style.color = c; break;
                    case "margin-top": v.style.marginTop = Len(x); break;
                    case "margin-left": v.style.marginLeft = Len(x); break;
                    case "margin": if (x == "0") v.style.marginBottom = v.style.marginTop = 0; break;
                    case "justify-content": v.style.justifyContent = x == "flex-end" ? Justify.FlexEnd : x == "space-between" ? Justify.SpaceBetween : Justify.FlexStart; break;
                    case "align-items": if (x == "center") v.style.alignItems = Align.Center; break;
                }
            }
        }

        // ---- pointer: position in the 1600×900 space ----
        public bool Hover(Vector2 pos, out bool onPanel)
        {
            onPanel = false; var panel = root.panel; if (panel == null) return false;
            var e = panel.Pick(pos); VisualElement hot = null;
            for (var x = e; x != null && x != host; x = x.parent) { if (x != root) onPanel = true; if (hot == null && Clickable(x)) hot = x; }
            if (hot != hovered) { hovered?.RemoveFromClassList("hover"); hovered = hot; hovered?.AddToClassList("hover"); }
            return hot != null;
        }

        static bool Clickable(VisualElement x) => x.userData is Action || x.userData is Dom d && (d.tag.StartsWith("button") || d.tag == "tr" || d.tag.EndsWith("!") && HasClass(d.cls, "txt")) && !x.ClassListContains("disabled");

        public void Leave() { hovered?.RemoveFromClassList("hover"); hovered = null; }

        /// <summary>Returns true when something on a panel was pressed.</summary>
        public bool Press()
        {
            if (hovered == null) return false; click?.Invoke("click");
            if (hovered.userData is Action a) { a(); return true; }
            var d = (Dom)hovered.userData; if (HasClass(d.cls, "pedal")) { held = d.id; core.Command("ui", d.id, "down"); return true; }
            core.Command("ui", d.id, "click"); return true;
        }

        public void Release() { if (held >= 0) { core.Command("ui", held, "up"); held = -1; } }

        public void Scroll(float dy) { if (Mathf.Abs(dy) > .01f) host.Query<ScrollBox>().ForEach(s => s.Move(dy)); }
    }

    /// <summary>A panel that is only as tall as its content, up to max-height, and can be scrolled by wheel or stick.</summary>
    public class ScrollBox : VisualElement
    {
        readonly VisualElement content = new VisualElement(); float at;
        public ScrollBox() { style.overflow = Overflow.Hidden; content.style.flexShrink = 0; content.pickingMode = PickingMode.Ignore; hierarchy.Add(content); content.RegisterCallback<GeometryChangedEvent>(_ => Move(0)); }
        public override VisualElement contentContainer => content;
        public void Move(float dy) { float room = Mathf.Max(0, content.layout.height - contentRect.height); at = Mathf.Clamp(at + dy, 0, float.IsNaN(room) ? 0 : room); content.style.top = -at; }
    }
}
