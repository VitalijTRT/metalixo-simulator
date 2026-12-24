using System.Collections.Generic;
using UnityEngine;

namespace Metalixo
{
    /// <summary>A colleague: motion capture chosen from what the game says he is doing, gaze, blinking and lip-sync.</summary>
    public class Person : MonoBehaviour
    {
        public string id; public bool female; public Transform[] bones; public SkinnedMeshRenderer[] skins; public float modelHeight = 1.8f, height = 1.8f;
        public AudioSource voice;
        [System.NonSerialized] public string pose = "", offer = "", props = "";
        [System.NonSerialized] public bool sitting, talking, listening, visible = true, carry;
        [System.NonSerialized] public float moveSpeed;

        ClipPlayer player; Transform pelvis, head, neck, eyeL, eyeR, jaw, handL, handR; Vector3 headFwd, neckFwd; Quaternion eyeRest;
        Transform gripL, gripR; string group = ""; float look, blink = 2, mouth, talkPhase, smile; readonly Dictionary<string, List<KeyValuePair<SkinnedMeshRenderer, int>>> shapes = new Dictionary<string, List<KeyValuePair<SkinnedMeshRenderer, int>>>();
        Vector3 pos, target; float yaw, targetYaw; bool placed; readonly float[] wave = new float[256]; Vector3 gaze; float gazeT;
        System.Random rnd;

        Transform B(string n) { foreach (var b in bones) if (b && b.name == n) return b; return null; }

        void Awake()
        {
            rnd = new System.Random(id.GetHashCode());
            player = new ClipPlayer(bones); pelvis = B("Bip01 Pelvis"); head = B("Bip01 Head"); neck = B("Bip01 Neck"); eyeL = B("Bip01 LEye"); eyeR = B("Bip01 REye"); handL = B("Bip01 L Hand"); handR = B("Bip01 R Hand");
            headFwd = Quaternion.Inverse(head.rotation) * transform.forward; neckFwd = Quaternion.Inverse(neck.rotation) * transform.forward; if (eyeL) eyeRest = eyeL.localRotation;
            gripL = Grip(handL, "Bip01 L Finger2", "Bip01 L Finger0"); gripR = Grip(handR, "Bip01 R Finger2", "Bip01 R Finger0");
            foreach (var s in skins)
                for (int i = 0; i < s.sharedMesh.blendShapeCount; i++)
                {
                    var n = s.sharedMesh.GetBlendShapeName(i); if (!shapes.TryGetValue(n, out var l)) shapes[n] = l = new List<KeyValuePair<SkinnedMeshRenderer, int>>();
                    l.Add(new KeyValuePair<SkinnedMeshRenderer, int>(s, i));
                }
            transform.localScale = Vector3.one * (height / modelHeight);
        }

        /// <summary>The game holds things in a frame with Y along the arm and Z towards the thumb.</summary>
        Transform Grip(Transform hand, string finger, string thumb)
        {
            var f = B(finger); var t = B(thumb); var g = new GameObject("grip").transform; g.SetParent(hand, false); if (!f || !t) return g;
            var up = -(f.position - hand.position).normalized; var fw = -Vector3.ProjectOnPlane(t.position - hand.position, up).normalized;
            g.rotation = Quaternion.LookRotation(fw, up); g.position = Vector3.Lerp(hand.position, f.position, .75f); g.localScale = Vector3.one / Mathf.Max(.01f, transform.lossyScale.x);
            return g;
        }

        public Transform Joint(string n) => n == "handL" ? gripL : n == "handR" ? gripR : n == "head" ? head : pelvis;
        public Vector3 HeadPos => head ? head.position : transform.position + Vector3.up * 1.6f;

        public void Set(bool vis, Vector3 p, float y, float speed, bool sit, string ps, bool talk, string of, string held, bool cr)
        {
            if (vis != visible || !placed) { visible = vis; foreach (var s in skins) s.enabled = vis; placed = false; }
            if (!placed || (p - pos).sqrMagnitude > 1) { pos = p; yaw = y; transform.SetPositionAndRotation(p, Quaternion.Euler(0, y, 0)); placed = true; }
            target = p; targetYaw = y; moveSpeed = speed; sitting = sit; pose = ps ?? ""; talking = talk; offer = of; props = held; carry = cr;
        }

        string Pick(params string[] a) => (female ? "f_" : "m_") + a[rnd.Next(a.Length)];

