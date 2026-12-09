using UnityEngine;

namespace Kitchen
{
    /// <summary>Test device for the Bong check (Cellar fauna has no projectiles): every period it telegraphs with its
    /// own warning sound and a magenta stripe on the floor under the projectile's path, then fires along the floor.</summary>
    public class ProjectileLauncher : MonoBehaviour
    {
        public Vector2 at;
        public AttackData attack;
        public float period = 1.4f;
        public float speed = 7f;
        int _left;
        float _t;
        DangerShape _warn;

        public void Fire(int count) { _left = count; _t = 0f; }

        void Update()
        {
            if (_left <= 0) return;
            _t += GameTime.Delta;
            float w = attack ? attack.Windup : 0.5f;
            if (_warn == null && _t >= period - w)
            {
                _warn = Telegraphs.I?.Stripe(at.x - 3f, at.x, 0f);
                Sfx.I?.Play("warn_slime", 0.7f, 1.5f, 0f);
            }
            if (_warn != null) Telegraphs.I.Pulse(_warn, (_t - (period - w)) / w);
            if (_t >= period)
            {
                _t = 0f; _left--;
                if (_warn != null) { Telegraphs.I.Release(_warn); _warn = null; }
                var tim = Combat.Player;
                float dir = tim && tim.body.pos.x < at.x ? -1f : 1f;
                Projectile.Fire(at, new Vector2(dir * speed, 0f), attack);
                Sfx.I?.Play("toad_lick", 0.8f, 0.6f);
                if (CombatLog.Enabled) CombatLog.Add("projectile", "fired");
            }
        }

        void OnDestroy() { if (_warn != null) Telegraphs.I?.Release(_warn); }
    }
}
