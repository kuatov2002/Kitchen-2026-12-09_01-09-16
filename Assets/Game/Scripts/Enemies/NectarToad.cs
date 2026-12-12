using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Nectar toad (wiki world/carnivorous-garden): the spore toad's sheets in yellow. Its cloud does no harm: the beasts in it are stronger
    /// and quicker for a while. First on the list of whoever thinks.</summary>
    public class NectarToad : Beast
    {
        protected override string RunAnim => data.id + "_idle";
        protected override float PrePopTime => 0.05f;
        protected override string PrePopAnim => data.id + "_death";
        protected override void Live(float dt) { body.vel.x = 0f; }
        protected override void Chase(float dt)
        {
            body.vel.x = 0f; if (_cooldown > 0f || !body.grounded) return;
            // keeps behind the others and away from Tim
            Enemy friend = null; float best = 8f; foreach (var e in Combat.Enemies) if (e != this && !e.dead && !e.IsBoss && !e.asleep && e.Sweet <= 0f && e.data.id != data.id && Mathf.Abs(e.body.pos.x - body.pos.x) < best) { best = Mathf.Abs(e.body.pos.x - body.pos.x); friend = e; }
            if (friend) { facing = friend.body.pos.x > body.pos.x ? 1 : -1; if (best < 3.4f) { Wind("windup", data.id + "_inflate", WindupTime); return; } SetState("hop"); HopOff(6f); facing = friend.body.pos.x > body.pos.x ? 1 : -1; body.vel.x = facing * data.moveSpeed; return; }
            if (Mathf.Abs(TimDx) < 3.5f) { HopOff(6f); facing = TimDx > 0f ? -1 : 1; body.vel.x = facing * data.moveSpeed; }
        }
        protected override void Act(float dt)
        {
            body.vel.x = 0f; if (stateT < WindupTime - 0.0005f) return;
            EndWindup(); fx.outline = 0f; float w = elite ? 6f : 3.6f;
            foreach (var e in Combat.Enemies) if (e != this && !e.dead && !e.IsBoss && Mathf.Abs(e.body.pos.x - body.pos.x) < w && Mathf.Abs(e.body.pos.y - body.pos.y) < 2.5f) e.Sweeten(5f);
            for (int s = -1; s <= 1; s += 2) { var c = Fx.I?.Spawn("vfx_spore-cloud", body.pos + new Vector2(s * 0.4f, 0.05f), 0f, elite ? 1.2f : 0.8f, s, Fx.CloudOrder); if (c != null) { c.life = 1.2f; c.fadeFrom = 0.5f; c.fx.tint = new Color(1f, 0.85f, 0.4f); } }
            Sfx.I?.Play("toad_exhale", 0.7f, 1.3f, x: body.pos.x); Punish(data.id + "_deflate");
        }
    }
}
