using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>The King's own hen: too heavy to fly. Takes a run and somersaults through the whole room.</summary>
    public class FatHen : Beast
    {
        float _x1; bool _hit; int _runs;
        protected override string RunAnim => data.id + "_fly";      // the wings still try
        protected override void Live(float dt) { body.vel.x = 0f; }
        protected override void Chase(float dt)
        {
            FaceTim(); if (ChangeLevel()) return; float adx = Mathf.Abs(TimDx);
            if (_cooldown <= 0f && body.grounded && adx is > 2.5f and < 12f && Mathf.Abs(TimDy) < 1.6f && Reach(facing, 3f) > 2.5f && Combat.CanStartWindup(this, WindupTime)) { Run(facing); return; }
            bool moves = adx < 3f ? WalkTo(body.pos.x - facing * 2f, data.moveSpeed) : WalkTo(Tim.body.pos.x, data.moveSpeed); if (!moves) body.vel.x = 0f; Play(moves ? RunAnim : IdleAnim, false);
        }
        void Run(int d) { facing = d; _hit = false; Wind("windup", data.id + "_windup", WindupTime); float x0 = body.pos.x; _x1 = x0 + d * Reach(d, 24f); float a = x0 + d * 0.5f, b = _x1 + d * 0.5f; Mark(Mathf.Min(a, b), Mathf.Max(a, b), body.pos.y, null); }
        protected override void Act(float dt)
        {
            if (stateName == "windup") { body.vel.x = 0f; float k = stateT / WindupTime; Pulse(k); fx.hold = new Vector2(1f + 0.1f * k, 1f - 0.2f * k); if (stateT < WindupTime - 0.0005f) return; EndWindup(); fx.outline = 0f; fx.hold = Vector2.one; SetState("attack"); Play(data.id + "_dive"); Sfx.I?.Play("hen_dive", 1f, 0.7f, x: body.pos.x); return; }
            Pulse(1f); body.vel.x = facing * 12f; fx.offset = new Vector2(0f, 0.25f * Mathf.Abs(Mathf.Sin(stateT * 9f)));
            if ((int)(stateT * 9f) != (int)((stateT - dt) * 9f)) { Fx.I?.Spawn("vfx_dust", body.pos, 0f, 1f, -facing, 18); Sfx.I?.Play("body_thud", 0.5f, 0.8f, x: body.pos.x); }
            if (!_hit && HitTim(new Rect(body.pos.x - 0.8f, body.pos.y, 1.6f, 1.2f), data.attack) != HitResult.Ignored) _hit = true;
            if ((_x1 - body.pos.x) * facing > 0.1f && body.wallDir != facing && stateT < 3f) return;
            fx.offset = Vector2.zero; body.vel.x = 0f; Fx.I?.Shake(0.4f, new Vector2(facing, 0f)); Sfx.I?.Play("body_thud_heavy", 0.9f, x: body.pos.x);
            if (elite && ++_runs < 2 && TimAlive) { ClearMarks(); Run(-facing); return; }
            _runs = 0; Punish(data.id + "_stuck");
        }
        protected override void OnInterrupted() { base.OnInterrupted(); fx.offset = Vector2.zero; _runs = 0; }
    }
}
