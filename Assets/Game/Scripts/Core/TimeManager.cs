using Unity.Cinemachine;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Game clock. Gameplay reads <see cref="Delta"/>; it is 0 during hit-stop and pause.</summary>
    public static class GameTime
    {
        public static float Delta;      // scaled game delta for this frame
        public static float Unscaled;   // real delta for this frame
        public static float Now;        // accumulated game time
        public static int Frame;        // frames counted by TimeManager
        public static bool Frozen;      // this frame is a hit-stop frame
        public static int FrozenFrames; // total hit-stop frames so far (tests)
        public static float RealNow;    // accumulated real (unscaled) time, capture-aware

        /// <summary>Real frame time that follows the fixed capture step when recording or testing
        /// (Time.unscaledDeltaTime ignores Time.captureDeltaTime), so clips and tests are deterministic.</summary>
        public static float RealDelta => Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);

        public static void Reset() { Delta = Unscaled = Now = RealNow = 0f; Frame = 0; Frozen = false; FrozenFrames = 0; }
    }

    /// <summary>The single owner of time scale: assist game speed, hit-stop (unscaled seconds), slow-mo, pause.</summary>
    [DefaultExecutionOrder(-1000)]
    public class TimeManager : MonoBehaviour
    {
        public static TimeManager I { get; private set; }

        float _hitstopLeft, _hitstopElapsed;
        float _slowLeft, _slowScale = 1f;
        public bool Paused;
        public int LastHitstopFrames { get; private set; }
        public float HitstopLeft => _hitstopLeft;

        public static event System.Action<int> HitStopStarted;

        void Awake() { I = this; GameTime.Reset(); }
        void OnDestroy()
        {
            if (I != this) return;
            I = null; Time.timeScale = 1f;
            CinemachineCore.UniformDeltaTimeOverride = -1f;
            CinemachineCore.CurrentTimeOverride = -1f;
        }

        /// <summary>Freeze the game for <paramref name="frames"/> frames at 60 fps, counted in unscaled seconds.
        /// Overlapping requests keep the longer one.</summary>
        float _spreeT = -9f, _spree;
        public void HitStop(int frames)
        {
            if (frames <= 0) return;
            // a chain of pops does not freeze the screen for half a second: a quarter of a second at most in any half
            float now = GameTime.RealNow; if (now - _spreeT > 0.5f || now < _spreeT) { _spreeT = now; _spree = 0f; }
            float t = Mathf.Min(frames / 60f, Mathf.Max(1f / 60f, 0.25f - _spree));
            if (t > _hitstopLeft) { _spree += t - _hitstopLeft; _hitstopLeft = t; }
            LastHitstopFrames = frames;
            HitStopStarted?.Invoke(frames);
        }

        /// <summary>Extend the running hit-stop (kill bonus pause).</summary>
        public void AddHitStop(int frames) { _hitstopLeft += frames / 60f; LastHitstopFrames += frames; }

        public void SlowMo(float scale, float unscaledSeconds) { _slowScale = scale; _slowLeft = unscaledSeconds; }

        public void EndSlowMo() { _slowLeft = 0f; }

        public void ClearAll() { _hitstopLeft = 0; _slowLeft = 0; }

        /// <summary>A defensive press (roll, jump, Bong) during a freeze: the freeze still lasts at least
        /// <paramref name="minFrames"/> frames, then ends, so no freeze ever adds to the wait for a defensive move.</summary>
        public bool CutHitStop(int minFrames)
        {
            if (_hitstopLeft <= 0.0001f) return false;
            float remain = Mathf.Max(0f, minFrames / 60f - _hitstopElapsed);
            if (remain >= _hitstopLeft) return false;
            _hitstopLeft = remain;
            Cuts++;
            return true;
        }

        public int Cuts { get; private set; }

        void Update()
        {
            float u = GameTime.RealDelta;
            GameTime.Unscaled = u;
            GameTime.RealNow += u;
            GameTime.Frame++;
            // Cinemachine (camera damping, blends, impulse shake) runs on the same real clock: it keeps shaking
            // through hit-stop and stays in sync with fixed-step recordings.
            CinemachineCore.UniformDeltaTimeOverride = u;
            CinemachineCore.CurrentTimeOverride = GameTime.RealNow;
            float baseSpeed = GameSettings.GameSpeed;
            if (Paused)
            {
                GameTime.Delta = 0f; GameTime.Frozen = false;
                Time.timeScale = 0f;
                return;
            }
            if (_hitstopLeft > 0.0001f)
            {
                _hitstopLeft -= u;
                _hitstopElapsed += u;
                GameTime.Delta = 0f;
                GameTime.Frozen = true;
                GameTime.FrozenFrames++;
                Time.timeScale = 0f;
                return;
            }
            _hitstopLeft = 0f;
            _hitstopElapsed = 0f;
            GameTime.Frozen = false;
            float scale = baseSpeed;
            if (_slowLeft > 0f) { scale *= _slowScale; _slowLeft -= u; }
            GameTime.Delta = u * scale;
            GameTime.Now += GameTime.Delta;
            Time.timeScale = scale;
        }
    }
}
