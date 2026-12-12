using UnityEngine;

namespace Kitchen
{
    /// <summary>The one gameplay loop: ticks Tim, enemies, projectiles, pickups and the room in a fixed order
    /// with the game clock (zero during hit-stop).</summary>
    [DefaultExecutionOrder(-500)]
    public class CombatWorld : MonoBehaviour
    {
        public static CombatWorld I { get; private set; }
        public FeelSettings feel;
        public Player tim;
        public RoomDirector director;
        public Sprite provisionSprite, glowSprite, projectileSprite, clodSprite;
        public Material spriteMaterial;
        public bool loadPlayerSettings = true;
        public int targetFrameRate = 60;

        void Awake()
        {
            I = this;
            FeelSettings.I = feel;
            Combat.Enemies.Clear(); Combat.Ticking.Clear();
            Provision.ResetStatics(); Projectile.ResetStatics();
            Provision.sprite = provisionSprite; Provision.glowSprite = glowSprite; Provision.material = spriteMaterial; Provision.root = transform;
            Projectile.sprite = projectileSprite; Projectile.clodSprite = clodSprite; Projectile.material = spriteMaterial; Projectile.root = transform;
            Provision.Prewarm(12);
            if (loadPlayerSettings && !BotHooks.Active) GameSettings.Load();
            // latency: gamepads polled at 250 Hz (Windows default is ~60 Hz, up to +16.7 ms per press)
            UnityEngine.InputSystem.InputSystem.pollingFrequency = 250f;
            Application.targetFrameRate = targetFrameRate;
#if !UNITY_EDITOR
            // in a build: one frame in flight instead of two, vSync for even pacing (effects are timed in seconds,
            // so 120-144 Hz displays are fine). Not in the Editor: there D3D12 hangs on the fence when the Game view
            // is not presenting (unfocused Editor), and the Editor's latency is not what players get anyway.
            QualitySettings.maxQueuedFrames = 1;
            QualitySettings.vSyncCount = 1;
#else
            QualitySettings.vSyncCount = 0;
#endif
            Patch.ResetStatics(); Patch.material = spriteMaterial; Patch.root = transform;
            Utensils.ResetStatics(); Utensils.material = spriteMaterial; Utensils.root = transform;
            Bubble.ResetStatics(); Bubble.material = spriteMaterial; Bubble.root = transform; Puff.ClearAll(); Blaze.ResetStatics(); Boomerang.ResetStatics(); Boomerang.material = spriteMaterial; Boomerang.root = transform;
            if (director) RoomLayout.Build(Arena.I ? Arena.I : FindFirstObjectByType<Arena>());
        }

        void Start()
        {
            if (!director) return;      // the whole game: Game runs the place
            Sfx.I?.Ambient("ambient_cellar", 0.55f);
            if (!BotHooks.SuppressAutoStart) director.Begin();
        }

        void OnDestroy() { if (I == this) I = null; }

        void Update()
        {
            if (!director && Stage.I == null) return;   // the title, or a place being changed
            float dt = GameTime.Delta;
            if (Tour.Active) Tour.Tick(dt, tim); else tim.Tick(dt);
            for (int i = Combat.Ticking.Count - 1; i >= 0; i--)
            {
                if (i >= Combat.Ticking.Count) continue;
                if (!Combat.Ticking[i].asleep) Combat.Ticking[i].Tick(dt);
            }
            Projectile.TickAll(dt);
            Provision.TickAll(dt);
            Patch.TickAll(dt);
            Utensils.TickAll(dt);
            Boomerang.TickAll(dt);
            Blaze.TickAll(dt); Bubble.TickAll(dt); Puff.TickAll(dt);
            Stage.I?.Tick(dt);
        }
    }

    /// <summary>Flags the bots and tests set before the scene starts.</summary>
    public static class BotHooks
    {
        public static bool Active;
        public static bool SuppressAutoStart;
    }
}
