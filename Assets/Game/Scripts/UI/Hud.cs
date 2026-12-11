using UnityEngine;
using UnityEngine.UI;

namespace Kitchen
{
    /// <summary>Top-left HUD: wooden ladle with a solid strip of orange soup (health, animates smoothly) and the
    /// snack baskets. No numbers, no text, no button prompts.</summary>
    public class Hud : MonoBehaviour
    {
        public Player tim;
        public RectTransform ladle;
        public Image soupFill;
        public Image[] baskets;
        public Image filling;
        public static Hud I { get; private set; }
        public RectTransform bossBar; public Image bossFill;
        [System.NonSerialized] public Boss boss; float _bossShown = 1f, _bossIn;
        void Awake() => I = this;
        void OnDestroy() { if (I == this) I = null; }
        public Image chip;                        // pale soup just lost: stays a moment, then drains after the real level
        public Sprite basketFull, basketEmpty;
        public HudGadget[] gadgets = System.Array.Empty<HudGadget>();
        public GameObject body;                   // everything but the menus
        public Text hpText;
        public float fillMin = 0.15f, fillMax = 1f;   // the groove's ends within the picture; the bowl's rim hides the last of the soup
        public void Show(bool on) { if (!on && bossBar) { boss = null; _bossIn = 0f; bossBar.gameObject.SetActive(false); } if (body) body.SetActive(on); _lastHp = -1f; _lastSnacks = -1; }
        public Color soup = Color.white;
        public float smoothTime = 0.25f;

        float _shown = 1f, _vel, _shakeT, _flashT;
        float _lastHp = -1f;
        int _lastSnacks = -1;
        Vector2 _ladleBase;
        Vector3 _ladleScale;
        float _hungryT, _chip = 1f, _chipT, _noSnackT;
        /// <summary>The food button with nothing left: the empty baskets shake and blush.</summary>
        public void NoSnack() { _noSnackT = 0.7f; for (int i = 0; i < Mathf.Min(baskets.Length, 2); i++) _pop[i] = 0.25f; }
        readonly float[] _pop = new float[8];

        CanvasGroup _group;
        public float ShownFill => _shown;

        void Start() { if (body && !(_group = GetComponent<CanvasGroup>())) _group = gameObject.AddComponent<CanvasGroup>(); _ladleBase = ladle.anchoredPosition; _ladleScale = ladle.localScale; _lastHp = tim ? tim.hp : -1f; }

        /// <summary>The wooden board at the bottom: rises when the fight begins, sinks when the boss has popped.</summary>
        void BossBar()
        {
            if (!bossBar) return;
            bool on = boss && boss.gameObject.activeSelf && boss.Awake0 && !boss.dead && boss is not King { Waiting: true } && !(Modal.Top && Modal.Top is not CampfireScreen);
            _bossIn = Mathf.MoveTowards(_bossIn, on ? 1f : 0f, GameTime.RealDelta * 3f);
            bossBar.gameObject.SetActive(_bossIn > 0f);
            if (_bossIn <= 0f) { _bossShown = 1f; return; }
            bossBar.anchoredPosition = new Vector2(bossBar.anchoredPosition.x, Mathf.Lerp(-90f, 62f, 1f - (1f - _bossIn) * (1f - _bossIn)));
            _bossShown = Mathf.MoveTowards(_bossShown, boss ? Mathf.Clamp01(boss.hp / boss.MaxHp) : 0f, GameTime.RealDelta * 0.6f);
            bossFill.fillAmount = _bossShown;
        }

