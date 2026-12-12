using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kitchen
{
    /// <summary>A pooled frame-animated sprite effect (sparks, dust, pop clouds, stars, spores).</summary>
    public class Effect
    {
        public GameObject go;
        public SpriteRenderer sr;
        public FramePlayer player;
        public SpriteFx fx;
        public bool active;
        public Vector2 velocity;
        public float gravity;
        public float fadeFrom = -1f;   // time when alpha starts dropping (s), -1 = never
        public float fadeStartAlpha = 1f;   // alpha right at fadeFrom (a harmless cloud thins at once)
        public float life = -1f;       // force end (s), -1 = when anim ends; a looping one plays one round unless told otherwise
        public float t;
        public Transform follow;
        public Vector2 followOffset;
        public bool unscaled;
    }

    /// <summary>Effects, screen shake (Cinemachine Impulse only) and gamepad rumble. No allocations per hit:
    /// effects come from a pre-warmed pool.</summary>
    public class Fx : MonoBehaviour
    {
        /// <summary>Clouds, puffs and steam lie under the beasts (11-14), Tim (20) and the danger shapes (26+): a cloud never hides who is fighting.</summary>
        public const int CloudOrder = 10;
        public static Fx I { get; private set; }

        public AnimLibrary library;
        public Material spriteMaterial;
        public CinemachineImpulseSource impulse;
        public int prewarm = 48;

        readonly Stack<Effect> _free = new();
        readonly List<Effect> _active = new();
        float _rumbleLeft;
        public int CreatedEffects { get; private set; }
        public int ActiveCount => _active.Count;

        void Awake()
        {
            I = this;
            for (int i = 0; i < prewarm; i++) _free.Push(Create());
            if (impulse) CinemachineImpulseManager.Instance.IgnoreTimeScale = false; // uses CinemachineCore.CurrentTimeOverride (real clock)
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            StopRumble();
        }

        Effect Create()
        {
            var go = new GameObject("fx");
            go.transform.SetParent(transform, false);
            // the sprite lives on a child: SpriteFx owns the child's local scale/offset, the root owns position/rotation
            var child = new GameObject("sprite");
            child.transform.SetParent(go.transform, false);
            var sr = child.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = spriteMaterial;
            go.SetActive(false);
            CreatedEffects++;
            return new Effect { go = go, sr = sr, player = new FramePlayer(sr), fx = new SpriteFx(sr) };
        }

        float _rumbleT = -99f, _rumbleLow, _rumbleHigh;
        int _burstFrame = -1, _sparks, _pops;
        public Effect Spawn(string anim, Vector2 pos, float rotDeg = 0f, float scale = 1f, int facing = 1, int order = 40)
        {
            // a blow through a crowd: a few sparks and pops, not one per beast over Tim's head
            if (Time.frameCount != _burstFrame) { _burstFrame = Time.frameCount; _sparks = _pops = 0; }
            if (anim == "vfx_impact" && ++_sparks > 3 || anim == "vfx_pop-cloud" && ++_pops > 2) return null;
            var a = library.Get(anim);
            if (!a) return null;
            var e = _free.Count > 0 ? _free.Pop() : Create();
            e.active = true; e.t = 0f; e.velocity = Vector2.zero; e.gravity = 0f; e.fadeFrom = -1f; e.fadeStartAlpha = 1f; e.life = a.loop ? a.Duration : -1f; e.follow = null; e.followOffset = Vector2.zero; e.unscaled = false;
            e.go.SetActive(true);
            e.go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, 0, rotDeg));
            e.fx.baseScale = scale * a.worldScale; e.fx.facing = facing; e.fx.alpha = 1f; e.fx.tint = Color.white; e.fx.squash = e.fx.hold = Vector2.one;
            e.fx.outline = 0f; e.fx.offset = Vector2.zero;
            e.sr.sortingOrder = order;
            e.player.Play(a);
            e.fx.Tick();
            _active.Add(e);
            return e;
        }

        public void Release(Effect e)
        {
            if (e == null || !e.active) return;
            e.active = false;
            e.go.SetActive(false);
            _active.Remove(e);
            _free.Push(e);
        }

        void Update()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var e = _active[i];
                float dt = e.unscaled ? GameTime.Unscaled : GameTime.Delta;
                e.t += dt;
                e.player.Tick(dt);
                if (e.velocity != Vector2.zero || e.gravity != 0f)
                {
                    e.velocity.y -= e.gravity * dt;
                    e.go.transform.position += (Vector3)(e.velocity * dt);
                }
                if (e.follow) e.go.transform.position = (Vector2)e.follow.position + e.followOffset;
                if (e.fadeFrom >= 0f && e.life > 0f)
                    e.fx.alpha = e.t < e.fadeFrom ? 1f : e.fadeStartAlpha * (1f - Mathf.Clamp01((e.t - e.fadeFrom) / Mathf.Max(0.01f, e.life - e.fadeFrom)));
                e.fx.Tick();
                bool done = e.life > 0f ? e.t >= e.life : e.player.Finished;
                if (done) Release(e);
            }
            if (_rumbleLeft > 0f)
            {
                _rumbleLeft -= GameTime.RealDelta;
                if (_rumbleLeft <= 0f) StopRumble();
            }
        }

        // ---------------------------------------------------------------- shake & rumble
        int _shakeFrame = -1; float _shakeThisFrame;
        public int ShakeCount { get; private set; }
        public float LastShake { get; private set; }

        /// <summary>Screen shake through Cinemachine Impulse; off when the player disables shake and flashes.</summary>
        public void Shake(float strength, Vector2 dir)
        {
            LastShake = strength;
            if (!GameSettings.ShakeAndFlash || !impulse || strength <= 0f) return;
            if (_shakeFrame == Time.frameCount && strength <= _shakeThisFrame) return;   // several victims, one camera kick
            _shakeFrame = Time.frameCount; _shakeThisFrame = strength;
            ShakeCount++;
            float g = FeelSettings.I ? FeelSettings.I.shakeGain : 1f;
            Vector2 v = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector2.down;
            v = (v + new Vector2(0f, -0.6f)).normalized;
            impulse.GenerateImpulseWithVelocity(new Vector3(v.x, v.y, 0f) * strength * g);
        }

        /// <summary>Every rumble (low, high motor, seconds) for the playtest stand, which also sets
        /// <see cref="NoRealPads"/> so a playtest copy never shakes the pad of the person at the computer.</summary>
        public static event System.Action<float, float, float> Rumbled;
        public static bool NoRealPads;

        public void Rumble(float low, float high, float time)
        {
            if (!GameSettings.Vibration) return;
            // several hits in one frame are one buzz, the strongest of them
            bool recent = GameTime.RealNow - _rumbleT < 0.05f;      // a plop's floor and the beast under it, a frame apart: one buzz (feel round 3)
            if (recent && low <= _rumbleLow && high <= _rumbleHigh) return;
            if (!recent) { _rumbleT = GameTime.RealNow; _rumbleLow = _rumbleHigh = 0f; }
            _rumbleLow = Mathf.Max(_rumbleLow, low); _rumbleHigh = Mathf.Max(_rumbleHigh, high);
            float g = FeelSettings.I ? FeelSettings.I.rumbleGain : 1f;
            Rumbled?.Invoke(Mathf.Clamp01(low * g), Mathf.Clamp01(high * g), time);
            if (NoRealPads) return;
            var pad = Gamepad.current;
            if (pad == null) return;
            pad.SetMotorSpeeds(Mathf.Clamp01(low * g), Mathf.Clamp01(high * g));
            _rumbleLeft = Mathf.Max(_rumbleLeft, time);
        }

        void StopRumble()
        {
            _rumbleLeft = 0f;
            if (NoRealPads) return;
            var pad = Gamepad.current;
            pad?.SetMotorSpeeds(0f, 0f);
        }

        public void ClearAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--) Release(_active[i]);
        }
    }
}
