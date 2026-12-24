import fs from 'fs'; import {createRequire} from 'module'; const req=createRequire(import.meta.url); const acorn=req('acorn'), walk=req('acorn-walk'), esbuild=req('esbuild');
let src=fs.readFileSync('game.js','utf8'); const ast=acorn.parse(src,{ecmaVersion:2024,sourceType:'module'});
const decl=new Map(); for(const st of ast.body){ if(st.type==='VariableDeclaration') for(const d of st.declarations) d.id.type==='Identifier'&&decl.set(d.id.name,{d,kind:'var'}); else if(st.id) decl.set(st.id.name,{d:st,kind:'fn'}); }
const ed=[]; const put=(a,b,s)=>ed.push([a,b,s]);
const init=(n,s)=>{const x=decl.get(n); if(!x) throw Error('no '+n); x.kind==='var'?put(x.d.init.start,x.d.init.end,s):put(x.d.start,x.d.end,`var ${n} = ${s};`);};
const cls=n=>{const x=decl.get(n); return x.kind==='var'?x.d.init:x.d;};
const meth=(n,m)=>{const c=cls(n).body.body.find(x=>x.key&&x.key.name===m); if(!c) throw Error(n+'.'+m); return c;};
const body=(n,m,s)=>{const f=meth(n,m).value; put(f.body.start,f.body.end,'{'+s+'}');};
const pre=(n,m,s)=>{const f=meth(n,m).value; put(f.body.start+1,f.body.start+1,s);};
const rep=(a,b,cnt=1)=>{let i=src.indexOf(a); if(i<0) throw Error('no text '+a.slice(0,60)); if(src.indexOf(a,i+1)>=0&&cnt===1) throw Error('dup '+a.slice(0,60)); while(i>=0){put(i,i+a.length,b); i=src.indexOf(a,i+1);} };
// three geometry classes become cheap placeholders while the (already exported) world is rebuilt
const GEO='NV Dq $0 qA CA wV js xA Ki qE jq tV pi Oi'.split(' ');
for(const g of GEO){ const {d}=decl.get(g); put(d.id.start,d.id.end,g+'$r'); const c=d.init; if(c.superClass&&GEO.includes(c.superClass.name)) put(c.superClass.start,c.superClass.end,c.superClass.name+'$r'); }
{ const f=decl.get('GV').d; put(f.body.start+1,f.body.start+1,'if (t.isNull) return t; if (t.isPar) { t._wuv = [q, V]; t.userData.worldUV = !0; return t; }'); }
for (const [f, n] of [['EE', 'Chair'], ['qr', 'HorseradishJar'], ['Vr', 'PicklesJar'], ['oQ', 'SlitCoil']]) { const d=decl.get(f).d; put(d.body.start+1,d.body.start+1,`if (!MX.null) { MX.null = !0; try { let r = ${f}(...arguments); r._tmpl = "${n}"; r._targ = ${f==='oQ'?'[arguments[0].width, arguments[0].od]':'null'}; return r; } finally { MX.null = !1; } }`); }
{ const d=decl.get('tn').d; put(d.body.start+1,d.body.start+1,d.params[0].name+'._tint = '+d.params[1].name+';'); }
// engine / rendering
init('Ti',`class { constructor(q, V) { this.settings = V; this.updaters = []; this.scene = new Si(); this.camera = new RA(V.data.fov, 16 / 9, 0.03, 200); this.camera.updateProjectionMatrix(); this.renderer = { domElement: new MXEl("canvas"), getPixelRatio: () => 1, info: { render: { calls: 0, triangles: 0 } } }; this.quality = V.quality; this.fps = 72; this.time = 0; this.film = { uniforms: { uDrunk: { value: 0 } } }; MX.engine = this; } onUpdate(q) { this.updaters.push(q); } applyQuality() { this.quality = this.settings.quality; } resize() {} renderOnce() {} start() { this.running = true; } step(dt) { this.time += dt; if (this.running) for (let u of this.updaters) u(dt, this.time); } }`);
const TX='new Proxy({}, { get: (t, k) => k === "isTexture" ? true : k === "clone" ? () => MXTEX : k === "repeat" || k === "offset" || k === "center" ? { set() { return this; }, copy() {} , x: 1, y: 1 } : k === "image" ? { width: 64, height: 64 } : undefined, set: () => true })';
init('di',`class { constructor() { const set = () => { let r = {}; for (let k of ["map", "normalMap", "roughnessMap"]) r[k] = MXTEX; for (let k of ["repeat", "offset", "center", "image", "clone", "isTexture"]) Object.defineProperty(r, k, { value: MXTEX[k], enumerable: false }); return r; }; return new Proxy({}, { get: (t, k) => k === "scale" ? 1e-5 : k === "shadows" ? true : k === "then" ? undefined : k === "aniso" ? 1 : k === "canvas" || k === "normalFromHeight" ? () => new MXEl("canvas") : k === "tex" ? () => MXTEX : k === "size" ? () => 0 : k === "rng" ? bq : set, set: () => true }); } }`);
init('ft','class { fromCubemap() { return { texture: MXTEX }; } dispose() {} }'); init('us','class { constructor() { this.texture = MXTEX; } dispose() {} }'); init('Js','class extends UA { constructor() { super(); } update() {} }');
if(decl.get('QQ')) init('QQ','class { static init() {} init() { return this; } }');
init('IK','() => ({ spangle: MXTEX, spRough: MXTEX, side: MXTEX, sideBump: MXTEX, label: MXTEX })');
init('EV','function (c) { let t = new yA(c); t.canvas = c; return t; }');
init('GE','(() => ({ merged: 0, drawCalls: 0 }))'); init('Ro','(() => 0)');
init('HQ','class { constructor() { this.group = new Sq(); } setSun() {} setQuality() {} update() {} }');
// day cycle keeps its maths and reports it
{ const c=meth('OQ','constructor').value.body, st=c.body; const t=src.slice(c.start,c.end); const i=t.indexOf('let s = 2600'); put(c.start+i,c.end-1,'this.drops = { visible: false }; this.dropMat = { uniforms: { uT: { value: 0 }, uPx: { value: 1 }, uSnow: { value: 0 }, uL: { value: 1 } } }; this.snow = { visible: false };'); }
pre('OQ','apply','this._rep = 1;');
pre('ji','constructor','MX.colliders = this;');
// characters: movement, poses and speech stay; bones are animated in Unity
init('CQ',`function (V, A, o, E) { let root = new Sq(); root.name = "npc_" + o; root.userData.npc = o; let joints = {}; for (let k of ["hips","legL","legR","kneeL","kneeR","torso","armL","armR","foreL","foreR","head","handL","handR","neck"]) { let j = joints[k] = new Sq(); j.name = "jnt_" + o + "_" + k; j.userData.rest = { rx: 0, ry: 0, rz: 0, py: 0 }; root.add(j); } return { root, joints, look: E.look, sheet: E, face: null }; }`);
body('RQ','sit','q.sitting = V;'); body('RQ','applyPose',''); body('RQ','clearPose','q.pose = null; q.sitting && this.sit(q, !0);');
body('RQ','bubble','q.bubble = { t: V }; q.bubbleT = A; MXemit("bubble", q.id, V, A);');
{ const f=meth('RQ','update').value.body, t=src.slice(f.start,f.end); const a=t.indexOf('if (E.sitting) ((s.foreL'), b=t.indexOf('let S = E.mounted ?'); if(a<0||b<0) throw 1; put(f.start+a,f.start+b,'E.moving = i; ');
  const c=t.indexOf('E.bubble &&\n'); const e=t.indexOf('E.bubbleT <= 0 && '); if(c<0||e<0) throw 2; const e2=t.indexOf('))));',e); put(f.start+c,f.start+e2+4,'E.bubble && ((E.bubbleT -= q), E.bubbleT <= 0 && (E.bubble = null)));'); }
