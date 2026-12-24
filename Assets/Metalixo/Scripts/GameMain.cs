using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Metalixo
{
    /// <summary>Connects the original game (running in GameCore) with everything Unity shows, plays and reads.</summary>
    public class GameMain : MonoBehaviour
    {
        public WorldRoot world; public PlayerRig player; public UIDocument document; public SoundView sound; public DayLight day;
        GameCore core; NodeSync nodes; UiView ui; readonly WalkMap map = new WalkMap(); readonly Dictionary<string, Person> people = new Dictionary<string, Person>(); readonly Dictionary<string, Label3D> bubbles = new Dictionary<string, Label3D>(), offers = new Dictionary<string, Label3D>(); readonly Dictionary<string, float> bubbleT = new Dictionary<string, float>();
        Dictionary<string, string> store; string savePath; float acc; readonly double[] n = new double[64]; object[] snap; bool began; VisualElement title; Label status; readonly List<Label> letters = new List<Label>(); float titleT; int stamped; Label3D order, quest, prompt, radioText; Transform[] hands3; RenderTexture rt; string preset = ""; float lastErr; int heldId = -1; bool canBegin;
        static readonly string[] Lines = { "Эгил распечатывает чертёж…", "Карлис заправляет рулон в разматыватель…", "Дед Кестис меряет рулеткой. Третий раз…", "Виталя ищет свой молоток…", "Лёня ищет «Матовую»…", "Прогреваем гидравлику HACO…", "Солим огурцы в раздевалке…", "Гайка охотится на мышь…", "Подметаем опилки…", "Заводим погрузчик (с третьего раза)…" };
        static float F(object o) => o is float f ? f : 0; static bool T(object o) => o is float f && f > 0;

        void Start()
        {
            savePath = Path.Combine(Application.persistentDataPath, "save.json"); store = Load(); core = new GameCore(); nodes = new NodeSync(world);
            foreach (var p in world.people) if (p) { people[p.id] = p; bubbles[p.id] = new Label3D(transform, world.font, world.textMaterial, new Color(1, .97f, .88f), .062f); offers[p.id] = new Label3D(transform, world.fontBold, world.textMaterial, Color.green, .24f); }
            nodes.joint = (who, bone) => people.TryGetValue(who, out var p) ? p.Joint(bone) : null; sound.people = people; sound.head = player.cam.transform; day.Init(world);
            order = new Label3D(transform, world.fontBold, world.textMaterial, new Color(1, .81f, .23f), .1f); quest = new Label3D(transform, world.fontBold, world.textMaterial, new Color(.56f, .82f, .41f), .1f); prompt = new Label3D(transform, world.fontBold, world.textMaterial, new Color(1, .86f, .45f), .05f); radioText = new Label3D(transform, world.font, world.textMaterial, new Color(.49f, .99f, .82f), .022f);
            if (world.cat) world.cat.sound = s => sound.Play(s, world.cat.transform.position, s == "vomit" ? .7f : .8f);
            player.world = world; player.map = map; player.core = core; player.sound = sound; player.cam.transform.SetPositionAndRotation(PrimMesh.V(3.75f, 1.62f, 9.2f), Quaternion.Euler(0, 100, 0)); Clock(); Headset.Reset(); Application.runInBackground = true;
            core.Start(Resources.Load<TextAsset>("Core/core").text, Resources.Load<TextAsset>("Core/host").text, store);
        }

        /// <summary>The game is for the headset. Mouse and keyboard stay only as a check mode: a tick in the Metalixo menu, or «-desktop» for the EXE.</summary>
        static bool Desktop
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.EditorPrefs.GetBool("mx.desktop", false);
#else
                return System.Environment.CommandLine.Contains("-desktop");
#endif
            }
        }
        bool set;

        /// <summary>Called once the headset really shows a picture: from here on it is known how the game is played.</summary>
        void Setup(bool vr)
        {
            set = true; if (vr) { rt = new RenderTexture(2048, 1152, 24, RenderTextureFormat.ARGB32) { useMipMap = true, autoGenerateMips = true, anisoLevel = 8 }; rt.Create(); }
            var ps = Instantiate(world.panelSettings); ps.targetTexture = rt; ps.clearColor = vr; ps.colorClearValue = Color.clear; ps.scaleMode = PanelScaleMode.ScaleWithScreenSize; ps.referenceResolution = new Vector2Int(1600, 900); ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight; ps.match = .5f; document.panelSettings = ps;
            SvgView.sans = world.font; SvgView.mono = Resources.Load<Font>("Fonts/MetalixoMono"); SvgView.hand = Resources.Load<Font>("Fonts/Caveat"); ui = new UiView(document.rootVisualElement, core, world.style, world.font) { click = Click }; player.ui = ui; player.Init(rt); Title();
            if (!vr) QualitySettings.vSyncCount = 1; else Debug.Log("Metalixo: шлем работает, управление с джойстиков.");
        }

        /// <summary>On the monitor, while the headset is not there yet.</summary>
        void OnGUI()
        {
            if (set) return; float k = Screen.height / 720f; var b = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(34 * k), fontStyle = FontStyle.Bold, wordWrap = true }; b.normal.textColor = new Color(1, .82f, .3f); var c = new GUIStyle(b) { fontSize = Mathf.RoundToInt(20 * k), fontStyle = FontStyle.Normal }; c.normal.textColor = Color.white;
            float w = Screen.width; GUI.Box(new Rect(w * .15f, 230 * k, w * .7f, 230 * k), ""); GUI.Label(new Rect(w * .17f, 250 * k, w * .66f, 60 * k), "Надень шлем и запусти Quest Link", b); GUI.Label(new Rect(w * .17f, 320 * k, w * .66f, 120 * k), Headset.Status, c);
        }

        void Click(string k) { if (k == "begin") Begin(); else sound.Play("click"); }

        // ---- title ----
        void Title()
        {
            title = new VisualElement { pickingMode = PickingMode.Ignore }; title.AddToClassList("title"); var w = new VisualElement(); w.AddToClassList("word"); title.Add(w);
            foreach (char c in "METALIXO") { var l = new Label(c.ToString()); l.AddToClassList("ch"); l.style.opacity = 0; w.Add(l); letters.Add(l); }
            Label L(string s, string cls) { var l = new Label(s) { pickingMode = PickingMode.Ignore }; l.AddToClassList(cls); title.Add(l); return l; }
            L("SIMULATOR", "sim"); L("ЛИСТОГИБ · ЦЕХ · ЛЁНЯ · «МАТОВАЯ»", "tag"); status = L("Открываем цех…", "status");
            L(player.vr ? "Левый стик — ходьба, нажать — бегом · Правый стик — поворот, вверх — прыжок, вниз — пригнуться\nКурок — действие и луч · Боковая кнопка — взять и бросить · A — карманы · X — журнал · Y — чертёж · кнопка меню — настройки\nДержать B — «Матовая» в руке, наклони у рта · У пресса: левый курок — педаль, X и Y — развернуть и перевернуть, A — взять деталь" : "WASD — ходьба · Shift — быстрее · Мышь — обзор · E или клик — действие · F — глоток «Матовой» · Tab — карманы · J — тетрадь · Q — чертёж · Esc — меню", "help");
            ui.root.Add(title);
        }

        void TitleTick()
        {
            titleT += Time.deltaTime; for (int i = 0; i < letters.Count; i++) { float a = Mathf.Clamp01((titleT - .4f - i * .14f) / .16f); letters[i].style.opacity = a; float s = Mathf.Lerp(1.9f, 1, a * a); letters[i].style.scale = new Scale(new Vector3(s, s, 1)); if (a >= 1 && stamped == i) { stamped++; sound.Play("clank", null, .35f, .8f + i * .03f); } }
            if (core.error != null) { status.text = "Ошибка запуска, подробности в консоли"; if (lastErr == 0) { lastErr = 1; Debug.LogError("Metalixo core: " + core.error); } return; }
            if (canBegin) return; status.text = Lines[(int)(titleT / 1.6f) % Lines.Length];
            if (core.ready && titleT > 2) { canBegin = true; status.text = "Смена начинается. Лёня, как всегда, опаздывает."; var go = new Label("▶ НАЧАТЬ СМЕНУ"); go.AddToClassList("go"); go.userData = (System.Action)Begin; title.Insert(title.IndexOf(status) + 1, go); }
        }

        void Begin() { if (!canBegin || began) return; began = true; player.Recentre(); core.Command("begin"); player.title = false; title.RemoveFromHierarchy(); sound.Play("clank"); }

        // ---- saves ----
        Dictionary<string, string> Load()
        {
            var r = new Dictionary<string, string>(); try { if (File.Exists(savePath)) foreach (var k in MiniJson.Obj(File.ReadAllText(savePath))) r[k.Key] = k.Value as string; } catch (System.Exception e) { Debug.LogWarning("Save not read: " + e.Message); }
            return r;
        }
        void Save() { var sb = new StringBuilder("{"); foreach (var k in store) { if (sb.Length > 1) sb.Append(",\n"); sb.Append(MiniJson.Quote(k.Key)).Append(':').Append(MiniJson.Quote(k.Value)); } try { File.WriteAllText(savePath, sb.Append('}').ToString()); } catch (System.Exception e) { Debug.LogWarning("Save not written: " + e.Message); } }

        // ---- loop ----
        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, .1f); if (!set) { if (Desktop) Setup(false); else if (Headset.On) Setup(true); else { Headset.Retry(); return; } }
            if (!began) TitleTick();
            GameCore.Frame f; while ((f = core.Take()) != null) Apply(f);
            player.Tick(dt); acc += Time.deltaTime; if (core.Idle && acc >= 1 / 40f) { Kick(Mathf.Min(acc, .1f)); nodes.step = Mathf.Lerp(nodes.step, Mathf.Min(acc, .1f), .3f); acc = 0; }
            nodes.Glide(dt); var eye = player.cam.transform.position; foreach (var p in people.Values) p.Tick(dt, eye, nodes.step); if (world.cat) world.cat.Tick(dt, eye); Labels(eye); sound.Tick(dt); ui.Tick(); Hands(); var rs = sound.RadioStatus(); if (rs != null) core.Command("radio", rs);
        }

        void Kick(float dt)
        {
            var fe = player.Feet; var v = player.Velocity; var h = player.cam.transform.position; int i = 0; System.Array.Clear(n, 0, n.Length);
            n[i++] = dt; n[i++] = fe.x; n[i++] = fe.y; n[i++] = -fe.z; n[i++] = v.x; n[i++] = -v.z; n[i++] = h.x; n[i++] = h.y; n[i++] = -h.z; n[i++] = -player.Yaw * Mathf.Deg2Rad; n[i++] = -player.Pitch * Mathf.Deg2Rad;
            int c = player.Rays(n, i + 1); n[i++] = c; i += c * 8; bool d = player.driving && player.vr; n[i++] = d ? 1 : 0; if (d) { var a = player.DriveAxes(); for (int k = 0; k < 5; k++) n[i + k] = a[k]; } i += 5; bool hold = heldId >= 0; n[i++] = hold ? 1 : 0; var hp = player.HoldPoint; if (hold) { n[i] = hp.x; n[i + 1] = hp.y; n[i + 2] = -hp.z; } i += 3;
            var send = new double[i]; System.Array.Copy(n, send, i); core.Kick(send);
        }

        void Apply(GameCore.Frame f)
        {
            if (f.boxes != null) map.Apply(f.boxes); if (f.events != null) foreach (object[] e in f.events) if (!nodes.Handle(e)) Event(e);
            if (f.people != null) for (int i = 0; i + 12 < f.people.Length; i += 13) { var a = f.people; if (people.TryGetValue((string)a[i], out var p)) { p.Set(T(a[i + 1]), PrimMesh.V(F(a[i + 2]), F(a[i + 3]), F(a[i + 4])), 180 - F(a[i + 5]) * Mathf.Rad2Deg, F(a[i + 6]), T(a[i + 7]), a[i + 8] as string, T(a[i + 9]), a[i + 10] as string, a[i + 11] as string, T(a[i + 12])); } }
            if (f.light != null) day.Set(f.light); if (f.snap != null) Snap(f.snap);
        }

        Transform Node(string name) { foreach (var t in world.nodes) if (t && t.name == name) return t; return null; }
        Transform fork;

        void Snap(object[] s)
        {
            snap = s; player.drunk = F(s[0]); player.speedMul = F(s[4]); player.press = T(s[5]); player.driving = T(s[8]); player.modal = T(s[24]) && !player.press || T(s[37]); player.sensitivity = F(s[43]); player.fov = F(s[44]); player.hasBottle = F(s[34]) > .001f;
            if (!fork) { fork = Node("Forklift"); player.forklift = fork; sound.radioPlace = Node("MusicCentre"); var b = Node("VodkaBottle"); if (b) { player.bottleModel = Instantiate(b.gameObject, transform).transform; player.bottleModel.gameObject.SetActive(false); player.bottleModel.localScale = Vector3.one; } }
            string dlg = s[25] as string; player.talkTo = !string.IsNullOrEmpty(dlg) && people.TryGetValue(dlg, out var who) ? who : null; foreach (var p in people.Values) p.listening = p == player.talkTo;
            if (world.cat) { world.cat.Set(PrimMesh.V(F(s[17]), F(s[18]), F(s[19])), 180 - F(s[20]) * Mathf.Rad2Deg, s[21] as string, T(s[22]), T(s[23])); }
            heldId = (int)F(s[26]); player.held = heldId >= 0 && player.vr ? nodes.Get(heldId) : null; if (F(s[30]) != 0) player.Kick(F(s[30]));
            bool eng = T(s[12]) || T(s[15]) && !T(s[8]); if (fork) { sound.Loop("forkengine", eng ? .55f : 0, fork, 2.2f, 35, .82f + F(s[13]) * .55f); }
            var hv = s[27] as object[]; if (hv != null && hv.Length > 7) { player.hoverHand = (int)F(hv[6]); player.hoverPoint = PrimMesh.V(F(hv[0]), F(hv[1]), F(hv[2])); string l = hv[7] as string ?? ""; player.hoverTake = l.StartsWith("Взять") || l.StartsWith("Поднять") || l.StartsWith("Забрать"); if (player.vr) { string hint = hv.Length > 8 ? hv[8] as string : ""; prompt.Set(l + (string.IsNullOrEmpty(hint) ? "" : "\n" + hint), PrimMesh.V(F(hv[0]), F(hv[1]) + Mathf.Min(.5f, F(hv[4])) + .06f, F(hv[2])), player.cam.transform.position); } } else { player.hoverHand = -1; prompt.Show(false); }
            string pr = s[41] as string ?? ""; if (pr != preset) { preset = pr; float k = pr == "ultra" ? 1.4f : pr == "high" ? 1.2f : pr == "medium" ? 1 : .8f; if (player.vr) Headset.Resolution(k); QualitySettings.shadowDistance = pr == "low" || pr == "phone" ? 18 : 40; }
            if (s.Length > 46 && s[46] is string vs) { var q = vs.Split('|'); if (q.Length == 3) { player.turnMode = q[0]; player.byHand = q[1] == "hand"; bool ah = q[2] != "raw"; if (ah != player.autoHeight) { player.autoHeight = ah; player.Recentre(); } } }
            var rl = s[42] as string; if (!string.IsNullOrEmpty(rl) && sound.radioPlace) { var rp = sound.radioPlace.position + new Vector3(.2f, .3f, 0); radioText.Set(rl, rp, player.cam.transform.position); } else radioText.Show(false);
        }

        void Labels(Vector3 eye)
        {
            foreach (var p in people.Values)
            {
                var b = bubbles[p.id]; var o = offers[p.id]; float d = Vector3.Distance(eye, p.HeadPos); bool say = bubbleT.TryGetValue(p.id, out var u) && u > Time.time && p.visible && d < 14; if (say) b.Set(bubbleText[p.id], p.HeadPos + Vector3.up * .26f, eye); else b.Show(false);
                bool of = !say && !string.IsNullOrEmpty(p.offer) && p.visible && !player.modal && !player.press; if (of) { o.Color = p.offer == "?" ? new Color(1, .81f, .23f) : new Color(.56f, .82f, .41f); o.Set(p.offer, p.HeadPos + Vector3.up * (.2f + Mathf.Sin(Time.time * 3) * .03f), eye); } else o.Show(false);
            }
            Mark(order, snap != null ? snap[28] : null, eye); Mark(quest, snap != null ? snap[29] : null, eye);
        }
        readonly Dictionary<string, string> bubbleText = new Dictionary<string, string>();

        void Mark(Label3D l, object at, Vector3 eye)
        {
            var a = at as object[]; if (a == null || player.modal || player.press || !began) { l.Show(false); return; } var p = PrimMesh.V(F(a[0]), F(a[1]) + .5f, F(a[2])); float d = Vector3.Distance(p, eye); if (d < 1.9f) { l.Show(false); return; }
            var dir = (p - eye) / d; float sd = Mathf.Min(d, 9); l.t.localScale = Vector3.one * (sd / 5 + .3f); l.Set("▼\n" + Mathf.RoundToInt(d) + " м", eye + dir * sd, eye);
        }

        void Clock()
        {
            var c = Node("WallClock"); if (!c) return; var black = world.litOpaque; foreach (var m in world.materials) if (m && m.name == "blackPlastic") black = m; foreach (var r in c.GetComponentsInChildren<MeshRenderer>()) if (r.sharedMaterial && r.sharedMaterial.name == "blackPlastic") r.enabled = false;
            void Part(Transform par, string type, object[] a, Vector3 p, Quaternion q, Material m) { var g = new GameObject("part"); g.transform.SetParent(par, false); g.transform.localPosition = p; g.transform.localRotation = q; g.AddComponent<MeshFilter>().sharedMesh = PrimMesh.Get(type, a, null, 0, false); g.AddComponent<MeshRenderer>().sharedMaterial = m; }
            Part(c, "wV", new object[] { .3f, .3f, .05f, 40f }, Vector3.zero, Quaternion.Euler(90, 0, 0), black); hands3 = new Transform[3]; float[] len = { .15f, .22f, .23f }, wid = { .016f, .01f, .004f };
            for (int i = 0; i < 3; i++) { hands3[i] = new GameObject("hand").transform; hands3[i].SetParent(c, false); hands3[i].localPosition = new Vector3(0, 0, -.034f - i * .003f); Part(hands3[i], "NV", new object[] { wid[i], len[i], .004f }, new Vector3(0, len[i] / 2 - .02f, 0), Quaternion.identity, black); }
        }

        void Hands() { if (hands3 == null || snap == null) return; float m = F(snap[2]); hands3[0].localRotation = Quaternion.Euler(0, 0, -m / 60 % 12 * 30); hands3[1].localRotation = Quaternion.Euler(0, 0, -m % 60 * 6); hands3[2].localRotation = Quaternion.Euler(0, 0, -Mathf.Floor(Time.time % 60) * 6); }

        void Event(object[] e)
        {
            switch ((string)e[0])
            {
                case "ui": ui.Update((int)F(e[1]), (string)e[2]); break;
                case "roots": ui.Roots((object[])e[1]); break;
                case "ground": map.Ground(e[1], e[2]); break;
                case "teleport": { var p = PrimMesh.V(F(e[1]), F(e[2]), F(e[3])); var l = PrimMesh.V(F(e[4]), F(e[5]), F(e[6])); if (player.vr && Mathf.Abs(F(e[1]) - 15.05f) < .01f && Mathf.Abs(F(e[3]) - 7.55f) < .01f) { p = PrimMesh.V(13.3f, 1.62f, 7.95f); l = PrimMesh.V(13.3f, 1.2f, 9.2f); } player.Teleport(p, l); break; }
                case "sfx": sound.Play((string)e[1], e[3] is float || e[2] is float ? PrimMesh.V(F(e[2]), F(e[3]), F(e[4])) : (Vector3?)null); if ((string)e[1] == "clank" && player.vr && player.press) { player.left.Buzz(.6f, .08f); player.right.Buzz(.6f, .08f); } break;
                case "loop": { string k = (string)e[1]; float v = F(e[2]); var at = k == "press" ? Node("PressTandem") : k == "cassette" ? sound.radioPlace : k == "forkhorn" ? fork : null; sound.Loop(k, v * (k == "rain" ? .5f : k == "wind" ? .3f : .8f), at, k == "cassette" ? 3 : 2.4f, 40); break; }
                case "vol": sound.Volume(F(e[1])); break;
                case "voice": sound.Voice((string)e[1], (string)e[2], F(e[4]), F(e[3])); break;
                case "voicecut": sound.VoiceCut((string)e[1]); break;
                case "bubble": bubbleText[(string)e[1]] = Label3D.Wrap((string)e[2], 26); bubbleT[(string)e[1]] = Time.time + F(e[3]); break;
                case "cat": if (world.cat) world.cat.Event((string)e[1]); break;
                case "radio": sound.Radio(e[1] as string, F(e[2])); break;
                case "radiovol": sound.RadioVolume(F(e[1])); break;
                case "vr": player.Recentre(); break;
                case "save": { string k = (string)e[1]; if (e[2] == null) store.Remove(k); else store[k] = (string)e[2]; Save(); break; }
                case "reload": SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); break;
                case "log": Debug.LogWarning("Metalixo: " + e[1]); break;
            }
        }

        void OnDestroy() { core?.Dispose(); if (rt) rt.Release(); }
        void OnApplicationQuit() { core?.Dispose(); Headset.Quit(); }
    }
}
