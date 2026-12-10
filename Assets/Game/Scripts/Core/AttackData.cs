using UnityEngine;

namespace Kitchen
{
    /// <summary>One attack. Player attacks take their timing from the animation's hit_frame, so an approved sheet
    /// lands on its own contact frame without code changes. Enemy attacks carry a windup (telegraph) that the
    /// assist multiplies.</summary>
    [CreateAssetMenu(menuName = "Kitchen/Attack")]
    public class AttackData : ScriptableObject
    {
        [Header("Animation and timing")]
        public string anim;
        [Tooltip("Active window length after the contact frame starts, ms")] public float activeMs = 100f;
        [Tooltip("From this time (ms from start) a buffered attack chains into the next swing")] public float comboFromMs = 234f;

        [Header("Enemy telegraph")]
        [Tooltip("Windup before the hit, seconds. Never below 0.5 s (0.8 s for elites and bosses). Multiplied by the assist.")]
        public float windup;
        public bool elite;
        public float punishWindow;
        public string warnSfx;
        public bool blockable = true;

        [Header("Hit")]
        public float damage = 10f;
        public int hitstopFrames = 4;
        public float knockDistance = 0.6f;
        public float knockTime = 0.18f;
        public float stun = 0.25f;
        public bool stunsHeavy;            // stun-type hit: interrupts heavy enemies, shows stars
        [Tooltip("0 light, 1 heavy, 2 plop, 3 the answer. After a windup's point of no return a light enemy needs 1, an armoured one 2.")] public int power;
        [Tooltip("Upward speed given to light enemies")] public float launch;
        [Tooltip("A light enemy thrown by this hit knocks over whoever it flies into")] public bool bowls;
        [Tooltip("Notches of the cleaver this blow leaves on the body: each one makes the next cleaver blow 8% stronger")] public int cuts;
        public Vector2 hitboxOffset = new(0.9f, 0.9f);
        public Vector2 hitboxSize = new(1.6f, 1.4f);

        [Tooltip("A shot instead of a swing: units per second, 0 for a blow")] public float shot;
        [Tooltip("The victim is rolled flat for this long")] public float flatten;
        [Tooltip("Leaves the victim wet for this long")] public float wets;
        [Tooltip("Seconds of frost in Tim's boots when it lands")] public float chill;

        [Header("Step forward")]
        public float lungeDistance = 0.3f;
        public float lungeMs = 120f;
        public float magnetRange = 1.8f;

        [Header("Feedback")]
        public float shake = 0.25f;
        public float rumbleLow = 0.25f, rumbleHigh = 0.45f, rumbleTime = 0.12f;
        public string swingSfx = "swing";
        public string hitSfx = "pan_bong";
        public string bodySfx = "body_thud";
        public string missSfx = "miss";

        public float Windup => windup * GameSettings.TelegraphMult;
    }

}
