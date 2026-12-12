using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>The puffball a grey cellar mouse leaves behind: swells for a moment, then puffs spores at everyone around, beasts included.</summary>
    public class Puff
    {
        static readonly List<Puff> Active = new();
        Vector2 _at; AttackData _atk; float _t; int _left; DangerShape _stripe; Effect _ball;
        public static void Put(Vector2 at, AttackData atk, int times) { var under = Arena.I.SurfaceBelow(at.x, at.y + 0.3f); var p = new Puff { _at = new Vector2(at.x, under != null ? under.Top : at.y), _atk = atk, _left = times }; p._stripe = Telegraphs.I?.Stripe(at.x - 1.1f, at.x + 1.1f, p._at.y, under); p._ball = Fx.I?.Spawn("vfx_spore-puff", p._at + new Vector2(0f, 0.3f), 0f, 0.7f, 1, Fx.CloudOrder); if (p._ball != null) p._ball.life = 9f; Sfx.I?.Play(atk.warnSfx, 0.7f, x: at.x); Active.Add(p); }
        public static void TickAll(float dt)
        {
            if (dt <= 0f) return;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                if (i >= Active.Count) continue;
                var p = Active[i]; p._t += dt; float w = p._atk.Windup; if (p._stripe != null) Telegraphs.I.Pulse(p._stripe, p._t / w); if (p._ball != null) p._ball.fx.hold = Vector2.one * (1f + 0.8f * p._t / w);
                if (p._t < w) continue;
                var r = new Rect(p._at.x - 0.95f, p._at.y, 1.9f, 1.5f); var tim = Combat.Player;
                if (r.Overlaps(tim.Hurtbox)) tim.TakeHit(new HitInfo { team = Team.Enemy, damage = p._atk.damage, point = p._at, dir = tim.body.pos.x >= p._at.x ? 1 : -1, knockDistance = 0.5f, knockTime = 0.15f, hitstopFrames = 4, blockable = true, source = "puffball" });
                for (int k = Combat.Enemies.Count - 1; k >= 0; k--) if (k < Combat.Enemies.Count && !Combat.Enemies[k].dead && r.Overlaps(Combat.Enemies[k].Hurtbox)) Combat.Enemies[k].Scald(p._atk.damage);
                var c = Fx.I?.Spawn("vfx_spore-cloud", p._at + new Vector2(-0.9f, 0.05f), 0f, 0.6f, 1, Fx.CloudOrder); if (c != null) { c.life = 0.7f; c.fadeFrom = 0.25f; } Sfx.I?.Play("toad_exhale", 0.6f, 1.4f, x: p._at.x);
                if (--p._left > 0) { p._t = 0f; continue; }
                p.Drop(); Active.RemoveAt(i);
            }
        }
        void Drop() { if (_stripe != null) Telegraphs.I?.Release(_stripe); if (_ball != null && _ball.active) Fx.I?.Release(_ball); }
        public static void ClearAll() { Active.Clear(); }
    }
}
