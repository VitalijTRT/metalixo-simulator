using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Metalixo
{
    /// <summary>A cat from the Asset Store in place of our own: the same behaviour, played with the model's own animations.</summary>
    public class StoreCat : MonoBehaviour
    {
        [Serializable] public class Move { public string name; public AnimationClip clip; }

        /// <summary>What to play when the model has no animation of its own for something.</summary>
        static readonly Dictionary<string, string> Instead = new Dictionary<string, string> {
            { "run", "walk" }, { "walk", "idle" }, { "sit", "idle" }, { "lie", "sit" }, { "sleep", "lie" }, { "lick", "sit" }, { "scratch", "lick" }, { "beg", "meow" }, { "meow", "sit" },
            { "rub", "idle" }, { "play", "pounce" }, { "pounce", "run" }, { "stretch", "idle" }, { "vomit", "eat" }, { "eat", "idle" } };

        public Animator animator; public Animation legacy; public List<Move> moves = new List<Move>();
        PlayableGraph graph; AnimationMixerPlayable mix; AnimationClipPlayable now, before; bool hasNow, hasBefore, loops; float fade = 1, fadeLen = .25f; AnimationClip clip;

        void Awake()
        {
            if (!animator) return; animator.runtimeAnimatorController = null; animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("Cat"); graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime); mix = AnimationMixerPlayable.Create(graph, 2); AnimationPlayableOutput.Create(graph, "Cat", animator).SetSourcePlayable(mix); graph.Play();
        }

        void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }

        public AnimationClip Find(string name)
        {
            for (int i = 0; i < 8 && name != null; i++) { foreach (var m in moves) if (m.name == name && m.clip) return m.clip; name = Instead.TryGetValue(name, out var n) ? n : null; }
            return null;
        }

        public void Play(string name, float fadeTime, bool loop, float speed)
        {
            var c = Find(name); if (!c) return;
            if (legacy) { if (legacy.GetClip(name) == null) legacy.AddClip(c, name); var st = legacy[name]; st.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever; st.speed = speed; legacy.CrossFade(name, fadeTime); return; }
            if (!graph.IsValid()) return; if (hasNow && clip == c && loop && loops) { now.SetSpeed(speed); return; }
            if (hasBefore) { graph.Disconnect(mix, 0); before.Destroy(); hasBefore = false; }
            if (hasNow) { graph.Disconnect(mix, 1); graph.Connect(now, 0, mix, 0); before = now; hasBefore = true; }
            now = AnimationClipPlayable.Create(graph, c); now.SetSpeed(speed); graph.Connect(now, 0, mix, 1); clip = c; loops = loop; fade = hasBefore ? 0 : 1; fadeLen = Mathf.Max(.01f, fadeTime); hasNow = true; Weights();
        }

        void Weights() { mix.SetInputWeight(0, hasBefore ? 1 - fade : 0); mix.SetInputWeight(1, hasBefore ? fade : 1); }

        void Update()
        {
            if (!hasNow) return; double len = clip.length;
            if (len > .01) { double t = now.GetTime(); if (t > len) now.SetTime(loops ? t % len : len); }
            if (fade < 1) { fade = Mathf.Min(1, fade + Time.deltaTime / fadeLen); Weights(); }
        }
    }
}
