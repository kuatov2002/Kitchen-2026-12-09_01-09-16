using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Pepper wasp (wiki entities/pepper-bee): hangs at an upper corner and dives along a straight line; burns the floor where the sting
    /// goes in, and is stuck there.</summary>
    public class Wasp : Beast
    {
        Vector2 _from, _to; float _bob, _dur; bool _hit; int _runs; Solid _surf; const float Speed = 17f;
        protected override bool Falls => stunLeft > 0f;
        protected override string RunAnim => data.id + "_fly";
        protected override void OnInit() { base.OnInit(); body.collide = false; _runs = 0; _bob = Random.value * 6f; }
        protected override void Live(float dt) { _bob += dt; body.vel = new Vector2(Mathf.Cos(_bob * 1.7f), Mathf.Sin(_bob * 3.1f)) * 0.8f; facing = body.vel.x >= 0f ? 1 : -1; }
        protected override void Chase(float dt)
        {
            FaceTim(); _bob += dt; float side = TimDx > 0f ? -1f : 1f;
            var at = new Vector2(Mathf.Clamp(Tim.body.pos.x + side * 3.8f, zone.xMin + 1f, zone.xMax - 1f), Mathf.Clamp(Tim.body.pos.y + 3.4f, zone.yMin + 2f, zone.yMax - 1f)) + new Vector2(Mathf.Sin(_bob * 5f), Mathf.Cos(_bob * 4f)) * 0.25f;
            body.vel = Vector2.MoveTowards(body.vel, Vector2.ClampMagnitude((at - body.pos) * 2.5f, data.moveSpeed), 26f * dt);
            if (_cooldown > 0f || TimDy > -1.6f || Mathf.Abs(TimDx) is < 1.6f or > 6f || !Combat.CanStartWindup(this, WindupTime)) return;
            Aim();
        }
        void Aim() { FaceTim(); _hit = false; Wind("windup", data.id + "_windup", WindupTime); Lay(); }
        /// <summary>The whole way is drawn down to the floor; until the point of no return it follows Tim.</summary>
        void Lay()
        {
            if (stripe != null && Committed) return;
            _from = body.pos; float x = Mathf.Clamp(Tim.body.pos.x, zone.xMin + 0.5f, zone.xMax - 0.5f); _surf = Tim.Grounded && Tim.body.ground != null ? Tim.body.ground : Arena.I.SurfaceBelow(x, Tim.body.pos.y + 0.1f);
            _to = new Vector2(x, _surf != null ? _surf.Top : Tim.body.pos.y); var d = _to - _from;
            if (stripe == null) stripe = Telegraphs.I?.Stripe(0f, 1f, _from.y, null);
            if (stripe != null) Telegraphs.I.Line(stripe, _from, _to, 0.24f);
        }
        protected override void Act(float dt)
        {
            if (stateName == "windup")
            {
                body.vel = Vector2.zero; Lay(); Pulse(stateT / WindupTime); fx.offset = new Vector2(Mathf.Sin(stateT * 80f) * 0.03f, 0f);
                if (stateT < WindupTime - 0.0005f) return;
                EndWindup(); fx.offset = Vector2.zero; SetState("attack"); Play(data.id + "_dive"); _dur = Mathf.Max(0.12f, (_to - _from).magnitude / Speed); Sfx.I?.Play("wasp_dive", 0.9f, x: body.pos.x); return;
            }
            Pulse(1f); float k = Mathf.Clamp01(stateT / _dur); body.vel = Vector2.zero; body.pos = Vector2.Lerp(_from, _to, k);
            if (!_hit) { var r = HitTim(new Rect(body.pos.x - 0.45f, body.pos.y - 0.1f, 0.9f, 0.9f), data.attack); if (r == HitResult.Blocked) { _hit = true; _runs = 0; body.collide = true; Stun(1.3f); return; } if (r != HitResult.Ignored) _hit = true; }
            if (k < 1f) return;
            if (Level.I && Level.I.things.Exists(t => t is Bog b && b.pit.Contains(_to + new Vector2(0f, 0.1f)))) Fx.I?.Spawn("vfx_steam", _to, 0f, 1f, 1, Fx.CloudOrder);      // a bog puts the fire out: under its surface it would burn unseen
            else Blaze.Put(_to.x - 0.8f, _to.x + 0.8f, _to.y, 2f, 5f, _surf); Fx.I?.Spawn("vfx_dust", _to, 0f, 0.8f, facing, 18); Sfx.I?.Play("body_thud", 0.7f, 1.4f, x: _to.x); fx.Squash(1.25f, 0.8f);
            if (elite && !_hit && ++_runs < 2 && TimAlive) { ClearMarks(); body.pos += new Vector2(-facing * 1.5f, 2.6f); Aim(); return; }
            _runs = 0; Punish(data.id + "_stuck");
        }
        protected override void OnInterrupted() { base.OnInterrupted(); fx.offset = Vector2.zero; _runs = 0; body.collide = true; }
        protected override void OnRecoverFromHit() { base.OnRecoverFromHit(); body.collide = false; body.vel = Vector2.zero; }
    }
}