// cat: brain stays, body is the skinned model
{ const c=meth('vQ','constructor').value.body, t=src.slice(c.start,c.end); const i=t.indexOf('let o = (K) =>'), j=t.indexOf('U.position.set(4.9, 0, 7.4)'); if(i<0||j<0) throw 3; put(c.start+i,c.start+j,'let U = (this.root = new Sq()); (U.name = "Cat"), q.add(U); ('); }
{ const f=meth('vQ','update').value.body, t=src.slice(f.start,f.end); const i=t.indexOf('let e = this.k;'); put(f.start+i,f.end-1,'this.fast = !!(i && o > 4); this.far = o;'); }
pre('vQ','feed','MXemit("cat", "feed");'); pre('vQ','pet','MXemit("cat", "pet");');
// player: Unity owns the body
body('UQ','_bind','addEventListener("keydown", (A) => { this.keys.add(A.code); }); addEventListener("keyup", (A) => { this.keys.delete(A.code); });');
body('UQ','update','this.t += q;'); pre('UQ','setPose','MXemit("teleport", q[0], q[1], q[2], V[0], V[1], V[2]);'); body('UQ','snap','this.eye = this.freeEye ?? aQ; this.camera.position.set(this.pos.x, this.y + this.eye, this.pos.z);');
// interaction: Unity sends the ray, the hit test is done against boxes
body('IQ','update','for (let s of this.anims) { let o = s.get(), i = s.target(); Math.abs(i - o) > 1e-4 && s.set(o + (i - o) * (1 - Math.exp(-s.speed * q))); } this.on = V; MX.pick(this, V);');
// audio: every sound is an event for Unity's mixer
init('WQ',`class { constructor() { this.volume = 0.8; this.tape = null; this.ctx = { currentTime: 0 }; this.master = {}; } ensure() { return true; } setVolume(q) { this.volume = q; MXemit("vol", q); } setListener() {}
 clank(x, z) { MXemit("sfx", "clank", x, 1, z); } bell() { MXemit("sfx", "bell", 13, 4, 5); } horn(on) { MXemit("sfx", "horn", 21.5, 2, 8); } blip() { MXemit("sfx", "blip"); } step() {} chime() { MXemit("sfx", "chime0"); } meow(x, y, z) { MXemit("sfx", "meow", x, y, z); MXemit("cat", "meow"); } purr(x, y, z) { MXemit("sfx", "purr", x, y, z); } dig() { MXemit("sfx", "dig"); } card() { MXemit("sfx", "card"); }
 pressHum(on) { on !== this._h && ((this._h = on), MXemit("loop", "press", on ? 1 : 0)); } weather(r, w) { (r !== this._r || w !== this._w) && ((this._r = r), (this._w = w), MXemit("loop", "rain", r), MXemit("loop", "wind", w)); }
 cassette(x, y, z, E) { this.stopCassette(); MXemit("loop", "cassette", 1, x, y, z); this.tape = { onEnd: E, end: setTimeout(() => { this.tape = null; MXemit("loop", "cassette", 0); E && E(); }, 35600) }; return 35; }
 stopCassette() { let q = this.tape; q && (clearTimeout(q.end), (this.tape = null), MXemit("loop", "cassette", 0), q.onEnd && q.onEnd()); }
 forklift() { return { horn: (o) => MXemit("loop", "forkhorn", o ? 1 : 0), starter: () => MXemit("sfx", "forkstart"), update: (s) => { MX.fork = s; } }; } }`);
