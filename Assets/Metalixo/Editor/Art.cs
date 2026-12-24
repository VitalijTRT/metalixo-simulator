using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Metalixo.EditorTools
{
    /// <summary>Reads the project's own model files and turns them into ordinary Unity assets.</summary>
    static class Art
    {
        public const string Root = "Assets/Metalixo/", Gen = Root + "Generated/", Tex = Root + "Art/Textures/";

        public static void Dir(string p) { p = p.TrimEnd('/'); if (AssetDatabase.IsValidFolder(p)) return; var par = Path.GetDirectoryName(p).Replace('\\', '/'); Dir(par); AssetDatabase.CreateFolder(par, Path.GetFileName(p)); }

        sealed class Blob
        {
            public byte[] b; public Dictionary<string, object> h; readonly int at;
            public Blob(string file) { b = File.ReadAllBytes(file); if (b.Length < 12 || b[0] != 'M' || b[1] != 'X') throw new Exception("Файл повреждён или скачан не полностью: " + file); int n = BitConverter.ToInt32(b, 4); h = MiniJson.Obj(Encoding.UTF8.GetString(b, 8, n)); at = 8 + n; }
            public int Pos;
            public void Seek(int o) => Pos = at + o;
            public float[] Floats(int n) { var r = new float[n]; Buffer.BlockCopy(b, Pos, r, 0, n * 4); Pos += n * 4; return r; }
            public int[] Ints(int n) { var r = new int[n]; Buffer.BlockCopy(b, Pos, r, 0, n * 4); Pos += n * 4; return r; }
            public Vector3[] V3(int n) { var f = Floats(n * 3); var r = new Vector3[n]; for (int i = 0; i < n; i++) r[i] = new Vector3(f[i * 3], f[i * 3 + 1], f[i * 3 + 2]); return r; }
            public Vector2[] V2(int n) { var f = Floats(n * 2); var r = new Vector2[n]; for (int i = 0; i < n; i++) r[i] = new Vector2(f[i * 2], f[i * 2 + 1]); return r; }
        }

        static float N(object o) => MiniJson.F(o); static int I(object o) => MiniJson.I(o); static List<object> L(object o) => (List<object>)o;
        static Vector3 Vec(object o) { var l = L(o); return new Vector3(N(l[0]), N(l[1]), N(l[2])); }
        static Quaternion Quat(object o) { var l = L(o); return new Quaternion(N(l[0]), N(l[1]), N(l[2]), N(l[3])); }

        static void Subs(Mesh m, List<object> subs, int[] idx) { m.subMeshCount = subs.Count; for (int s = 0; s < subs.Count; s++) { var a = L(subs[s]); int st = I(a[1]), c = I(a[2]); var t = new int[c]; Array.Copy(idx, st, t, 0, c); m.SetTriangles(t, s, false); } }

        // ---- the workshop and props ----
        public sealed class World { public Transform root; public Transform[] nodes; public List<string> names = new List<string>(); }

        public static World ReadWorld(string file, Dictionary<string, Material> mats, string store, Transform parent, string rootName)
        {
            var f = new Blob(file); var ml = L(f.h["mats"]); var meshes = L(f.h["meshes"]); var made = new Mesh[meshes.Count]; var used = new Material[meshes.Count][]; var path = Gen + store + ".asset"; AssetDatabase.DeleteAsset(path);
            var keep = ScriptableObject.CreateInstance<MeshStore>(); AssetDatabase.CreateAsset(keep, path); var nodes = L(f.h["nodes"]); var owner = new string[meshes.Count]; foreach (Dictionary<string, object> n in nodes) foreach (var x in n.L("m")) owner[I(L(x)[0])] = n.S("n");
            for (int i = 0; i < meshes.Count; i++)
            {
                if (i % 24 == 0) EditorUtility.DisplayProgressBar("Metalixo", "Модели цеха: " + (owner[i] ?? ""), i / (float)meshes.Count);
                var d = (Dictionary<string, object>)meshes[i]; int v = d.I("v"); f.Seek(d.I("o")); var m = new Mesh { name = (owner[i] ?? "part") + "_" + i }; if (v > 65000) m.indexFormat = IndexFormat.UInt32;
                m.vertices = f.V3(v); m.normals = f.V3(v); m.uv = f.V2(v); var idx = f.Ints(d.I("i")); var subs = d.L("subs"); Subs(m, subs, idx); m.RecalculateBounds(); m.RecalculateTangents(); MeshUtility.Optimize(m);
                used[i] = new Material[subs.Count]; for (int s = 0; s < subs.Count; s++) { var nm = (string)ml[I(L(subs[s])[0])]; used[i][s] = mats.TryGetValue(nm, out var mt) ? mt : null; }
                made[i] = m; AssetDatabase.AddObjectToAsset(m, keep);
            }
            var w = new World { root = new GameObject(rootName).transform, nodes = new Transform[nodes.Count] }; w.root.SetParent(parent, false);
            for (int i = 0; i < nodes.Count; i++)
            {
                var d = (Dictionary<string, object>)nodes[i]; var g = new GameObject(d.S("n")); var t = g.transform; int p = d.I("p", -1); t.SetParent(p >= 0 ? w.nodes[p] : w.root, false); t.localPosition = Vec(d["t"]); t.localRotation = d.ContainsKey("r") ? Quat(d["r"]) : Quaternion.identity; if (d.ContainsKey("s")) t.localScale = Vec(d["s"]); w.nodes[i] = t; w.names.Add(g.name);
                var list = d.L("m"); for (int k = 0; k < list.Count; k++)
                {
                    var a = L(list[k]); int mi = I(a[0]); var o = k == 0 ? g : new GameObject(g.name + "_" + k); if (k > 0) o.transform.SetParent(t, false);
                    o.AddComponent<MeshFilter>().sharedMesh = made[mi]; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterials = used[mi]; r.shadowCastingMode = N(a[1]) > 0 ? ShadowCastingMode.On : ShadowCastingMode.Off;
                }
            }
            for (int i = 0; i < nodes.Count; i++) if (((Dictionary<string, object>)nodes[i]).B("h")) w.nodes[i].gameObject.SetActive(false);
            EditorUtility.SetDirty(keep); return w;
        }

        // ---- people, the cat, hands ----
        public static SkinnedMeshRenderer ReadSkin(string file, GameObject go, Dictionary<string, Material> mats, UnityEngine.Object store, out Transform[] bones)
        {
            var f = new Blob(file); var bl = L(f.h["bones"]); bones = new Transform[bl.Count];
            for (int i = 0; i < bl.Count; i++) { var d = (Dictionary<string, object>)bl[i]; var t = new GameObject(d.S("n")).transform; int p = d.I("p", -1); t.SetParent(p >= 0 ? bones[p] : go.transform, false); t.localPosition = Vec(d["t"]); t.localRotation = Quat(d["r"]); bones[i] = t; }
            var bind = new Matrix4x4[bones.Length]; for (int i = 0; i < bind.Length; i++) bind[i] = bones[i].worldToLocalMatrix * go.transform.localToWorldMatrix; SkinnedMeshRenderer first = null;
            foreach (Dictionary<string, object> d in L(f.h["meshes"]))
            {
                int v = d.I("v"); f.Seek(d.I("o")); var m = new Mesh { name = d.S("n") }; if (v > 65000) m.indexFormat = IndexFormat.UInt32; m.vertices = f.V3(v); m.normals = f.V3(v); m.uv = f.V2(v); int bp = f.Pos; f.Pos += v * 4; var w = f.Floats(v * 4); var bw = new BoneWeight[v];
                for (int i = 0; i < v; i++) bw[i] = new BoneWeight { boneIndex0 = f.b[bp + i * 4], boneIndex1 = f.b[bp + i * 4 + 1], boneIndex2 = f.b[bp + i * 4 + 2], boneIndex3 = f.b[bp + i * 4 + 3], weight0 = w[i * 4], weight1 = w[i * 4 + 1], weight2 = w[i * 4 + 2], weight3 = w[i * 4 + 3] };
                m.boneWeights = bw; m.bindposes = bind; var subs = d.L("subs"); Subs(m, subs, f.Ints(d.I("i")));
                var shapes = d.L("shapes"); if (shapes != null) foreach (var so in shapes) { var a = L(so); int c = I(a[1]); f.Seek(I(a[2])); var id = f.Ints(c); var dv = f.V3(c); var all = new Vector3[v]; for (int i = 0; i < c; i++) all[id[i]] = dv[i]; m.AddBlendShapeFrame((string)a[0], 100, all, null, null); }
                m.RecalculateBounds(); m.RecalculateTangents(); AssetDatabase.AddObjectToAsset(m, store);
                var g = new GameObject(m.name); g.transform.SetParent(go.transform, false); var r = g.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = m; r.bones = bones; r.rootBone = bones[0]; var ma = new Material[subs.Count]; for (int s = 0; s < ma.Length; s++) ma[s] = mats.TryGetValue((string)L(subs[s])[0], out var x) ? x : null; r.sharedMaterials = ma; r.quality = SkinQuality.Bone4; r.updateWhenOffscreen = false; var b = m.bounds; b.Expand(.8f); r.localBounds = new Bounds(bones[0].InverseTransformPoint(go.transform.TransformPoint(b.center)), Vector3.one * b.size.magnitude); if (!first) first = r;
            }
            return first;
        }

        // ---- materials ----
        public static Texture2D T(string p) => string.IsNullOrEmpty(p) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(p);

        public static Material Save(Material m, string folder)
        {
            Dir(Gen + folder); var p = Gen + folder + "/" + m.name + ".mat"; var old = AssetDatabase.LoadAssetAtPath<Material>(p); if (old) { old.shader = m.shader; old.CopyPropertiesFromMaterial(m); old.shaderKeywords = m.shaderKeywords; old.renderQueue = m.renderQueue; EditorUtility.SetDirty(old); return old; }
            AssetDatabase.CreateAsset(m, p); return m;
        }

        public static Material Lit(string name, Color tint, float metal, float smooth, Texture baseMap = null, Texture normal = null, Texture mask = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name }; m.SetColor("_BaseColor", tint); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
            if (baseMap) m.SetTexture("_BaseMap", baseMap); if (normal) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            if (mask) { m.SetTexture("_MetallicGlossMap", mask); m.SetTexture("_OcclusionMap", mask); m.SetFloat("_OcclusionStrength", 1); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.EnableKeyword("_OCCLUSIONMAP"); }
            return m;
        }

        public static void Mode(Material m, string mode, float cut)
        {
            if (mode == "cutout") { m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", cut); m.EnableKeyword("_ALPHATEST_ON"); m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = (int)RenderQueue.AlphaTest; }
            else if (mode == "transparent") { m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = (int)RenderQueue.Transparent; }
        }

        public static void Glow(Material m, Color c, float k, Texture map = null) { m.SetColor("_EmissionColor", c.linear * k); if (map) m.SetTexture("_EmissionMap", map); m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; }

        public static Dictionary<string, Material> ReadMaterials(string json, string folder)
        {
            var r = new Dictionary<string, Material>(); var l = L(MiniJson.Parse(File.ReadAllText(json))); int n = 0; Dir(Gen + folder); AssetDatabase.StartAssetEditing();
            try
            {
            foreach (Dictionary<string, object> d in l)
            {
                if (n++ % 20 == 0) EditorUtility.DisplayProgressBar("Metalixo", "Материалы: " + d.S("name"), n / (float)l.Count);
                var c = Vec(d["tint"]); var m = Lit(d.S("name"), new Color(c.x, c.y, c.z, d.F("alpha", 1)), d.F("metal"), d.F("smooth"), T(Tx(d, "base")), T(Tx(d, "normal")), T(Tx(d, "mask")));
                var ti = d.L("tile"); var of = d.L("off"); var ts = new Vector2(N(ti[0]), N(ti[1])); m.SetTextureScale("_BaseMap", ts); m.SetTextureOffset("_BaseMap", new Vector2(N(of[0]), N(of[1]))); m.SetFloat("_BumpScale", d.F("nscale", 1)); m.SetFloat("_Cull", d.B("two") ? 0 : 2);
                string dt = d.S("detail"); if (dt != "none" && dt != "") { var a = T(Tex + "detail_" + dt + ".jpg"); var b = T(Tex + "detail_" + dt + "_n.jpg"); if (a) { m.SetTexture("_DetailAlbedoMap", a); m.SetTextureScale("_DetailAlbedoMap", Vector2.one * d.F("dtile", 4)); m.SetFloat("_DetailAlbedoMapScale", 1); if (b) { m.SetTexture("_DetailNormalMap", b); m.SetFloat("_DetailNormalMapScale", .6f); } m.EnableKeyword("_DETAIL_MULX2"); } }
                var e = d.L("emis"); if (e != null) Glow(m, new Color(N(e[0]), N(e[1]), N(e[2])), N(e[3]), T(Tx(d, "emap"))); Mode(m, d.S("mode"), d.F("cut", .5f)); r[m.name] = Save(m, folder);
            }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            return r;
        }
        static string Tx(Dictionary<string, object> d, string k) { var s = d.S(k); return s == "" ? null : Tex + s; }

        public static Material Skin(string dir, string name)
        {
            bool glass = name.EndsWith("glasses"), clip = name.EndsWith("opacity") || glass; string col = glass ? name + "_opacity_color.png" : clip ? name + "_color.png" : name + "_color.jpg";
            var m = Lit(name, Color.white, 0, name.EndsWith("head") ? .85f : 1, T(dir + col), T(dir + name + "_normal.jpg"), T(dir + name + "_mask.png")); if (clip) { if (glass) Mode(m, "transparent", .5f); else Mode(m, "cutout", .35f); m.SetFloat("_Cull", 0); m.SetFloat("_Smoothness", .3f); }
            return Save(m, "People");
        }
    }

    /// <summary>Import settings follow file names: _n = normal map, _m/_mask = data, detail = data.</summary>
    class ArtImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Art.Root + "Art/")) return; var t = (TextureImporter)assetImporter; var n = Path.GetFileNameWithoutExtension(assetPath); bool normal = n.EndsWith("_n") || n.EndsWith("_normal") || n.EndsWith("_Normal"), data = n.EndsWith("_m") || n.EndsWith("_mask") || n.Contains("OcculusionSmoothness") || n.StartsWith("detail_");
            t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; if (!normal) { t.sRGBTexture = !data; t.alphaIsTransparency = !data && assetPath.EndsWith(".png"); }
            t.mipmapEnabled = true; t.anisoLevel = 8; t.wrapMode = TextureWrapMode.Repeat; t.maxTextureSize = n.StartsWith("hallFloor") || n.StartsWith("hallWall") ? 8192 : 4096; t.textureCompression = assetPath.Contains("hallFloor") || assetPath.Contains("People") ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed; t.mipMapsPreserveCoverage = n == "cat_fur" || n.Contains("opacity");
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Art.Root + "Resources/")) return; var a = (AudioImporter)assetImporter; var s = a.defaultSampleSettings; bool voice = assetPath.Contains("/Voices/"); s.loadType = voice ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = .75f; s.preloadAudioData = !voice; a.defaultSampleSettings = s; a.loadInBackground = voice;
        }
    }
}
