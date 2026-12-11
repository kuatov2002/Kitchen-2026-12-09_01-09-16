using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Frost slime (wiki entities/frost-slime): the truffle slime's sheets in ice. Leaps like it, but leaves a crust of ice where it
    /// lands, and from afar slides along the floor on its belly.</summary>
    public class FrostSlime : Beast
    {
        float _x, _top, _x1, _t, _dur; Solid _surf; bool _hit, _slide; int _runs; const float G = 52f;
        protected override bool PopsItself => true;
        protected override string RunAnim => data.id + "_hop"; protected override string IdleAnim => data.id + "_hop";
        protected override string TossedAnim => data.id + "_leap";
        protected override bool Falls => stateName != "attack" || _slide;
        protected override void Live(float dt) { body.vel.x = 0f; }
        protected override void Chase(float dt)
        {
            FaceTim(); float adx = Mathf.Abs(TimDx); bool air = anim.Frame is 2 or 3; body.vel.x = air ? facing * data.moveSpeed * (adx > 5f ? 3f : 1.6f) : 0f;
            if (_cooldown > 0f || !body.grounded || air || Mathf.Abs(TimDy) > 6f) return;
            if (adx < (Mathf.Abs(TimDy) > 1f ? 7.5f : 3f) && Combat.CanStartWindup(this, WindupTime)) { _slide = false; _hit = false; Wind("windup", data.id + "_windup", WindupTime); Aim(); }
            else if (adx > 4f && adx < 8f && Mathf.Abs(TimDy) < 1f && Reach(facing, 3f) > 2.5f && Combat.CanStartWindup(this, WindupTime + 0.1f)) Slide(facing);
        }
        void Slide(int d) { facing = d; _slide = true; _hit = false; voiced = data.attack2; Wind("windup", data.id + "_windup", WindupTime + 0.1f); float x0 = body.pos.x; _x1 = x0 + d * Reach(d, 6f); float a = x0 + d * 0.5f, b = _x1 + d * 0.6f; Mark(Mathf.Min(a, b), Mathf.Max(a, b), body.pos.y, body.ground); }
        void Aim()
        {
            if (stripe != null && Committed || !TimAlive) return;
            _x = Mathf.Clamp(Tim.body.pos.x, zone.xMin, zone.xMax); _surf = Tim.body.grounded && Tim.body.ground != null ? Tim.body.ground : Arena.I.SurfaceBelow(_x, Tim.body.pos.y + 0.1f); _top = _surf != null ? _surf.Top : body.pos.y; Mark(_x - 0.78f, _x + 0.78f, _top, _surf);
        }
        protected override void Act(float dt)
        {
            float w = WindupTime + (_slide ? 0.1f : 0f);
            if (stateName == "windup")
            {
                body.vel.x = 0f; float k = stateT / w; if (!_slide) { FaceTim(); Aim(); } Pulse(k); fx.hold = new Vector2(1f + 0.35f * k, 1f - 0.4f * k);
                if (stateT < w - 0.0005f) return;
                EndWindup(); fx.outline = 0f; SetState("attack"); _t = 0f;
                if (_slide) { Play(data.id + "_pancake"); fx.hold = new Vector2(1.3f, 0.7f); Sfx.I?.Play("ice_slide", 0.8f, x: body.pos.x); return; }
                Play(data.id + "_leap"); float dy = _top - body.pos.y; _dur = Mathf.Clamp(0.34f + Mathf.Abs(_x - body.pos.x) * 0.025f + Mathf.Max(0f, dy) * 0.035f, 0.34f, 0.54f);
                body.vel = new Vector2((_x - body.pos.x) / _dur, (dy + 0.5f * G * _dur * _dur) / _dur + G / 120f); if (dy < -0.5f) { body.ignore = body.ground; body.ignoreTimer = _dur + 0.2f; } body.grounded = false;
                fx.hold = new Vector2(0.82f, 1.25f); column = Telegraphs.I?.Column(_x, 1.4f, _top, _top + 2.6f); Sfx.I?.Play("slime_leap", 0.8f, 1.15f, x: body.pos.x); return;
            }
            Pulse(1f); _t += dt;
            if (_slide)
            {
                body.vel.x = facing * 11f;
                if (!_hit && HitTim(new Rect(body.pos.x - 0.6f, body.pos.y, 1.2f, 0.6f), data.attack) != HitResult.Ignored) _hit = true;
                if ((_x1 - body.pos.x) * facing > 0f && body.wallDir != facing && _t < 1f) return;
                body.vel.x = 0f; if (elite && ++_runs < 2 && TimAlive) { ClearMarks(); Slide(-facing); return; }
                _runs = 0; Punish(data.id + "_pancake"); return;
            }
            body.vel.y -= G * dt; if (dt > 0f && _t < _dur) body.vel.x = (_x - body.pos.x) / Mathf.Max(dt, _dur - _t + dt);
            if (body.vel.y < 0f && !_hit && body.pos.y <= _top + 0.8f && HitTim(new Rect(_x - 0.6f, body.pos.y, 1.2f, 0.6f), data.attack) != HitResult.Ignored) _hit = true;
            if (!body.grounded || _t < 0.1f) return;
            body.vel = Vector2.zero; fx.Squash(1.6f, 0.45f); Patch.Put(Patch.Kind.Ice, body.pos, 2.4f, 6f); Fx.I?.Spawn("vfx_ice", body.pos + new Vector2(0f, 0.2f), 0f, 0.8f, 1, 24); Sfx.I?.Play("slime_land", 0.8f, 1.2f, x: body.pos.x); Fx.I?.Shake(0.12f, Vector2.down);
            Punish(data.id + "_pancake");
        }
        protected override void OnInterrupted() { base.OnInterrupted(); _runs = 0; }
    }
}
