using UnityEngine;

namespace Kitchen
{
    /// <summary>Player-facing combat settings (pause menu). Stored in PlayerPrefs.</summary>
    public static class GameSettings
    {
        public static bool ShakeAndFlash = true;
        public static bool Vibration = true;         // gamepad rumble, separate: many players drop the shake and keep the rumble
        public static float TelegraphMult = 1f;      // 1, 1.25, 1.5
        public static float GameSpeed = 1f;          // 0.7 .. 1.0
        public static float DamageTakenMult = 1f;    // 0.5 .. 1.5
        public static bool BongToggle;               // false = hold
        public static bool NoBurn;                   // "Без пригорания"
        public static float NoBurnCap = 0.8f;        // max resistance
        public static int Deaths;                    // deaths this session (No-burn grows +2% per death)

        public static readonly float[] TelegraphSteps = { 1f, 1.25f, 1.5f };

        public const float NoBurnStart = 0.2f;
        public static float NoBurnResist => NoBurn ? Mathf.Min(NoBurnCap, NoBurnStart + 0.02f * Deaths) : 0f;

        public static float IncomingDamage(float dmg) => dmg * DamageTakenMult * (1f - NoBurnResist);

        public static void Load()
        {
            ShakeAndFlash = PlayerPrefs.GetInt("k.shake", 1) == 1;
            Vibration = PlayerPrefs.GetInt("k.rumble", ShakeAndFlash ? 1 : 0) == 1;   // old saves: it followed the shake setting
            TelegraphMult = PlayerPrefs.GetFloat("k.tele", 1f);
            GameSpeed = PlayerPrefs.GetFloat("k.speed", 1f);
            DamageTakenMult = PlayerPrefs.GetFloat("k.dmg", 1f);
            BongToggle = PlayerPrefs.GetInt("k.bongt", 0) == 1;
            NoBurn = PlayerPrefs.GetInt("k.noburn", 0) == 1;
            NoBurnCap = PlayerPrefs.GetFloat("k.noburncap", 0.8f);
        }

        public static void Save()
        {
            if (BotHooks.Active) return;   // bots, tests and playtest copies never touch the player's own settings
            PlayerPrefs.SetInt("k.shake", ShakeAndFlash ? 1 : 0);
            PlayerPrefs.SetInt("k.rumble", Vibration ? 1 : 0);
            PlayerPrefs.SetFloat("k.tele", TelegraphMult);
            PlayerPrefs.SetFloat("k.speed", GameSpeed);
            PlayerPrefs.SetFloat("k.dmg", DamageTakenMult);
            PlayerPrefs.SetInt("k.bongt", BongToggle ? 1 : 0);
            PlayerPrefs.SetInt("k.noburn", NoBurn ? 1 : 0);
            PlayerPrefs.SetFloat("k.noburncap", NoBurnCap);
            PlayerPrefs.Save();
        }

        /// <summary>Defaults without touching PlayerPrefs (tests, bots).</summary>
        public static void ResetDefaults()
        {
            ShakeAndFlash = true; Vibration = true; TelegraphMult = 1f; GameSpeed = 1f; DamageTakenMult = 1f;
            BongToggle = false; NoBurn = false; NoBurnCap = 0.8f; Deaths = 0;
        }
    }
}
