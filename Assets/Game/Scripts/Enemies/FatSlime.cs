using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>The King's own game (wiki world/glutton-king-kitchen): a slime fed for years. Jumps out of the picture and comes down with a wave
    /// running both ways along the floor.</summary>
    public class FatSlime : Beast
    {
        float _x, _top, _wave; Solid _surf; bool _hit, _waveHit; DangerShape _l, _r;
        protected override bool PopsItself => true;
        protected override string RunAnim => data.id + "_hop"; protected override string IdleAnim => data.id + "_hop"; protected override string TossedAnim => data.id + "_leap";
        protected override bool Falls => stateName is not ("rise" or "fall");
        protected override void Live(float dt) { body.vel.x = 0f; }
        protected override void Chase(float dt)
        {
            FaceTim(); bool air = anim.Frame is 2 or 3; body.vel.x = air ? facing * data.moveSpeed * 1.5f : 0f;
            if (_cooldown > 0f || !body.grounded || air || Mathf.Abs(TimDx) > data.attackRange || !Combat.CanStartWindup(this, WindupTime)) return;
            _hit = _waveHit = false; Wind("windup", data.id + "_windup", WindupTime); Aim();
        }
        void Aim()
        {
            if (stripe != null && Committed || !TimAlive) return;
            _x = Mathf.Clamp(Tim.body.pos.x, zone.xMin + 1.2f, zone.xMax - 1.2f); _surf = Tim.Grounded && Tim.body.ground != null ? Tim.body.ground : Arena.I.SurfaceBelow(_x, Tim.body.pos.y + 0.1f); _top = _surf != null ? _surf.Top : body.pos.y; Mark(_x - 1.5f, _x + 1.5f, _top, _surf);
        }
        protected override void Act(float dt)
        {
            switch (stateName)
            {
                case "windup":
                    body.vel.x = 0f; float k = stateT / WindupTime; Aim(); Pulse(k); fx.hold = new Vector2(1f + 0.3f * k, 1f - 0.45f * k);
                    if (stateT < WindupTime - 0.0005f) return;
                    EndWindup(); fx.outline = 0f; fx.hold = new Vector2(0.8f, 1.3f); SetState("rise"); Play(data.id + "_leap"); column = Telegraphs.I?.Column(_x, 2.6f, _top, _top + 9f); _l = Telegraphs.I?.Stripe(_x - WaveReach - 0.35f, _x - 1.5f, _top, _surf); _r = Telegraphs.I?.Stripe(_x + 1.5f, _x + WaveReach + 0.35f, _top, _surf); Sfx.I?.Play("slime_leap", 1f, 0.7f, x: body.pos.x); return;      // the wave will run this far
                case "rise": Pulse(0.6f); Sides(stateT); body.collide = false; body.vel = new Vector2(0f, 34f); if (stateT < 0.45f) return; body.pos = new Vector2(_x, _top + 13f); SetState("fall"); return;
                case "fall":
                    Pulse(1f); Sides(1f); body.vel = new Vector2(0f, -30f);
                    if (!_hit && body.pos.y < _top + 1.6f && HitTim(new Rect(_x - 1.3f, _top, 2.6f, 1.6f), data.attack) != HitResult.Ignored) _hit = true;
                    if (body.pos.y > _top + 0.4f) return;
                    body.pos = new Vector2(_x, _top + 0.01f); body.vel = Vector2.zero; body.collide = true; body.grounded = true; fx.hold = Vector2.one; fx.Squash(1.6f, 0.45f); base.ClearMarks(); Fx.I?.Shake(0.6f, Vector2.down); Sfx.I?.Play("slime_land", 1f, 0.6f, x: _x);
                    SetState("wave"); _wave = 0.8f; Play(data.id + "_pancake"); return;
                case "wave":
                    body.vel.x = 0f; float was = _wave; _wave += 11f * dt;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float x = _x + s * _wave; if ((int)(_wave * 1.4f) != (int)(was * 1.4f)) Fx.I?.Spawn("vfx_dust", new Vector2(x, _top), 0f, 1.2f, s, 18);
                        if (!_waveHit && !_hit && HitTim(new Rect(x - 0.35f, _top, 0.7f, 0.55f), data.attack) != HitResult.Ignored) _waveHit = true;
                    }
                    // the marks shrink with the wave: what it has run over is safe again, the front is where the danger is (feel round 3)
                    if (_l != null) { float x0 = _x - WaveReach - 0.35f, x1 = _x - _wave + 0.35f; Telegraphs.Clip(ref x0, ref x1, _surf); if (x1 > x0) Telegraphs.I.Place(_l, new Rect(x0, _top - 0.03f, x1 - x0, Telegraphs.I.stripeHeight), 26); }
                    if (_r != null) { float x0 = _x + _wave - 0.35f, x1 = _x + WaveReach + 0.35f; Telegraphs.Clip(ref x0, ref x1, _surf); if (x1 > x0) Telegraphs.I.Place(_r, new Rect(x0, _top - 0.03f, x1 - x0, Telegraphs.I.stripeHeight), 26); }
                    if (_wave < WaveReach) return;
                    DropSides(); Punish(data.id + "_pancake"); return;
            }
        }
        const float WaveReach = 4.4f;
        void Sides(float k) { if (_l != null) Telegraphs.I.Pulse(_l, k); if (_r != null) Telegraphs.I.Pulse(_r, k); }
        void DropSides() { if (_l != null) Telegraphs.I?.Release(_l); if (_r != null) Telegraphs.I?.Release(_r); _l = _r = null; }
        protected override void ClearMarks() { base.ClearMarks(); DropSides(); }
        protected override void OnInterrupted() { base.OnInterrupted(); body.collide = true; }
    }
}
