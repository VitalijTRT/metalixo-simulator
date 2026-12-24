// ---- browser stand-in: virtual clock, events, storage, tiny DOM ----
var MX = { t: 0, ev: [], null: true, raf: [], timers: [], tid: 1, lis: {}, dirty: new Set(), els: new Map(), eid: 1, store: (typeof HOST !== "undefined" && HOST.store) || {}, touch: false, focus: null };
var MXemit = (k, a, b, c, d, e, f, g) => { MX.ev.push([k, a, b, c, d, e, f, g]); };
globalThis.MX = MX;
var performance = { now: () => MX.t * 1000 };
var setTimeout = (f, ms = 0) => { let id = MX.tid++; MX.timers.push({ id, at: MX.t + ms / 1000, f, every: 0 }); return id; };
var setInterval = (f, ms = 0) => { let id = MX.tid++; MX.timers.push({ id, at: MX.t + ms / 1000, f, every: Math.max(0.03, ms / 1000) }); return id; };
var clearTimeout = (id) => { if (id === undefined) return; let i = MX.timers.findIndex((x) => x.id === id); i >= 0 && MX.timers.splice(i, 1); };
var clearInterval = clearTimeout;
var requestAnimationFrame = (f) => { MX.raf.push(f); return 1; };
MX.runTimers = () => {
  if (MX.timers.length) {
    let due = null;
    for (let x of MX.timers) x.at <= MX.t && (due || (due = [])).push(x);
    if (due) { due.sort((a, b) => a.at - b.at || a.id - b.id); for (let x of due) { let i = MX.timers.indexOf(x); if (i < 0) continue; if (x.every) { x.at = Math.max(x.at + x.every, MX.t); } else MX.timers.splice(i, 1); x.f(); } }
  }
  if (MX.raf.length) { let r = MX.raf; MX.raf = []; for (let f of r) f(MX.t * 1000); }
};
var addEventListener = (k, f) => { (MX.lis[k] || (MX.lis[k] = [])).push(f); };
var removeEventListener = (k, f) => { MX.lis[k] && (MX.lis[k] = MX.lis[k].filter((x) => x !== f)); };
MX.fire = (k, e) => { e.type = k; e.stopped = false; e.preventDefault || (e.preventDefault = () => {}); e.stopPropagation = () => { e.stopped = true; }; for (let f of [...(MX.lis[k] || [])]) { f(e); if (e.stopped) break; } };
var localStorage = { getItem: (k) => (k in MX.store ? MX.store[k] : null), setItem: (k, v) => { MX.store[k] = String(v); MXemit("save", k, String(v)); }, removeItem: (k) => { delete MX.store[k]; MXemit("save", k, null); } };
var innerWidth = 1600, innerHeight = 900, devicePixelRatio = 1;
var screen = { width: 1600, height: 900 };
var navigator = { maxTouchPoints: 0, userAgent: "Unity", webdriver: false };
var location = { search: "", reload() { MXemit("reload"); } };
var matchMedia = () => ({ matches: false, addEventListener() {} });
var visualViewport = null;
var VOID = { br: 1, img: 1, input: 1, hr: 1, meta: 1 };
var ENT = { amp: "&", lt: "<", gt: ">", quot: '"', nbsp: "\u00a0", middot: "·", laquo: "«", raquo: "»" };
var unent = (s) => (s.indexOf("&") < 0 ? s : s.replace(/&(#?\w+);/g, (m, k) => (k[0] === "#" ? String.fromCodePoint(+k.slice(1)) : (ENT[k] ?? m))));
var touch = (el) => { MX.dirty.add(el); };
class Txt { constructor(s) { this._s = s; this.parentNode = null; this.nodeType = 3; } get textContent() { return this._s; } set textContent(v) { v = String(v); if (v !== this._s) { this._s = v; this.parentNode && touch(this.parentNode); } } remove() { this.parentNode && this.parentNode.removeChild(this); } }
var STY = ["display", "width", "height", "left", "top", "right", "bottom", "transform", "opacity", "background", "color", "minHeight", "maxWidth", "marginTop", "flex"];
class Sty {
  constructor(el) { this._el = el; this._v = {}; }
  set cssText(s) { this._v = {}; for (let p of s.split(";")) { let i = p.indexOf(":"); i > 0 && (this._v[p.slice(0, i).trim()] = p.slice(i + 1).trim()); } touch(this._el); }
  get cssText() { let r = ""; for (let k in this._v) this._v[k] !== "" && (r += k + ":" + this._v[k] + ";"); return r; }
  setProperty(k, v) { this._v[k] = String(v); touch(this._el); }
}
for (let k of STY) { let c = k.replace(/[A-Z]/g, (m) => "-" + m.toLowerCase()); Object.defineProperty(Sty.prototype, k, { get() { return this._v[c] ?? ""; }, set(v) { v = String(v); if ((this._v[c] ?? "") !== v) { this._v[c] = v; touch(this._el); } } }); }
var sel1 = (el, s) => {
  // simple selector: tag.class[attr=val]
  let m = s._p || (s._p = null);
  return m;
};
var SEL = {};
var parseSel = (s) => SEL[s] || (SEL[s] = s.split(",").map((g) => g.trim().split(/\s+/).map((p) => { let r = { tag: null, cls: [], at: [] }; p.replace(/\[([\w-]+)(?:=["']?([^\]"']*)["']?)?\]/g, (m, k, v) => { r.at.push([k, m.includes("=") ? v ?? "" : undefined]); return ""; }).replace(/\.([\w-]+)/g, (m, c) => { r.cls.push(c); return ""; }).replace(/^[\w-]+/, (t) => { r.tag = t; return ""; }); return r; })));
var match1 = (el, p) => { if (p.tag && el.tag !== p.tag) return false; for (let c of p.cls) if (!el._c.includes(c)) return false; for (let [k, v] of p.at) if (!(k in el._a) || (v !== undefined && el._a[k] !== v)) return false; return true; };
var matchSel = (el, chain) => { let i = chain.length - 1; if (!match1(el, chain[i])) return false; i--; for (let p = el.parentNode; i >= 0 && p; p = p.parentNode) match1(p, chain[i]) && i--; return i < 0; };
class MXEl {
  constructor(tag) { this.tag = tag; this.nodeType = 1; this.id_ = MX.eid++; this._c = []; this._a = {}; this.childNodes = []; this.parentNode = null; this.style = new Sty(this); this._l = null; this._value = undefined; this._raw = ""; this.scrollTop = 0; this.clientWidth = 1600; this.clientHeight = 900; }
  get tagName() { return this.tag.toUpperCase(); }
  get parentElement() { return this.parentNode; }
  get className() { return this._c.join(" "); }
  set className(v) { this._c = v.split(/\s+/).filter(Boolean); touch(this); }
  get classList() { let el = this; return { contains: (c) => el._c.includes(c), add: (...a) => { for (let c of a) el._c.includes(c) || (el._c.push(c), touch(el)); }, remove: (...a) => { for (let c of a) { let i = el._c.indexOf(c); i >= 0 && (el._c.splice(i, 1), touch(el)); } }, toggle: (c, f) => { let h = el._c.includes(c); f = f === undefined ? !h : !!f; f !== h && (f ? el._c.push(c) : el._c.splice(el._c.indexOf(c), 1), touch(el)); return f; } }; }
  get dataset() { if (!this._d) { this._d = {}; for (let k in this._a) k.startsWith("data-") && (this._d[k.slice(5).replace(/-(\w)/g, (m, c) => c.toUpperCase())] = this._a[k]); } return this._d; }
  setAttribute(k, v) { this._a[k] = String(v); this._d = null; k === "class" && (this.className = String(v)); k === "style" && (this.style.cssText = String(v)); }
  getAttribute(k) { return this._a[k] ?? null; }
  removeAttribute(k) { delete this._a[k]; }
  get children() { return this.childNodes.filter((x) => x.nodeType === 1); }
  get firstChild() { return this.childNodes[0] || null; }
  get lastChild() { return this.childNodes[this.childNodes.length - 1] || null; }
  get firstElementChild() { return this.children[0] || null; }
  _adopt(n) { typeof n === "object" && n !== null && n.nodeType || (n = new Txt(String(n))); n.parentNode && n.parentNode.removeChild(n); n.parentNode = this; return n; }
  append(...a) { for (let n of a) this.childNodes.push(this._adopt(n)); touch(this); }
  appendChild(n) { this.append(n); return n; }
  prepend(...a) { this.childNodes.unshift(...a.map((n) => this._adopt(n))); touch(this); }
  removeChild(n) { let i = this.childNodes.indexOf(n); i >= 0 && this.childNodes.splice(i, 1); n.parentNode = null; touch(this); return n; }
  replaceChildren(...a) { for (let c of this.childNodes) c.parentNode = null; this.childNodes = []; this.append(...a); }
  remove() { this.parentNode && this.parentNode.removeChild(this); }
  contains(n) { for (; n; n = n.parentNode) if (n === this) return true; return false; }
  get textContent() { let r = ""; for (let c of this.childNodes) r += c.textContent; return r; }
  set textContent(v) { v = v == null ? "" : String(v); if (this.childNodes.length === 1 && this.childNodes[0].nodeType === 3) { this.childNodes[0].textContent = v; return; } if (!this.childNodes.length && !v) return; for (let c of this.childNodes) c.parentNode = null; this.childNodes = []; if (v) { let t = new Txt(v); t.parentNode = this; this.childNodes.push(t); } touch(this); }
  set innerHTML(h) { h = String(h); if (this.tag === "svg") { if (this._raw !== h) { this._raw = h; touch(this); } return; } if (this.tag === "style") return; for (let c of this.childNodes) c.parentNode = null; this.childNodes = []; parseHTML(h, this); touch(this); }
  get innerHTML() { return this.tag === "svg" ? this._raw : ""; }
  set outerHTML(h) { let p = this.parentNode, i = p.childNodes.indexOf(this), t = new MXEl("div"); parseHTML(h, t); let k = t.childNodes; for (let c of k) c.parentNode = p; p.childNodes.splice(i, 1, ...k); this.parentNode = null; touch(p); }
  matches(s) { return parseSel(s).some((c) => matchSel(this, c)); }
  closest(s) { for (let e = this; e; e = e.parentNode) if (e.matches(s)) return e; return null; }
  _find(cs, out, one) { for (let c of this.childNodes) { if (c.nodeType !== 1) continue; for (let ch of cs) if (matchSel(c, ch)) { out.push(c); if (one) return true; break; } if (c._find(cs, out, one)) return true; } return false; }
  querySelector(s) { let o = []; this._find(parseSel(s), o, true); return o[0] || null; }
  querySelectorAll(s) { let o = []; this._find(parseSel(s), o, false); return o; }
  addEventListener(k, f) { this._l || (this._l = {}); (this._l[k] || (this._l[k] = [])).push(f); }
  removeEventListener(k, f) { this._l && this._l[k] && (this._l[k] = this._l[k].filter((x) => x !== f)); }
  dispatch(k, e = {}) { e.type = k; e.target = this; e.changedTouches = []; let st = false; e.preventDefault = () => {}; e.stopPropagation = () => { st = true; }; for (let n = this; n && !st; n = n.parentNode) { let h = n["on" + k]; h && h.call(n, e); if (n._l && n._l[k]) for (let f of [...n._l[k]]) f.call(n, e); } k === "click" && !st && MX.lis.click && MX.fire("click", e); }
  click() { this.dispatch("click"); }
  focus() { MX.focus = this; } blur() {}
  getBoundingClientRect() { return { left: 0, top: 0, width: 100, height: 100 }; }
  requestPointerLock() {}
  get value() { if (this.tag === "select") { let o = this.querySelectorAll("option"), s = o.find((x) => x._sel) || o[0]; return s ? (s._a.value ?? s.textContent) : ""; } return this._value ?? this._a.value ?? ""; }
  set value(v) { v = String(v); if (this.tag === "select") { for (let o of this.querySelectorAll("option")) o._sel = (o._a.value ?? o.textContent) === v; touch(this); return; } if (this.value !== v) { this._value = v; touch(this); } }
  get checked() { return this._ch ?? ("checked" in this._a); }
  set checked(v) { this._ch = !!v; touch(this); }
  get disabled() { return this._dis ?? ("disabled" in this._a); }
  set disabled(v) { v = !!v; if (this.disabled !== v) { this._dis = v; touch(this); } }
  getContext() { return this._ctx || (this._ctx = new Ctx(this)); }
}
var parseHTML = (h, root) => {
  let st = [root], i = 0, n = h.length;
  while (i < n) {
    let top = st[st.length - 1], a = h.indexOf("<", i);
    if (a !== i) { let s = h.slice(i, a < 0 ? n : a); if (s.trim()) { let t = new Txt(unent(s.replace(/\s+/g, " "))); t.parentNode = top; top.childNodes.push(t); } else if (s && top.childNodes.length && !s.includes("\n")) { let t = new Txt(" "); t.parentNode = top; top.childNodes.push(t); } if (a < 0) break; i = a; }
    if (h.startsWith("<!--", i)) { i = h.indexOf("-->", i) + 3; continue; }
    if (h[i + 1] === "/") { let e = h.indexOf(">", i), tg = h.slice(i + 2, e).trim(); for (let k = st.length - 1; k > 0; k--) if (st[k].tag === tg) { st.length = k; break; } i = e + 1; continue; }
    let m = /^<([\w-]+)/.exec(h.slice(i, i + 24)), el = new MXEl(m[1]), j = i + m[0].length;
    for (;;) {
      while (j < n && (h[j] === " " || h[j] === "\n" || h[j] === "\t")) j++;
      if (h[j] === ">" || (h[j] === "/" && h[j + 1] === ">")) break;
      let k0 = j; while (j < n && !/[\s=>\/]/.test(h[j])) j++;
      if (j === k0) { j++; continue; }
      let k = h.slice(k0, j), v = "";
      if (h[j] === "=") { j++; let q = h[j]; if (q === '"' || q === "'") { let e = h.indexOf(q, j + 1); v = h.slice(j + 1, e); j = e + 1; } else { let s = j; while (j < n && !/[\s>]/.test(h[j])) j++; v = h.slice(s, j); } }
      v = unent(v); el._a[k] = v; k === "class" && (el._c = v.split(/\s+/).filter(Boolean)); k === "style" && (el.style.cssText = v); k === "selected" && (el._sel = true);
    }
    let selfc = h[j] === "/"; j += selfc ? 2 : 1;
    el.parentNode = top; top.childNodes.push(el);
    if (el.tag === "svg" && !selfc) { let e = h.indexOf("</svg>", j); el._raw = h.slice(j, e); j = e + 6; } else if (!selfc && !VOID[el.tag]) st.push(el);
    i = j;
  }
};
class Ctx {
  constructor(c) { this.canvas = c; this.font = "10px sans-serif"; this.ops = null; }
  measureText(s) { return { width: String(s).length * (parseFloat((/(\d+(\.\d+)?)px/.exec(this.font) || [0, 10])[1]) * 0.52) }; }
  createLinearGradient() { return { addColorStop() {} }; }
  createRadialGradient() { return { addColorStop() {} }; }
  createPattern() { return null; }
  createImageData(w, h) { return { data: { fill() {} }, width: w, height: h }; }
  getImageData(x, y, w, h) { return { data: { fill() {} }, width: w, height: h }; }
}
for (let k of ["fillRect", "strokeRect", "clearRect", "beginPath", "closePath", "moveTo", "lineTo", "arc", "arcTo", "ellipse", "rect", "roundRect", "quadraticCurveTo", "bezierCurveTo", "fill", "stroke", "fillText", "strokeText", "save", "restore", "translate", "rotate", "scale", "setTransform", "drawImage", "putImageData", "clip", "setLineDash", "transform"]) Ctx.prototype[k] = function () {};
var document = { createElement: (t) => new MXEl(t), createElementNS: (n, t) => new MXEl(t), getElementById: (i) => (i === "app" ? document._app : null), addEventListener: (k, f) => {}, pointerLockElement: null, exitPointerLock() { MXemit("unlock"); }, fullscreenElement: null, activeElement: null, hidden: false, fonts: null };
document.body = new MXEl("body"); document.head = new MXEl("head"); document.documentElement = new MXEl("html"); document._app = new MXEl("div"); document.documentElement.requestFullscreen = null;
var console = globalThis.console || { log() {}, warn() {}, error(...a) { MXemit("log", a.map((x) => (x && x.stack) || String(x)).join(" ")); } };
var window = globalThis; globalThis.document = document; globalThis.addEventListener = addEventListener;
var navigatorMX = navigator;

var MXTEX = /*TX*/null;
export { MX, MXEl, MXemit, MXTEX, performance, setTimeout, setInterval, clearTimeout, clearInterval, requestAnimationFrame, addEventListener, removeEventListener, localStorage, innerWidth, innerHeight, devicePixelRatio, screen, navigator, location, matchMedia, visualViewport, document, console, window };
