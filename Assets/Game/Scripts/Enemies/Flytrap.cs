using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Flytrap (wiki entities/flytrap): rooted, but it decides where one may stand. Snaps at whoever comes near, beasts included,
    /// and chews with its eyes shut.</summary>
    public class Flytrap : Beast
    {
        const float Half = 1.3f; float _hold; int _snaps; bool _hit;
        protected override string RunAnim => data.id + "_idle";
        protected override float NoticeTime => 0.2f;
        protected override void OnInit() { base.OnInit(); _hold = 0f; _snaps = 0; }
        protected override void Live(float dt) { body.vel.x = 0f; fx.hold = new Vector2(1f + 0.03f * Mathf.Sin(stateT * 2.2f), 1f - 0.03f * Mathf.Sin(stateT * 2.2f)); }
        protected override void Chase(float dt)
        {
            body.vel.x = 0f; FaceTim();
            if (_cooldown > 0f || Mathf.Abs(TimDx) > data.attackRange || Mathf.Abs(TimDy) > 2f || !Combat.CanStartWindup(this, WindupTime)) return;
            Snap(facing);
        }
        void Snap(int d)
        {
            facing = d; _hit = false; Wind("windup", data.id + "_windup", WindupTime); float x = body.pos.x + d * 0.9f;
            Mark(x - Half, x + Half, body.pos.y, body.ground); column = Telegraphs.I?.Column(x, 2.2f, body.pos.y, body.pos.y + 2.2f);
        }
        protected override void Act(float dt)
        {
            body.vel.x = 0f; float x = body.pos.x + facing * 0.9f;
            if (stateName == "windup")
            {
                Pulse(stateT / WindupTime);
                if (stateT < WindupTime - 0.0005f) return;
                EndWindup(); fx.outline = 0f; SetState("attack"); Play(data.id + "_snap"); fx.Squash(1.25f, 0.8f); Sfx.I?.Play("trap_snap", 1f, x: body.pos.x); Fx.I?.Shake(0.25f, Vector2.up);
                // a light beast in the jaws is lunch
                foreach (var e in Combat.Enemies.ToArray()) if (e != this && !e.dead && !e.IsBoss && e.data.weight == Weight.Light && e.data.id != data.id && new Rect(x - Half, body.pos.y, Half * 2f, 2.2f).Overlaps(e.Hurtbox)) { e.Scald(9999f); Sfx.I?.Play("gulp", 0.8f, x: body.pos.x); }
                return;
            }
            if (_hold > 0f) { Hold(dt); return; }
            if (!_hit && stateT < 0.14f)
            {
                var r = HitTim(new Rect(x - Half + 0.2f, body.pos.y, Half * 2f - 0.4f, 2f), data.attack);
                if (r == HitResult.Hit && Tim.state != Player.State.Dead) { _hold = 1f; Tim.ForceState(Player.State.Move); return; }
                if (r != HitResult.Ignored) _hit = true;
            }
            if (stateT < 0.3f) return;
            if (elite && ++_snaps < 2 && TimAlive) { ClearMarks(); Snap(-facing); return; }
            _snaps = 0; Punish(data.id + "_chew");
        }
        /// <summary>In the jaws: every swing and every roll cuts the time in two.</summary>
        void Hold(float dt)
        {
            _hold -= dt;
            if (Tim.state == Player.State.Roll) { _hold = 0f; fx.Squash(1.12f, 0.9f); Sfx.I?.Play("body_thud", 0.6f, 1.3f, x: body.pos.x); }      // a roll slips out of the jaws at once (feel round 6)
            else if (Tim.state is Player.State.Attack or Player.State.Throw) { _hold *= 0.5f; fx.Squash(1.12f, 0.9f); Sfx.I?.Play("body_thud", 0.6f, 1.3f, x: body.pos.x); Tim.ForceState(Player.State.Move); if (_hold < 0.2f) _hold = 0f; }
            if (_hold > 0f && Tim.state != Player.State.Dead) { Tim.Held = true; Tim.body.pos = body.pos + new Vector2(facing * 0.9f, 0.5f + 0.06f * Mathf.Sin(stateT * 40f)); Tim.body.vel = Vector2.zero; return; }
            _hold = 0f; _snaps = 0; Tim.Held = false; Tim.SetInvulnUntil(GameTime.Now + 0.6f); if (Tim.state != Player.State.Roll) Tim.body.vel = new Vector2(facing * 4f, 8f); Punish(data.id + "_chew");
        }
        protected override void OnInterrupted() { base.OnInterrupted(); if (_hold > 0f && Tim) Tim.Held = false; _hold = 0f; _snaps = 0; }
    }
}
