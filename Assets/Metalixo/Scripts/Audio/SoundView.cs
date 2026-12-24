using System.Collections.Generic;
using UnityEngine;

namespace Metalixo
{
    /// <summary>All sound: one-shots in the room, machine loops, voices and the radio.</summary>
    public class SoundView : MonoBehaviour
    {
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(); readonly List<AudioSource> pool = new List<AudioSource>(); readonly Dictionary<string, AudioSource> loops = new Dictionary<string, AudioSource>(); readonly Dictionary<string, float> want = new Dictionary<string, float>();
        AudioSource self; RadioStream radio; public Transform head, radioPlace; float volume = .8f, stepLen; int stepN;
        [System.NonSerialized] public Dictionary<string, Person> people = new Dictionary<string, Person>();

        AudioClip Clip(string n) { if (clips.TryGetValue(n, out var c)) return c; c = Resources.Load<AudioClip>("Sfx/" + n); if (!c) c = Synth.Make(n); return clips[n] = c; }

        void Awake() { self = gameObject.AddComponent<AudioSource>(); self.spatialBlend = 0; Loop("ambience", .55f, null, 0, 0); radio = gameObject.AddComponent<RadioStream>(); }

        public void Volume(float v) { volume = v; AudioListener.volume = Mathf.Clamp01(v * 1.2f); }

        AudioSource Source(Vector3 p, float min, float max)
        {
            AudioSource s = null; foreach (var x in pool) if (!x.isPlaying) { s = x; break; }
            if (!s) { var g = new GameObject("sound"); g.transform.SetParent(transform); s = g.AddComponent<AudioSource>(); pool.Add(s); }
            Setup(s, min, max); s.transform.position = p; return s;
        }

        static void Setup(AudioSource s, float min, float max) { s.spatialBlend = 1; s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = min; s.maxDistance = max; s.dopplerLevel = 0; s.playOnAwake = false; }

        public void Play(string n, Vector3? at = null, float vol = 1, float pitch = 1)
        {
            string file = n == "meow" ? "meow" + Random.Range(1, 4) : n == "horn" ? "bell" : n == "forkstart" ? "fork_starter" : n; var c = Clip(file); if (!c) return;
            if (at.HasValue) { var s = Source(at.Value, n == "clank" ? 2.4f : n == "bell" ? 6 : 1.4f, 40); s.pitch = pitch * Random.Range(.96f, 1.04f); s.PlayOneShot(c, vol); } else self.PlayOneShot(c, vol);
        }

        public void Loop(string key, float vol, Transform at, float min, float max, float pitch = 1)
        {
            string file = key == "press" ? "press_loop" : key == "rain" ? "rain_loop" : key == "wind" ? "wind_loop" : key == "forkhorn" ? "fork_horn" : key == "forkengine" ? "fork_loop" : key == "forklift" ? "fork_hydraulic" : key;
            if (!loops.TryGetValue(key, out var s))
            {
                if (vol <= 0) return; var c = Clip(file); if (!c) return; var g = new GameObject("loop " + key); g.transform.SetParent(transform); s = g.AddComponent<AudioSource>(); s.clip = c; s.loop = key != "cassette"; s.volume = 0; if (at) Setup(s, min, max); else s.spatialBlend = 0; loops[key] = s;
            }
            if (at) s.transform.position = at.position; s.pitch = pitch; want[key] = vol; if (vol > 0 && !s.isPlaying) { s.time = 0; s.Play(); }
        }

        public void Tick(float dt)
        {
            foreach (var k in loops) { var s = k.Value; s.volume = Mathf.MoveTowards(s.volume, want[k.Key], dt * (k.Key == "ambience" || k.Key == "rain" || k.Key == "wind" ? .6f : 5)); if (s.volume <= 0 && s.isPlaying && want[k.Key] <= 0) s.Stop(); }
            if (radioPlace) radio.Place(radioPlace.position);
        }

        public void Steps(float moved, bool outside) { stepLen += moved; if (stepLen < .74f) return; stepLen = 0; stepN = stepN % 3 + 1; Play("step" + stepN, head.position + Vector3.down * 1.5f, outside ? .35f : .5f); }

        // ---- voices ----
        AudioSource Mouth(string who)
        {
            if (who == "lyonya" || !people.TryGetValue(who, out var p)) return self;
            if (!p.voice) { var g = new GameObject("voice"); g.transform.SetParent(p.Joint("head"), false); p.voice = g.AddComponent<AudioSource>(); Setup(p.voice, 1.7f, 40); }
            return p.voice;
        }

        public void Voice(string file, string who, float rate, float vol)
        {
            var c = Resources.Load<AudioClip>("Voices/" + file); if (!c) return; var s = Mouth(who);
            if (s == self) { if (!selfVoice) { selfVoice = gameObject.AddComponent<AudioSource>(); selfVoice.spatialBlend = 0; } s = selfVoice; }
            s.Stop(); s.clip = c; s.pitch = rate; s.volume = vol; s.Play();
        }
        AudioSource selfVoice;
        public void VoiceCut(string who) { if (who == "lyonya") { if (selfVoice) selfVoice.Stop(); } else if (people.TryGetValue(who, out var p) && p.voice) p.voice.Stop(); }

        // ---- radio ----
        public void Radio(string url, float vol) { radio.SetVolume(vol); radio.Tune(url); }
        public void RadioVolume(float v) => radio.SetVolume(v);
        public string RadioStatus() => radio.TakeStatus();
    }

    /// <summary>The two or three effects that have no recording.</summary>
    static class Synth
    {
        public static AudioClip Make(string n)
        {
            const int sr = 22050; int len = n == "vomit" ? sr * 2 : n == "squeak" ? sr / 4 : n == "click" ? sr / 30 : 0; if (len == 0) return null; var d = new float[len]; var r = new System.Random(5); float lp = 0, ph = 0;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr, w = (float)r.NextDouble() * 2 - 1;
                if (n == "click") d[i] = w * Mathf.Exp(-t * 260) * .25f;
                else if (n == "squeak") { ph += (3400 + 900 * Mathf.Sin(t * 60)) / sr; d[i] = Mathf.Sin(ph * 6.283f) * Mathf.Exp(-t * 14) * .22f; }
                else { float g = Mathf.Max(0, Mathf.Sin(t * 9.5f)) * (t < 1.5f ? 1 : 0) + (t > 1.55f ? Mathf.Exp(-(t - 1.55f) * 7) * 1.6f : 0); lp += (w - lp) * (t > 1.55f ? .35f : .07f); ph += (78 + 30 * Mathf.Sin(t * 9.5f)) / sr; d[i] = (lp * 1.6f + (Mathf.Repeat(ph, 1) - .5f) * .35f * (t < 1.5f ? 1 : 0)) * g * .5f; }
            }
            var c = AudioClip.Create(n, len, 1, sr, false); c.SetData(d, 0); return c;
        }
    }
}
