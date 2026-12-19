using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Kitchen
{
    /// <summary>Xbox gamepad button icons drawn in code in the HUD's style: cream body, dark brown 3 px outline,
    /// the face buttons ringed in muted Xbox colours. Used by the controls screen in the pause menu and by the first-run hints.</summary>
    public static class PadIcons
    {
        public static readonly Color Cream = new(1f, 0.957f, 0.878f);
        public static readonly Color Ink = new(0.16f, 0.08f, 0.1f);
        public static readonly Color Green = new(0.42f, 0.66f, 0.3f), Red = new(0.82f, 0.33f, 0.24f),
            Blue = new(0.33f, 0.52f, 0.8f), Yellow = new(0.92f, 0.73f, 0.25f);

        public enum Shape { Face, Trigger, Stick, StickDown, StickUp, Menu, View }

        static readonly Dictionary<string, Sprite> Cache = new();
        static Sprite Get(Shape s, Color c) { string k = s + ColorUtility.ToHtmlStringRGB(c); if (!Cache.TryGetValue(k, out var v) || !v) Cache[k] = v = Make(s, c); return v; }

        /// <summary>The pad button an action sits on now, as a short name ("A", "RT", "UP"…).</summary>
        public static string KeyOf(UnityEngine.InputSystem.InputAction a, bool keys = false)
        {
            var b = a.bindings[keys ? GameInput.KeyBinding(a) : GameInput.PadBinding(a)];
            string p = b.effectivePath; p = p.Substring(p.IndexOf('/') + 1);
            if (keys) return p switch { "leftButton" => "ЛКМ", "rightButton" => "ПКМ", "middleButton" => "СКМ", "space" => "Пробел", "leftShift" => "Shift", "tab" => "Tab", "leftCtrl" => "Ctrl", "leftAlt" => "Alt", _ => p.Length <= 3 ? p.ToUpperInvariant() : char.ToUpperInvariant(p[0]) + p.Substring(1) };
            return p switch
            {
                "buttonSouth" => "A", "buttonEast" => "B", "buttonWest" => "X", "buttonNorth" => "Y", "leftShoulder" => "LB", "rightShoulder" => "RB", "leftTrigger" => "LT", "rightTrigger" => "RT",
                "select" => "VIEW", "start" => "MENU", "dpad/up" => "UP", "dpad/down" => "DOWN", "dpad/left" => "LEFT", "dpad/right" => "RIGHT", "leftStickPress" => "LS", "rightStickPress" => "RS", _ => p
            };
        }

        /// <summary>One drawn button: Xbox colours on the face buttons, letters in ink; a key is a plain cap with its name. Returns its width.</summary>
        public static float Draw(Transform parent, string key, Vector2 pos, float size, bool keys = false)
        {
            if (keys)
            {
                float w = key.Length <= 2 ? size : size * 0.5f + key.Length * size * 0.3f;
                var cap = Ui.Panel(parent, "ui_map_room", pos + new Vector2((w - size) * 0.5f, 0f), new Vector2(w, size), Cream);
                Ui.Text(cap.transform, key, Vector2.zero, new Vector2(w, size), Mathf.RoundToInt(size * 0.44f), Ink);
                return w;
            }
            var (shape, ring, letter) = key switch
            {
                "A" => (Shape.Face, Green, "A"), "B" => (Shape.Face, Red, "B"), "X" => (Shape.Face, Blue, "X"), "Y" => (Shape.Face, Yellow, "Y"),
                "L" => (Shape.Stick, Cream, ""), "down" => (Shape.StickDown, Cream, ""), "up" => (Shape.StickUp, Cream, ""), "MENU" => (Shape.Menu, Cream, ""), "UP" => (Shape.StickUp, Cream, ""), "DOWN" => (Shape.StickDown, Cream, ""),
                "VIEW" => (Shape.View, Cream, ""), _ => (Shape.Trigger, Cream, key)
            };
            var i = Ui.Img(parent, Get(shape, ring), pos, new Vector2(size, size));
            if (letter != "") Ui.Text(i.transform, letter, Vector2.zero, new Vector2(size, size), Mathf.RoundToInt(size * (letter.Length > 1 ? 0.36f : 0.48f)), Ink);
            return size;
        }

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
                    if (shape == Shape.View && (Frame(p - new Vector2(-0.12f, 0.1f)) || Frame(p - new Vector2(0.14f, -0.12f)))) c = Ink;
                    if (shape == Shape.Menu && Mathf.Abs(p.x) < 0.42f && (Mathf.Abs(p.y) < 0.06f || Mathf.Abs(Mathf.Abs(p.y) - 0.24f) < 0.06f)) c = Ink;
                }
                px[y * S + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
        }

        static bool Frame(Vector2 p) { float d = Mathf.Max(Mathf.Abs(p.x) - 0.28f, Mathf.Abs(p.y) - 0.22f); return d < 0f && d > -0.09f; }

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
