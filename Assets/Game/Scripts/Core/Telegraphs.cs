using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>A flat danger shape: thin stripe on a platform's top edge, or a translucent vertical column.</summary>
    public class DangerShape
    {
        public GameObject go;
        public SpriteRenderer sr;
        public MaterialPropertyBlock mpb = new();
        public bool active;
        public bool column;
        public float height;
        public Rect rect;          // where it lies in the world (bots read it as a person reads the shape)
        public float progress;     // how far the white core has grown
    }

    /// <summary>Pool of danger shapes drawn by the Kitchen/Danger shader (magenta with a white core).</summary>
    public class Telegraphs : MonoBehaviour
    {
        public static Telegraphs I { get; private set; }
        public Sprite white;
        public Material dangerMaterial;
        public float stripeHeight = 0.22f;   // ~1/8 of Tim's height
        public float columnAlpha = 0.32f;   // blended in linear space: reads as ~48% on screen

        readonly Stack<DangerShape> _free = new();
        public readonly List<DangerShape> active = new();
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int CoreId = Shader.PropertyToID("_Core");
        static readonly int AxisId = Shader.PropertyToID("_CoreAxis");
        static readonly int CoreAlphaId = Shader.PropertyToID("_CoreAlpha");
        static readonly int PulseId = Shader.PropertyToID("_Pulse");
        static readonly int ProgressId = Shader.PropertyToID("_Progress");

        void Awake()
        {
            I = this;
            for (int i = 0; i < 12; i++) _free.Push(Create());
        }

        void OnDestroy() { if (I == this) I = null; }

        DangerShape Create()
        {
            var go = new GameObject("danger");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = white; sr.sharedMaterial = dangerMaterial; sr.drawMode = SpriteDrawMode.Simple;
            go.SetActive(false);
            return new DangerShape { go = go, sr = sr };
        }

        DangerShape Get()
        {
            var d = _free.Count > 0 ? _free.Pop() : Create();
            d.active = true; d.go.SetActive(true); active.Add(d);
            return d;
        }

        /// <summary>Is this point inside a danger shape being shown?</summary>
        public bool DangerAt(Vector2 p) { foreach (var d in active) if (d.active && d.sr && d.sr.bounds.Contains(new Vector3(p.x, p.y, d.sr.bounds.center.z))) return true; return false; }

        public void Release(DangerShape d)
        {
            if (d == null || !d.active) return;
            d.active = false; d.go.transform.rotation = Quaternion.identity; d.go.SetActive(false); active.Remove(d); _free.Push(d);
        }

        /// <summary>Thin stripe along the top edge of a platform from x0 to x1.</summary>
        public DangerShape Stripe(float x0, float x1, float top, Solid on = null)
        {
            Clip(ref x0, ref x1, on);
            var d = Get(); d.column = false;
            Place(d, new Rect(x0, top - 0.03f, x1 - x0, stripeHeight), 26);
            Set(d, 1f, 0.3f, 0f, 1f, 0f);
            return d;
        }

        /// <summary>A mark lies on its platform: not on the room's walls and not on the air past the edge.</summary>
        public static void Clip(ref float x0, ref float x1, Solid on)
        {
            float lo = -1e6f, hi = 1e6f;
            if (Stage.I != null) Stage.I.MarkLimits(x0, x1, out lo, out hi);
            if (on != null) { lo = Mathf.Max(lo, on.rect.xMin); hi = Mathf.Min(hi, on.rect.xMax); }
            x0 = Mathf.Clamp(x0, lo, hi - 0.1f); x1 = Mathf.Clamp(x1, x0 + 0.1f, hi);
        }

        /// <summary>Wide translucent vertical column (35–40% opacity) from y0 up to y1.</summary>
        public DangerShape Column(float x, float width, float y0, float y1)
        {
            var d = Get(); d.column = true;
            float x0 = x - width * 0.5f, x1 = x + width * 0.5f;
            Clip(ref x0, ref x1, null);
            Place(d, new Rect(x0, y0, x1 - x0, y1 - y0), 6);
            Set(d, columnAlpha, 0.08f, 1f, 0.6f, 0f);
            return d;
        }

        public void Place(DangerShape d, Rect r, int order)
        {
            float ppu = white.pixelsPerUnit;
            float sw = white.rect.width / ppu, sh = white.rect.height / ppu;
            d.rect = r; d.progress = 0f;
            d.go.transform.position = new Vector3(r.center.x, r.center.y, 0f);
            d.go.transform.localScale = new Vector3(r.width / sw, r.height / sh, 1f);
            d.sr.sortingOrder = order; d.height = r.height;
        }

        /// <summary>A stripe laid along any line: the way of a dive.</summary>
        public void Line(DangerShape d, Vector2 a, Vector2 b, float width)
        {
            float l = (b - a).magnitude; Place(d, new Rect((a + b) * 0.5f - new Vector2(l * 0.5f, width * 0.5f), new Vector2(l, width)), 26);
            d.go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
            d.rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x) - width, Mathf.Min(a.y, b.y) - width, Mathf.Max(a.x, b.x) + width, Mathf.Max(a.y, b.y) + width);
        }

        public void Set(DangerShape d, float alpha, float core, float axis, float coreAlpha, float pulse, float progress = 0f)
        {
            d.sr.GetPropertyBlock(d.mpb);
            d.mpb.SetFloat(AlphaId, alpha);
            d.mpb.SetFloat(CoreId, core);
            d.mpb.SetFloat(AxisId, axis);
            d.mpb.SetFloat(CoreAlphaId, coreAlpha);
            d.mpb.SetFloat(PulseId, pulse);
            d.mpb.SetFloat(ProgressId, progress); d.progress = progress;
            d.sr.SetPropertyBlock(d.mpb);
        }

        public void Pulse(DangerShape d, float progress)
        {
            if (d == null) return;
            // the shape fills as the windup runs out: from a faint warning to full strength (feel round 1: "the box stays the same until the blow")
            // a zone tall enough to stand in is at most half-opaque: the danger reads, Tim stays visible inside it (feel round 5)
            float a = (d.column ? columnAlpha : d.height > 0.4f ? 0.5f : 1f) * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(progress));
            Set(d, a, d.column ? 0.08f : 0.3f, d.column ? 1f : 0f, d.column ? 0.6f : 1f, progress > 0.85f || progress > Enemy.CommitAt && progress < Enemy.CommitAt + 0.12f ? 1f : 0f, Mathf.Clamp01(progress));
        }

        public void ClearAll()
        {
            for (int i = active.Count - 1; i >= 0; i--) Release(active[i]);
        }
    }
}
