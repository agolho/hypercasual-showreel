using System.Collections.Generic;
using UnityEngine;

namespace GamesSoup.Core
{
    /// Sound effects for games that shipped silent. Clips live in a Resources/Sfx folder and are all
    /// loaded once at start-up (Init), so playing one never loads anything mid-game.
    public static class Sfx
    {
        static readonly Dictionary<string, AudioClip> Clips = new();
        static readonly Dictionary<string, float> LastPlayed = new();
        static AudioSource _source;
        static readonly AudioSource[] Voices = new AudioSource[6];
        static int _voice;

        public static void Init()
        {
            if (_source) return;
            foreach (var c in Resources.LoadAll<AudioClip>("Sfx")) Clips[c.name] = c;
            var go = new GameObject("Sfx");
            Object.DontDestroyOnLoad(go);
            _source = go.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0;
            for (int i = 0; i < Voices.Length; i++)
            {
                Voices[i] = go.AddComponent<AudioSource>();
                Voices[i].playOnAwake = false;
            }
        }

        /// Plays one of name1..nameN (e.g. "bone_crunch" picks bone_crunch1..3) at a random pitch around 1,
        /// on its own voice so the pitch doesn't bend other sounds. Repeats inside minGap are dropped.
        public static void PlayVariant(string name, float volume = 1f, float pitchSpread = 0.12f, float minGap = 0.12f)
        {
            if (!_source) Init();
            float now = Time.unscaledTime;
            if (LastPlayed.TryGetValue(name, out var last) && now - last < minGap) return;
            int n = 0;
            while (Clips.ContainsKey(name + (n + 1))) n++;
            if (n == 0) return;
            LastPlayed[name] = now;
            var v = Voices[_voice = (_voice + 1) % Voices.Length];
            v.pitch = 1f + Random.Range(-pitchSpread, pitchSpread);
            v.PlayOneShot(Clips[name + Random.Range(1, n + 1)], volume);
        }

        /// Plays a clip by name; repeats of the same clip closer than minGap seconds are dropped.
        public static void Play(string name, float volume = 1f, float minGap = 0.08f)
        {
            if (!_source) Init();
            if (!Clips.TryGetValue(name, out var clip)) return;
            float now = Time.unscaledTime;
            if (LastPlayed.TryGetValue(name, out var last) && now - last < minGap) return;
            LastPlayed[name] = now;
            _source.PlayOneShot(clip, volume);
        }
    }
}
