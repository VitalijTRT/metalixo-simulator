using System;
using System.IO;
using System.Net;
using System.Threading;
using UnityEngine;

namespace Metalixo
{
    /// <summary>Internet radio: a thread downloads and decodes MP3, a streamed clip plays it from the tape recorder.</summary>
    public class RadioStream : MonoBehaviour
    {
        AudioSource src; Thread thread; volatile int session; readonly float[] ring = new float[44100 * 2 * 12]; int rd, wr, fill; readonly object gate = new object(); volatile string status; volatile int rate, channels; float vol = .5f; bool started;

        void Awake() { var g = new GameObject("radio"); g.transform.SetParent(transform); src = g.AddComponent<AudioSource>(); src.spatialBlend = 1; src.minDistance = 1.6f; src.maxDistance = 45; src.rolloffMode = AudioRolloffMode.Logarithmic; src.dopplerLevel = 0; src.loop = true; g.AddComponent<AudioLowPassFilter>().cutoffFrequency = 9000; }
        public void Place(Vector3 p) => src.transform.position = p;
        public void SetVolume(float v) { vol = v; src.volume = Mathf.Clamp01(v * 1.3f); }
        public string TakeStatus() { var s = status; status = null; return s; }

        public void Tune(string url)
        {
            session++; src.Stop(); started = false; lock (gate) { rd = wr = fill = 0; } rate = 0; if (string.IsNullOrEmpty(url)) return;
            int my = session; thread = new Thread(() => Run(url, my)) { IsBackground = true, Name = "radio" }; thread.Start();
        }

        void Run(string url, int my)
        {
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; var q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "MetalixoSimulator"; q.Timeout = 9000; q.ReadWriteTimeout = 9000; q.AllowReadStreamBuffering = false;
                using (var a = q.GetResponse()) using (var s = new Forward(a.GetResponseStream()))
                {
                    var mp3 = new NLayer.MpegFile(s); rate = mp3.SampleRate; channels = mp3.Channels; var buf = new float[4608];
                    while (session == my)
                    {
                        int n = mp3.ReadSamples(buf, 0, buf.Length); if (n <= 0) break;
                        while (session == my) { lock (gate) { if (fill + n < ring.Length) { for (int i = 0; i < n; i++) { ring[wr] = buf[i]; wr = (wr + 1) % ring.Length; } fill += n; break; } } Thread.Sleep(15); }
                    }
                }
                if (session == my) status = "error";
            }
            catch (Exception) { if (session == my) status = "error"; }
        }

        void Update()
        {
            if (started || rate == 0) return; int have; lock (gate) have = fill; if (have < rate * channels) return;
            started = true; var c = AudioClip.Create("radio", rate * 10, channels, rate, true, Read); src.clip = c; src.volume = Mathf.Clamp01(vol * 1.3f); src.Play(); status = "playing";
        }

        void Read(float[] d) { lock (gate) for (int i = 0; i < d.Length; i++) { if (fill > 0) { d[i] = ring[rd]; rd = (rd + 1) % ring.Length; fill--; } else d[i] = 0; } }
        void OnDestroy() => session++;

        /// <summary>Forward-only network stream that never returns short reads.</summary>
        sealed class Forward : Stream
        {
            readonly Stream s; long pos; public Forward(Stream x) { s = x; }
            public override int Read(byte[] b, int o, int c) { int n = 0; while (n < c) { int k = s.Read(b, o + n, c - n); if (k <= 0) break; n += k; } pos += n; return n; }
            public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false; public override long Length => throw new NotSupportedException(); public override long Position { get => pos; set => throw new NotSupportedException(); }
            public override void Flush() { } public override long Seek(long o, SeekOrigin r) => throw new NotSupportedException(); public override void SetLength(long v) => throw new NotSupportedException(); public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
            protected override void Dispose(bool d) { if (d) s.Dispose(); base.Dispose(d); }
        }
    }
}
