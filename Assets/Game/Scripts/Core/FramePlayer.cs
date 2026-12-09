using UnityEngine;

namespace Kitchen
{
    /// <summary>Frame player driven by its owner's Tick (game time), so hit-stop freezes it for free.
    /// Raises OnFrame when the shown frame changes; owners read HitReached / Finished.</summary>
    public class FramePlayer
    {
        public readonly SpriteRenderer renderer;
        public FrameAnim Anim { get; private set; }
        public float Time { get; private set; }
        public float Speed = 1f;
        public int Frame { get; private set; }
        public System.Action<int> OnFrame;

        public FramePlayer(SpriteRenderer r) { renderer = r; }

        public bool Finished => Anim && !Anim.loop && Time >= Anim.Duration - 0.0001f;
        public bool HitReached => Anim && Anim.hitFrame >= 0 && Time >= Anim.HitTime;

        /// <summary>Starts an animation and shows its first frame immediately (same frame as the input).</summary>
        public void Play(FrameAnim anim, bool restart = true, float speed = 1f)
        {
            if (!anim) return;
            Speed = speed;
            if (!restart && Anim == anim) return;
            Anim = anim;
            Time = 0f;
            Frame = -1;
            Apply();
        }

        /// <summary>Plays so the whole animation lasts exactly <paramref name="duration"/> seconds.</summary>
        public void PlayFit(FrameAnim anim, float duration)
        {
            if (!anim) return;
            Play(anim, true, anim.Duration / Mathf.Max(0.01f, duration));
        }

        public void Tick(float dt)
        {
            if (!Anim) return;
            Time += dt * Speed;
            if (!Anim.loop && Time > Anim.Duration) Time = Anim.Duration;
            Apply();
        }

        public void SetTime(float t) { Time = t; Apply(); }

        void Apply()
        {
            int f = Anim.FrameAt(Anim.loop ? Time : Mathf.Min(Time, Anim.Duration - 0.0001f));
            if (f == Frame) return;
            Frame = f;
            if (renderer && Anim.frames.Length > 0) renderer.sprite = Anim.frames[f];
            OnFrame?.Invoke(f);
        }
    }
}
