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
            panel.SetActive(false);
        }

        void Build()
        {
            AddRow(() => "Вернуться в бой", null, Close);
            AddRow(() => "Тряска экрана, вспышки и вибрация: " + (GameSettings.ShakeAndFlash ? "включены" : "выключены"),
                d => GameSettings.ShakeAndFlash = !GameSettings.ShakeAndFlash, () => GameSettings.ShakeAndFlash = !GameSettings.ShakeAndFlash);
            AddRow(() => "Замах врагов длиннее: ×" + GameSettings.TelegraphMult.ToString("0.##"),
                d => GameSettings.TelegraphMult = Step(GameSettings.TelegraphSteps, GameSettings.TelegraphMult, d), () => GameSettings.TelegraphMult = Step(GameSettings.TelegraphSteps, GameSettings.TelegraphMult, 1));
            AddRow(() => "Скорость игры: " + Mathf.RoundToInt(GameSettings.GameSpeed * 100f) + "%",
                d => GameSettings.GameSpeed = Mathf.Clamp(Mathf.Round((GameSettings.GameSpeed + d * 0.05f) * 20f) / 20f, 0.7f, 1f), null);
            AddRow(() => "Получаемый урон: " + Mathf.RoundToInt(GameSettings.DamageTakenMult * 100f) + "%",
                d => GameSettings.DamageTakenMult = Mathf.Clamp(GameSettings.DamageTakenMult + d * 0.25f, 0.25f, 1.5f), null);
            AddRow(() => "«Бонг»: " + (GameSettings.BongToggle ? "нажать, чтобы поднять и опустить" : "держать кнопку"),
                d => GameSettings.BongToggle = !GameSettings.BongToggle, () => GameSettings.BongToggle = !GameSettings.BongToggle);
            AddRow(() => "Режим «Без пригорания»: " + (GameSettings.NoBurn ? "включён, сопротивление урону " + Mathf.RoundToInt(GameSettings.NoBurnResist * 100f) + "%" : "выключен"),
                d => GameSettings.NoBurn = !GameSettings.NoBurn, () => GameSettings.NoBurn = !GameSettings.NoBurn);
            AddRow(() => "Потолок сопротивления «Без пригорания»: " + Mathf.RoundToInt(GameSettings.NoBurnCap * 100f) + "%",
                d => GameSettings.NoBurnCap = Mathf.Clamp(GameSettings.NoBurnCap + d * 0.1f, 0.2f, 0.8f), null);
            AddRow(() => "Начать комнату заново", null, () => { Close(); RoomDirector.I?.Restart(); });
            Refresh();
        }

        static float Step(float[] steps, float v, int d)
        {
            int i = 0;
            for (int k = 0; k < steps.Length; k++) if (Mathf.Abs(steps[k] - v) < 0.01f) i = k;
            i = (i + d + steps.Length) % steps.Length;
            return steps[i];
        }

        void AddRow(System.Func<string> text, System.Action<int> change, System.Action press)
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
            if (TimeManager.I) TimeManager.I.Paused = false;
            GameSettings.Save();
            Sfx.I?.Play("ui_close", 0.6f, 1f, 0f);
        }

        void Activate()
        {
            var r = _rows[_sel];
            if (r.press != null) r.press(); else r.change?.Invoke(1);
            Sfx.I?.Play("ui_click", 0.7f, 1f, 0f);
            Refresh();
        }

        void Update()
        {
            if (tim == null || tim.input == null) return;
            var inp = tim.input;
            if (inp.pause.WasPressedThisFrame()) { if (IsOpen) Close(); else Open(); return; }
            if (!IsOpen) return;
            if (inp.interact.WasPressedThisFrame()) { Close(); return; }
            var m = inp.Move;
            _navCooldown -= GameTime.RealDelta;
            if (m.sqrMagnitude < 0.2f) _navCooldown = 0f;
            if (_navCooldown <= 0f && m.sqrMagnitude >= 0.25f)
            {
                _navCooldown = 0.22f;
                if (Mathf.Abs(m.y) > Mathf.Abs(m.x)) { _sel = (_sel + (m.y < 0 ? 1 : -1) + _rows.Count) % _rows.Count; Sfx.I?.Play("ui_move", 0.5f, 1f, 0f); }
                else if (_rows[_sel].change != null) { _rows[_sel].change(m.x > 0 ? 1 : -1); Sfx.I?.Play("ui_click", 0.6f, 1f, 0f); }
                Refresh();
            }
            if (inp.jump.WasPressedThisFrame()) Activate();
        }
    }
}
