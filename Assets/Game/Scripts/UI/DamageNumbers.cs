using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Kitchen
{
    /// <summary>Damage numbers, off by default.</summary>
    public class DamageNumbers : MonoBehaviour
    {
        class N { public Text t; public float life; public Vector2 at; }
        readonly System.Collections.Generic.List<N> _all = new();
        void OnEnable() => Enemy.Damaged += Hit;
        void OnDisable() => Enemy.Damaged -= Hit;
        void Hit(Enemy e, float d)
        {
            if (!GameSettings.DamageNumbers || d < 0.5f) return;
            var n = _all.Find(x => x.life <= 0f);
            if (n == null) { n = new N { t = Ui.Text(transform, "", Vector2.zero, new Vector2(200f, 60f), 34, Ui.Cream, TextAnchor.MiddleCenter, true) }; _all.Add(n); }
            n.life = 0.7f; n.at = e.Center + new Vector2(Random.Range(-0.4f, 0.4f), 0.8f); n.t.text = Mathf.RoundToInt(d).ToString(); n.t.enabled = true;
        }
        void LateUpdate()
        {
            var cam = Camera.main; if (!cam) return;
            foreach (var n in _all)
            {
                if (n.life <= 0f) { if (n.t.enabled) n.t.enabled = false; continue; }
                n.life -= GameTime.RealDelta; n.at.y += GameTime.RealDelta * 1.5f;
                Vector2 v = cam.WorldToViewportPoint(n.at); var size = ((RectTransform)transform).rect.size;
                n.t.rectTransform.anchoredPosition = new Vector2((v.x - 0.5f) * size.x, (v.y - 0.5f) * size.y);
                n.t.color = new Color(1f, 0.96f, 0.88f, Mathf.Clamp01(n.life / 0.3f));
            }
        }
    }
}
