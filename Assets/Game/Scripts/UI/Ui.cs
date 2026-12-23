using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Kitchen
{
    /// <summary>Small factory for the screens: cream paper, dark brown ink, drawn icons, one font. Sizes are for 1920x1080.</summary>
    public static class Ui
    {
        public static readonly Color Cream = new(1f, 0.957f, 0.878f), Ink = new(0.25f, 0.13f, 0.12f), Dark = new(0.12f, 0.07f, 0.13f, 0.88f),
            Gold = new(1f, 0.85f, 0.55f), Wood = new(0.45f, 0.27f, 0.2f), WoodLight = new(0.66f, 0.42f, 0.28f), Grey = new(0.62f, 0.55f, 0.52f);

        public static Transform Root;       // the canvas
        public static Font Font => Content.I && Content.I.font ? Content.I.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static RectTransform Box(Transform parent, string name, Vector2 pos, Vector2 size, Vector2? anchor = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Fill(Transform parent, string name)
        {
            var rt = Box(parent, name, Vector2.zero, Vector2.zero);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Img(Transform parent, Sprite s, Vector2 pos, Vector2 size, Color? tint = null, bool keep = true)
        {
            var rt = Box(parent, s ? s.name : "image", pos, size);
            var i = rt.gameObject.AddComponent<Image>();
            i.sprite = s; i.color = tint ?? Color.white; i.raycastTarget = false; i.preserveAspect = keep;
            return i;
        }

        /// <summary>A framed sheet: nine-sliced drawing when there is one, a plain outlined box otherwise.</summary>
        public static Image Panel(Transform parent, string sprite, Vector2 pos, Vector2 size, Color? tint = null)
        {
            var i = Img(parent, Content.Spr(sprite), pos, size, tint, false);
            i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 1f;
            return i;
        }

        public static Text Text(Transform parent, string text, Vector2 pos, Vector2 size, int fontSize, Color color, TextAnchor align = TextAnchor.MiddleCenter, bool outline = false)
        {
            var rt = Box(parent, "text", pos, size);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font; t.fontSize = fontSize; t.color = color; t.alignment = align; t.fontStyle = FontStyle.Bold; t.text = text; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            if (outline) { var o = rt.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0.16f, 0.08f, 0.1f, 0.95f); o.effectDistance = new Vector2(2f, -2f); }
            return t;
        }

        /// <summary>The text shrinks until it fits its box: a long line never runs over its neighbour.</summary>
        public static Text Fit(Text t) { t.resizeTextForBestFit = true; t.resizeTextMinSize = 14; t.resizeTextMaxSize = t.fontSize; t.verticalOverflow = VerticalWrapMode.Truncate; return t; }

        /// <summary>An icon with a number beside it: a price, a stock.</summary>
        public static (Image icon, Text text) Tally(Transform parent, string icon, string text, Vector2 pos, float size = 56f, Color? color = null)
        {
            var i = Img(parent, Content.Spr(icon), pos, new Vector2(size, size));
            var t = Text(parent, text, pos + new Vector2(size * 0.5f + 110f, 0f), new Vector2(200f, size), Mathf.RoundToInt(size * 0.62f), color ?? Cream, TextAnchor.MiddleLeft, true);
            return (i, t);
        }

        public static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject); }

        public static readonly Color[] CuisineColor =
        {
            new(0.82f, 0.25f, 0.2f), new(0.13f, 0.56f, 0.55f), new(0.93f, 0.68f, 0.16f), new(0.45f, 0.62f, 0.25f), new(0.86f, 0.93f, 0.97f),
            new(0.39f, 0.55f, 0.92f), new(0.45f, 0.29f, 0.18f), new(0.85f, 0.5f, 0.2f)      // cornflower cheese, coffee brown, crust orange
        };
        /// <summary>A seasoning and a sharpening belong to no cuisine: a warm grey and a steel frame of their own.</summary>
        public static Color FrameColor(DishData d) => d.seasoning ? new Color(0.76f, 0.68f, 0.52f) : d.sharpen != "" ? new Color(0.58f, 0.63f, 0.68f) : CuisineColor[(int)d.cuisine];
        public static string FrameIcon(DishData d) => d.seasoning ? "cuisine_seasoning" : d.sharpen != "" ? "cuisine_sharpen" : CuisineIcon[(int)d.cuisine];
        public static readonly string[] CuisineIcon = { "cuisine_spicy", "cuisine_sea", "cuisine_sweet", "cuisine_ferment", "cuisine_ice", "cuisine_cheese", "cuisine_coffee", "cuisine_bakery" };
    }

    /// <summary>A screen over the stopped game. One at a time is on top and gets the input; closing it gives the world back.</summary>
    public abstract class Modal : MonoBehaviour
    {
        static readonly List<Modal> Stack = new();
        public static Modal Top => Stack.Count > 0 ? Stack[^1] : null;
        public static bool Any => Stack.Count > 0;
        protected RectTransform root;
        protected static GameInput Inp => Game.I ? Game.I.tim.input : Combat.Player ? Combat.Player.input : null;
        int _openedFrame;
        static float _deafUntil = -9f;
        /// <summary>Something is about to open by itself: the press that was under way belongs to the fight, not to the menu.</summary>
        /// <summary>When the last screen went away: the press that closed it does not open it again.</summary>
        public static float ClosedAt { get; private set; } = -9f;
        public static void Deafen(float seconds) => _deafUntil = GameTime.RealNow + seconds;
        float _nav; bool _ready;
        /// <summary>This step is a press of its own, not the repeat of a held stick: only such a step goes round the end of a list.</summary>
        protected bool Fresh { get; private set; }

        public static T Open<T>(Action<T> setup = null) where T : Modal
        {
            var rt = Ui.Fill(Ui.Root, typeof(T).Name);
            var m = rt.gameObject.AddComponent<T>();
            m.root = rt;
            if (Top) Top.OnCovered(true); else CombatLog.Add("ui", "open " + typeof(T).Name);
            Stack.Add(m);
            m._openedFrame = Time.frameCount;
            if (TimeManager.I) TimeManager.I.Paused = true;
            setup?.Invoke(m);
            m.Build();
            return m;
        }

        protected abstract void Build();
        protected abstract void OnInput();
        protected virtual void OnCovered(bool covered) { root.gameObject.SetActive(!covered); }
        protected virtual void OnClosed() { }
        protected virtual bool StopsWorld => true;

        protected void Dim(float a = 0.72f) { var i = Ui.Img(root, null, Vector2.zero, Vector2.zero, new Color(0.08f, 0.045f, 0.09f, a), false); var r = i.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

        public void Close(bool sound = true)
        {
            if (!Stack.Remove(this)) return;
            if (sound) Sfx.I?.Play("ui_close", 0.6f, 1f, 0f);
            if (Top) { Top.OnCovered(false); Top._openedFrame = Time.frameCount; }
            else { if (TimeManager.I) TimeManager.I.Paused = false; CombatLog.Add("ui", "close"); ClosedAt = GameTime.RealNow; }
            Destroy(gameObject);
            OnClosed();
        }

        public static void CloseAll() { if (Stack.Count > 0) CombatLog.Add("ui", "close"); while (Stack.Count > 0) { var m = Stack[^1]; Stack.RemoveAt(Stack.Count - 1); if (m) Destroy(m.gameObject); } if (TimeManager.I) TimeManager.I.Paused = false; }
        public static void ResetStatics() { Stack.Clear(); _deafUntil = ClosedAt = -9f; }

        void Update()
        {
            OnFrame();
            if (Top != this || Time.frameCount == _openedFrame || GameTime.RealNow < _deafUntil || Inp == null || Game.I && Game.I.Busy) return;   // the press that opened it is not its first input
            OnInput();
        }

        protected virtual void OnFrame() { }

        protected bool Yes => Inp.yes.WasPressedThisFrame();
        protected bool No => Inp.no.WasPressedThisFrame();

        /// <summary>One step of the selection from the stick or the d-pad, with a repeat while it is held.</summary>
        protected Vector2Int Step()
        {
            var m = Inp.menuDpad.ReadValue<Vector2>();
            if (m.sqrMagnitude < 0.2f) m = Inp.Move;
            _nav -= GameTime.RealDelta;
            // a stick still held from the run belongs to the run: the list waits until it is let go
            if (m.sqrMagnitude < 0.2f || Inp.menuDpad.WasPressedThisFrame()) { _nav = 0f; _ready = Fresh = true; }
            if (!_ready || _nav > 0f || m.sqrMagnitude < 0.25f) return Vector2Int.zero;
            Fresh = _nav == 0f; _nav = 0.22f;
            return Mathf.Abs(m.y) > Mathf.Abs(m.x) ? new Vector2Int(0, m.y > 0 ? 1 : -1) : new Vector2Int(m.x > 0 ? 1 : -1, 0);
        }

        protected static void Tick() => Sfx.I?.Play("ui_move", 0.5f, 1f, 0f);
        protected static void Click() => Sfx.I?.Play("ui_click", 0.7f, 1f, 0f);
        protected static void Refuse() => Sfx.I?.Play("ui_refuse", 0.7f, 1f, 0f);
    }

    /// <summary>A column of rows: the pause, the settings, the shop, the storeroom. A row can show an icon, a price and a line about itself.</summary>
    public class ListScreen : Modal
    {
        public class Row
        {
            public Func<string> text; public Func<string> note; public Func<string> icon; public Func<List<(string icon, int n, bool ok)>> price;
            public Action press; public Action<int> change; public Func<bool> dim;
            internal Image bg, pic; internal Text label; internal RectTransform tags;
        }

        public string title = "";
        public readonly List<Row> rows = new();
        public Func<List<(string icon, string text)>> stock;       // what Tim has, top right
        public Action onBack;
        public float width = 1120f;
        public string portrait = "";
        public string why = "";      // what a press on a row that only tells about itself answers
        public Row Selected => rows.Count > 0 ? rows[Mathf.Clamp(_sel, 0, rows.Count - 1)] : null;
        int _sel, _first;
        Text _note; RectTransform _list, _stock; float _sayT = -9f; int _saySel;
        /// <summary>Why the row refused: stands in the line below for a moment.</summary>
        public void Say(string why) { _note.text = why; _sayT = GameTime.RealNow + 1.5f; _saySel = _sel; }
        float RowH => rows.Count > 9 ? 64f : 74f;
        int Visible => Mathf.Min(rows.Count, 9);

        public ListScreen Add(Func<string> text, Action press = null, Action<int> change = null, Func<string> note = null, Func<string> icon = null, Func<List<(string, int, bool)>> price = null, Func<bool> dim = null)
        { rows.Add(new Row { text = text, press = press, change = change, note = note, icon = icon, price = price, dim = dim }); return this; }

        protected override void Build()
        {
            Dim(0.8f);
            if (title != "") Ui.Text(root, title, new Vector2(0f, 440f), new Vector2(width, 70f), 42, Ui.Gold, TextAnchor.MiddleLeft, true);
            _list = Ui.Box(root, "list", Vector2.zero, new Vector2(width, 800f));
            _stock = Ui.Box(root, "stock", new Vector2(0f, 0f), Vector2.zero);
            _note = Ui.Text(root, "", new Vector2(0f, -430f), new Vector2(width + 100f, 90f), 30, Ui.Cream, TextAnchor.MiddleCenter, true);
            Rebuild();
            Sfx.I?.Play("ui_open", 0.6f, 1f, 0f);
        }

        public void Rebuild()
        {
            Ui.Clear(_list);
            for (int i = 0; i < rows.Count; i++) { rows[i].bg = null; }
            _sel = Mathf.Clamp(_sel, 0, Mathf.Max(0, rows.Count - 1));
            _first = Mathf.Clamp(_first, Mathf.Max(0, _sel - Visible + 1), Mathf.Min(_sel, Mathf.Max(0, rows.Count - Visible)));
            for (int k = 0; k < Visible; k++)
            {
                var r = rows[_first + k];
                r.bg = Ui.Panel(_list, "ui_row", new Vector2(0f, 340f - k * RowH), new Vector2(width, RowH - 8f));
                bool pic = r.icon != null && Content.Spr(r.icon());
                if (pic) r.pic = Ui.Img(r.bg.transform, Content.Spr(r.icon()), new Vector2(-width * 0.5f + 46f, 0f), new Vector2(RowH - 14f, RowH - 14f));
                r.label = Ui.Text(r.bg.transform, "", new Vector2(pic ? 40f : 0f, 0f), new Vector2(width - (pic ? 130f : 50f), RowH), 30, Ui.Cream, TextAnchor.MiddleLeft, true);
                r.tags = Ui.Box(r.bg.transform, "price", new Vector2(width * 0.5f - 30f, 0f), Vector2.zero);
            }
            // more rows beyond the edge peek out, dim: the list goes on
            foreach (var (i, y) in new[] { (_first - 1, 340f + RowH), (_first + Visible, 340f - Visible * RowH) })
            {
                if (i < 0 || i >= rows.Count) continue;
                var p = Ui.Panel(_list, "ui_row", new Vector2(0f, y), new Vector2(width * 0.97f, RowH - 10f), new Color(0.3f, 0.19f, 0.27f, 0.35f));
                Ui.Text(p.transform, rows[i].text(), Vector2.zero, new Vector2(width - 90f, RowH), 26, new Color(1f, 0.957f, 0.878f, 0.35f), TextAnchor.MiddleLeft);
            }
            Refresh();
        }

        public void Refresh()
        {
            foreach (var r in rows)
            {
                if (!r.bg) continue;
                bool on = rows[_sel] == r, dim = r.dim != null && r.dim();
                r.label.text = r.text();
                r.label.color = dim ? Ui.Grey : Ui.Cream;
                r.bg.color = on ? new Color(0.72f, 0.45f, 0.3f) : new Color(0.36f, 0.22f, 0.3f, 0.95f);
                r.bg.rectTransform.localScale = on ? Vector3.one * 1.015f : Vector3.one;
                Ui.Clear(r.tags);
                if (r.price == null) continue;
                float x = 0f;
                foreach (var (icon, n, ok) in r.price())
                {
                    Ui.Text(r.tags, n.ToString(), new Vector2(x - 30f, 0f), new Vector2(60f, 60f), 30, ok ? Ui.Cream : new Color(0.95f, 0.5f, 0.42f), TextAnchor.MiddleRight, true);
                    Ui.Img(r.tags, Content.Spr(icon), new Vector2(x - 88f, 0f), new Vector2(46f, 46f));
                    x -= 130f;
                }
            }
            if (GameTime.RealNow >= _sayT || _sel != _saySel) _note.text = rows.Count > 0 && rows[_sel].note != null ? rows[_sel].note() : "";
            Ui.Clear(_stock);
            if (stock == null) return;
            float sx = width * 0.5f - 130f;
            foreach (var (icon, text) in stock()) { Ui.Tally(_stock, icon, text, new Vector2(sx, 440f), 52f); sx -= 150f; }
        }

        protected override void OnInput()
        {
            if (Inp.pause.WasPressedThisFrame() || No) { Back(); return; }
            var s = Step();
            if (s.y != 0 && rows.Count > 0)
            {
                int to = Fresh ? (_sel - s.y + rows.Count) % rows.Count : Mathf.Clamp(_sel - s.y, 0, rows.Count - 1);
                if (to != _sel) { _sel = to; Tick(); if (_sel < _first || _sel >= _first + Visible) Rebuild(); else Refresh(); }
            }
            else if (s.x != 0 && rows.Count > 0 && rows[_sel].change != null) Change(s.x);
            if (Yes && rows.Count > 0)
            {
                var r = rows[_sel];
                if (r.press == null && why != "") { Refuse(); Say(why); }
                else if (r.press != null) { Click(); r.press(); if (this && Top == this) Refresh(); }
                else if (r.change != null && !Change(1)) { string b; do { b = r.text(); r.change(-1); } while (r.text() != b); Click(); Refresh(); }   // the end of the range: A starts over
            }
        }

        bool Change(int d)
        {
            var r = rows[_sel]; string before = r.text();
            r.change(d);
            if (r.text() == before) return false;
            Click(); Refresh(); return true;
        }

        void Back() { var b = onBack; Close(); b?.Invoke(); }
    }

    /// <summary>A question about one thing: a picture, a line, two or three answers.</summary>
    public class AskScreen : Modal
    {
        public string icon = "", text = "", head = "";
        public readonly List<(string label, Action act)> answers = new();
        public int safe;                       // what B means
        int _sel; readonly List<Image> _b = new();
        protected override void Build()
        {
            Dim(0.6f);
            var p = Ui.Panel(root, "ui_paper", new Vector2(0f, 60f), new Vector2(980f, 420f));
            if (icon != "") Ui.Img(p.transform, Content.Spr(icon), new Vector2(-340f, 20f), new Vector2(230f, 230f));
            if (head != "") Ui.Text(p.transform, head, new Vector2(120f, 120f), new Vector2(620f, 60f), 38, Ui.Ink, TextAnchor.MiddleLeft);
            Ui.Text(p.transform, text, new Vector2(120f, head != "" ? -20f : 20f), new Vector2(620f, 260f), 32, Ui.Ink, TextAnchor.MiddleLeft);
            float w = answers.Count > 2 ? 400f : 460f;
            for (int i = 0; i < answers.Count; i++)
            {
                var b = Ui.Panel(root, "ui_row", new Vector2((i - (answers.Count - 1) * 0.5f) * (w + 24f), -230f), new Vector2(w, 84f));
                Ui.Text(b.transform, answers[i].label, Vector2.zero, new Vector2(w - 30f, 80f), 30, Ui.Cream, TextAnchor.MiddleCenter, true);
                _b.Add(b);
            }
            Paint();
            Sfx.I?.Play("ui_open", 0.6f, 1f, 0f);
        }
        void Paint() { for (int i = 0; i < _b.Count; i++) _b[i].color = i == _sel ? new Color(0.72f, 0.45f, 0.3f) : new Color(0.36f, 0.22f, 0.3f, 0.95f); }
        protected override void OnInput()
        {
            var s = Step();
            if (s.x != 0) { int to = Mathf.Clamp(_sel + s.x, 0, answers.Count - 1); if (to != _sel) { _sel = to; Tick(); Paint(); } }
            if (Yes) { var a = answers[_sel].act; Click(); Close(false); a?.Invoke(); }
            else if (No || Inp.pause.WasPressedThisFrame()) { var a = answers[safe].act; Close(); a?.Invoke(); }
        }
    }
}
