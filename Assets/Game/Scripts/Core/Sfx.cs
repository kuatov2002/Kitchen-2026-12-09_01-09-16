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
        readonly Dictionary<string, (int frame, AudioSource src)> _thisFrame = new();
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

        /// <summary>Every played sound (id, final volume, pitch, pan): the playtest stand describes it in words.</summary>
        public static event System.Action<string, float, float, float> Played;

        /// <summary>Plays a clip; pitch jitter defaults to the feel setting (±5–8%). <paramref name="x"/> is where the
        /// sound comes from in the world; it is panned gently by its place on screen. Without it (Tim's own sounds, the room,
        /// the UI) the sound stays centred: the hero is never heard off to one side.</summary>
        public AudioSource Play(string id, float volume = 1f, float pitch = 1f, float jitter = -1f, float priority = 1f, float x = float.NaN)
        {
            if (string.IsNullOrEmpty(id) || !_map.TryGetValue(id, out var clip)) return null;
            // one blow through five beasts is one sound, a little louder, not five (feel round 1: 5 pops and 23 squeaks in a frame)
            if (_thisFrame.TryGetValue(id, out var same) && same.frame == Time.frameCount && same.src) { same.src.volume = Mathf.Min(1f, same.src.volume * 1.12f); return same.src; }
            if (jitter < 0f) jitter = FeelSettings.I ? FeelSettings.I.pitchJitter : 0.065f;
            var s = _pool[_next];
            _next = (_next + 1) % _pool.Length;
            s.Stop();
            s.clip = clip;
            s.volume = Mathf.Clamp01(volume * sfxGain * priority * (priority > 1.2f ? 1f : DuckMult));
            s.pitch = pitch * (1f + Random.Range(-jitter, jitter)) * Mathf.Lerp(1f, GameSettings.GameSpeed, 0.5f);
            s.panStereo = Pan(x);
            s.Play();
            Played?.Invoke(id, s.volume, s.pitch, s.panStereo);
            LastPlayed = id;
            PlayCount++;
            _counts.TryGetValue(id, out int n);
            _counts[id] = n + 1;
            _thisFrame[id] = (Time.frameCount, s);
            return s;
        }

        /// <summary>Gentle stereo placement by screen position: at most half-way to one speaker.</summary>
        static float Pan(float x)
        {
            if (float.IsNaN(x)) return 0f;
            var cam = Camera.main;
            if (!cam || !cam.orthographic) return 0f;
            float half = cam.orthographicSize * cam.aspect;
            return Mathf.Clamp((x - cam.transform.position.x) / half, -1f, 1f) * 0.5f;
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
