using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Crayfish (wiki entities/crayfish-miner): its broad claw is a shield. From the front light blows ring off it; from behind, from
    /// above and with the answer they land. Pounds the floor with the other claw and sits with it stuck.</summary>
    public class Crayfish : Beast
    {
        float _down, _turned; bool _hit;
        protected override string RunAnim => data.id + "_walk";
        bool Shielded => _down <= 0f && stateName is "chase" or "notice" or "idle" or "windup" && stunLeft <= 0f;
        protected override void Live(float dt) { body.vel.x = 0f; if (stateT > 1.4f) { stateT = 0f; fx.Squash(1.06f, 0.95f); Fx.I?.Spawn("vfx_dust", body.pos + new Vector2(facing * 0.9f, 0.8f), 0f, 0.5f, facing, 17); Sfx.I?.Play("mole_dig", 0.25f, 1.3f, x: body.pos.x); } }

        protected override void Chase(float dt)
        {
            _down -= dt; _turned -= dt;
            // slow to turn round: rolling through it opens its back
            int want = TimDx > 0f ? 1 : -1;
            if (want != facing && _turned <= 0f) { facing = want; _turned = 0.7f; }
            if (ChangeLevel()) return;
            float adx = Mathf.Abs(TimDx);
            if (_cooldown <= 0f && body.grounded && want == facing && adx < data.attackRange && Mathf.Abs(TimDy) < 1.2f && Combat.CanStartWindup(this, WindupTime))
            {
                _hit = false; Wind("windup", data.id + "_windup", WindupTime);
                Span(out float a, out float b); Mark(a, b, body.pos.y, body.ground); return;
            }
            bool moves = adx > data.attackRange * 0.8f && WalkTo(Tim.body.pos.x, data.moveSpeed);
            if (!moves) body.vel.x = 0f; else if (body.vel.x * facing < 0f) body.vel.x *= 0.6f;
            Play(moves ? RunAnim : IdleAnim, false);
        }

        void Span(out float a, out float b) { float x0 = body.pos.x + facing * 0.5f, x1 = x0 + facing * (elite ? 5.5f : 2.8f); a = Mathf.Min(x0, x1); b = Mathf.Max(x0, x1); }

        protected override void Act(float dt)
        {
            body.vel.x = 0f;
            if (stateName == "windup")
            {
                float k = stateT / WindupTime; Pulse(k); fx.hold = new Vector2(1f - 0.06f * k, 1f + 0.1f * k);
                if (stateT < WindupTime - 0.0005f) return;
                EndWindup(); fx.outline = 0f; fx.hold = Vector2.one; SetState("attack"); Play(data.id + "_strike"); fx.Squash(1.2f, 0.8f);
                Sfx.I?.Play("claw_slam", 0.9f, x: body.pos.x); Fx.I?.Shake(0.25f, Vector2.down);
                Span(out float a, out float b); Fx.I?.Spawn("vfx_dust", new Vector2(facing > 0 ? b - 0.4f : a + 0.4f, body.pos.y), 0f, 1.1f, facing, 18);
                if (elite) for (int i = 1; i <= 3; i++) Fx.I?.Spawn("vfx_dirt", body.pos + new Vector2(facing * (1.4f + i), 0f), 0f, 0.9f, facing, 17);      // garnished: pebbles fan out along the floor
                return;
            }
            if (!_hit && stateT < 0.12f) { Span(out float a, out float b); if (HitTim(new Rect(a + 0.2f, body.pos.y, b - a - 0.4f, 0.9f), data.attack) != HitResult.Ignored) _hit = true; }
            if (stateT < 0.2f) return;
            _down = data.attack.punishWindow + 0.2f; Punish(data.id + "_stuck");
        }

        public override HitResult TakeHit(in HitInfo h)
        {
            bool front = h.dir * facing < 0f;
            if (!dead && Shielded && front && h.power < 1 && h.team == Team.Player)
            {
                // rings off the claw: no damage, the pan bounces
                fx.Squash(0.95f, 1.03f); Sfx.I?.Play("armor_clank", 0.9f, 1.1f, x: body.pos.x); Fx.I?.Spawn("vfx_dust", h.point, 0f, 0.8f, facing, 45);
                Bounced = true; FaceAfterClank(); return HitResult.Hit;
            }
            var r = base.TakeHit(h);
            if (r == HitResult.Hit && h.power >= 1) { _down = 1.5f; }
            return r;
        }
        void FaceAfterClank() { if (stateName == "idle") Alert(); }
        protected override void OnStunned() => Play(data.id + "_stunned");
    }
}
