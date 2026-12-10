using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Lantern eel (wiki entities/lantern-eel): swims in the air, comes to Tim's height and shoots across the screen along a thin
    /// stripe. Touching water, it makes the whole pool electric for a moment.</summary>
    public class Eel : Beast
    {
        const float Len = 9f, Speed = 19f; float _y, _x0, _x1, _bob; int _dir = 1, _runs; bool _hit; DangerShape _pool; Water _wet;
        protected override bool Falls => stateName is "punish" ? false : stunLeft > 0f;
        protected override string RunAnim => data.id + "_swim";
        protected override void OnInit() { base.OnInit(); body.collide = false; _runs = 0; }
        protected override void Live(float dt) { _bob += dt; body.vel = new Vector2(Mathf.Cos(_bob * 1.1f) * 1.3f, Mathf.Sin(_bob * 2.2f) * 0.9f); facing = body.vel.x >= 0f ? 1 : -1; }

        protected override void Chase(float dt)
        {
            FaceTim(); _bob += dt;
            // to one side of Tim and level with him
            float side = TimDx > 0f ? -1f : 1f, tx = Mathf.Clamp(Tim.body.pos.x + side * 5.5f, zone.xMin + 1f, zone.xMax - 1f), ty = Mathf.Clamp(Tim.body.pos.y + 0.75f, zone.yMin + 0.8f, zone.yMax - 1f) + 0.15f * Mathf.Sin(_bob * 6f);
            var to = new Vector2(tx - body.pos.x, ty - body.pos.y);
            body.vel = Vector2.MoveTowards(body.vel, Vector2.ClampMagnitude(to * 2.5f, data.moveSpeed), 24f * dt);
            if (_cooldown > 0f || Mathf.Abs(to.y) > 0.8f || Mathf.Abs(TimDx) < 2.5f || Mathf.Abs(TimDx) > data.attackRange || !Combat.CanStartWindup(this, WindupTime)) return;
            Aim(TimDx > 0f ? 1 : -1);
        }

        void Aim(int dir) { _dir = facing = dir; _hit = false; _y = body.pos.y; Wind("windup", data.id + "_windup", WindupTime); Lay(); }

        /// <summary>The stripe hangs in the air at Tim's height until the point of no return.</summary>
        void Lay()
        {
            if (stripe != null && Committed) return;
            if (TimAlive) _y = Mathf.Clamp(Tim.body.pos.y + 0.75f, zone.yMin + 0.8f, zone.yMax - 1f);
            _x0 = body.pos.x; _x1 = Mathf.Clamp(_x0 + _dir * Len, zone.xMin + 0.6f, zone.xMax - 0.6f);
            float a = Mathf.Min(_x0, _x1), b = Mathf.Max(_x0, _x1);
            if (stripe == null) stripe = Telegraphs.I?.Stripe(a, b, _y, null);
            if (stripe != null) Telegraphs.I.Place(stripe, new Rect(a, _y - 0.11f, b - a, 0.22f), 26);
            var w = Water.At(new Vector2((_x0 + _x1) * 0.5f, _y)) ?? Water.At(new Vector2(_x1, _y));
            if (w != _wet) { if (_pool != null) Telegraphs.I?.Release(_pool); _pool = null; _wet = w; }
            if (w != null) { if (_pool == null) _pool = Telegraphs.I?.Stripe(w.pit.xMin, w.pit.xMax, w.Level0, null); if (_pool != null) Telegraphs.I.Place(_pool, new Rect(w.pit.xMin, w.Level0 - 0.1f, w.pit.width, 0.22f), 26); }
        }

        protected override void Act(float dt)
        {
            if (stateName == "windup")
            {
                Lay(); float k = stateT / WindupTime; Pulse(k); if (_pool != null) Telegraphs.I.Pulse(_pool, k);
                body.vel = new Vector2(0f, Mathf.Clamp((_y - body.pos.y) * 10f, -7f, 7f)); fx.hold = new Vector2(1f + 0.2f * k, 1f - 0.15f * k);
                if (stateT < WindupTime - 0.0005f) return;
                EndWindup(); SetState("attack"); Play(data.id + "_dash"); Sfx.I?.Play("eel_zap", 0.9f, x: body.pos.x);
                if (_wet != null) { _wet.shock = 0.8f; Sfx.I?.Play("eel_zap", 0.7f, 0.7f, x: body.pos.x); }
                return;
            }
            Pulse(1f);
            body.vel = new Vector2(_dir * Speed, (_y - body.pos.y) * 12f);
            if (!_hit)
            {
                var r = HitTim(new Rect(body.pos.x - 0.8f, body.pos.y - 0.1f, 1.6f, 0.5f), data.attack);
                if (r == HitResult.Blocked) { _hit = true; _runs = 0; body.vel = Vector2.zero; Stun(1.2f); return; }
                if (r != HitResult.Ignored) _hit = true;
                else if (_wet != null && _wet.shock > 0f && Water.At(Tim.body.pos + new Vector2(0f, 0.2f)) == _wet) { if (Tim.TakeHit(new HitInfo { team = Team.Enemy, damage = data.attack.damage, point = Tim.Center, dir = _dir, knockDistance = 0.3f, knockTime = 0.1f, hitstopFrames = 5, blockable = false, source = this, attack = data.attack }) != HitResult.Ignored) _hit = true; }
            }
            if ((_x1 - body.pos.x) * _dir > 0.2f && stateT < 1f) return;
            body.vel = Vector2.zero;
            if (elite && ++_runs < 2 && TimAlive) { ClearMarks(); Aim(-_dir); return; }
            _runs = 0; Punish(data.id + "_spent");
        }

        protected override void ClearMarks() { base.ClearMarks(); if (_pool != null) Telegraphs.I?.Release(_pool); _pool = null; _wet = null; }
        protected override void OnInterrupted() { base.OnInterrupted(); _runs = 0; body.collide = true; }
        protected override void OnRecoverFromHit() { base.OnRecoverFromHit(); body.collide = false; body.vel = Vector2.zero; }
    }
}
