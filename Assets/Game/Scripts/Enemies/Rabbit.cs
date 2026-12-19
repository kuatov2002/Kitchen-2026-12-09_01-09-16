using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Horned snow rabbit (wiki entities/horned-snow-rabbit): three hops in a row, all three landings marked beforehand, the last one
    /// under Tim. Ends with its horns in the ice.</summary>
    public class Rabbit : Beast
    {
        readonly List<float> _spots = new(); readonly List<DangerShape> _marks = new(); int _i; float _t, _from; bool _hit; const float Hop = 0.3f;
        protected override string RunAnim => data.id + "_hop";
        protected override void Live(float dt) { body.vel.x = 0f; if (stateT > 1.7f) { stateT = 0f; fx.Squash(0.92f, 1.12f); Fx.I?.Spawn("vfx_drops", body.pos + new Vector2(facing * 0.5f, 0.9f), 0f, 0.5f, facing, 17); } }
        protected override void Chase(float dt)
        {
            FaceTim();
            if (ChangeLevel()) return;
            float adx = Mathf.Abs(TimDx);
            if (_cooldown <= 0f && body.grounded && adx < data.attackRange && adx > 1.2f && Mathf.Abs(TimDy) < 1.4f && Combat.CanStartWindup(this, WindupTime)) { Aim(); return; }
            bool moves = adx < 3f ? WalkTo(body.pos.x - facing * 2f, data.moveSpeed) : adx > 6f && WalkTo(Tim.body.pos.x, data.moveSpeed);
            if (!moves) body.vel.x = 0f;
            Play(moves ? RunAnim : IdleAnim, false);
        }
        void Aim()
        {
            _hit = false; _i = 0; _spots.Clear(); foreach (var m in _marks) if (m != null) Telegraphs.I?.Release(m); _marks.Clear(); Wind("windup", data.id + "_windup", WindupTime);
            int n = elite ? 5 : 3; float to = Tim.body.pos.x, reach = Mathf.Clamp(to - body.pos.x, -Reach(-1, 8f), Reach(1, 8f));
            for (int k = 1; k <= n; k++) _spots.Add(elite && k > 3 ? body.pos.x + reach * (1f - 0.4f * (k - 3)) : body.pos.x + reach * k / Mathf.Min(3, n));      // garnished: turns back after the third
            foreach (float x in _spots) _marks.Add(Telegraphs.I?.Stripe(x - 0.65f, x + 0.65f, body.pos.y, body.ground));
        }
        protected override void Act(float dt)
        {
            if (stateName == "windup")
            {
                body.vel.x = 0f; float k = stateT / WindupTime; foreach (var m in _marks) if (m != null) Telegraphs.I.Pulse(m, k); fx.hold = new Vector2(1f + 0.12f * k, 1f - 0.22f * k);
                if (stateT < WindupTime - 0.0005f) return;
                EndWindup(); fx.hold = Vector2.one; if (_i >= _spots.Count) { Punish(data.id + "_stuck"); return; } SetState("attack"); Play(data.id + "_leap"); Go(); return;
            }
            _t += dt;
            if (_i >= _spots.Count) { Punish(data.id + "_stuck"); return; }      // the hops were taken away (an interrupted aim, a garnish swap)
            float x = _spots[_i]; body.vel.x = _t < Hop ? (x - body.pos.x) / Mathf.Max(dt, Hop - _t + dt) : 0f;
            bool wall = body.wallDir != 0 && _t > 0.05f;
            if (body.vel.y < 0f && !_hit && HitTim(new Rect(body.pos.x - 0.55f, body.pos.y, 1.1f, 0.9f), data.attack) != HitResult.Ignored) _hit = true;
            if (!body.grounded && _t < 0.8f) return;
            if (_i < _marks.Count && _marks[_i] != null) { Telegraphs.I?.Release(_marks[_i]); _marks[_i] = null; }      // a cleared aim takes the marks, not the hops
            Fx.I?.Spawn("vfx_dust", body.pos, 0f, 0.8f, facing, 18); Sfx.I?.Play("rabbit_land", 0.6f, 1f + 0.1f * _i, x: body.pos.x); fx.Squash(1.25f, 0.75f);
            if (!wall && ++_i < _spots.Count) { _hit = false; Go(); return; }
            Punish(data.id + "_stuck");
        }
        void Go() { _t = 0f; facing = _spots[_i] >= body.pos.x ? 1 : -1; body.vel.y = 30f * Hop * 0.5f; body.grounded = false; Sfx.I?.Play("slime_leap", 0.5f, 1.3f, x: body.pos.x); }
        protected override void ClearMarks() { base.ClearMarks(); foreach (var m in _marks) if (m != null) Telegraphs.I?.Release(m); _marks.Clear(); }
    }
}
