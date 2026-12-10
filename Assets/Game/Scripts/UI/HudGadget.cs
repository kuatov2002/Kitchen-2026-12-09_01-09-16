using UnityEngine;
using UnityEngine.UI;

namespace Kitchen
{
    /// <summary>One gadget slot, bottom left: the picture is dimmed while it cools down and fills back up from below; it hops when
    /// it is ready and shakes its head when pressed too early. No key is ever named.</summary>
    public class HudGadget : MonoBehaviour
    {
        public Player tim;
        public int slot;
        public Image dim, full;
        float _pop, _no; string _id; bool _was = true, _hooked;

        void Update()
        {
            if (!tim) return;
            if (!_hooked) { _hooked = true; tim.GadgetRefused += s => { if (s == slot) _no = 0.3f; }; }
            var u = Utensils.In(slot);
            dim.enabled = full.enabled = u != null;
            if (u == null) { _id = null; return; }
            if (_id != u.id) { _id = u.id; dim.sprite = full.sprite = u.icon; _pop = 0.35f; }
            float left = Utensils.Cooldown(slot);
            full.fillAmount = 1f - left;
            full.color = left > 0f ? new Color(0.62f, 0.56f, 0.6f, 0.9f) : Color.white;      // filling up is not yet ready
            bool ready = left <= 0f;
            if (ready && !_was) { _pop = 0.3f; Sfx.I?.Play("gadget_ready", 0.35f, 1f, 0f); }
            _was = ready;
            _pop = Mathf.Max(0f, _pop - GameTime.RealDelta); _no = Mathf.Max(0f, _no - GameTime.RealDelta);
            float s = 1f + 0.35f * Mathf.Sin(Mathf.Clamp01(_pop / 0.3f) * Mathf.PI);
            transform.localScale = new Vector3(s, s, 1f);
            full.rectTransform.anchoredPosition = dim.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(_no * 60f) * 10f * _no * 3f, 0f);
        }
    }

}