init('MM','(HOST.voices)');
{ const c=meth('fQ','decode').value.body; put(c.start,c.end,'{ return Promise.resolve(q); }'); }
body('fQ','has','return !!this.find(q, V);');
body('fQ','start',`let i = q.speaker === "lyonya" ? 1 - this.drunk() * 0.1 : 1, e = q.d[1] / i, s = q.opts, id = (MX.vid = (MX.vid || 0) + 1);
 MXemit("voice", q.d[0], q.speaker, (this.settings?.data?.voiceVolume ?? 1), i, s.pos ? [s.pos.x, s.pos.y, s.pos.z] : null);
 this.current = { id, speaker: q.speaker, ch: q.ch }; setTimeout(() => { this.current && this.current.id === id && ((this.current = null), (this.freeAt = performance.now() + (q.ch === "dialog" ? 350 : 600)), this.pump()); }, e * 1000); q.resolve(e); s.onStart && s.onStart(e);`);
body('fQ','cut','this.current && (MXemit("voicecut", this.current.speaker), (this.current = null), (this.freeAt = performance.now() + 200));');
// radio: Unity streams it
body('XQ','place','');
body('dQ','_element','return null;'); body('dQ','_tune','this.status = "tuning"; this.onChange?.(); MXemit("radio", this.station.url, this.volume);'); body('dQ','_applyVolume','MXemit("radiovol", this.volume * this.master);');
body('dQ','power','this.on = q; q ? this._tune() : (clearTimeout(this.retryT), MXemit("radio", null, 0), (this.status = "off"), this.onChange?.());');
rep('this.sp'+'ace += (o - this.space) * Math.min(1, q * 4)), this._applyVolume(), (this.t += q)','this.t += q)');
{ const f=meth('uQ','input').value.body; put(f.start+1,f.start+1,'if (MX.drv) return { throttle: MX.drv[0], steer: MX.drv[1] + (this.state.drunk > 0.5 ? Math.sin(performance.now() / 700) * 0.25 * this.state.drunk : 0), brake: MX.drv[2] > 0.5, liftUp: MX.drv[3] > 0.5, liftDown: MX.drv[4] > 0.5 };'); }
rep('(zq.update(X, bV),','(MX.hand && bV.set(MX.hand[0], MX.hand[1], MX.hand[2]), zq.update(X, bV),');
// title: Unity shows its own
init('TQ','class { constructor() { this.el = new MXEl("div"); } nextStatus() {} progress(q) { MXemit("progress", q); } ready(q) { MX.begin = q; MXemit("ready"); } }');
init('UM','(() => ({ touch: !1 }))');
init('rM','(() => 0)');
body('YQ','spawnBundle',src.slice(meth('YQ','spawnBundle').value.body.start+1,meth('YQ','spawnBundle').value.body.end-1));
// third person body
init('qe','class { constructor() { this.third = !1; this.root = new Sq(); } toggle() { return !0; } update() {} chase() {} }');
// the async boot runs in one go
{ const f=decl.get('up').d; put(f.start,f.start+5,''); }
rep('await Ro()','0',99);
{ const last=ast.body[ast.body.length-1]; put(last.start,last.end,'/*BOOT*/'); }
rep('function QE(X) {','E.keepSave = () => kq(!0); E.dayEnd = hq; function QE(X) {');
// ---- everything the player reads names Touch controller buttons, not keys ----
const vr=[['>Закрыть (Esc)</button></div><div class="svg">','>Закрыть (B)</button></div><div class="svg">'],['Закрыть (Tab)','Закрыть (B)'],['Журнал заданий (J)','Журнал заданий (X)'],['title="Журнал (J)"','title="Журнал (X)"'],
 ['"E — пульт: станции, громкость"','"пульт: станции, громкость"'],['на месте. F — глоток, Tab — инвентарь.','на месте. Держи B, и бутылка в руке. A — карманы.'],['Подойди к ванне у пресса (E) — переложите','Подойди к ванне у пресса и нажми курок — переложите'],['на погрузчике (сядь — E) или','на погрузчике (сесть — курок) или'],
 ['Ванна у пресса. Подойди к ней (E) — переложите','Ванна у пресса. Подойди к ней и нажми курок — переложите'],['Иди к прессу (E у пульта)','Иди к прессу (курок у пульта)'],['ПЕДАЛЬ — держать (Пробел)','ПЕДАЛЬ — держать левый курок'],['title="R">↻ Развернуть (R)','title="X">↻ Развернуть (X)'],['title="T">⇅ Перевернуть (T)','title="Y">⇅ Перевернуть (Y)'],
 ['>Взять заготовку</button>\n  <button class="pedal"','>Взять заготовку (A)</button>\n  <button class="pedal"'],['>Измерить и снять</button>','>Измерить и снять (A)</button>'],['Чертёж (Q)','Чертёж (нажать левый стик)'],['Отойти от пресса (Esc)','Отойти от пресса (B)'],['сколько нужно (R / T)','сколько нужно (X / Y)'],
 ['Ещё раз — R.','Ещё раз — A.'],['Лёня за рулём. R — стартер (держать).','Лёня за рулём. A — стартер.'],['"стартер — R"','"стартер — A"'],['data-a="close" style="margin-left:auto">Закрыть (Esc)','data-a="close" style="margin-left:auto">Закрыть (B)'],['(Tab → \\xABПосмотреть\\xBB)','(Y)']];
