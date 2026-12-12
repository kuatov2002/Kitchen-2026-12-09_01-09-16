using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>The King's own toad: one long burp that rolls along the floor.</summary>
    public class FatToad : Beast
    {
        const float Len = 5.2f, Roll = 3f; float _x; bool _hit; Effect _cloud;
        protected override string RunAnim => data.id + "_idle";
        protected override float PrePopTime => 0.05f; protected override string PrePopAnim => data.id + "_death";
        protected override void Live(float dt) { body.vel.x = 0f; }
        protected override void Chase(float dt)
        {
            FaceTim(); body.vel.x = 0f; if (_cooldown > 0f || !body.grounded) return; float adx = Mathf.Abs(TimDx);
            if (adx < data.attackRange && Mathf.Abs(TimDy) < 1.4f && Combat.CanStartWindup(this, WindupTime)) { _hit = false; Wind("windup", data.id + "_inflate", WindupTime); float a = body.pos.x + facing * 0.8f, b = a + facing * (Len + Roll); Mark(Mathf.Min(a, b), Mathf.Max(a, b), body.pos.y, body.ground); column = Telegraphs.I?.Column(a + facing * Len * 0.5f, Len, body.pos.y, body.pos.y + 1.8f); return; }
            HopOff(7f); Sfx.I?.Play("toad_hop", 0.7f, 0.7f, x: body.pos.x);
        }
        protected override void Act(float dt)
        {
            body.vel.x = 0f;
            if (stateName == "windup")
            {
                Pulse(stateT / WindupTime); if (stateT < WindupTime - 0.0005f) return;
                EndWindup(); fx.outline = 0f; SetState("attack"); Play(data.id + "_release"); _x = body.pos.x + facing * 0.8f; _cloud = Fx.I?.Spawn("vfx_spore-cloud", new Vector2(_x, body.pos.y + 0.05f), 0f, 1.8f, facing, Fx.CloudOrder); if (_cloud != null) { _cloud.life = 1.1f; _cloud.fadeFrom = 0.7f; _cloud.velocity = new Vector2(facing * Roll / 0.7f, 0f); _cloud.fx.outline = 1f; _cloud.fx.outlineWidth = 10f; } Sfx.I?.Play("toad_exhale", 1f, 0.6f, x: body.pos.x); Fx.I?.Shake(0.3f, new Vector2(facing, 0f)); return;
            }
            Pulse(1f); float k = Mathf.Clamp01(stateT / 0.7f), x0 = _x + facing * Roll * k, x1 = x0 + facing * (Len - 0.5f);
            if (!_hit && HitTim(new Rect(Mathf.Min(x0, x1), body.pos.y, Mathf.Abs(x1 - x0), 1.6f), data.attack) != HitResult.Ignored) _hit = true;
            if (k >= 1f) { if (_cloud != null && _cloud.active) _cloud.fx.outline = 0f; Punish(data.id + "_deflate"); }
        }
    }
}
