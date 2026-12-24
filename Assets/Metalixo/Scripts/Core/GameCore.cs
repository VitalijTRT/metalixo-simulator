using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using Jint;
using Jint.Native;

namespace Metalixo
{
    /// <summary>
    /// The original game (orders, bending maths, people, story, dialogues, saves) runs here unchanged,
    /// inside a JavaScript interpreter on its own thread. Unity only sends in the player and reads out
    /// what happened, so a heavy moment of game logic can never drop a VR frame.
    /// </summary>
    public sealed class GameCore : IDisposable
    {
        public sealed class Frame
        {
            public object[] events, people, snap, light, boxes;
            public float dt;
        }

        public volatile bool ready;
        public volatile string error;
        public float lastTickMs;

        readonly object gate = new object();
        readonly List<KeyValuePair<string, object[]>> commands = new List<KeyValuePair<string, object[]>>();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly Queue<Frame> done = new Queue<Frame>();
        Thread thread;
        volatile bool stop, busy = true;
        double[] input;
        Engine js;
        JsValue tick, cmd;

        /// <param name="store">saved games: key → value</param>
        public void Start(string code, string host, Dictionary<string, string> store, bool threaded = true)
        {
            if (threaded)
            {
                thread = new Thread(() => { Boot(code, host, store); Loop(); }, 64 * 1024 * 1024) { IsBackground = true, Name = "Metalixo core", Priority = ThreadPriority.AboveNormal };
                thread.Start();
            }
            else Boot(code, host, store);
        }

        void Boot(string code, string host, Dictionary<string, string> store)
        {
            try
            {
                js = new Engine();
                js.SetValue("__host", host);
                js.SetValue("__log", new Action<string>(s => { lock (gate) done.Enqueue(new Frame { events = new object[] { new object[] { "log", s } } }); }));
                var sb = new StringBuilder("var HOST=JSON.parse(__host);HOST.store={");
                foreach (var kv in store) sb.Append(MiniJson.Quote(kv.Key)).Append(':').Append(MiniJson.Quote(kv.Value)).Append(',');
                sb.Append("};var console={log(){},warn(){},error(...a){__log(a.map(x=>x&&x.stack?x.message+' '+x.stack:String(x)).join(' '))}};");
                js.Execute(sb.ToString());
                js.Execute(code);
                var mx = js.GetValue("MX").AsObject();
                tick = mx.Get("tick"); cmd = mx.Get("cmd");
                ready = true;
            }
            catch (Exception e) { Fail(e); }
            busy = false;
        }

        void Fail(Exception e)
        {
            error = e is Jint.Runtime.JavaScriptException j ? j.Message + "\n" + j.JavaScriptStackTrace : e.ToString();
        }

        /// <summary>Runs before the next step of the game.</summary>
        public void Command(string name, params object[] args)
        {
            lock (gate) commands.Add(new KeyValuePair<string, object[]>(name, args));
        }

        public bool Idle => ready && !busy;

        /// <summary>Starts one step. See MX.tick in the core for the layout of the numbers.</summary>
        public void Kick(double[] numbers)
        {
            input = numbers; busy = true;
            if (thread != null) wake.Set(); else Step();
        }

        public Frame Take() { lock (gate) return done.Count > 0 ? done.Dequeue() : null; }

        void Loop()
        {
            while (!stop)
            {
                wake.WaitOne(200);
                if (stop) break;
                if (busy && ready) Step();
            }
        }

        void Step()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                KeyValuePair<string, object[]>[] todo = null;
                lock (gate) if (commands.Count > 0) { todo = commands.ToArray(); commands.Clear(); }
                if (todo != null)
                    foreach (var c in todo)
                    {
                        var a = new JsValue[c.Value.Length];
                        for (int i = 0; i < a.Length; i++) a[i] = ToJs(c.Value[i]);
                        try { cmd.AsObject().Get(c.Key).Call(cmd, a); }
                        catch (Jint.Runtime.JavaScriptException e) { Log(c.Key + ": " + e.Message + "\n" + e.JavaScriptStackTrace); }
                    }
                var n = input; var args = new JsValue[n.Length];
                for (int i = 0; i < n.Length; i++) args[i] = JsNumber.Create(n[i]);
                var r = (object[])FromJs(tick.Call(JsValue.Undefined, args));
                js.Advanced.ProcessTasks();
                var f = new Frame { events = (object[])r[0], people = (object[])r[1], snap = (object[])r[2], light = (object[])r[3], boxes = (object[])r[4], dt = (float)n[0] };
                lock (gate) done.Enqueue(f);
            }
            catch (Jint.Runtime.JavaScriptException e) { Log("tick: " + e.Message + "\n" + e.JavaScriptStackTrace); }
            catch (Exception e) { Log("tick: " + e); }
            lastTickMs = (float)sw.Elapsed.TotalMilliseconds;
            busy = false;
        }

        void Log(string s) { lock (gate) done.Enqueue(new Frame { events = new object[] { new object[] { "log", s } } }); }

        static JsValue ToJs(object o)
        {
            switch (o)
            {
                case null: return JsValue.Undefined;
                case string s: return new JsString(s);
                case bool b: return b ? JsBoolean.True : JsBoolean.False;
                case int i: return JsNumber.Create(i);
                case float f: return JsNumber.Create((double)f);
                case double d: return JsNumber.Create(d);
                default: return new JsString(o.ToString());
            }
        }

        static object FromJs(JsValue v)
        {
            if (v.IsNumber()) return (float)v.AsNumber();
            if (v.IsString()) return v.AsString();
            if (v.IsBoolean()) return v.AsBoolean();
            if (v.IsNull() || v.IsUndefined()) return null;
            if (v is JsArray a)
            {
                int n = (int)a.Length; var r = new object[n];
                for (int i = 0; i < n; i++) r[i] = FromJs(a[(uint)i]);
                return r;
            }
            if (v.IsFloat32Array()) return v.AsFloat32Array();
            if (v.IsUint16Array()) { var s = v.AsUint16Array(); var r = new int[s.Length]; for (int i = 0; i < r.Length; i++) r[i] = s[i]; return r; }
            if (v.IsUint32Array()) { var s = v.AsUint32Array(); var r = new int[s.Length]; for (int i = 0; i < r.Length; i++) r[i] = (int)s[i]; return r; }
            if (v.IsObject())
            {
                var d = new Dictionary<string, object>();
                foreach (var p in v.AsObject().GetOwnProperties()) d[p.Key.ToString()] = FromJs(p.Value.Value);
                return d;
            }
            return null;
        }

        public void Dispose()
        {
            stop = true; wake.Set();
            if (thread != null && thread.IsAlive && !thread.Join(1500)) try { thread.Interrupt(); } catch { }
        }
    }
}
