using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace Metalixo.EditorTools
{
    /// <summary>Menu «Metalixo»: builds the whole game scene from the project's files, bakes the light and makes the EXE.</summary>
    [InitializeOnLoad]
    static class Setup
    {
        const string ScenePath = Art.Root + "Metalixo.unity", Art3D = Art.Root + "Art/";

        static Setup() { EditorApplication.delayCall += First; }

        static void First()
        {
            if (Application.isBatchMode || File.Exists(ScenePath) || SessionState.GetBool("mx.asked", false)) return; if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += First; return; }
            SessionState.SetBool("mx.asked", true); if (EditorUtility.DisplayDialog("Metalixo Simulator", "Проект открыт в первый раз. Собрать цех сейчас?\n\nЭто займёт несколько минут. Потом можно сразу нажимать Play.", "Собрать", "Позже")) BuildAll();
        }

        [MenuItem("Metalixo/1. Собрать всё", priority = 1)]
        public static void BuildAll()
        {
            if (EditorApplication.isPlaying) { EditorUtility.DisplayDialog("Metalixo", "Сначала останови игру (Play).", "Ок"); return; }
            var steps = new List<KeyValuePair<string, Action>>(); void Step(string n, Action a) => steps.Add(new KeyValuePair<string, Action>(n, a));
            Step("Настройки проекта", ProjectSetup); Step("Графика (URP)", Pipeline); Step("Шлем (OpenXR)", Xr); Step("Сцена", BuildScene); var bad = new List<string>();
            try { foreach (var s in steps) { EditorUtility.DisplayProgressBar("Metalixo", s.Key, .1f); try { s.Value(); } catch (Exception e) { Debug.LogException(e); bad.Add(s.Key + ": " + e.Message); if (s.Key == "Сцена") break; } } }
            finally { EditorUtility.ClearProgressBar(); }
            AssetDatabase.SaveAssets();
            if (bad.Count > 0) EditorUtility.DisplayDialog("Metalixo: не всё получилось", string.Join("\n\n", bad) + "\n\nСкопируй красный текст из окна Console и пришли его.", "Ок");
            else if (EditorUtility.DisplayDialog("Metalixo", "Цех собран. Можно нажимать Play (▶ сверху).\n\nЗапечь свет? Картинка станет заметно лучше, но займёт 10–40 минут. Это можно сделать и потом: меню Metalixo → 2.", "Запечь сейчас", "Потом")) Bake();
        }

        // ---- project ----
        static void ProjectSetup()
        {
            PlayerSettings.companyName = "Metalixo"; PlayerSettings.productName = "Metalixo Simulator"; PlayerSettings.colorSpace = ColorSpace.Linear; PlayerSettings.runInBackground = true; PlayerSettings.gcIncremental = true; PlayerSettings.stereoRenderingPath = StereoRenderingPath.Instancing;
            var ps = new SerializedObject(Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings")); var ih = ps.FindProperty("activeInputHandler"); if (ih != null && ih.intValue == 0) { ih.intValue = 1; ps.ApplyModifiedPropertiesWithoutUndo(); Debug.Log("Metalixo: включена новая система ввода. Если Unity предложит перезапуск, соглашайся."); }
            QualitySettings.shadows = UnityEngine.ShadowQuality.All;
        }

        static void Set(SerializedObject o, string p, object v)
        {
            var q = o.FindProperty(p); if (q == null) { Debug.LogWarning("Metalixo: нет настройки " + p); return; }
            if (v is bool b) q.boolValue = b; else if (v is int i) q.intValue = i; else if (v is float f) q.floatValue = f; else if (v is UnityEngine.Object u) q.objectReferenceValue = u;
        }

        static void Pipeline()
        {
            Art.Dir(Art.Gen + "Settings"); string rp = Art.Gen + "Settings/Metalixo_Renderer.asset", ap = Art.Gen + "Settings/Metalixo_URP.asset"; const string pkg = "Packages/com.unity.render-pipelines.universal";
            var r = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rp);
            if (!r)
            {
                r = ScriptableObject.CreateInstance<UniversalRendererData>(); r.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(pkg + "/Runtime/Data/PostProcessData.asset"); AssetDatabase.CreateAsset(r, rp); ResourceReloader.ReloadAllNullIn(r, pkg);
                r.renderingMode = RenderingMode.ForwardPlus; var ao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>(); ao.name = "SSAO"; AssetDatabase.AddObjectToAsset(ao, r); AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ao, out _, out long id); var ro = new SerializedObject(r); var fl = ro.FindProperty("m_RendererFeatures"); var fm = ro.FindProperty("m_RendererFeatureMap"); fl.arraySize++; fl.GetArrayElementAtIndex(fl.arraySize - 1).objectReferenceValue = ao; fm.arraySize++; fm.GetArrayElementAtIndex(fm.arraySize - 1).longValue = id; ro.ApplyModifiedPropertiesWithoutUndo();
                var so = new SerializedObject(ao); Set(so, "m_Settings.Intensity", 1.1f); Set(so, "m_Settings.Radius", .28f); Set(so, "m_Settings.Downsample", true); Set(so, "m_Settings.DirectLightingStrength", .3f); so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(r); AssetDatabase.SaveAssets();
            }
            var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(ap); if (!a) { a = UniversalRenderPipelineAsset.Create(r); AssetDatabase.CreateAsset(a, ap); }
            a.supportsHDR = true; a.msaaSampleCount = 4; a.renderScale = 1; a.shadowDistance = 40; a.shadowCascadeCount = 4; a.supportsCameraDepthTexture = true; a.maxAdditionalLightsCount = 8;
            var o = new SerializedObject(a); Set(o, "m_MainLightShadowmapResolution", 4096); Set(o, "m_AdditionalLightsRenderingMode", 1); Set(o, "m_AdditionalLightShadowsSupported", true); Set(o, "m_AdditionalLightsShadowmapResolution", 4096); Set(o, "m_SoftShadowsSupported", true); Set(o, "m_ReflectionProbeBlending", true); Set(o, "m_ReflectionProbeBoxProjection", true); o.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(a);
            GraphicsSettings.defaultRenderPipeline = a; int q = QualitySettings.GetQualityLevel(); for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = a; QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable; } QualitySettings.SetQualityLevel(q, false); AssetDatabase.SaveAssets();
        }

        static void Xr()
        {
            const BuildTargetGroup g = BuildTargetGroup.Standalone; Art.Dir("Assets/XR"); EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget all);
            if (!all) { all = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>(); AssetDatabase.CreateAsset(all, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset"); EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, all, true); }
            if (!all.HasSettingsForBuildTarget(g)) all.CreateDefaultSettingsForBuildTarget(g); if (!all.HasManagerSettingsForBuildTarget(g)) all.CreateDefaultManagerSettingsForBuildTarget(g);
            var s = all.SettingsForBuildTarget(g); s.InitManagerOnStart = true; if (!XRPackageMetadataStore.AssignLoader(s.AssignedSettings, "UnityEngine.XR.OpenXR.OpenXRLoader", g)) Debug.LogWarning("Metalixo: OpenXR не назначился сам. Открой Edit → Project Settings → XR Plug-in Management и поставь галочку OpenXR.");
            EditorUtility.SetDirty(s); EditorUtility.SetDirty(all); AssetDatabase.SaveAssets(); UnityEditor.XR.OpenXR.Features.FeatureHelpers.RefreshFeatures(g); var x = OpenXRSettings.GetSettingsForBuildTargetGroup(g); if (x == null) { Debug.LogWarning("Metalixo: настройки OpenXR ещё не готовы, запусти «Собрать всё» ещё раз."); return; }
            x.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced; var touch = x.GetFeature<OculusTouchControllerProfile>(); if (touch) { touch.enabled = true; EditorUtility.SetDirty(touch); } else Debug.LogWarning("Metalixo: включи профиль «Oculus Touch Controller Profile» в Project Settings → XR Plug-in Management → OpenXR."); EditorUtility.SetDirty(x); AssetDatabase.SaveAssets();
        }

        // ---- scene ----
        static readonly HashSet<string> Moving = new HashSet<string> { "Crane", "Trolley", "Ropes", "Hook", "GatePanels", "OfficeDoor", "Ram", "BackGauge", "StorageDoorLeaf", "WcDoorLeaf", "FrontDoorLeaf", "ExitDoorLeaf", "DoorLeaf", "LockerDoor", "SlitCoil", "CidanBlade", "FeedBlade", "Tub", "TubChains", "Truck", "page0", "page1", "page2", "clamp0", "clamp1", "clamp2", "clamp3", "ruler", "cassette", "rod", "Cactus", "VodkaBottle", "HorseradishJar", "PicklesJar", "Hren0", "Hren1", "Hren2", "Hren3", "Hren4", "Hren5", "HemTool", "Forklift", "WallClock", "Chair", "Prop_box", "Prop_boxBig", "Prop_bucket", "Prop_crate", "Prop_helmet", "Prop_bottle", "Vise", "Hammer" };

        static Light Lamp(Transform p, string n, LightType t, Vector3 game, Vector3 look, Color c, float i, float range, float angle = 150, bool shadow = false)
        {
            var g = new GameObject(n); g.transform.SetParent(p, false); g.transform.position = PrimMesh.V(game.x, game.y, game.z); var d = PrimMesh.V(look.x, look.y, look.z) - g.transform.position; if (d.sqrMagnitude > .001f) g.transform.rotation = Quaternion.LookRotation(d, Mathf.Abs(d.normalized.y) > .98f ? Vector3.forward : Vector3.up);
            var l = g.AddComponent<Light>(); l.type = t; l.color = c; l.intensity = i; l.range = range; if (t == LightType.Spot) { l.spotAngle = angle; l.innerSpotAngle = angle * .35f; } l.shadows = shadow ? LightShadows.Soft : LightShadows.None; l.shadowBias = .04f; l.shadowNormalBias = .4f; l.lightmapBakeType = LightmapBakeType.Mixed; return l;
        }

        static void BuildScene()
        {
            Art.Dir(Art.Gen + "Settings"); var sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var mats = Art.ReadMaterials(Art3D + "World/materials.json", "World"); var pm = Art.ReadMaterials(Art3D + "World/props_materials.json", "Props"); var live = Live(); foreach (var m in live) mats[m.name] = m;
            var top = new GameObject("Metalixo").transform; var w = Art.ReadWorld(Art3D + "World/Workshop.mxw", mats, "WorldMeshes", top, "Workshop"); var p = Art.ReadWorld(Art3D + "World/Props.mxw", pm, "PropMeshes", top, "PropLibrary");
            var root = w.root.gameObject.AddComponent<WorldRoot>(); root.nodes = w.nodes; root.materials = mats.Values.Where(m => m).ToArray(); Dictionary<string, Transform> lib = new Dictionary<string, Transform>(); for (int i = 0; i < p.nodes.Length; i++) lib[p.names[i]] = p.nodes[i]; p.root.gameObject.SetActive(false);
            Transform N(string n, int k = 0) { foreach (var t in w.nodes) if (t.name == n && k-- == 0) return t; return null; }
            root.litOpaque = live[0]; root.litGlass = live[1]; root.litGlow = live[2]; root.templates = new[] { "Chair", "HorseradishJar", "PicklesJar", "SlitCoil" }.Select(n => new WorldRoot.Template { name = n, source = n == "Chair" ? N("Chair", 4) : N(n, n == "SlitCoil" ? 1 : 0) }).ToArray();

            foreach (var t in w.nodes) if (!Moves(t, w.root)) { foreach (var r in Own(t)) GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.ContributeGI | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.ReflectionProbeStatic); foreach (var r in Own(t)) r.receiveGI = Big(r) ? ReceiveGI.Lightmaps : ReceiveGI.LightProbes; }
            foreach (var r in top.GetComponentsInChildren<MeshRenderer>(true)) if (r.sharedMaterials.Any(m => m && (m.name.StartsWith("windowGlass") || m.name == "tubeLit"))) r.shadowCastingMode = ShadowCastingMode.Off;

            // ready-made tools instead of the hand-drawn ones
            foreach (var t in w.nodes) if (t.name == "Hammer") Fit.Replace(t, lib["Hammer"].gameObject, Quaternion.identity, false); else if (t.name == "Prop_helmet") Fit.Replace(t, lib["SafetyHat"].gameObject, Quaternion.identity, false);
            var deco = new GameObject("Extra").transform; deco.SetParent(top, false); void Put(string n, float x, float y, float z, float yaw, float s = 1) { if (!lib.TryGetValue(n, out var src)) return; var c = UnityEngine.Object.Instantiate(src.gameObject, deco); c.name = n; c.SetActive(true); c.transform.position = PrimMesh.V(x, y, z); c.transform.rotation = Quaternion.Euler(0, yaw, 0); c.transform.localScale = Vector3.one * s; foreach (var r in c.GetComponentsInChildren<MeshRenderer>()) { GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.ContributeGI); r.receiveGI = ReceiveGI.LightProbes; } }
            float bench = Top(lib, "Workbench"); Put("BenchDrill", 29.4f, .006f, 11.45f, 0); Put("Workbench", 30.95f, .006f, 11.42f, 0); Put("Level", 30.75f, bench, 11.25f, 8); Put("PipeWrench", 31.25f, bench, 11.4f, 35); Put("PaintCan", 30.55f, bench, 11.55f, 0); Put("SafetyGoggles", 31.05f, bench, 11.55f, -20); Put("Jigsaw", 31.4f, bench, 11.6f, 110); Put("PaintPail", 28.55f, .006f, 11.6f, 0); Put("PaintBrush", 30.58f, bench, 11.4f, 60); Put("ConstructionLight", 32.05f, .006f, 11.2f, 200);

            // people, cat, hands
            var store = ScriptableObject.CreateInstance<MeshStore>(); AssetDatabase.DeleteAsset(Art.Gen + "PeopleMeshes.asset"); AssetDatabase.CreateAsset(store, Art.Gen + "PeopleMeshes.asset"); var folk = new GameObject("People").transform; folk.SetParent(top, false); var list = new List<Person>();
            foreach (var (dir, id, h, f) in new[] { ("Egils", "egils", 1.88f, false), ("Vitalya", "vitalya", 1.83f, false), ("Karlis", "karlis", 1.8f, false), ("Kestis", "kestis", 1.71f, false), ("Inga", "inga", 1.72f, true) }) { EditorUtility.DisplayProgressBar("Metalixo", "Люди: " + dir, .7f); list.Add(Human(dir, id, h, f, folk, store)); }
            root.people = list.ToArray(); root.cat = Cat(folk, store); root.handMaterial = Art.Save(Art.Lit("glove", new Color(.30f, .27f, .24f), 0, .25f, Art.T(Art.Tex + "rubber.jpg"), Art.T(Art.Tex + "rubber_n.jpg")), "World"); var hm = new Dictionary<string, Material> { { "hand", root.handMaterial } }; var hands = new GameObject("Hands").transform; hands.SetParent(top, false);
            root.handLeft = Hand("left", hands, store, hm, out root.handBonesLeft); root.handRight = Hand("right", hands, store, hm, out root.handBonesRight); EditorUtility.SetDirty(store);

            Lights(top, root); var fonts = Art.Root + "Resources/Fonts/"; root.font = AssetDatabase.LoadAssetAtPath<Font>(fonts + "MetalixoSans.ttf"); root.fontBold = AssetDatabase.LoadAssetAtPath<Font>(fonts + "MetalixoSansBold.ttf");
            root.panel = Mat("Metalixo/Panel", "Panel"); root.textMaterial = Mat("Metalixo/Text3D", "Text3D"); root.skybox = Mat("Metalixo/Sky", "Sky"); RenderSettings.skybox = root.skybox; var fade = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Laser" }; fade.SetColor("_BaseColor", new Color(1, .82f, .3f)); root.fadeMaterial = Art.Save(fade, "World"); var part = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Drops" }; Art.Mode(part, "transparent", .5f); root.particle = Art.Save(part, "World");
            root.style = AssetDatabase.LoadAssetAtPath<StyleSheet>(Art.Root + "Ui/Metalixo.uss"); var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(Art.Gen + "Settings/Panel.asset"); if (!panel) { panel = ScriptableObject.CreateInstance<PanelSettings>(); AssetDatabase.CreateAsset(panel, Art.Gen + "Settings/Panel.asset"); } panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Art.Root + "Ui/Metalixo.tss"); panel.scaleMode = PanelScaleMode.ScaleWithScreenSize; panel.referenceResolution = new Vector2Int(1600, 900); EditorUtility.SetDirty(panel); root.panelSettings = panel;

            // player
            var rig = new GameObject("Player"); var space = new GameObject("Space").transform; space.SetParent(rig.transform, false); var cg = new GameObject("Camera") { tag = "MainCamera" }; cg.transform.SetParent(space, false); cg.transform.localPosition = new Vector3(0, 1.66f, 0); var cam = cg.AddComponent<Camera>(); cam.nearClipPlane = .05f; cam.farClipPlane = 220; cam.fieldOfView = 70; cg.AddComponent<AudioListener>(); var cd = cg.AddComponent<UniversalAdditionalCameraData>(); cd.renderPostProcessing = true; cd.antialiasing = AntialiasingMode.None; cd.renderShadows = true; var pr = rig.AddComponent<PlayerRig>(); pr.cam = cam; pr.space = space; space.position = PrimMesh.V(3.75f, 0, 9.2f); space.rotation = Quaternion.Euler(0, 100, 0);
            var gm = new GameObject("Game"); var ui = gm.AddComponent<UIDocument>(); ui.panelSettings = panel; var snd = new GameObject("Sound").AddComponent<SoundView>(); var main = gm.AddComponent<GameMain>(); main.world = root; main.player = pr; main.document = ui; main.sound = snd; main.day = gm.AddComponent<DayLight>();
            Slots.Apply(w.root); EditorUtility.SetDirty(root); EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc, ScenePath); EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static Material Mat(string shader, string name) { var s = Shader.Find(shader); if (!s) { Debug.LogError("Metalixo: шейдер не найден: " + shader); s = Shader.Find("Universal Render Pipeline/Unlit"); } return Art.Save(new Material(s) { name = name }, "World"); }
        static bool Moves(Transform t, Transform root) { for (var x = t; x && x != root; x = x.parent) if (Moving.Contains(x.name)) return true; return false; }
        static IEnumerable<MeshRenderer> Own(Transform t) { var r = t.GetComponent<MeshRenderer>(); if (r) yield return r; for (int i = 1; ; i++) { var c = t.Find(t.name + "_" + i); if (!c) yield break; if (c.TryGetComponent<MeshRenderer>(out r)) yield return r; } }
        static bool Big(Renderer r) { var s = r.bounds.size; return Mathf.Max(s.x * s.z, Mathf.Max(s.x * s.y, s.y * s.z)) > 2.2f && r.GetComponent<MeshFilter>().sharedMesh.vertexCount < 60000; }
        static float Top(Dictionary<string, Transform> l, string n) { var b = l[n].GetComponent<MeshFilter>().sharedMesh.bounds; return b.max.y + .008f; }

        /// <summary>Materials for things that appear during play: loose steel, film, primer, cards.</summary>
        static Material[] Live()
        {
            Texture2D D(string n) => Art.T(Art.Tex + n); Material Det(Material m, string d, float t) { m.SetTexture("_DetailAlbedoMap", D("detail_" + d + ".jpg")); m.SetTexture("_DetailNormalMap", D("detail_" + d + "_n.jpg")); m.SetTextureScale("_DetailAlbedoMap", Vector2.one * t); m.SetFloat("_DetailNormalMapScale", .5f); m.EnableKeyword("_DETAIL_MULX2"); return m; }
            var o = Art.Lit("liveOpaque", Color.white, 0, .4f); var g = Art.Lit("liveGlass", new Color(1, 1, 1, .5f), 0, .85f); Art.Mode(g, "transparent", .5f); var e = Art.Lit("liveGlow", Color.white, 0, .5f); Art.Glow(e, Color.white, 1);
            var s = Det(Art.Lit("mxSheet", new Color(.79f, .80f, .81f), .95f, .62f), "metal", 5); var f = Art.Lit("mxFilm", Color.white, .05f, .6f, D("game/mxFilm.jpg")); f.SetTextureScale("_BaseMap", new Vector2(3, 1)); var p = Det(Art.Lit("mxPrimer", new Color(.56f, .57f, .58f), 0, .28f), "paint", 5); var c = Art.Lit("mxCard", Color.white, 0, .45f, D("game/mxCard.jpg")); foreach (var m in new[] { s, f, p, c }) m.SetFloat("_Cull", 0);
            return new[] { o, g, e, s, f, p, c }.Select(m => Art.Save(m, "World")).ToArray();
        }

        static Person Human(string dir, string id, float h, bool female, Transform par, MeshStore store)
        {
            string d = Art3D + "People/" + dir + "/"; var g = new GameObject(id); g.transform.SetParent(par, false); string code = Path.GetFileName(Directory.GetFiles(d, "*_body_color.jpg")[0]).Split('_')[0]; var mats = new Dictionary<string, Material>(); foreach (var k in new[] { "body", "head", "helmet", "tools", "opacity", "glasses" }) if (Directory.GetFiles(d, code + "_" + k + "_*").Length > 0) mats[code + "_" + k] = Art.Skin(d, code + "_" + k);
            var s = Art.ReadSkin(d + dir + ".mxc", g, mats, store, out var bones); var p = g.AddComponent<Person>(); p.id = id; p.female = female; p.bones = bones; p.skins = g.GetComponentsInChildren<SkinnedMeshRenderer>(); p.height = h; p.modelHeight = female ? 1.72f : 1.82f; g.transform.position = new Vector3(0, -20, 0); return p;
        }

        static CatView Cat(Transform par, MeshStore store)
        {
            string d = Art3D + "Cat/"; var skin = Art.T(d + "cat_skin.jpg"); var fur = Art.T(d + "cat_fur.png"); var mats = new Dictionary<string, Material> { { "cat_skin", Art.Save(Art.Lit("cat_skin", Color.white, 0, .12f, skin), "People") }, { "cat_eye", Art.Save(Art.Lit("cat_eye", Color.white, 0, .95f, Art.T(d + "cat_eye.jpg")), "People") }, { "cat_whisker", Art.Save(Art.Lit("cat_whisker", new Color(.92f, .9f, .86f), 0, .3f), "People") } };
            for (int i = 1; i <= 10; i++) { float k = i / 10f; var m = Art.Lit("cat_fur" + i, Color.Lerp(new Color(.62f, .6f, .58f), Color.white, k), 0, .1f, fur ? fur : skin); Art.Mode(m, "cutout", Mathf.Min(.9f, .18f + .068f * i)); m.SetFloat("_Cull", 0); mats["cat_fur" + i] = Art.Save(m, "People"); }
            var g = new GameObject("Гайка"); g.transform.SetParent(par, false); var s = Art.ReadSkin(d + "Cat.mxc", g, mats, store, out var bones); s.shadowCastingMode = ShadowCastingMode.On; var c = g.AddComponent<CatView>(); c.bones = bones; c.skin = s; c.puddleMesh = Blot(store); var pu = Art.Lit("puddle_cat", new Color(.55f, .42f, .16f, .92f), 0, .82f); Art.Mode(pu, "transparent", .5f); c.puddleMaterial = Art.Save(pu, "People"); c.mouseMaterial = Art.Save(Art.Lit("mouse", new Color(.33f, .3f, .28f), 0, .2f), "People"); c.ballMaterial = Art.Save(Art.Lit("ball", new Color(.75f, .16f, .12f), 0, .35f), "People"); g.transform.position = PrimMesh.V(4.9f, 0, 7.4f); return c;
        }

        static Mesh Blot(MeshStore store)
        {
            var r = new System.Random(3); int n = 40; var v = new Vector3[n + 1]; var no = new Vector3[n + 1]; var t = new int[n * 3]; no[0] = Vector3.up; for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n, k = .09f + .035f * Mathf.Sin(a * 3 + 1) + .02f * Mathf.Sin(a * 7) + (float)r.NextDouble() * .006f; v[i + 1] = new Vector3(Mathf.Cos(a) * k, 0, Mathf.Sin(a) * k * .8f); no[i + 1] = Vector3.up; t[i * 3] = 0; t[i * 3 + 1] = (i + 1) % n + 1; t[i * 3 + 2] = i + 1; }
            var m = new Mesh { name = "blot", vertices = v, normals = no, triangles = t }; m.uv = v.Select(q => new Vector2(q.x * 5, q.z * 5)).ToArray(); m.RecalculateTangents(); AssetDatabase.AddObjectToAsset(m, store); return m;
        }

        static SkinnedMeshRenderer Hand(string side, Transform par, MeshStore store, Dictionary<string, Material> m, out Transform[] bones) { var g = new GameObject("Hand " + side); g.transform.SetParent(par, false); var s = Art.ReadSkin(Art3D + "Hands/Hand_" + side + ".mxc", g, m, store, out bones); s.updateWhenOffscreen = true; g.SetActive(false); return s; }

        static void Lights(Transform top, WorldRoot root)
        {
            var l = new GameObject("Lights").transform; l.SetParent(top, false); var warm = new Color(1, .9f, .76f); var cool = new Color(.86f, .93f, 1);
            root.sun = Lamp(l, "Sun", LightType.Directional, new Vector3(27, 17, 34), new Vector3(18, 0, 6), new Color(1, .86f, .68f), 1.5f, 10, 0, true); root.sun.shadowNormalBias = .5f; RenderSettings.sun = root.sun;
            var sky = new List<Light>(); foreach (float x in new[] { 17.5f, 21.5f, 25.5f, 29.5f, 33.5f }) sky.Add(Lamp(l, "Window", LightType.Spot, new Vector3(x, 3.6f, 11.8f), new Vector3(x, 1.4f, 4), cool, 15, 15, 150)); foreach (float z in new[] { 4f, 8f }) sky.Add(Lamp(l, "Window E", LightType.Spot, new Vector3(34.7f, 3.7f, z), new Vector3(26, 1.5f, z), cool, 12, 14, 150)); root.skyFill = sky.ToArray();
            var lamps = new List<Light>(); foreach (var (x, z, s) in new[] { (18f, 3.5f, true), (22.5f, 3.5f, false), (27f, 8.5f, true), (31.5f, 8.5f, false) }) lamps.Add(Lamp(l, "High bay", LightType.Spot, new Vector3(x, 5.3f, z), new Vector3(x, 0, z), warm, 9, 12, 140, s)); foreach (float x in new[] { 7.6f, 10.4f, 12, 14.6f }) lamps.Add(Lamp(l, "Tube", LightType.Spot, new Vector3(x, 2.74f, 8.7f), new Vector3(x, 0, 8.3f), new Color(1, .93f, .82f), 2.6f, 6, 150, x == 12));
            foreach (var (n, x, y, z, i, r) in new[] { ("Locker", 3.75f, 1.95f, 11.15f, .7f, 5f), ("Office", -.4f, 5.3f, 2.95f, 1.6f, 7f), ("Hall", -.6f, 2.4f, 6.875f, .7f, 5f), ("Sofa", 1.55f, 2.5f, 10.6f, 1.2f, 5f), ("Kitchen", 1.4f, 2.5f, 8.62f, 1.2f, 5f), ("Under stair", 1.9f, 2.3f, 3.9f, .5f, 4f) }) lamps.Add(Lamp(l, n, LightType.Point, new Vector3(x, y, z), new Vector3(x, 0, z), warm, i, r)); root.lamps = lamps.ToArray();
            var pr = new List<ReflectionProbe>(); void Probe(string n, Vector3 a, Vector3 b, Vector3 at) { var g = new GameObject("Probe " + n); g.transform.SetParent(l, false); var A = PrimMesh.V(a.x, a.y, a.z); var B = PrimMesh.V(b.x, b.y, b.z); var c = PrimMesh.V(at.x, at.y, at.z); g.transform.position = c; var p = g.AddComponent<ReflectionProbe>(); p.mode = ReflectionProbeMode.Realtime; p.refreshMode = ReflectionProbeRefreshMode.ViaScripting; p.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces; p.resolution = 256; p.hdr = true; p.boxProjection = true; var bb = new Bounds(); bb.SetMinMax(Vector3.Min(A, B), Vector3.Max(A, B)); p.size = bb.size; p.center = bb.center - c; p.intensity = .9f; pr.Add(p); }
            Probe("Hall", new Vector3(5.4f, 0, 0), new Vector3(35, 6.6f, 12), new Vector3(20, 2.2f, 5.5f)); Probe("Press", new Vector3(5.6f, 0, 6), new Vector3(16, 2.9f, 12), new Vector3(12.5f, 1.6f, 7.8f)); Probe("Rooms", new Vector3(-3, 0, 7.6f), new Vector3(5.4f, 2.8f, 12), new Vector3(2.6f, 1.6f, 9.4f)); Probe("Office", new Vector3(-3, 2.9f, 0), new Vector3(1.6f, 6, 6.3f), new Vector3(-.5f, 4.4f, 3)); root.probes = pr.ToArray();
            var lp = new GameObject("Light probes").AddComponent<LightProbeGroup>(); lp.transform.SetParent(l, false); var pts = new List<Vector3>(); for (float x = -2.4f; x < 35; x += 2.2f) for (float z = .7f; z < 12; z += 1.9f) foreach (float y in new[] { .35f, 1.5f, 3.4f, 5 }) pts.Add(PrimMesh.V(x, y, z)); lp.probePositions = pts.ToArray();
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.fog = true; RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Skybox; var v = new GameObject("Post").AddComponent<Volume>(); v.transform.SetParent(l, false); v.isGlobal = true; string vp = Art.Gen + "Settings/Post.asset"; var pf = AssetDatabase.LoadAssetAtPath<VolumeProfile>(vp);
            if (!pf) { pf = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(pf, vp); T Add<T>() where T : VolumeComponent { var c = pf.Add<T>(true); AssetDatabase.AddObjectToAsset(c, pf); return c; } Add<Tonemapping>().mode.value = TonemappingMode.Neutral; var b = Add<Bloom>(); b.threshold.value = 1.1f; b.intensity.value = .22f; b.scatter.value = .62f; var ca = Add<ColorAdjustments>(); ca.postExposure.value = .1f; ca.contrast.value = 9; ca.saturation.value = 4; EditorUtility.SetDirty(pf); }
            v.sharedProfile = pf;
        }

        // ---- light baking ----
        [MenuItem("Metalixo/2. Запечь свет (красивее, 10–40 мин)", priority = 2)]
        static void Bake()
        {
            if (!File.Exists(ScenePath)) { EditorUtility.DisplayDialog("Metalixo", "Сначала «1. Собрать всё».", "Ок"); return; } if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath);
            try { var done = new HashSet<Mesh>(); var rs = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.receiveGI == ReceiveGI.Lightmaps && GameObjectUtility.AreStaticEditorFlagsSet(r.gameObject, StaticEditorFlags.ContributeGI)).ToArray(); for (int i = 0; i < rs.Length; i++) { var m = rs[i].GetComponent<MeshFilter>().sharedMesh; if (!m || !done.Add(m) || m.uv2.Length > 0) continue; EditorUtility.DisplayProgressBar("Metalixo", "Развёртки для света: " + m.name, i / (float)rs.Length); Unwrapping.GenerateSecondaryUVSet(m); EditorUtility.SetDirty(m); } }
            finally { EditorUtility.ClearProgressBar(); }
            AssetDatabase.SaveAssets(); string p = Art.Gen + "Settings/Light.lighting"; var s = AssetDatabase.LoadAssetAtPath<LightingSettings>(p); if (!s) { s = new LightingSettings { name = "Light" }; AssetDatabase.CreateAsset(s, p); }
            s.bakedGI = true; s.realtimeGI = false; s.mixedBakeMode = MixedLightingMode.IndirectOnly; s.lightmapper = SystemInfo.graphicsMemorySize > 6000 ? LightingSettings.Lightmapper.ProgressiveGPU : LightingSettings.Lightmapper.ProgressiveCPU; s.lightmapResolution = 22; s.lightmapMaxSize = 2048; s.lightmapPadding = 4; s.directSampleCount = 32; s.indirectSampleCount = 384; s.environmentSampleCount = 256; s.maxBounces = 4; s.ao = false; s.directionalityMode = LightmapsMode.CombinedDirectional; EditorUtility.SetDirty(s); Lightmapping.lightingSettings = s; EditorSceneManager.SaveOpenScenes(); Lightmapping.bakeCompleted -= Baked; Lightmapping.bakeCompleted += Baked; Lightmapping.BakeAsync();
        }
        static void Baked() { Lightmapping.bakeCompleted -= Baked; EditorSceneManager.SaveOpenScenes(); Debug.Log("Metalixo: свет запечён."); }

        // ---- build ----
        [MenuItem("Metalixo/3. Сделать EXE для Windows", priority = 3)]
        public static void BuildExe()
        {
            if (!File.Exists(ScenePath)) BuildAll(); if (!File.Exists(ScenePath)) return; EditorSceneManager.SaveOpenScenes(); var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath }, locationPathName = "Build/MetalixoSimulator/MetalixoSimulator.exe", target = BuildTarget.StandaloneWindows64, targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.None });
            if (r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorUtility.RevealInFinder("Build/MetalixoSimulator/MetalixoSimulator.exe"); else EditorUtility.DisplayDialog("Metalixo", "EXE не собрался. Красный текст из окна Console пришли мне.", "Ок");
        }

        const string DeskItem = "Metalixo/Проверка без шлема (мышь и клавиатура)";
        [MenuItem(DeskItem, priority = 41)] static void DeskMode() => EditorPrefs.SetBool("mx.desktop", !EditorPrefs.GetBool("mx.desktop", false));
        [MenuItem(DeskItem, true)] static bool DeskCheck() { Menu.SetChecked(DeskItem, EditorPrefs.GetBool("mx.desktop", false)); return true; }

        [MenuItem("Metalixo/Стереть сохранение", priority = 40)]
        static void Wipe() { var p = Path.Combine(Application.persistentDataPath, "save.json"); if (File.Exists(p) && EditorUtility.DisplayDialog("Metalixo", "Стереть сохранённую игру?", "Стереть", "Нет")) File.Delete(p); }
    }
}
