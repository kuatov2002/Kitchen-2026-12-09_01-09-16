using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Kitchen
{
    /// <summary>Pooled 2D sound playback routed into the mixer groups. Pitch varies per play so repeats don't grate.</summary>
    public class Sfx : MonoBehaviour
    {
        public static Sfx I { get; private set; }

        public List<AudioClip> clips = new();
        public AudioMixerGroup sfxGroup, ambientGroup, musicGroup;
        public int voices = 32;
        [Range(0f, 1f)] public float sfxGain = 0.62f;   // headroom: hits layer three sounds at once

        readonly Dictionary<string, AudioClip> _map = new();
        AudioSource[] _pool;
        int _next;
        AudioSource _ambient;
        readonly Dictionary<string, int> _counts = new();
        public string LastPlayed { get; private set; }
        public int PlayCount { get; private set; }

        void Awake()
        {
            I = this;
            foreach (var c in clips) if (c) _map[c.name] = c;
            _pool = new AudioSource[voices];
            for (int i = 0; i < voices; i++)
            {
                var go = new GameObject("voice" + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false; s.spatialBlend = 0f; s.outputAudioMixerGroup = sfxGroup;
                _pool[i] = s;
            }
            var ag = new GameObject("ambient");
            ag.transform.SetParent(transform, false);
            _ambient = ag.AddComponent<AudioSource>();
            _ambient.loop = true; _ambient.playOnAwake = false; _ambient.outputAudioMixerGroup = ambientGroup; _ambient.volume = 0.5f;
        }

        void OnDestroy() { if (I == this) I = null; }

        public bool Has(string id) => !string.IsNullOrEmpty(id) && _map.ContainsKey(id);

        /// <summary>Plays a clip; pitch jitter defaults to the feel setting (±5–8%).</summary>
        public AudioSource Play(string id, float volume = 1f, float pitch = 1f, float jitter = -1f, float priority = 1f)
        {
            if (string.IsNullOrEmpty(id) || !_map.TryGetValue(id, out var clip)) return null;
            if (jitter < 0f) jitter = FeelSettings.I ? FeelSettings.I.pitchJitter : 0.065f;
            var s = _pool[_next];
            _next = (_next + 1) % _pool.Length;
            s.Stop();
            s.clip = clip;
            s.volume = Mathf.Clamp01(volume * sfxGain * priority * (priority > 1.2f ? 1f : DuckMult));
            s.pitch = pitch * (1f + Random.Range(-jitter, jitter)) * Mathf.Lerp(1f, GameSettings.GameSpeed, 0.5f);
            s.Play();
            LastPlayed = id;
            PlayCount++;
            _counts.TryGetValue(id, out int n);
            _counts[id] = n + 1;
            return s;
        }

        public int Count(string id) => _counts.TryGetValue(id, out var n) ? n : 0;

        public void Ambient(string id, float volume)
        {
            if (!_map.TryGetValue(id, out var clip)) return;
            _ambient.clip = clip; _ambient.volume = volume; _ambient.Play();
        }

        public int VoiceCount => _pool?.Length ?? 0;

        float _duckUntil;
        /// <summary>Lowers impact sounds by ~4 dB for a moment so a warning or Tim's hurt cue cuts through.</summary>
        public void Duck(float seconds, float mult = 0.63f) { _duckUntil = Mathf.Max(_duckUntil, GameTime.RealNow + seconds); _duckMult = mult; }
        float _duckMult = 0.63f;
        public float DuckMult => GameTime.RealNow < _duckUntil ? _duckMult : 1f;
    }
}
