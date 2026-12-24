using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Metalixo
{
    /// <summary>One motion-capture clip (Microsoft Rocketbox) in a compact form.</summary>
    public class Clip
    {
        public string name; public string[] bones; public int frames; public float fps, length; public Vector3[] root; short[] rot;
        public Vector3 drift;   // how far the hips travel over the whole clip
        static readonly Dictionary<string, Clip> all = new Dictionary<string, Clip>();

        public static Clip Load(string name)
        {
            if (all.TryGetValue(name, out var c)) return c;
            var ta = Resources.Load<TextAsset>("Anim/" + name);
            if (!ta) { Debug.LogWarning("No clip " + name); all[name] = null; return null; }
            var b = ta.bytes; int n = BitConverter.ToInt32(b, 4); var h = MiniJson.Obj(Encoding.UTF8.GetString(b, 8, n));
            c = new Clip { name = name, frames = (int)h.F("frames"), fps = h.F("fps") };
            var bl = h.L("bones"); c.bones = new string[bl.Count]; for (int i = 0; i < bl.Count; i++) c.bones[i] = (string)bl[i];
            int o = 8 + n; c.root = new Vector3[c.frames];
            for (int i = 0; i < c.frames; i++, o += 12) c.root[i] = new Vector3(BitConverter.ToSingle(b, o), BitConverter.ToSingle(b, o + 4), BitConverter.ToSingle(b, o + 8));
            c.rot = new short[c.frames * c.bones.Length * 4]; Buffer.BlockCopy(b, o, c.rot, 0, c.rot.Length * 2);
            c.length = Mathf.Max(.05f, (c.frames - 1) / c.fps); c.drift = c.root[c.frames - 1] - c.root[0]; c.drift.y = 0;
            all[name] = c; Resources.UnloadAsset(ta);
            return c;
        }

        Quaternion R(int f, int b) { int i = (f * bones.Length + b) * 4; return new Quaternion(rot[i] / 32767f, rot[i + 1] / 32767f, rot[i + 2] / 32767f, rot[i + 3] / 32767f); }

        public Quaternion Rot(int bone, float t)
        {
            float f = Mathf.Clamp(t * fps, 0, frames - 1.001f); int a = (int)f; return Quaternion.Lerp(R(a, bone), R(Mathf.Min(a + 1, frames - 1), bone), f - a);
        }

        public Vector3 Root(float t, bool inPlace)
        {
            float f = Mathf.Clamp(t * fps, 0, frames - 1.001f); int a = (int)f; var p = Vector3.Lerp(root[a], root[Mathf.Min(a + 1, frames - 1)], f - a);
            if (inPlace) p -= root[0] - new Vector3(0, root[0].y, 0) + drift * Mathf.Clamp01(t / length);
            return p;
        }
    }

    /// <summary>Plays clips on a bone hierarchy with cross-fades and an optional upper-body layer.</summary>
    public class ClipPlayer
    {
        class Track { public Clip c; public int[] map; public float t, speed = 1, w; public bool loop; }
        readonly Transform[] bones; readonly Dictionary<string, int> index = new Dictionary<string, int>(); readonly Dictionary<Clip, int[]> maps = new Dictionary<Clip, int[]>();
        readonly Quaternion[] pose, layer; readonly bool[] has;
        readonly bool[] arms;
        Track cur, prev; float fade, fadeLen = .3f; public float hipScale = 1; Vector3 rootPos;
        Track over; float overW;
        public Clip Current => cur?.c;
        public float Time => cur != null ? cur.t : 0;
        public float Left => cur != null ? (cur.c.length - cur.t) / Mathf.Max(.05f, cur.speed) : 0;

        public ClipPlayer(Transform[] b)
        {
            bones = b; pose = new Quaternion[b.Length]; layer = new Quaternion[b.Length]; has = new bool[b.Length]; arms = new bool[b.Length];
            for (int i = 0; i < b.Length; i++) { index[b[i].name] = i; pose[i] = b[i].localRotation; string n = b[i].name; arms[i] = n.Contains("Clavicle") || n.Contains("Arm") || n.Contains("Forearm") || n.Contains("Hand") || n.Contains("Finger"); }
        }

        int[] Map(Clip c)
        {
            if (maps.TryGetValue(c, out var m)) return m;
            m = new int[c.bones.Length]; for (int i = 0; i < m.Length; i++) m[i] = index.TryGetValue(c.bones[i], out var k) ? k : -1;
            return maps[c] = m;
        }

        public void Play(string name, float fadeTime = .3f, bool loop = false, float speed = 1, float start = 0)
        {
            var c = Clip.Load(name); if (c == null) return;
            if (cur != null && cur.c == c && loop) { cur.speed = speed; cur.loop = true; return; }
            prev = cur; cur = new Track { c = c, map = Map(c), loop = loop, speed = speed, t = start * c.length }; fade = 0; fadeLen = prev == null ? 0 : fadeTime;
        }

        public void Speed(float s) { if (cur != null) cur.speed = s; }

        public void Overlay(string name)
        {
            if (name == null) { if (over != null) over.w = 0; return; }
            var c = Clip.Load(name); if (c == null) return;
            if (over == null || over.c != c) over = new Track { c = c, map = Map(c), loop = true };
            over.w = 1;
        }

        static void Step(Track k, float dt) { k.t += dt * k.speed; if (k.loop) k.t = Mathf.Repeat(k.t, k.c.length); else k.t = Mathf.Min(k.t, k.c.length); }

        public void Update(float dt, bool inPlace, float smoothing)
        {
            if (cur == null) return;
            Step(cur, dt); if (prev != null) Step(prev, dt);
            fade += dt; float w = fadeLen <= 0 ? 1 : Mathf.SmoothStep(0, 1, fade / fadeLen); if (w >= 1) prev = null;
            for (int i = 0; i < has.Length; i++) has[i] = false;
            for (int i = 0; i < cur.map.Length; i++)
            {
                int b = cur.map[i]; if (b < 0) continue; pose[b] = cur.c.Rot(i, cur.t); has[b] = true;
            }
            var r = cur.c.Root(cur.t, inPlace);
            if (prev != null)
            {
                for (int i = 0; i < prev.map.Length; i++) { int b = prev.map[i]; if (b >= 0 && has[b]) pose[b] = Quaternion.Slerp(prev.c.Rot(i, prev.t), pose[b], w); }
                r = Vector3.Lerp(prev.c.Root(prev.t, inPlace), r, w);
            }
            if (over != null)
            {
                Step(over, dt); overW = Mathf.MoveTowards(overW, over.w, dt * 4); if (overW <= 0 && over.w <= 0) over = null;
                if (over != null) for (int i = 0; i < over.map.Length; i++) { int b = over.map[i]; if (b >= 0 && arms[b]) pose[b] = Quaternion.Slerp(pose[b], over.c.Rot(i, over.t), overW); }
            }
            for (int i = 0; i < bones.Length; i++) if (has[i]) bones[i].localRotation = pose[i];
            rootPos = r; 
        }

        public Vector3 RootPosition => rootPos * hipScale;
    }
}
