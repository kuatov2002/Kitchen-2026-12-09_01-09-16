using UnityEngine;

namespace Kitchen
{
    /// <summary>The settings screen: assists, feel, sound, text. Everything can be changed at any moment without a penalty.</summary>
    public static class Settings
    {
        static string OnOff(bool b) => Loc.T(b ? "set.on" : "set.off");
        static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";
        static float Step(float v, int d, float by, float lo, float hi) => Mathf.Clamp(Mathf.Round((v + d * by) / by) * by, lo, hi);

        public static void Open() => Modal.Open<ListScreen>(s =>
        {
            s.title = Loc.T("set.title"); s.width = 1240f;
            s.onBack = GameSettings.Save;
            void Toggle(string key, System.Func<bool> get, System.Action<bool> set) => s.Add(() => Loc.T(key, OnOff(get())), () => set(!get()), _ => set(!get()), () => Loc.Has(key + ".note") ? Loc.T(key + ".note") : "");
            void Value(string key, System.Func<string> text, System.Action<int> change) => s.Add(() => Loc.T(key, text()), null, change, () => Loc.Has(key + ".note") ? Loc.T(key + ".note") : "");

            Toggle("set.noburn", () => GameSettings.NoBurn, v => GameSettings.NoBurn = v);
            s.rows[^1].note = () => GameSettings.NoBurn ? Loc.T("set.noburn.note", Pct(GameSettings.NoBurnResist)) : Loc.T("set.noburn.off", Pct(GameSettings.NoBurnStart));
            Value("set.noburncap", () => Pct(GameSettings.NoBurnCap), d => GameSettings.NoBurnCap = Step(GameSettings.NoBurnCap, d, 0.1f, 0.2f, 0.8f));
            Value("set.damage", () => Pct(GameSettings.DamageTakenMult), d => GameSettings.DamageTakenMult = Step(GameSettings.DamageTakenMult, d, 0.25f, 0.25f, 1.5f));
            Toggle("set.mercy", () => GameSettings.Mercy, v => GameSettings.Mercy = v);
            Value("set.telegraph", () => "×" + GameSettings.TelegraphMult.ToString("0.##"), d => GameSettings.TelegraphMult = Step(GameSettings.TelegraphMult, d, 0.25f, 1f, 1.5f));
            Value("set.speed", () => Pct(GameSettings.GameSpeed), d => GameSettings.GameSpeed = Step(GameSettings.GameSpeed, d, 0.05f, 0.7f, 1f));
            Toggle("set.autoaim", () => GameSettings.AutoAim, v => GameSettings.AutoAim = v);
            s.Add(() => Loc.T("set.hold", Loc.T(GameSettings.BongToggle ? "set.hold.toggle" : "set.hold.hold")), () => GameSettings.BongToggle = !GameSettings.BongToggle, _ => GameSettings.BongToggle = !GameSettings.BongToggle);
            Toggle("set.shake", () => GameSettings.ShakeAndFlash, v => GameSettings.ShakeAndFlash = v);
            Toggle("set.rumble", () => GameSettings.Vibration, v => GameSettings.Vibration = v);
            Value("set.sound", () => Pct(GameSettings.SoundVolume), d => { GameSettings.SoundVolume = Step(GameSettings.SoundVolume, d, 0.1f, 0f, 1f); AudioListener.volume = GameSettings.SoundVolume; });
            Value("set.text", () => Pct(GameSettings.TextScale), d => GameSettings.TextScale = Step(GameSettings.TextScale, d, 0.25f, 1f, 1.5f));
            Toggle("set.hints", () => GameSettings.Hints, v => GameSettings.Hints = v);
            Toggle("set.hpnumbers", () => GameSettings.HpNumbers, v => GameSettings.HpNumbers = v);
            Toggle("set.dmgnumbers", () => GameSettings.DamageNumbers, v => GameSettings.DamageNumbers = v);
            Toggle("set.telemetry", () => GameSettings.Telemetry, v => GameSettings.Telemetry = v);
        });
    }
}
