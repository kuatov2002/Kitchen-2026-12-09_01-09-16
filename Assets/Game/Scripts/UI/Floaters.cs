using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Kitchen
{
    /// <summary>A small picture that hops up and fades: what was just gained.</summary>
    public class Floaters : MonoBehaviour
    {
        class F { public GameObject go; public SpriteRenderer sr; public float t, alpha; public Vector2 at; }
        static Floaters _i; readonly List<F> _all = new();
        void Awake() { _i = this; }
        /// <summary><paramref name="alpha"/> below 1 places the picture exactly there, as one of a row: filled seals and empty ones.</summary>
        public static void Show(Sprite s, Vector2 at, float alpha = -1f, float size = 0.9f)
        {
            if (!_i || !s) return;
            var f = _i._all.Find(x => x.t > 1.2f);
            if (f == null)
            {
                f = new F { go = new GameObject("floater") }; f.go.transform.SetParent(_i.transform, false);
                f.sr = f.go.AddComponent<SpriteRenderer>(); f.sr.sortingOrder = 60; _i._all.Add(f);
            }
            if (alpha < 0f) foreach (var o in _i._all) if (o != f && o.t < 0.5f) at.x += 0.8f;      // two gains side by side, not one over the other
            f.sr.sprite = s; f.t = size > 1f ? -0.9f : 0f; f.at = at;      // a big one, a dish or a gadget, stays to be recognised
            f.alpha = alpha < 0f ? 1f : alpha; f.go.SetActive(true);
            f.go.transform.localScale = Vector3.one * (size / Mathf.Max(0.1f, s.bounds.size.y));
        }
        void Update()
        {
            foreach (var f in _all)
            {
                if (f.t > 1.2f) { if (f.go.activeSelf) f.go.SetActive(false); continue; }
                f.t += GameTime.RealDelta;
                f.go.transform.position = f.at + new Vector2(0f, 0.7f * (1f - Mathf.Exp(-5f * Mathf.Max(0f, f.t))));
                f.sr.color = new Color(1f, 1f, 1f, f.alpha * Mathf.Clamp01((1.2f - f.t) / 0.35f));
            }
        }
    }
}
