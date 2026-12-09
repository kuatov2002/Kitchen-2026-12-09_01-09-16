using UnityEngine;
using UnityEngine.UI;

namespace Kitchen
{
    /// <summary>Plain black fade for the quick room restart (not a cinematic effect; unscaled time).</summary>
    public class ScreenFader : MonoBehaviour
    {
        public Image image;
        float _from, _to, _t, _dur;

        public void FadeOut(float d) { Run(image.color.a, 1f, d); }
        public void FadeIn(float d) { Run(image.color.a, 0f, d); }

        void Run(float from, float to, float d) { _from = from; _to = to; _t = 0f; _dur = Mathf.Max(0.01f, d); enabled = true; }

        void Update()
        {
            _t += GameTime.RealDelta;
            float k = Mathf.Clamp01(_t / _dur);
            var c = image.color; c.a = Mathf.Lerp(_from, _to, k); image.color = c;
            image.raycastTarget = c.a > 0.01f;
            if (k >= 1f) enabled = false;
        }
    }
}
