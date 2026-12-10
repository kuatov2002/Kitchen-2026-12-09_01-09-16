using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Bog toad (wiki entities/bog-toad): the spore toad's sheets in bog green. Blows three slow bubbles that drift after Tim and
    /// carry him off his feet; any blow bursts them.</summary>
    public class BogToad : Beast
    {
        protected override string RunAnim => data.id + "_idle";
        protected override float PrePopTime => 0.05f;
        protected override string PrePopAnim => data.id + "_death";
        protected override void Live(float dt) { body.vel.x = 0f; }
        protected override void Chase(float dt)
        {
            FaceTim(); body.vel.x = 0f;
            if (_cooldown > 0f || !body.grounded) return;
            float adx = Mathf.Abs(TimDx);
            if (adx < data.attackRange && Combat.CanStartWindup(this, WindupTime)) { Wind("windup", data.id + "_inflate", WindupTime); return; }
            if (adx >= data.attackRange) { HopOff(6f); Sfx.I?.Play("toad_hop", 0.4f, 1.1f, x: body.pos.x); }
        }
        protected override void Act(float dt)
        {
            body.vel.x = 0f; FaceTim();
            if (stateT < WindupTime - 0.0005f) return;
            EndWindup(); fx.outline = 0f;
            for (int i = 0; i < (elite ? 5 : 3); i++) Bubble.Blow(body.pos + new Vector2(facing * 0.9f, 1.1f), new Vector2(facing * (2.4f + 0.5f * i), 1.4f - 0.9f * i), data.attack, this);
            Sfx.I?.Play("bubble", 0.9f, 0.7f, x: body.pos.x); Punish(data.id + "_deflate");
        }
    }
}