        string Choose(out string over, out bool loop, out float speed)
        {
            over = null; loop = false; speed = 1;
            if (moveSpeed > .05f)
            {
                loop = true; string w = female ? "f_walk_neutral_01" : moveSpeed > 2 ? "m_run_neutral" : id == "kestis" ? "m_walk_slow_01" : id == "vitalya" ? "m_walk_cool_01" : id == "egils" ? "m_walk_fast_01" : "m_walk_neutral_01";
                var c = Clip.Load(w); if (c != null) speed = Mathf.Clamp(moveSpeed / Mathf.Max(.2f, c.drift.magnitude * transform.lossyScale.x / c.length), .5f, 1.8f);
                if (carry || pose == "carry" || props.Length > 0 && pose == "") over = female ? "f_documents_idle" : "m_hold_bag_idle"; if (pose == "sweep") over = "m_trolley_idle"; if (pose == "clipboard") over = female ? "f_documents_idle" : "m_documents_idle";
                return w;
            }
            if (sitting)
            {
                if (pose == "drink") over = "m_drink_drinking"; if (pose == "eat") over = "m_drink_idle";
                if (pose == "cards" || pose == "eat" || pose == "drink" || id == "egils" && pose != "drive") return Pick("sit_table_idle_neutral_01", "sit_table_idle_neutral_02", "sit_table_idle_look_around", "sit_table_gestic_thoughtful", "sit_table_idle_scratch_head", talking ? "sit_table_gestic_shrug_01" : "sit_table_idle_yawn");
                return Pick("sit_chair_idle_neutral_01", "sit_chair_idle_relaxed_01", "sit_chair_idle_neutral_01", "sit_chair_idle_yawn");
            }
            switch (pose)
            {
                case "drink": return Pick("drink_drinking", "drink_idle");
                case "eat": case "cards": return Pick("drink_idle");
                case "sweep": return "m_trolley_idle";
                case "carry": return Pick("hold_bag_idle");
                case "measure": return Pick("work_table", "crouch_gestic");
                case "clipboard": return Pick("documents_check", "documents_idle", "documents_note");
                case "pendant": return "m_cell_phone_textmessage";
                case "hammer": return "m_work_mid";
                case "laugh": return Pick("gestic_laugh_loud", "gestic_laugh_extreme", "gestic_laugh_low");
                case "dance": return Pick("dancing_silly", "dancing_cool", "dancing_neutral", "dancing_aggressive");
                case "wave": return "m_wave_01";
            }
            if (talking) return female ? Pick("gestic_talk_neutral_01", "gestic_talk_neutral_02", "gestic_talk_self-assured_01") : id == "vitalya" ? Pick("gestic_talk_excited_01", "gestic_talk_neutral_02", "gestic_shrug_01") : id == "egils" ? Pick("gestic_talk_neutral_01", "gestic_talk_angry_01", "gestic_talk_neutral_03") : Pick("gestic_talk_relaxed_01", "gestic_talk_neutral_02", "gestic_talk_neutral_03", "gestic_talk_excited_01");
            if (listening) return female ? Pick("gestic_listen_neutral_01", "gestic_listen_accept_01") : Pick("gestic_listen_neutral_01", "gestic_listen_neutral_02", "gestic_listen_accept_01", "gestic_thoughtful_01");
            if (female) return Pick("documents_idle", "documents_note", "idle_breathe_01", "idle_look_around_01", "documents_check");
            if (rnd.NextDouble() < .55) return Pick("idle_breathe_01", "idle_neutral_01", "idle_neutral_03");
            return id == "kestis" ? Pick("idle_cough_01", "idle_stretch_arms_01", "idle_dust_01", "idle_look_around_01") : id == "vitalya" ? Pick("cell_phone_textmessage", "idle_stretch_arms_01", "idle_look_around_02", "headphones_idle") : Pick("idle_look_around_01", "idle_look_around_02", "idle_scratch_head_01", "idle_yawn_01", "idle_dust_01");
        }

        public void Tick(float dt, Vector3 eye, float step)
        {
            if (!visible) return;
            float k = 1 - Mathf.Exp(-dt * (moveSpeed > 0 ? 14 : 10));
            pos = Vector3.Lerp(pos, target, k); yaw = Mathf.LerpAngle(yaw, targetYaw, 1 - Mathf.Exp(-dt * 12)); transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));