        void Update()
        {
            if (!tim || FeelSettings.I == null) return;
            BossBar();
            if (_group) _group.alpha = Modal.Top && !(Modal.Top is CampfireScreen) ? 0f : 1f;      // a menu has the screen to itself
            float target = Mathf.Clamp01(tim.hp / tim.MaxHp);
            if (hpText) { hpText.enabled = GameSettings.HpNumbers; if (hpText.enabled) hpText.text = Mathf.CeilToInt(tim.hp) + "/" + Mathf.RoundToInt(tim.MaxHp); }
            if (_lastHp >= 0f && tim.hp < _lastHp - 0.01f) { _shakeT = 0.3f; _flashT = 0.2f; }
            if (_lastHp > 0f && tim.hp > _lastHp + 0.01f && tim.state != Player.State.Dead) _shakeT = -0.25f;
            _lastHp = tim.hp;
            _shown = Mathf.SmoothDamp(_shown, target, ref _vel, smoothTime, Mathf.Infinity, GameTime.RealDelta);
            soupFill.fillAmount = _shown <= 0.002f ? 0f : Mathf.Lerp(fillMin, fillMax, _shown);   // some soup always shows while Tim lives
            if (chip)
            {
                if (_shown < _chip - 0.001f) { _chipT += GameTime.RealDelta; if (_chipT > 0.45f) _chip = Mathf.Max(_shown, _chip - 0.5f * GameTime.RealDelta); }
                else { _chip = _shown; _chipT = 0f; }
                chip.fillAmount = _chip <= 0.002f ? 0f : Mathf.Lerp(fillMin, fillMax, _chip);
            }
            // the soup that is left flashes when Tim is hit, never as pale as what was spilled: a full ladle must not look empty
            if (_flashT > 0f && GameSettings.ShakeAndFlash) { _flashT -= GameTime.RealDelta; soupFill.color = Mathf.Repeat(_flashT * 15f, 1f) < 0.5f ? Color.Lerp(soup, Color.white, 0.3f) : soup; }
            else soupFill.color = Stars.On("while_hot") && Level.I ? Color.Lerp(soup, new Color(0.62f, 0.68f, 0.72f), Mathf.Clamp01(Level.I.Time / Level.HotTime)) : soup;      // the soup goes cold before one's eyes

            if (_shakeT > 0f)
            {
                _shakeT -= GameTime.RealDelta;
                float a = _shakeT * 30f;
                ladle.anchoredPosition = _ladleBase + new Vector2(Mathf.Sin(_shakeT * 90f) * a, Mathf.Cos(_shakeT * 70f) * a * 0.5f);
            }
            else if (_shakeT < 0f)
            {
                _shakeT += GameTime.RealDelta;
                float s = 1f + 0.1f * Mathf.Sin(-_shakeT / 0.25f * Mathf.PI);
                ladle.localScale = _ladleScale * s;
                ladle.anchoredPosition = _ladleBase;
                if (_shakeT >= 0f) ladle.localScale = _ladleScale;
            }
            else ladle.anchoredPosition = _ladleBase;

            if (tim.snacks != _lastSnacks)
            {
                for (int i = 0; i < baskets.Length; i++)
                {
                    bool full = i < tim.snacks;
                    if (baskets[i].sprite != (full ? basketFull : basketEmpty)) _pop[i] = 0.25f;
                    baskets[i].sprite = full ? basketFull : basketEmpty;
                    baskets[i].enabled = i < Mathf.Max(tim.SnackMax, tim.snacks);
                }
                _lastSnacks = tim.snacks;
            }
            if (_noSnackT > 0f) { _noSnackT -= GameTime.RealDelta; for (int i = 0; i < baskets.Length; i++) baskets[i].color = _noSnackT > 0f ? Color.Lerp(Color.white, new Color(1f, 0.55f, 0.4f), Mathf.Abs(Mathf.Sin(_noSnackT * 12f))) : Color.white; }
            // hungry: the next basket hops now and then while the soup is low, so the food is remembered without a word
            if (tim.snacks > 0 && tim.snacks <= baskets.Length && tim.state != Player.State.Dead && tim.hp < tim.MaxHp * 0.45f && (_hungryT -= GameTime.RealDelta) <= 0f)
            { _hungryT = 1.1f; _pop[tim.snacks - 1] = 0.25f; }
            // portions fill the next basket from the bottom
            if (filling)
            {
                bool on = Game.Run == null && tim.snacks < baskets.Length && tim.portions > 0;
                filling.enabled = on;
                if (on)
                {
                    filling.rectTransform.anchoredPosition = baskets[tim.snacks].rectTransform.anchoredPosition;
                    float want = 0.2f + 0.8f * tim.portions / FeelSettings.I.portionsPerSnack;
                    if (want > filling.fillAmount + 0.01f) _pop[tim.snacks] = 0.25f;
                    filling.fillAmount = want;
                    filling.rectTransform.localScale = baskets[tim.snacks].rectTransform.localScale;
                }
                else filling.fillAmount = 0f;
            }
            for (int i = 0; i < baskets.Length; i++)
            {
                if (_pop[i] <= 0f) { baskets[i].rectTransform.localScale = Vector3.one; continue; }
                _pop[i] -= GameTime.RealDelta;
                float s = 1f + 0.3f * Mathf.Sin(Mathf.Clamp01(1f - _pop[i] / 0.25f) * Mathf.PI);
                baskets[i].rectTransform.localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
