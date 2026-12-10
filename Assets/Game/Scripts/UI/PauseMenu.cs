using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Kitchen
{
    /// <summary>Pause with combat settings: shake/flashes (+rumble), telegraph length, game speed, damage taken,
    /// hold or toggle for the Bong, "No burning" mode. Driven by the same gameplay input (gamepad and keyboard).</summary>
    public class PauseMenu : MonoBehaviour
    {
        public Player tim;
        public GameObject panel;
        public RectTransform list;
        public Font font;
        public int fontSize = 30;

        class Row { public Text label; public Image bg; public System.Func<string> text; public System.Action<int> change; public System.Action press; }
        readonly List<Row> _rows = new();
        int _sel;
        float _navCooldown;
        public bool IsOpen { get; private set; }

        static readonly Color Cream = new(1f, 0.957f, 0.878f);
        static readonly Color RowBg = new(0.27f, 0.16f, 0.27f, 0.9f);
        static readonly Color RowSel = new(0.54f, 0.33f, 0.24f, 0.95f);

        void Start()
        {
            Build();
            BuildControls();
            panel.SetActive(false);
        }

        // ------------------------------------------------------------------ controls screen
        GameObject _controls;
        Text _bongLabel;
        public bool ControlsOpen => _controls && _controls.activeSelf;

        /// <summary>The gamepad layout (the only place the controls are shown): Xbox buttons drawn in the game's
        /// style, each with what it does in this room.</summary>
        void BuildControls()
        {
            _controls = new GameObject("Controls", typeof(RectTransform));
            _controls.transform.SetParent(panel.transform, false);
            var crt = (RectTransform)_controls.transform;
            crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one; crt.offsetMin = crt.offsetMax = Vector2.zero;
            var bg = new GameObject("bg", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(crt, false);
            var brt = (RectTransform)bg.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f); brt.anchoredPosition = new Vector2(0, -20); brt.sizeDelta = new Vector2(1180, 1010);
            bg.GetComponent<Image>().color = new Color(0.12f, 0.07f, 0.13f, 1f);
            var stick = PadIcons.Make(PadIcons.Shape.Stick, PadIcons.Cream);
            var down = PadIcons.Make(PadIcons.Shape.StickDown, PadIcons.Cream);
            Sprite Face(Color c) => PadIcons.Make(PadIcons.Shape.Face, c);
            var a = Face(PadIcons.Green); var b = Face(PadIcons.Red); var x = Face(PadIcons.Blue); var y = Face(PadIcons.Yellow);
            var upStick = PadIcons.Make(PadIcons.Shape.StickUp, PadIcons.Cream);
            var trig = PadIcons.Make(PadIcons.Shape.Trigger, PadIcons.Cream);
            var menu = PadIcons.Make(PadIcons.Shape.Menu, PadIcons.Cream);
            Label(crt, "Управление", new Vector2(-540, 390), 40, new Color(1f, 0.85f, 0.55f));
            int row = 0;
            void Row(string text, params (Sprite s, string letter)[] icons) => RowJoined("+", text, icons);
            void RowJoined(string join, string text, params (Sprite s, string letter)[] icons)
            {
                float yy = 318 - row * 66;
                float xx = -520;
                for (int i = 0; i < icons.Length; i++)
                {
                    if (i > 0) { Label(crt, join, new Vector2(xx - 6, yy), join.Length > 1 ? 24 : 34, Cream, 60); xx += join.Length > 1 ? 44 : 34; }
                    Icon(crt, icons[i].s, icons[i].letter, new Vector2(xx + 32, yy));
                    xx += 72;
                }
                var t = Label(crt, text, new Vector2(-330, yy), fontSize, Cream, 860);
                if (text.StartsWith("«Бонг»")) _bongLabel = t;
                row++;
            }
            Row("Бег", (stick, "L"));
            Row("Прыжок: держи кнопку — прыгнешь выше", (a, "A"));
            Row("Спрыгнуть с полки", (down, ""), (a, "A"));
            Row("Удар сковородой: жми ещё — серия из трёх", (x, "X"));
            Row("Подброс: лёгкого врага — в воздух", (upStick, ""), (x, "X"));
            Row("«Плюх»: в прыжке удар вниз с пикирования", (down, ""), (x, "X"));
            Row("Ответ: сразу после блока или переката сквозь удар", (x, "X"));
            Row("«Бонг»", (y, "Y"));
            RowJoined("или", "Перекат", (trig, "RT"), (b, "B"));
            Row("Перекус: лечит", (trig, "LT"));
            Row("Пауза", (menu, ""));
            row++;
            Row("Назад", (b, "B"));
            _controls.SetActive(false);
        }

        Text Label(RectTransform parent, string text, Vector2 pos, int size, Color color, float width = 600)
        {
            var go = new GameObject("label", typeof(RectTransform), typeof(Text), typeof(Outline));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(width, 64);
            var t = go.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.color = color; t.alignment = TextAnchor.MiddleLeft; t.fontStyle = FontStyle.Bold; t.text = text;
            go.GetComponent<Outline>().effectColor = new Color(0.16f, 0.08f, 0.1f, 0.9f);
            return t;
        }

        void Icon(RectTransform parent, Sprite sprite, string letter, Vector2 pos)
        {
            var go = new GameObject("icon", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(64, 64);
            go.GetComponent<Image>().sprite = sprite;
            if (string.IsNullOrEmpty(letter)) return;
            var t = new GameObject("letter", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            t.transform.SetParent(rt, false);
            var trt = (RectTransform)t.transform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
            t.font = font; t.fontSize = letter.Length > 1 ? 22 : 30; t.fontStyle = FontStyle.Bold; t.alignment = TextAnchor.MiddleCenter;
            t.color = PadIcons.Ink; t.text = letter;
        }

        void ShowControls()
        {
            if (_bongLabel) _bongLabel.text = GameSettings.BongToggle ? "«Бонг»: нажми — поднять щит, ещё раз — опустить" : "«Бонг»: держи — закрыться сковородой";
            list.gameObject.SetActive(false);
            _controls.SetActive(true);
        }

        void HideControls()
        {
            _controls.SetActive(false);
            list.gameObject.SetActive(true);
            Sfx.I?.Play("ui_close", 0.6f, 1f, 0f);
        }

        void Build()
        {
            AddRow(() => "Вернуться в бой", null, Close);
            AddRow(() => "Управление геймпадом", null, ShowControls);
            AddRow(() => "Тряска экрана и вспышки: " + (GameSettings.ShakeAndFlash ? "включены" : "выключены"),
                d => GameSettings.ShakeAndFlash = !GameSettings.ShakeAndFlash, () => GameSettings.ShakeAndFlash = !GameSettings.ShakeAndFlash);
            AddRow(() => "Вибрация геймпада: " + (GameSettings.Vibration ? "включена" : "выключена"),
                d => GameSettings.Vibration = !GameSettings.Vibration, () => GameSettings.Vibration = !GameSettings.Vibration);
            AddRow(() => "Замах врагов длиннее: ×" + GameSettings.TelegraphMult.ToString("0.##"),
                d => GameSettings.TelegraphMult = Step(GameSettings.TelegraphSteps, GameSettings.TelegraphMult, d));
            AddRow(() => "Скорость игры: " + Mathf.RoundToInt(GameSettings.GameSpeed * 100f) + "%",
                d => GameSettings.GameSpeed = Mathf.Clamp(Mathf.Round((GameSettings.GameSpeed + d * 0.05f) * 20f) / 20f, 0.7f, 1f));
            AddRow(() => "Получаемый урон: " + Mathf.RoundToInt(GameSettings.DamageTakenMult * 100f) + "%",
                d => GameSettings.DamageTakenMult = Mathf.Clamp(GameSettings.DamageTakenMult + d * 0.25f, 0.25f, 1.5f));
            AddRow(() => "«Бонг», блок сковородой: " + (GameSettings.BongToggle ? "нажать, чтобы поднять и опустить" : "держать кнопку"),
                d => GameSettings.BongToggle = !GameSettings.BongToggle, () => GameSettings.BongToggle = !GameSettings.BongToggle);
            AddRow(() => "«Без пригорания»: " + (GameSettings.NoBurn ? "урон меньше на " + Mathf.RoundToInt(GameSettings.NoBurnResist * 100f) + "%, после каждой смерти — ещё на 2%" : "выключено (убавит урон на " + Mathf.RoundToInt(GameSettings.NoBurnStart * 100f) + "%)"),
                d => GameSettings.NoBurn = !GameSettings.NoBurn, () => GameSettings.NoBurn = !GameSettings.NoBurn);
            AddRow(() => "«Без пригорания» уменьшает урон не больше чем на " + Mathf.RoundToInt(GameSettings.NoBurnCap * 100f) + "%",
                d => GameSettings.NoBurnCap = Mathf.Clamp(GameSettings.NoBurnCap + d * 0.1f, 0.2f, 0.8f));
            AddRow(() => "Начать комнату заново", null, () => { Close(); RoomDirector.I?.Restart(); });
            Refresh();
        }

        static float Step(float[] steps, float v, int d)
        {
            int i = 0;
            for (int k = 0; k < steps.Length; k++) if (Mathf.Abs(steps[k] - v) < 0.01f) i = k;
            i = Mathf.Clamp(i + d, 0, steps.Length - 1);
            return steps[i];
        }

        void AddRow(System.Func<string> text, System.Action<int> change, System.Action press = null)
        {
            var go = new GameObject("row", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(list, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(1100, 58);
            var bg = go.GetComponent<Image>(); bg.color = RowBg;
            var tgo = new GameObject("text", typeof(RectTransform), typeof(Text), typeof(Outline));
            tgo.transform.SetParent(go.transform, false);
            var trt = (RectTransform)tgo.transform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = new Vector2(24, 0); trt.offsetMax = new Vector2(-24, 0);
            var t = tgo.GetComponent<Text>();
            t.font = font; t.fontSize = fontSize; t.color = Cream; t.alignment = TextAnchor.MiddleLeft; t.fontStyle = FontStyle.Bold;
            var ol = tgo.GetComponent<Outline>(); ol.effectColor = new Color(0.16f, 0.08f, 0.1f, 0.9f); ol.effectDistance = new Vector2(2, -2);
            int index = _rows.Count;
            var row = new Row { label = t, bg = bg, text = text, change = change, press = press };
            var btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => { _sel = index; Activate(); });
            _rows.Add(row);
        }

        void Refresh()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                _rows[i].label.text = _rows[i].text();
                _rows[i].bg.color = i == _sel ? RowSel : RowBg;
            }
        }

        public void Open()
        {
            IsOpen = true; panel.SetActive(true); _sel = 0;
            if (TimeManager.I) TimeManager.I.Paused = true;
            AudioListener.pause = false;
            Sfx.I?.Play("ui_open", 0.6f, 1f, 0f);
            Refresh();
        }

        public void Close()
        {
            IsOpen = false; panel.SetActive(false);
            if (ControlsOpen) { _controls.SetActive(false); list.gameObject.SetActive(true); }
            if (TimeManager.I) TimeManager.I.Paused = false;
            GameSettings.Save();
            Sfx.I?.Play("ui_close", 0.6f, 1f, 0f);
        }

        /// <summary>Steps a value row; the click sounds only when the value really moved.</summary>
        bool Change(Row r, int d)
        {
            string before = r.text();
            r.change(d);
            if (r.text() == before) return false;
            Sfx.I?.Play("ui_click", 0.6f, 1f, 0f);
            Refresh();
            return true;
        }

        void Activate()
        {
            var r = _rows[_sel];
            if (r.press != null) { r.press(); Sfx.I?.Play("ui_click", 0.7f, 1f, 0f); Refresh(); return; }
            // a value row: A steps up and, at the end of the range, starts over; left and right stop at the ends
            if (!Change(r, 1)) { string before; do { before = r.text(); r.change(-1); } while (r.text() != before); Sfx.I?.Play("ui_click", 0.7f, 1f, 0f); Refresh(); }
        }

        void Update()
        {
            if (tim == null || tim.input == null) return;
            var inp = tim.input;
            if (inp.pause.WasPressedThisFrame()) { if (IsOpen) Close(); else Open(); return; }
            if (!IsOpen) return;
            if (ControlsOpen)
            {
                if (inp.interact.WasPressedThisFrame() || inp.jump.WasPressedThisFrame()) HideControls();
                return;
            }
            if (inp.interact.WasPressedThisFrame()) { Close(); return; }
            var m = inp.menuDpad.ReadValue<Vector2>();
            if (m.sqrMagnitude < 0.2f) m = inp.Move;
            _navCooldown -= GameTime.RealDelta;
            if (m.sqrMagnitude < 0.2f || inp.menuDpad.WasPressedThisFrame()) _navCooldown = 0f;   // a fresh d-pad press never waits for the stick's repeat
            if (_navCooldown <= 0f && m.sqrMagnitude >= 0.25f)
            {
                _navCooldown = 0.22f;
                if (Mathf.Abs(m.y) > Mathf.Abs(m.x)) { _sel = Mathf.Clamp(_sel + (m.y < 0 ? 1 : -1), 0, _rows.Count - 1);   // no wrap: "restart" is not one press above "back to the fight"
                    Sfx.I?.Play("ui_move", 0.5f, 1f, 0f); }
                else if (_rows[_sel].change != null) Change(_rows[_sel], m.x > 0 ? 1 : -1);
                Refresh();
            }
            if (inp.jump.WasPressedThisFrame()) Activate();
        }
    }
}
