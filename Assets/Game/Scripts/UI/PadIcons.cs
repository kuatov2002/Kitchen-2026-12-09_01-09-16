using UnityEngine;

namespace Kitchen
{
    /// <summary>Xbox gamepad button icons drawn in code in the HUD's style: cream body, dark brown 3 px outline,
    /// the face buttons ringed in muted Xbox colours. Used only by the controls screen in the pause menu.</summary>
    public static class PadIcons
    {
        public static readonly Color Cream = new(1f, 0.957f, 0.878f);
        public static readonly Color Ink = new(0.16f, 0.08f, 0.1f);
        public static readonly Color Green = new(0.42f, 0.66f, 0.3f), Red = new(0.82f, 0.33f, 0.24f),
            Blue = new(0.33f, 0.52f, 0.8f), Yellow = new(0.92f, 0.73f, 0.25f);

        public enum Shape { Face, Trigger, Stick, StickDown, StickUp, Menu }

        const int S = 128;

        public static Sprite Make(Shape shape, Color ring)
        {
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                Vector2 p = new((x + 0.5f) / S * 2f - 1f, (y + 0.5f) / S * 2f - 1f);
                float d = Dist(shape, p);
                const float outline = 0.094f;   // 3 px on screen at the icon's 64 px size
                Color c;
                if (d > 0f) c = new Color(Ink.r, Ink.g, Ink.b, Mathf.Clamp01(1f - d * S * 0.5f));   // anti-aliased rim
                else if (d > -outline) c = Ink;
                else
                {
                    c = Cream;
                    if (shape == Shape.Face && d > -0.26f) c = ring;          // coloured ring like the real pad
                    if (shape == Shape.Stick && Mathf.Abs(p.magnitude - 0.48f) < 0.06f) c = Ink;   // the stick's cap
                    if (shape == Shape.StickDown || shape == Shape.StickUp)
                    {
                        if (shape == Shape.StickUp) p.y = -p.y;
                        // a solid arrow pointing down (or up)
                        bool shaft = Mathf.Abs(p.x) < 0.13f && p.y > -0.1f && p.y < 0.55f;
                        bool head = p.y <= -0.02f && p.y > -0.58f && Mathf.Abs(p.x) < (p.y + 0.58f) * 0.8f;
                        if (shaft || head) c = Ink;
                    }
                    if (shape == Shape.Menu && Mathf.Abs(p.x) < 0.42f && (Mathf.Abs(p.y) < 0.06f || Mathf.Abs(Mathf.Abs(p.y) - 0.24f) < 0.06f)) c = Ink;
                }
                px[y * S + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
        }

        static float Dist(Shape shape, Vector2 p)
        {
            switch (shape)
            {
                case Shape.Trigger:
                    // taller, rounded more at the top
                    return RoundBox(p - new Vector2(0f, 0.02f), new Vector2(0.62f, 0.86f), p.y > 0f ? 0.55f : 0.2f);
                default: return p.magnitude - 0.88f;
            }
        }

        static float RoundBox(Vector2 p, Vector2 half, float r)
        {
            Vector2 q = new(Mathf.Abs(p.x) - half.x + r, Mathf.Abs(p.y) - half.y + r);
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
        }
    }
}
