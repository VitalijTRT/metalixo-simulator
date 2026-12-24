// ---- bridge: the original game runs here, Unity sees nodes, people, panels and sounds ----
MX.nid = 10000; MX.nodes = []; MX.hot = []; MX.gone = new Set(); MX.live = false; MX.mats = new Map(); MX.rr = 0; MX.ray = null; MX.hover = null;
MX.sent = new Map();
var XQplace = 0;
var hasId = (o) => o._id !== undefined;
var inScene = (o) => { for (; o; o = o.parent) if (o === MX.engine.scene) return true; return false; };
var trs = (o) => { let p = o.position, q = o.quaternion, s = o.scale; return [p.x, p.y, p.z, q._x, q._y, q._z, q._w, s.x, s.y, s.z, o.visible ? 1 : 0]; };
var track = (o, hot) => { o._s = trs(o); MX.nodes.push(o); (o._still = 0), hot && (MX.hot.push(o), (o._hot = 1)); };
var changed = (o) => { let s = o._s, p = o.position, q = o.quaternion, c = o.scale, v = o.visible ? 1 : 0; if (p.x === s[0] && p.y === s[1] && p.z === s[2] && q._x === s[3] && q._y === s[4] && q._z === s[5] && q._w === s[6] && c.x === s[7] && c.y === s[8] && c.z === s[9] && v === s[10]) return false; o._s = trs(o); return true; };
var ensureId = (o) => { if (!o || o === MX.engine.scene) return -1; if (hasId(o)) return o._id; let par = ensureId(o.parent); o._id = MX.nid++; o._anchor = 1; track(o, false); MXemit("node", o._id, par, trs(o), o.name || ""); return o._id; };
var matId = (m) => { if (Array.isArray(m)) return m.map(matId); if (m._mid) return m._mid; m._mid = MX.mats.size + 1; MX.mats.set(m._mid, m); MXemit("mat", m._mid, { n: m.name || (m.map ? "mxCard" : ""), c: m.color ? m.color.getHexString() : "ffffff", m: m.metalness ?? 0, r: m.roughness ?? 0.8, a: m.transparent ? m.opacity : 1, e: m.emissive ? m.emissive.getHexString() : "000000", ei: m.emissiveIntensity ?? 0, two: m.side === 2 ? 1 : 0, map: m.map ? 1 : 0, unlit: m.isMeshBasicMaterial ? 1 : 0 }); return m._mid; };
var gver = (g) => (g.isPar ? -1 : g.attributes.position.version);
var sendGeo = (o) => { let g = o.geometry; o._g = g; o._gv = gver(g); if (g.isPar) { let p = g.parameters.a; MXemit("geo", o._id, g.type, p.map((x) => (Array.isArray(x) ? x.flatMap((v) => [v.x, v.y]) : x)), g.ops.map((x) => [x[0], ...x[1]]), g._wuv ? g._wuv[0] : 0, matId(o.material), o.castShadow ? 1 : 0); o._m = o.material; return; } let a = g.attributes; g.isNull || MXemit("mesh", o._id, [a.position.array, a.normal ? a.normal.array : null, a.uv ? a.uv.array : null, g.index ? g.index.array : null], matId(o.material), g.groups.length ? g.groups.map((x) => [x.start, x.count, x.materialIndex]) : null, o.castShadow ? 1 : 0); o._m = o.material; };
var spawn = (o) => {
  if (o.isLight && o.isSpotLight !== true && o.isPointLight !== true) return;
  if (hasId(o)) { MX.gone.delete(o); MXemit("parent", o._id, ensureId(o.parent), trs(o)); o._s = trs(o); return; }
  let par = ensureId(o.parent); o._id = MX.nid++; track(o, true); MXemit("node", o._id, par, trs(o), o.name || (o.isMesh ? "" : "g"));
  if (o._tmpl) { MXemit("tmpl", o._id, o._tmpl, o._targ, o._tint || null); return; }
  o.isMesh && !o.isSprite && sendGeo(o); o.isLight && MXemit("light", o._id, o.color.getHexString(), o.intensity, o.distance);
  for (let c of o.children) spawn(c);
};
{
  let add = UA.prototype.add, rem = UA.prototype.remove;
  UA.prototype.add = function (...a) { add.apply(this, a); if (MX.live) for (let o of a) o && o.isObject3D && inScene(this) && spawn(o); return this; };
  UA.prototype.remove = function (...a) { rem.apply(this, a); if (MX.live) for (let o of a) o && hasId(o) && MX.gone.add(o); return this; };
}
var forget = (o) => { o._s = null; o._id = undefined; o._dead = 1; for (let c of o.children) c._id >= 10000 && forget(c); };
MX.sync = () => {
  if (MX.gone.size) { for (let o of MX.gone) { if (o.parent && inScene(o)) continue; if (o._id >= 10000) { MXemit("kill", o._id); forget(o); } else MXemit("hide", o._id); } MX.gone.clear(); MX.nodes = MX.nodes.filter((o) => o._s); MX.hot = MX.hot.filter((o) => o._s); }
  let cold = 0; for (let o of MX.hot) { changed(o) ? ((o._still = 0), MXemit("trs", o._id, o._s)) : ++o._still > 120 && !o.isInstancedMesh && !o._keep && ((o._hot = 0), cold++); if (o.isMesh && o._id >= 10000) { (o._g !== o.geometry || o._gv !== gver(o.geometry) || o._m !== o.material) && sendGeo(o); if (o.isInstancedMesh && (o._ic !== o.count || o._iv !== o.instanceMatrix.version)) { o._ic = o.count; o._iv = o.instanceMatrix.version; MXemit("inst", o._id, o.count, o.instanceMatrix.array); } } }
  cold && (MX.hot = MX.hot.filter((o) => o._hot));
  let n = MX.nodes.length; for (let i = 0; i < 24 && i < n; i++) { let o = MX.nodes[(MX.rr = (MX.rr + 1) % n)]; if (!o._hot && changed(o)) { o._hot = 1; o._still = 0; MX.hot.push(o); MXemit("trs", o._id, o._s); } }
};
// ---- picking ----
MX.boxes = (HOST.boxes || []);
var itemBox = (it, i) => {
  let r = it.root, wp = fastPos(r, new O()), b = !MX.live && MX.boxes[i];
  if (b && b[0] === "npc") return { o: [0, 0.95, 0], h: [0.3, 0.95, 0.3], yaw: r.rotation.y, w: null };
  if (b) return { o: [b[0] - wp.x, b[1] - wp.y, b[2] - wp.z], h: [b[3] / 2, b[4] / 2, b[5] / 2], yaw: r.rotation.y, w: null };
  let bb = new K0().setFromObject(r), c = bb.getCenter(new O()), s = bb.getSize(new O()); bb.isEmpty() && (c.copy(wp), s.set(0.3, 0.3, 0.3));
  return { o: [c.x - wp.x, c.y - wp.y, c.z - wp.z], h: [Math.max(0.08, s.x / 2), Math.max(0.08, s.y / 2), Math.max(0.08, s.z / 2)], yaw: r.rotation.y, w: null };
};
var tmpV = null;
var fastPos = (o, out) => { let x = 0, y = 0, z = 0, s = 1; for (; o; o = o.parent) { let p = o.position, r = o.rotation.y, k = o.scale.x; if (k !== 1) { x *= k; y *= k; z *= k; } if (r) { let c = Math.cos(r), n = Math.sin(r), t = x * c + z * n; z = -x * n + z * c; x = t; } x += p.x; y += p.y; z += p.z; } out.x = x; out.y = y; out.z = z; return out; };
var isMoving = (r) => { for (let o = r; o; o = o.parent) if (o._hot || o.name === "Cat" || (o.name && o.name.startsWith("npc_"))) return true; return false; };
MX.pick = (I, on) => {
  if (!on || !MX.ray) { I.current = null; MX.hover = null; I.panels.setPrompt(null); return; }
  tmpV || (tmpV = new O()); let best = null, bd = 1e9, bt = null, items = I.items, rays = MX.ray;
  if (!MX.near || MX.frame % 8 === 0 || MX.nearN !== items.length) { MX.nearN = items.length; MX.near = []; let y = rays[0]; for (let k = 0; k < items.length; k++) { let it = items[k], b = it._b || (it._b = itemBox(it, k)); if (!b.w || b.mv || MX.frame % 64 === 0) { fastPos(it.root, tmpV); b.w = [tmpV.x + b.o[0], tmpV.y + b.o[1], tmpV.z + b.o[2]]; b.mv = isMoving(it.root); } let r = (it.range || 2.4) + 1.6; Math.abs(b.w[0] - y[0]) < r + b.h[0] && Math.abs(b.w[2] - y[2]) < r + b.h[2] && Math.abs(b.w[1] - y[1]) < r + b.h[1] && MX.near.push(it); } }
  for (let k = 0; k < MX.near.length; k++) {
    let it = MX.near[k], b = it._b;
    if (!b.w || b.mv || b.ry !== it.root.rotation.y) { b.ry = it.root.rotation.y; fastPos(it.root, tmpV); let dy = it.root.rotation.y - b.yaw, cs = Math.cos(dy), sn = Math.sin(dy); b.w = [tmpV.x + b.o[0] * cs + b.o[2] * sn, tmpV.y + b.o[1], tmpV.z - b.o[0] * sn + b.o[2] * cs]; b.mv = isMoving(it.root); }
    let w = b.w, h = b.h, rg = it.range || 2.4;
    for (let ri = 0; ri < rays.length; ri++) {
      let y = rays[ri], dx = w[0] - y[0], dyy = w[1] - y[1], dz = w[2] - y[2];
      if (Math.abs(dx) > rg + h[0] || Math.abs(dz) > rg + h[2] || Math.abs(dyy) > rg + h[1]) continue;
      let pad = y[6], t0 = 0, t1 = rg, ok = true, touch = Math.max(Math.abs(dx) - h[0], Math.abs(dyy) - h[1], Math.abs(dz) - h[2]);
      let d;
      if (touch < y[7]) d = touch - 1; // the hand is on it
      else {
        for (let a = 0; a < 3; a++) { let o = a === 0 ? dx : a === 1 ? dyy : dz, v = y[3 + a], e = h[a] + pad; if (Math.abs(v) < 1e-6) { if (Math.abs(o) > e) { ok = false; break; } } else { let p = (o - e) / v, q = (o + e) / v; if (p > q) { let z = p; p = q; q = z; } p > t0 && (t0 = p); q < t1 && (t1 = q); if (t0 > t1) { ok = false; break; } } }
        if (!ok) continue; d = t0;
        // prefer what is closer to the centre of view
        let al = dx * y[3] + dyy * y[4] + dz * y[5], off = Math.hypot(dx - y[3] * al, dyy - y[4] * al, dz - y[5] * al); d += off * 0.6;
      }
      if (d < bd && (!it.enabled || it.enabled())) {
        if (d > 0 && I.occluded) { let C = Math.hypot(dx, dz) || 1, f = Math.max(0, C - 0.25) / C; if (I.occluded(y[0], y[2], y[0] + dx * f, y[2] + dz * f)) continue; }
        bd = d; best = it; bt = [w[0], w[1], w[2], h[0], h[1], h[2], ri];
      }
    }
  }
  I.current = best; MX.hover = bt; if (best) { let l = best.label(), h = best.hint ? best.hint() : ""; bt.push(l, h || ""); I.panels.setPrompt(l, h); } else I.panels.setPrompt(null);
};
// ---- panels ----
var INL = { b: 1, i: 1, u: 1, em: 1, strong: 1, small: 1, span: 1, br: 1, a: 1 };
var BOXY = ["pm-meter", "pm-prompt", "g", "lcd", "hd", "mk", "bar", "top", "who"];
var flat = (el) => { if (el.tag === "button" || el.tag === "option" || el.tag === "label") { let f = true; for (let c of el.childNodes) c.nodeType === 1 && (!INL[c.tag] || !flat0(c)) && (f = false); return f; } for (let b of BOXY) if (el._c.includes(b)) return false; let txt = false; for (let c of el.childNodes) { if (c.nodeType === 3) txt = true; else if (!INL[c.tag] || !flat0(c)) return false; else txt = true; } return txt; };
var flat0 = (el) => { if (el._a.style && /width/.test(el._a.style)) return false; for (let c of el.childNodes) if (c.nodeType === 1 && (!INL[c.tag] || !flat0(c))) return false; return true; };
var EMO = { "\u{1F4E3}": "", "\u{1F4BF}": "◉", "\u{1F4C4}": "", "❗": "!", "\u{1F5D7}": "" };
var esc = (s) => (/[<\u2757\u{1F000}-\u{1FFFF}]/u.test(s) ? s.replace(/</g, "‹").replace(/[\u2757\u{1F000}-\u{1FFFF}]/gu, (m) => EMO[m] ?? "") : s);
var colorOf = (el, root) => { let c = el.style._v.color; if (c) return c; if (el._c.includes("ok")) return "#7fcf6a"; if (el._c.includes("bad")) return "#ff7b6b"; if (el.tag === "b" && root._c.includes("msg")) return "#e0b532"; if (el.tag === "i" && root._c.includes("q")) return "#8fc06a"; if (el.tag === "small" && !root._c.includes("c")) return "#a9a69d"; return null; };
var rich = (el, root) => { let r = ""; for (let c of el.childNodes) { if (c.nodeType === 3) { r += esc(c._s); continue; } if (c.style._v.display === "none") continue; if (c.tag === "br") { r += "\n"; continue; } let s = rich(c, root); if (!s) continue; let k = colorOf(c, root); c.tag === "b" || (c.tag === "i" && root._c.includes("q")) ? (s = `<b>${s}</b>`) : c.tag === "u" ? (s = `<u>${s}</u>`) : c.tag === "small" ? (s = `<size=85%>${s}</size>`) : c.tag === "i" && (s = `<i>${s}</i>`); k && (s = `<color=${k}>${s}</color>`); /[>\w\u0400-\u04ff.!?,»]$/.test(r) && !/^\s/.test(s) && r && (r += " "); r += s; let nx = c.parentNode.childNodes[c.parentNode.childNodes.indexOf(c) + 1]; nx && nx.nodeType === 3 && /^[\w\u0400-\u04ff«]/.test(nx._s) && (r += " "); } return r; };
var node = (el) => {
  if (el.nodeType === 3) { let s = el._s.trim(); return s ? { t: "#", x: esc(s) } : null; }
  if (el.tag === "style" || el.tag === "script" || (el.tag === "label" && el.style._v.display === "none")) return null;
  let o = { i: el.id_, t: el.tag, c: el._c.join(" ") }, s = el.style.cssText; MX.els.set(el.id_, el); s && (o.s = s); el.disabled && (o.d = 1);
  if (el.tag === "svg") { o.v = `<svg ${Object.keys(el._a).map((k) => `${k}="${el._a[k]}"`).join(" ")}>${el._raw}</svg>`; return o; }
  if (el.tag === "input") { o.y = el._a.type || "text"; o.v = o.y === "checkbox" ? (el.checked ? "1" : "") : el.value; for (let k of ["min", "max", "step"]) k in el._a && (o[k] = +el._a[k]); return o; }
  if (el.tag === "select") { let ops = el.querySelectorAll("option"); o.v = el.value; o.o = ops.map((x) => [x._a.value ?? x.textContent, x.textContent]); return o; }
  if (flat(el)) { o.x = rich(el, el).trim(); return o; }
  let k = [], box = BOXY.some((x) => el._c.includes(x)), cs = el.childNodes;
  for (let i = 0; i < cs.length; i++) {
    let c = cs[i];
    if (!box && (c.nodeType === 3 || INL[c.tag])) { let j = i, raw = false, r = new MXEl("span"); while (j < cs.length && (cs[j].nodeType === 3 || (INL[cs[j].tag] && flat0(cs[j])))) { cs[j].nodeType === 3 && (raw = true); j++; } if (raw && j > i + 1) { r.childNodes = cs.slice(i, j); let keep = r.childNodes.map((x) => x.parentNode); r.childNodes.forEach((x) => (x.parentNode = r)); let s = rich(r, el).trim(); r.childNodes.forEach((x, n) => (x.parentNode = keep[n])); s && k.push({ t: "#", x: s }); i = j - 1; continue; } }
    let q = node(c); q && k.push(q);
  } o.k = k; return o;
};
MX.uiSkip = new Set(["hud", "mk", "pm-touch"]);
MX.uiSync = () => {
  if (!MX.dirty.size) return;
  let roots = new Set(), B = document.body;
  for (let e of MX.dirty) { let r = e; if (e === B) { roots.add(B); continue; } while (r.parentNode && r.parentNode !== B) r = r.parentNode; r.parentNode === B && roots.add(r); }
  MX.dirty.clear();
  if (roots.has(B)) { let ids = []; for (let c of B.childNodes) if (c.nodeType === 1 && !c._c.some((x) => MX.uiSkip.has(x))) { ids.push(c.id_); c._sent || roots.add(c); } MXemit("roots", ids); roots.delete(B); }
  for (let r of roots) {
    if (r._c.some((x) => MX.uiSkip.has(x))) continue;
    // big root .pm-ui: ship its children separately
    if (r._c.includes("pm-ui")) { r._sent = 1; let ids = []; for (let c of r.childNodes) { if (c.nodeType !== 1 || c._c.includes("pm-touch")) continue; ids.push(c.id_); one(c); } let key = ids.join(","); if (r._ids !== key) { r._ids = key; MXemit("ui", r.id_, JSON.stringify({ i: r.id_, t: "div", c: "pm-ui", k: ids.map((i) => ({ i, ref: 1 })) })); } }
    else { r._sent = 1; one(r); }
  }
};
var one = (r) => { let hid = r._c.includes("hidden"); if (hid && r._hid) return; r._hid = hid; let j = hid ? JSON.stringify({ i: r.id_, t: r.tag, c: r._c.join(" "), k: [] }) : JSON.stringify(node(r)); if (r._j !== j) { r._j = j; MXemit("ui", r.id_, j); } };
// ---- input from Unity ----
var KEY = (c, extra) => ({ code: c, repeat: false, target: { closest: () => null, matches: () => false }, ...extra });
MX.cmd = {
  key: (c, d) => { let E = MX.app; if (c === "KeyQ" && d && !E.pressPanel.open && !E.drive.active && !E.panels.isOpen() && !E.storyUI.isOpen && !E.radioPanel.open) { E.inventory.onView(); return; } MX.fire(d ? "keydown" : "keyup", KEY(c)); },
  ui: (id, k, v) => { let e = MX.els.get(id); if (!e || !document.body.contains(e)) return; if (k === "click") { if (e.disabled) return; e.dispatch("click"); return; } if (k === "down") { e.dispatch("pointerdown"); return; } if (k === "up") { e.dispatch("pointerup"); MX.fire("pointerup", {}); return; } if (e.tag === "input" && e._a.type === "checkbox") e.checked = v === "1" || v === true; else e.value = v; e.dispatch("input"); e.dispatch("change"); },
  begin: () => { MX.begin && MX.begin(); MX.begin = null; },
  use: () => MX.app.inter.trigger(),
  drop: (vx, vy, vz) => { let P = MX.app.props; P.held && (P.release(vx === undefined ? null : new O(vx, vy, vz)), (MX.app.controller.speedHeld = 1)); },
  sip: () => MX.fire("keydown", KEY("KeyF")),
  save: () => MX.app.keepSave(),
  radio: (s) => { let r = MX.app.radio; if (r.on) { r.status = s; r.onChange && r.onChange(); s === "error" && r._retry(); } },
  cam: (id) => MX.app.goto(id),
  exitPress: () => MX.app.exitPress(),
  // one button at the press: take a blank when the table is empty, measure and unload when the part is finished
  piece: () => { let p = MX.app.pressPanel; if (!p.open) return; for (let a of ["take", "measure"]) { let b = p.el.querySelector(`[data-a=${a}]`); if (!b || b.disabled) continue; let m = MX.app.machine; if (a === "measure" && m.piece.bends.length < m.prog.steps.length) { MX.app.panels.toast("Ещё не все гибы сделаны. Снять деталь раньше можно на пульте."); return; } p.h[a](); return; } },
  gym: () => MX.fire("keydown", KEY("KeyC")),
  dev: (code) => { new Function("E", "MX", code)(MX.app, MX); },
};
// ---- one step ----
MX.frame = 0;
MX.step = (dt, P, rays, drv, hand) => {
  let E = MX.app, s = E.controller, c = MX.engine.camera; MX.frame++; MX.t += dt; MX.ray = rays; MX.drv = drv; MX.hand = hand;
  s.pos.set(P[0], 0, P[2]); s.y = P[1]; s.level = P[1] > 0.02 ? 1 : 0; s.vel.set(P[3], P[4]); s.yaw = P[8]; s.pitch = P[9]; let p0 = P[9];
  c.position.set(P[5], P[6], P[7]); c.rotation.order = "YXZ"; c.rotation.set(P[9], P[8], 0); c.updateMatrixWorld();
  MX.engine.step(dt); MX.runTimers();
  MX.jolt = s.pitch - p0;
};
var wp = null;
MX.people = () => {
  wp || (wp = new O()); let r = [], E = MX.app, now = performance.now(), ic = E.storyUI.icons;
  for (let c of E.cast.chars) {
    let R = c.root; c.mounted ? R.getWorldPosition(wp) : wp.copy(R.position);
    let yaw = c.mounted ? c.mounted.parent.rotation.y + R.rotation.y : R.rotation.y, q = c.props || [];
    r.push(c.id, c.away ? 0 : 1, wp.x, wp.y, wp.z, yaw, c.moving ? (c.walk ? c.walk.speed : 1) : 0, c.sitting ? 1 : 0, c.mounted ? "drive" : c.pose || "", c.talkUntil > now ? 1 : 0, (!c.bubble && ic[c.id].userData.o) || "", q.length ? q.map((x) => x.name || x.userData.kind || "prop").join(",") : "", c.carry ? 1 : 0);
  }
  return r;
};
MX.snap = () => {
  let E = MX.app, g = E.state, m = E.machine, f = E.forklift, d = E.drive, k = E.cat, D = E.day, L = D.d, ui = E.storyUI, pp = E.pressPanel, hq = MX.fork || {};
  let dlg = E.dialogue.active;
  return [g.drunk, g.energy, E.time.min, g.time.day, E.controller.speedMul || 1, pp.open ? 1 : 0, m.pedal ? 1 : 0, m.piece ? (m.piece.phase === "pressing" ? 2 : 1) : 0, d.active ? 1 : 0, d.look || 0, f.v, f.lift, f.engine ? 1 : 0, hq.rpm || 0, f.lights ? 1 : 0, f.driver ? 1 : 0, f.steer,
    k.pos.x, k.pos.y, k.pos.z, k.root.rotation.y, k.pose, k.path ? 1 : 0, k.fast ? 1 : 0, E.panels.isOpen() ? 1 : 0, dlg ? dlg.npcId : "", E.props.held ? E.props.held.obj._id : -1, MX.hover, (E.settings.data.marker !== false && ui.order) || null, (E.settings.data.marker !== false && ui.quest) || null, MX.jolt || 0, g.order ? g.order.stage : "none", D.lightLevel, D.weather, E.inventory.has("vodka_matte") ? (E.inventory.get("vodka_matte").fill ?? 1) : -1, E.voice.current ? E.voice.current.speaker : "", E.radio.on ? 1 : 0, E.durak.el ? 1 : 0, E.decor ? g.scrapDays || 0 : 0, E.yard.truck.visible ? 1 : 0, g.flags.vitalyaAtPress ? 1 : 0, E.settings.data.preset, E.radio.on ? E.radio.label()[0] + "\n" + E.radio.label()[1] : "", E.settings.data.mouseSensitivity || 1, E.settings.data.fov || 70, m.ramOffset || 0, [E.settings.data.vrTurn, E.settings.data.vrMove, E.settings.data.vrHeight].join("|")];
};
MX.light = () => { let L = MX.app.day.d, s = L.sun, R = L.skyMat.uniforms, h = (c) => [c.r, c.g, c.b]; return [s.position.x - 18, s.position.y, s.position.z - 6, s.intensity, h(s.color), h(R.uTop.value), h(R.uHor.value), R.uCloud.value, MX.app.day.lightLevel, L.lamp ? L.lamp.intensity : 0, h(L.sky[0].color), MX.app.day.drops.visible ? (MX.app.day.dropMat.uniforms.uSnow.value ? 2 : 1) : 0, MX.engine.scene.fog.density, h(MX.engine.scene.fog.color)]; };
MX.doors = () => MX.app.press && MX.colliders.boxes.map((b) => [b.minX, b.maxX, b.minZ, b.maxZ, b.level === null ? -1 : b.level, b.enabled ? 1 : 0]);
MX.boxSync = (all) => { let B = MX.colliders.boxes, out = []; for (let i = 0; i < (all ? B.length : 40); i++) { let k = all ? i : (MX.bi = ((MX.bi || 0) + 1) % B.length), b = B[k]; if (b.tag.startsWith("npc_")) continue; let h = b.minX + b.maxX * 3 + b.minZ * 7 + b.maxZ * 13 + (b.enabled ? 1e6 : 0); if (b._h !== h) { b._h = h; out.push(k, b.minX, b.maxX, b.minZ, b.maxZ, b.level === null ? -1 : b.level, b.enabled ? 1 : 0); } } return out.length ? out : null; };
MX.tick = (...n) => {
  let P = n.slice(1, 11), rc = n[11], rays = [], i = 12; for (let r = 0; r < rc; r++, i += 8) rays.push(n.slice(i, i + 8));
  let drv = n[i++] ? n.slice(i, i + 5) : null; i += 5; let hand = n[i++] ? n.slice(i, i + 3) : null;
  MX.step(n[0], P, rc ? rays : null, drv, hand); MX.sync(); MX.frame % 3 === 0 && MX.uiSync();
  let ev = MX.ev; MX.ev = []; return [ev, MX.people(), MX.snap(), MX.frame % 30 === 1 ? MX.light() : null, MX.boxSync(MX.frame === 1)];
};
MX.boot = () => {
  up(); MX.app = window.__app; MX.null = false; { let m = MX.app.machine; m.sheetMat.name = "mxSheet"; m.filmMat.name = "mxFilm"; m.primerMat.name = "mxPrimer"; }
  let S = MX.engine.scene, list = []; S.traverse((o) => { o.name && o !== S && !o.name.startsWith("jnt_") && list.push(o); });
  let names = HOST.nodes, j = 0; MX.miss = [];
  // same traversal order as the exported world, so names can be matched one by one
  let used = new Set(); for (let o of list) { let k = j; while (k < names.length && names[k] !== o.name) k++; if (k < names.length) { o._id = k; j = k + 1; } else MX.miss.push(o.name); }
  S._id = -1; for (let o of list) hasId(o) && track(o, false);
  for (let [i, it] of MX.app.inter.items.entries()) it._b = itemBox(it, i);
  for (let c of MX.app.cast.chars) { c.root._id = -100; for (let k in c.joints) { let o = c.joints[k]; o._id = MX.nid++; o._s = null; MXemit("joint", o._id, c.id, k); } }
  { let C = MX.colliders; C.addBox(28.95, 31.75, 10.95, 12, "drill", 0); MXemit("ground", C.ramps.flatMap((r) => [r.x0, r.x1, r.z0, r.z1, r.za, r.zb, r.h0, r.h1]), C.platforms.flatMap((p) => [p.x0, p.x1, p.z0, p.z1, p.h])); }
  MX.live = true;
  // piles drawn by instancing get a real unit box
  let ins = []; S.traverse((o) => { o.isInstancedMesh && ins.push(o); });
  for (let o of ins) { o.geometry = new NV(1, 1, 1); ensureId(o); o._hot = 1; o._keep = 1; o._still = 0; MX.hot.push(o); sendGeo(o); }
};
MX.boot();
