using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>One frame-by-frame animation built by the game-ready importer from a sheet + JSON.</summary>
    public class FrameAnim : ScriptableObject
    {
        public string animName;
        public Sprite[] frames = Array.Empty<Sprite>();
        public int[] frameMs = Array.Empty<int>();
        public bool loop;
        public int hitFrame = -1;
        public Vector2 pivotNorm = new(0.5f, 0f);
        public float worldScale = 1f;
        [Tooltip("Highest drawn point of every frame, units from the pivot (an elite's sprig sits on it)")] public Vector2[] tops = Array.Empty<Vector2>();
        public bool approved;
        public string sourcePath;

        public float Duration
        {
            get { int s = 0; foreach (var m in frameMs) s += m; return s / 1000f; }
        }

        /// <summary>Time (s) at which frame <paramref name="index"/> starts.</summary>
        public float FrameStart(int index)
        {
            int s = 0;
            for (int i = 0; i < index && i < frameMs.Length; i++) s += frameMs[i];
            return s / 1000f;
        }

        public float HitTime => hitFrame >= 0 ? FrameStart(hitFrame) : -1f;

        public int FrameAt(float t)
        {
            if (frames.Length == 0) return 0;
            float d = Duration;
            if (loop && d > 0f) t %= d;
            int acc = 0;
            int ms = Mathf.FloorToInt(t * 1000f + 0.5f);
            for (int i = 0; i < frameMs.Length; i++)
            {
                acc += frameMs[i];
                if (ms < acc) return i;
            }
            return frames.Length - 1;
        }
    }
}