for(const [a,b] of vr) rep(a,b,99);
rep('"E — положить \\xB7 F — бросить"','"отпусти боковую кнопку — бросишь"',99);
rep('name: "Взгляд со стороны"','name: "Производственная гимнастика"'); rep('desc: "Посмотреть на Лёню со стороны (C). Зрелище."','desc: "Подпрыгнуть и присесть. Спина сказала спасибо."');
rep('"Камера от третьего лица. Вот он, Лёня. Красавец."','"Хрустнуло в трёх местах. Зато размялся."');
const cut=(a,b,s)=>{const i=src.indexOf(a); if(i<0) throw Error('no '+a); const j=src.indexOf(b,i); put(i,j,s);};
cut('<div class="keys">R — стартер','</div>','<div class="keys">Левый стик — газ и руль \\xB7 Левая боковая — тормоз \\xB7 Правый стик ↑↓ — вилы \\xB7 A — стартер \\xB7 X — фары \\xB7 B — бибикнуть \\xB7 Y — выйти');
cut('<div class="keys">← → станция','</div>','<div class="keys">');
cut('<div class="keys">WASD','</div>','<div class="keys">Левый стик — ходьба, нажать — бегом \\xB7 Правый стик ←→ — поворот, ↑ — прыжок, ↓ — пригнуться<br>Курок — действие \\xB7 Боковая — взять, отпустить — бросить<br>A — карманы \\xB7 B — \\xABМатовая\\xBB в руке, у рта наклони \\xB7 X — журнал \\xB7 Y — чертёж<br>У пресса: левый курок — педаль \\xB7 X и Y — развернуть и перевернуть \\xB7 A — взять или снять деталь \\xB7 B — отойти');
rep('<label>Чувствительность мыши','<label>Поворот правым стиком<select data-set="vrTurn"><option value="30">Рывком на 30°</option><option value="45">Рывком на 45°</option><option value="smooth">Плавно</option></select></label><label>Идти<select data-set="vrMove"><option value="head">Куда смотрю</option><option value="hand">Куда показывает левая рука</option></select></label><label>Рост<select data-set="vrHeight"><option value="auto">Подстроить (можно играть сидя)</option><option value="raw">Мой настоящий</option></select></label><button class="pm-btn" data-act="vrcenter">Выровнять вид и рост</button><label style="display:none">Чувствительность мыши');
rep('<label style="display:flex;align-items:center;gap:8px;min-height:40px"><input type="checkbox" data-set="autoRes"','<label style="display:none"><input type="checkbox" data-set="autoRes"'); rep('<label style="display:flex;align-items:center;gap:8px;min-height:40px">Размер интерфейса','<label style="display:none">Размер интерфейса'); rep('<label>Ограничение FPS','<label style="display:none">Ограничение FPS');
rep('let i = this.menu.querySelector("[data-set=mouseSensitivity]");','for (let z of ["vrTurn", "vrMove", "vrHeight"]) { let w = this.menu.querySelector("[data-set=" + z + "]"); w.value = q.data[z]; w.addEventListener("change", (h) => q.set(z, h.target.value)); } let i = this.menu.querySelector("[data-set=mouseSensitivity]");');
rep('mouseSensitivity: 1, autoRes','vrTurn: "30", vrMove: "head", vrHeight: "auto", mouseSensitivity: 1, autoRes');
rep('V.onclick = () => q[V.dataset.act]?.();','V.onclick = () => (V.dataset.act === "vrcenter" ? MXemit("vr", "center") : q[V.dataset.act]?.());');
ed.sort((a,b)=>b[0]-a[0]||b[1]-a[1]); let prev=1e12; for(const [a,b,s] of ed){ if(b>prev){ console.log('overlap',src.slice(a,a+80),'|',s.slice(0,60)); process.exit(1);} src=src.slice(0,a)+s+src.slice(b); prev=a; }
const wraps=GEO.map(g=>`var ${g} = wrapGeo(${g}$r, "${g}");`).join('\n');
const shim=fs.readFileSync('shim.js','utf8').replace('/*TX*/null',()=>TX);
const names=/export \{([^}]*)\}/.exec(shim)[1];
const out=`import {${names}} from "./shim.gen.js";\n`+src.replace('/*BOOT*/',()=>`var PAR = { NV: 1, Oi: 1, Dq: 1, $0: 1, tV: 1, wV: 1, js: 1, jq: 1, CA: 1, qA: 1 };
var OPS = ["translate", "rotateX", "rotateY", "rotateZ", "scale"];
function wrapGeo(C, n) { function W(...a) { if (!MX.null && !PAR[n]) return new C(...a); let g = Object.create(C.prototype), b = new FV(); Object.assign(g, b); Object.defineProperty(g, "id", { value: b.id }); g.type = n; g.parameters = { a };
 if (MX.null) { g.isNull = !0; for (let k of ["position", "normal", "uv"]) g.setAttribute(k, new PV(new Float32Array(0), k === "uv" ? 2 : 3)); g.setIndex(new PV(new Uint16Array(0), 1)); return g; }
 // parametric: Unity builds the mesh; real vertices appear only if the game deforms them
 g.isPar = !0; g.ops = []; let real = () => { let R = new C(...a), ops = g.ops; g.isPar = !1; Object.defineProperty(g, "attributes", { value: R.attributes, writable: !0, configurable: !0, enumerable: !0 }); Object.defineProperty(g, "index", { value: R.index, writable: !0, configurable: !0, enumerable: !0 }); g.groups = R.groups; for (let k of OPS) delete g[k]; for (let [k, v] of ops) g[k](...v); g._wuv && GV(g, ...g._wuv); };
 Object.defineProperty(g, "attributes", { configurable: !0, enumerable: !0, get() { real(); return g.attributes; }, set(v) { real(); g.attributes = v; } }); Object.defineProperty(g, "index", { configurable: !0, enumerable: !0, get() { real(); return g.index; }, set(v) { real(); g.index = v; } });
 for (let k of OPS) g[k] = (...v) => { g.ops.push([k, v]); return g; };
 return g; } W.prototype = C.prototype; return W; }\n${wraps}\n(() => {\n`+fs.readFileSync('bridge.js','utf8')+'\n})();');
fs.writeFileSync('shim.gen.js',shim); fs.writeFileSync('core.gen.js',out);
const b=await esbuild.build({entryPoints:['core.gen.js'],bundle:true,treeShaking:true,format:'iife',write:false,target:'es2022',minifySyntax:true,minifyWhitespace:process.argv[2]==='min',logLevel:'error'}); const code=b.outputFiles[0].text; fs.writeFileSync('core.js',code); console.log(out.length,'→',code.length);
