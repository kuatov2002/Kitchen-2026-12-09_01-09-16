using UnityEngine;

namespace Kitchen
{
    /// <summary>Every feel number in one asset. Values are read each frame, so editing the asset in Play Mode
    /// retunes the game live without a recompile.</summary>
    [CreateAssetMenu(menuName = "Kitchen/Feel Settings")]
    public class FeelSettings : ScriptableObject
    {
        public static FeelSettings I;

        [Header("World")]
        public float timHeight = 1.8f;              // 360 px at PPU 200

        [Header("Run (no inertia)")]
        public float runSpeed = 6.3f;               // 3.5 Tim heights per second (the approved cycle plays 1.5x faster, the feet stay planted)
        public float runStrideSpeed = 4.14f;        // the approved run cycle's own stride; the cycle plays faster in step
        public float stickDeadzone = 0.3f;

        [Header("Jump")]
        public float jumpHeight = 3.0f;
        public float jumpRiseTime = 0.30f;
        public float fallGravityMult = 1.9f;
        public float jumpCutMult = 0.45f;
        public float fastFallGravityMult = 2.8f;
        public float maxFallSpeed = 17f;
        public float fastFallMaxSpeed = 26f;
        public float coyoteTime = 0.12f;
        public float jumpBuffer = 0.15f;
        [Tooltip("How much faster the run gets with no beast about")] public float hurry = 0.25f;
        [Tooltip("How long after its contact a swing holds back a jump, roll or Bong")] public float swingCommit = 0.05f;
        [Tooltip("Real seconds a press waits for the next swing of the string before it burns")] public float swingPressLife = 0.35f;
        public float ledgeAssistHeight = 1.25f;
        [Tooltip("In the air, a ledge whose top is this far above the feet is reached with the hands: he pulls himself up")] public float ledgeReach = 1.7f;
        [Tooltip("A shelf or a belt missed by this much is caught by its edge")] public float shelfAssistHeight = 0.55f;
        [Tooltip("A full jump that ends this far under a board is finished with the hands")] public float pullUpHeight = 1.25f;
        public float dropThroughTime = 0.25f;

        [Header("Buffers")]
        public float attackBuffer = 0.25f;
        public float rollBuffer = 0.5f;    // longer than a roll and its rest: any press during a roll rolls again as soon as it can

        [Header("Roll")]
        public float rollInvuln = 0.35f;
        public float rollDuration = 0.36f;
        public float rollDistance = 3.6f;
        public float rollCooldown = 0.06f;
        public float rollAttackCancelFrom = 0.16f;
        public float rollFrontLoad = 0.45f;
        public float airControlInAttack = 5f;       // air drift while swinging (~half of free air control)
        public float missComboDelay = 0.034f;       // after a whiff the next swing opens 2 frames after the active window
        public int freezeCutMinFrames = 3;          // a roll/jump/Bong press cuts a running freeze after this many frames
        public float rollReadyGlint = 0f;      // no white flash: on Tim it reads as a hit taken (feel round 2); the click stays        // glint + click when the roll comes back after a press that was too early        // roll speed starts 45% above average and ends 45% below

        [Header("Getting hit")]
        public float invulnAfterHit = 1.0f;
        public float hurtDuration = 0.15f;          // control returns when the knockback ends
        public float hurtKnockDistance = 1.2f;
        public float hurtKnockTime = 0.15f;
        public int hurtHitstopFrames = 8;
        public float hurtShake = 1.0f;
        public float blinkHz = 15f;
        public float maxHp = 100f;

        [Header("Snack")]
        public float snackDuration = 0.6f;
        public float snackHeal = 35f;
        public int snackCharges = 2;

        [Header("Bong (block)")]
        public float bongPushTim = 0.35f;
        public float bongPushAttacker = 0.8f;
        public int bongHitstopFrames = 4;
        public float bongShake = 0.2f;

        [Header("Plop")]
        public float plopDiveSpeed = 22f;
        public float plopStartHop = 2.5f;
        public float plopMinHeight = 0.15f;         // down + X in the air always means the plop
        public float plopLateDown = 0.08f;        // the stick may arrive this much after X
        public float bongMinHold = 0.25f;         // a tapped Bong stays up this long
        public float bongWalkOut = 0.25f;         // toggle mode: the stick held this long lowers the pan
        [Header("The answer (X after a defended attack)")]
        public float counterWindow = 0.9f;
        public float rollCounterMult = 1.75f;     // rolling through an attack is riskier than blocking it, and pays accordingly
        public float counterRange = 4.2f;
        public float counterLunge = 2.4f;
        [Header("Provision")]
        public int snackMax = 3;
        public int portionsPerSnack = 5;
        public float portionSip = 3f;             // what a portion gives when every basket is full
        [Header("Mercy")]
        public float mercyHp = 40f;               // below this the enemies leave more time between their strikes
        public float mercySpacing = 0.8f;
        [Header("Stunned target")]
        public float stunnedMagnetRange = 3.4f;   // soft pull toward a stunned enemy
        public float stunnedLunge = 1.9f;
        public float runMagnetRange = 3.6f;       // stick held toward an enemy just out of reach
        public float runLunge = 1.3f;
        public float airHitHang = 1.5f;
        public float airHitboxDrop = 0.35f;      // air swings reach further down (the drawn arc does)          // upward speed kept after an air hit (units/s)        // below this a down + attack is a normal swing
        public float plopCancelFrom = 0.12f;       // plop landing recovery cancels into a swing or a roll
        public float plopLandingGrace = 0.034f;   // 2 frames

        [Header("Impact feel")]
        public int impactFlashFrames = 2;
        public int killExtraHitstopFrames = 5;       // wave-ending kill
        public int killExtraHitstopFramesBusy = 2;   // kill while other enemies are still up: keep the rhythm
        public int heavyKillMinHitstopFrames = 7;   // popping a heavy always gets a long pause
        public float lastEnemySlowScale = 0.4f;
        public float lastEnemySlowTime = 0.25f;
        public float sparkScale = 0.6f;
        public float sparkScaleJitter = 0.15f;
        public float sparkRotJitter = 25f;
        public float pitchJitter = 0.065f;          // ±6.5%
        public AnimationCurve knockCurve = new(new Keyframe(0, 0, 0, 3.2f), new Keyframe(1, 1, 0, 0));

        [Header("Squash & stretch")]
        public float landSquash = 0.78f;
        public float jumpStretch = 1.18f;
        public float squashReturn = 14f;            // spring stiffness

        [Header("Step dust & sounds")]
        public float stepInterval = 0.25f;

        [Header("Room")]
        public float deathRestartDelay = 1.1f;
        public float waveBreak = 2.0f;
        public float waveBreakAfterPickup = 0.5f;
        public float provisionHomingDelay = 0.4f;
        public float provisionSpeed = 14f;

        [Header("Camera")]
        public float shakeGain = 0.16f;          // measured: hit 1 ~6 px, plop ~16 px, hurt ~12 px of camera travel at 1080p
        public float rumbleGain = 1f;
    }
}
