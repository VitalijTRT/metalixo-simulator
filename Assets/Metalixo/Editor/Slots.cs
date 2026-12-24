using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Metalixo.EditorTools
{
    /// <summary>Puts another model in the place and size of an existing one.</summary>
    static class Fit
    {
        public static Bounds Local(Transform frame, IEnumerable<Renderer> rs)
        {
            var b = new Bounds(); bool any = false;
            foreach (var r in rs)
            {
                Mesh m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null; if (!m) continue; var mb = m.bounds;
                for (int i = 0; i < 8; i++) { var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1)); var p = frame.InverseTransformPoint(r.transform.TransformPoint(c)); if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); }
            }
            return b;
        }

        /// <summary>Only the look is needed: no colliders, physics, cameras or the shop's own demo scripts.</summary>
        public static void Strip(GameObject inst)
        {
            foreach (var c in inst.GetComponentsInChildren<MonoBehaviour>(true)) if (c) c.enabled = false; foreach (var c in inst.GetComponentsInChildren<Joint>(true)) Object.DestroyImmediate(c); foreach (var c in inst.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c); foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var c in inst.GetComponentsInChildren<AudioListener>(true)) Object.DestroyImmediate(c); foreach (var c in inst.GetComponentsInChildren<Camera>(true)) c.enabled = false; foreach (var c in inst.GetComponentsInChildren<Light>(true)) c.enabled = false; foreach (var c in inst.GetComponentsInChildren<AudioSource>(true)) c.enabled = false;
        }

        static readonly Quaternion[] Turns = { Quaternion.identity, Quaternion.Euler(0, 90, 0), Quaternion.Euler(90, 0, 0), Quaternion.Euler(0, 0, 90), Quaternion.Euler(90, 90, 0), Quaternion.Euler(0, 90, 90) };

        /// <param name="upright">big machines only turn around the vertical axis; small tools may lie any way</param>
        public static GameObject Replace(Transform node, GameObject prefab, Quaternion extra, bool upright)
        {
            var old = node.GetComponentsInChildren<Renderer>(true).Where(r => !r.GetComponentInParent<FitMark>(true)).ToArray(); var want = Local(node, old); if (want.size.sqrMagnitude < 1e-6f) return null; var inst = PrefabUtility.IsPartOfPrefabAsset(prefab) ? (GameObject)PrefabUtility.InstantiatePrefab(prefab) : Object.Instantiate(prefab); inst.SetActive(true); Strip(inst);
            var hold = new GameObject("model: " + prefab.name); hold.AddComponent<FitMark>(); hold.transform.SetParent(node, false); inst.transform.SetParent(hold.transform, false); inst.transform.localPosition = Vector3.zero; inst.transform.localRotation = Quaternion.identity; inst.transform.localScale = Vector3.one; var size = Local(hold.transform, inst.GetComponentsInChildren<Renderer>(true)).size;
            var best = Quaternion.identity; float err = 1e9f; foreach (var q in Turns) { if (upright && q != Turns[0] && q != Turns[1]) continue; var s = Abs(q * size); float k = want.size.magnitude / Mathf.Max(1e-4f, s.magnitude), e = (s * k - want.size).sqrMagnitude; if (e < err - 1e-6f) { err = e; best = q; } }
            hold.transform.localRotation = extra * best; var sz = Abs(best * size); float sc = upright ? want.size.y / Mathf.Max(1e-4f, sz.y) : want.size.magnitude / Mathf.Max(1e-4f, sz.magnitude); hold.transform.localScale = Vector3.one * sc; var now = Local(node, inst.GetComponentsInChildren<Renderer>(true)); hold.transform.localPosition += new Vector3(want.center.x - now.center.x, want.min.y - now.min.y, want.center.z - now.center.z); foreach (var r in old) r.enabled = false; return hold;
        }
        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        public static void Clear(Transform node) { foreach (var m in node.GetComponentsInChildren<FitMark>(true)) Object.DestroyImmediate(m.gameObject); foreach (var r in node.GetComponentsInChildren<Renderer>(true)) r.enabled = true; }
    }

    /// <summary>Window «Модели из Asset Store»: what can be replaced, where to get it, and one button to put it in.</summary>
    class Slots : EditorWindow
    {
        class Slot { public string key, name, nodes, search; public bool upright = true; }
        static readonly Slot[] All = {
            new Slot { key = "forklift", name = "Вилочный погрузчик", nodes = "Forklift", search = "forklift" }, new Slot { key = "compressor", name = "Компрессор", nodes = "Compressor", search = "air compressor" }, new Slot { key = "press", name = "Листогиб (станина)", nodes = "PressUnit", search = "press brake" },
            new Slot { key = "punch", name = "Пробивной пресс", nodes = "KingslandPunch", search = "metalworking machine" }, new Slot { key = "folder", name = "Ручной листогиб", nodes = "CidanFolder", search = "sheet metal folder" }, new Slot { key = "shear", name = "Гильотина CIDAN", nodes = "CidanShear", search = "guillotine shear" }, new Slot { key = "trolley", name = "Тележка с инструментом", nodes = "ToolTrolley", search = "tool trolley" },
            new Slot { key = "skip", name = "Контейнер для отходов", nodes = "ScrapSkip", search = "industrial container" }, new Slot { key = "reel", name = "Катушка с кабелем", nodes = "CableReel", search = "cable reel" }, new Slot { key = "truck", name = "Грузовик у ворот", nodes = "Truck", search = "truck" }, new Slot { key = "car", name = "Машина Эгила", nodes = "EgilsCar", search = "station wagon" }, new Slot { key = "bike", name = "Велосипед", nodes = "Bicycle", search = "bicycle" },
            new Slot { key = "sofa", name = "Диван", nodes = "Sofa", search = "old sofa" }, new Slot { key = "chair", name = "Стулья", nodes = "Chair", search = "chair" }, new Slot { key = "microwave", name = "Микроволновка", nodes = "Microwave", search = "microwave" }, new Slot { key = "cooler", name = "Кулер", nodes = "Cooler", search = "water cooler" },
            new Slot { key = "grinder", name = "Болгарка", nodes = "AngleGrinder", search = "angle grinder", upright = false }, new Slot { key = "drill", name = "Дрель", nodes = "Drill", search = "power drill", upright = false }, new Slot { key = "hammer", name = "Молоток", nodes = "Hammer", search = "hammer", upright = false }, new Slot { key = "pliers", name = "Пассатижи", nodes = "Pliers", search = "pliers", upright = false }, new Slot { key = "screw", name = "Отвёртки", nodes = "Screwdriver", search = "screwdriver", upright = false }, new Slot { key = "vise", name = "Тиски", nodes = "Vise", search = "bench vise" }, new Slot { key = "bucket", name = "Ведро", nodes = "Prop_bucket", search = "bucket" }, new Slot { key = "box", name = "Коробки", nodes = "Prop_box,Prop_boxBig", search = "cardboard box" } };

        static string File_ => Art.Root + "Settings/Slots.asset"; Vector2 scroll;
        static SlotSet Load() { var s = AssetDatabase.LoadAssetAtPath<SlotSet>(File_); if (!s) { Art.Dir(Art.Root + "Settings"); s = CreateInstance<SlotSet>(); AssetDatabase.CreateAsset(s, File_); } return s; }

        [MenuItem("Metalixo/Модели из Asset Store…", priority = 20)] static void Open() => GetWindow<Slots>("Модели из Asset Store").minSize = new Vector2(560, 480);

        void OnGUI()
        {
            EditorGUILayout.HelpBox("1. Нажми «Найти» и выбери модель в магазине (войди под своим аккаунтом Unity).\n2. Добавь её в проект: Window → Package Manager → My Assets → Download → Import.\n3. Перетащи prefab модели в поле справа. Она встанет на место старой, в том же размере.\n4. Если смотрит не туда, крути «Поворот».", MessageType.Info);
            var set = Load(); var root = FindFirstObjectByType<WorldRoot>(); if (!root) { EditorGUILayout.HelpBox("Открой сцену Metalixo (или сначала собери её: Metalixo → 1).", MessageType.Warning); return; }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var s in All)
            {
                var e = set.Get(s.key); EditorGUILayout.BeginHorizontal(); GUILayout.Label(s.name, GUILayout.Width(170)); EditorGUI.BeginChangeCheck(); var g = (GameObject)EditorGUILayout.ObjectField(e.prefab, typeof(GameObject), false); float y = e.turn; GUILayout.Label("Поворот", GUILayout.Width(56)); y = EditorGUILayout.FloatField(y, GUILayout.Width(44)); if (GUILayout.Button("↻", GUILayout.Width(24))) y = Mathf.Repeat(y + 90, 360);
                if (EditorGUI.EndChangeCheck() || y != e.turn) { e.prefab = g; e.turn = y; EditorUtility.SetDirty(set); Apply(root.transform, s, e); EditorSceneManager.MarkSceneDirty(root.gameObject.scene); }
                if (GUILayout.Button("Найти", GUILayout.Width(56))) Application.OpenURL("https://assetstore.unity.com/search#q=" + UnityEngine.Networking.UnityWebRequest.EscapeURL(s.search)); EditorGUILayout.EndHorizontal();
            }
            CatRow(set, root);
            EditorGUILayout.EndScrollView();
        }

        // ---- the cat: model + its own animations ----
        static readonly string[,] Moves = {
            { "idle", "стоит", "idle,stand,breath" }, { "walk", "идёт", "walk" }, { "run", "бежит", "run,gallop,trot" }, { "sit", "сидит", "sit" }, { "lie", "лежит", "lie,lay,rest" }, { "sleep", "спит", "sleep" },
            { "eat", "ест", "eat,drink,feed" }, { "lick", "умывается", "lick,clean,groom,wash" }, { "scratch", "чешется", "scratch,itch" }, { "stretch", "потягивается", "stretch,yawn" }, { "meow", "мяукает", "meow,miaow,miau,sound" },
            { "beg", "просит еду", "beg,ask,standup,hind" }, { "rub", "трётся о ноги", "rub,caress,pet" }, { "play", "играет", "play,paw,bat" }, { "pounce", "прыгает на мышь", "pounce,attack,jump,hit" }, { "vomit", "тошнит", "vomit,puke,sick,cough" } };
        bool catOpen = true;

        void CatRow(SlotSet set, WorldRoot root)
        {
            EditorGUILayout.Space(); GUILayout.Label("Кошка Гайка", EditorStyles.boldLabel); var e = set.Get("cat"); EditorGUILayout.BeginHorizontal(); GUILayout.Label("Модель с анимациями", GUILayout.Width(170)); EditorGUI.BeginChangeCheck();
            var g = (GameObject)EditorGUILayout.ObjectField(e.prefab, typeof(GameObject), false); GUILayout.Label("Поворот", GUILayout.Width(56)); float y = EditorGUILayout.FloatField(e.turn, GUILayout.Width(44)); bool ch = EditorGUI.EndChangeCheck();
            if (GUILayout.Button("Найти", GUILayout.Width(56))) Application.OpenURL("https://assetstore.unity.com/search#q=animated%20cat"); EditorGUILayout.EndHorizontal();
            if (ch) { if (g != e.prefab) set.cat = g ? Guess(g) : new List<StoreCat.Move>(); e.prefab = g; e.turn = y; }
            if (e.prefab && (catOpen = EditorGUILayout.Foldout(catOpen, "Анимации (подобраны по названиям, можно поменять)", true)))
                for (int i = 0; i < Moves.GetLength(0); i++)
                {
                    var m = set.cat.Find(x => x.name == Moves[i, 0]); if (m == null) { m = new StoreCat.Move { name = Moves[i, 0] }; set.cat.Add(m); }
                    var c = (AnimationClip)EditorGUILayout.ObjectField("    " + Moves[i, 1], m.clip, typeof(AnimationClip), false); if (c != m.clip) { m.clip = c; ch = true; }
                }
            if (ch) { EditorUtility.SetDirty(set); ApplyCat(root, set); EditorSceneManager.MarkSceneDirty(root.gameObject.scene); }
        }

        /// <summary>Looks through the animations that came with the model and picks one for each thing the cat does.</summary>
        static List<StoreCat.Move> Guess(GameObject prefab)
        {
            string path = AssetDatabase.GetAssetPath(prefab); var part = path.Split('/'); string pack = part.Length > 2 ? part[0] + "/" + part[1] : System.IO.Path.GetDirectoryName(path).Replace('\\', '/'); var clips = new HashSet<AnimationClip>();
            void Take(string p) { foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p)) if (o is AnimationClip c && !c.name.StartsWith("__preview")) clips.Add(c); }
            foreach (var d in AssetDatabase.GetDependencies(path, true)) Take(d); if (clips.Count < 4) foreach (var id in AssetDatabase.FindAssets("t:AnimationClip", new[] { pack })) Take(AssetDatabase.GUIDToAssetPath(id));
            var res = new List<StoreCat.Move>();
            for (int i = 0; i < Moves.GetLength(0); i++)
            {
                AnimationClip best = null; int score = int.MaxValue; var keys = Moves[i, 2].Split(',');
                for (int k = 0; k < keys.Length; k++) foreach (var c in clips) { string n = c.name.ToLowerInvariant().Replace("_", "").Replace(" ", "").Replace("-", ""); int at = n.IndexOf(keys[k], System.StringComparison.Ordinal); if (at < 0) continue; int sc = k * 100 + n.Length; foreach (var bad in new[] { "start", "end", "back", "left", "right", "turn", "death", "die", "transition", "tosit", "tostand", "up", "down" }) if (n.Contains(bad) && !keys[k].Contains(bad)) sc += 60; if (sc < score) { score = sc; best = c; } }
                res.Add(new StoreCat.Move { name = Moves[i, 0], clip = best });
            }
            return res;
        }

        static void ApplyCat(WorldRoot root, SlotSet set)
        {
            var cat = root.cat; if (!cat) return; if (cat.store) DestroyImmediate(cat.store.gameObject); cat.store = null; var e = set.Get("cat"); cat.skin.enabled = !e.prefab; EditorUtility.SetDirty(cat); if (!e.prefab) return;
            var inst = Object.Instantiate(e.prefab); inst.name = "model: " + e.prefab.name; inst.SetActive(true); Fit.Strip(inst); var tr = inst.transform; tr.SetParent(cat.transform, false); tr.localPosition = Vector3.zero; tr.localRotation = Quaternion.Euler(0, e.turn, 0); tr.localScale = Vector3.one;
            var rs = inst.GetComponentsInChildren<Renderer>(true); var b = Fit.Local(cat.transform, rs); if (b.size.y > 1e-4f) { tr.localScale = Vector3.one * (.36f / b.size.y); b = Fit.Local(cat.transform, rs); tr.localPosition = new Vector3(0, -b.min.y, 0); }
            var s = inst.AddComponent<StoreCat>(); s.moves = set.cat.Where(m => m.clip).ToList(); s.legacy = inst.GetComponentInChildren<Animation>(); if (!s.legacy) { s.animator = inst.GetComponentInChildren<Animator>(); if (!s.animator) s.animator = inst.AddComponent<Animator>(); }
            cat.store = s;
        }

        public static void Apply(Transform root) { var set = AssetDatabase.LoadAssetAtPath<SlotSet>(File_); if (!set) return; foreach (var s in All) { var e = set.Get(s.key); if (e.prefab) Apply(root, s, e); } var w = root.GetComponent<WorldRoot>(); if (w && set.Get("cat").prefab) ApplyCat(w, set); }

        static void Apply(Transform root, Slot s, SlotSet.Entry e)
        {
            var names = s.nodes.Split(','); var w = root.GetComponent<WorldRoot>(); foreach (var t in w.nodes) { if (!t || !names.Contains(t.name)) continue; Fit.Clear(t); if (e.prefab) Fit.Replace(t, e.prefab, Quaternion.Euler(0, e.turn, 0), s.upright); }
        }
    }
}