            string g = moveSpeed > .05f ? "w" + pose + carry + (moveSpeed > 2) : (sitting ? "s" : "") + pose + (talking && !sitting ? "t" : listening && !sitting ? "l" : "");
            if (g != group || player.Current == null || moveSpeed <= .05f && player.Left < .4f)
            {
                bool same = g == group; group = g; var c = Choose(out var over, out var loop, out var sp); player.Play(c, same ? .4f : loop ? .22f : .32f, loop, sp); player.Overlay(over);
            }
            else if (moveSpeed > .05f) { Choose(out var over, out _, out var sp); player.Speed(sp); }
            player.Update(dt, true, 0);
            pelvis.localPosition = player.RootPosition;
            Gaze(dt, eye); Face(dt);
        }

        void Gaze(float dt, Vector3 eye)
        {
            var to = eye - head.position; float d = to.magnitude; float ang = Vector3.Angle(Vector3.ProjectOnPlane(to, Vector3.up), transform.forward);
            bool want = d < 5.5f && ang < 80 && moveSpeed < .05f && pose != "pendant" && pose != "hammer" && pose != "measure" && (listening || talking || (Time.time + id.Length * 3) % 9 < 5);
            look = Mathf.MoveTowards(look, want ? 1 : 0, dt * 1.6f); if (look <= 0) { if (eyeL) { eyeL.localRotation = eyeRest; eyeR.localRotation = eyeRest; } return; }
            float s = Mathf.SmoothStep(0, 1, look); var dir = to / Mathf.Max(.01f, d);
            Turn(neck, neckFwd, dir, s * .35f, 30); Turn(head, headFwd, dir, s * .75f, 45);
        }

        static void Turn(Transform b, Vector3 fwd, Vector3 dir, float w, float max)
        {
            var q = Quaternion.FromToRotation(b.rotation * fwd, dir); q.ToAngleAxis(out var a, out var ax); if (a > 180) a -= 360; if (float.IsInfinity(ax.x)) return;
            b.rotation = Quaternion.AngleAxis(Mathf.Clamp(a * w, -max, max), ax) * b.rotation;
        }

        void Shape(string n, float v) { if (shapes.TryGetValue(n, out var l)) foreach (var p in l) p.Key.SetBlendShapeWeight(p.Value, Mathf.Clamp01(v) * 100); }

        static readonly string[] Vis = { "AA_VI_10_aa", "AA_VI_11_E", "AA_VI_13_O", "AA_VI_12_I", "AA_VI_14_U", "AA_VI_04_DD", "AA_VI_07_SS", "AA_VI_02_FF" };

        void Face(float dt)
        {
            blink -= dt; float b = blink < 0 ? Mathf.Clamp01(1 - Mathf.Abs(blink + .08f) / .08f) : 0; if (blink < -.16f) blink = 1.6f + (float)rnd.NextDouble() * 4;
            Shape("AK_09_EyeBlinkLeft", b); Shape("AK_10_EyeBlinkRight", b);
            float amp = 0;
            if (voice && voice.isPlaying) { voice.GetOutputData(wave, 0); float s = 0; foreach (var x in wave) s += x * x; amp = Mathf.Clamp01(Mathf.Sqrt(s / wave.Length) * 9); }
            else if (talking) amp = Mathf.Clamp01(Mathf.PerlinNoise(Time.time * 9, id.Length) * 1.4f - .3f);
            mouth = Mathf.Lerp(mouth, amp, 1 - Mathf.Exp(-dt * 26)); talkPhase += dt * (4 + amp * 7);
            for (int i = 0; i < Vis.Length; i++) { float w = Mathf.Max(0, 1 - Mathf.Abs(Mathf.Repeat(talkPhase - i + Vis.Length / 2f, Vis.Length) - Vis.Length / 2f)); Shape(Vis[i], w * mouth * .9f); }
            Shape("AK_25_JawOpen", mouth * .35f);
            smile = Mathf.MoveTowards(smile, pose == "laugh" || pose == "dance" ? 1 : listening && id != "egils" ? .3f : 0, dt * 2); Shape("AK_44_MouthSmileLeft", smile); Shape("AK_45_MouthSmileRight", smile);
            Shape("AK_01_BrowDownLeft", id == "egils" ? .35f : 0); Shape("AK_02_BrowDownRight", id == "egils" ? .35f : 0); Shape("AK_03_BrowInnerUp", mouth * .4f);
        }
    }
}
