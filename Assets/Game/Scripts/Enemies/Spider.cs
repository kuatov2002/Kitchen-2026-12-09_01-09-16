using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Pumpkin spider (wiki entities/pumpkin-spider): knits under the ceiling, drops on whoever passes below, spits balls of sticky web.</summary>
    public class Spider : Beast
    {
        bool _up, _hit; float _floor, _vy; Solid _surf; LineRenderer _thread; Vector2 _hang;
        protected override string RunAnim => data.id + "_walk";
        protected override bool Falls => !_up && stateName != "drop";
        float SpitTime => elite ? Mathf.Max(EliteWindup, data.attack2.windup) * GameSettings.TelegraphMult : data.attack2.Windup;
        protected override void OnInit()
        {
            base.OnInit(); _hit = false;
            // under the ceiling, if there is one within reach above the mark
            float y = body.pos.y; while (y < zone.yMax - 0.2f && !Arena.I.Blocked(new Vector2(body.pos.x, y + body.size.y + 0.4f))) y += 0.25f;
            _up = y - body.pos.y > 2.5f && spawnId != -2; if (_up) { _hang = new Vector2(body.pos.x, y); body.pos = _hang; }
            Thread(_up); Play(data.id + (_up ? "_hang" : "_idle"));
        }
        void Thread(bool on)
        {
            if (!_thread && on) { var go = new GameObject("thread"); go.transform.SetParent(transform.parent, false); _thread = go.AddComponent<LineRenderer>(); _thread.sharedMaterial = spriteRenderer.sharedMaterial; _thread.startWidth = _thread.endWidth = 0.05f; _thread.startColor = _thread.endColor = new Color(0.93f, 0.9f, 0.82f, 0.9f); _thread.sortingOrder = 9; _thread.positionCount = 2; }
            if (_thread) _thread.enabled = on;
        }
        protected override void Live(float dt) { body.vel = Vector2.zero; if (_up) Hanging(); }
        void Hanging()
        {
            body.vel = Vector2.zero; body.pos = _hang + new Vector2(0f, 0.12f * Mathf.Sin(stateT * 2f)); if (_thread) { _thread.SetPosition(0, (Vector3)(_hang + new Vector2(0f, body.size.y + 1.5f))); _thread.SetPosition(1, (Vector3)(body.pos + new Vector2(0f, body.size.y * 0.8f))); }
            if (!TimAlive || Mathf.Abs(TimDx) > 1.5f || TimDy > 0f || !Combat.CanStartWindup(this, WindupTime)) return;
            _hit = false; Wind("windup", data.id + "_hang", WindupTime); Sfx.I?.Play("thread", 0.8f, x: body.pos.x);
            _surf = Arena.I.SurfaceBelow(body.pos.x, Tim.body.pos.y + 0.2f); _floor = _surf != null ? _surf.Top : Tim.body.pos.y; Mark(body.pos.x - 0.9f, body.pos.x + 0.9f, _floor, _surf); column = Telegraphs.I?.Column(body.pos.x, 1.6f, _floor, body.pos.y);
        }
        protected override void Notice() { if (!_up) base.Notice(); }
        public override void Alert() { if (!_up) base.Alert(); }
        protected override void Chase(float dt)
        {
            FaceTim(); if (_up) { Hanging(); return; }
            if (ChangeLevel()) return;
            float adx = Mathf.Abs(TimDx);
            if (_cooldown <= 0f && body.grounded && adx is > 2f and < 9f && Combat.CanStartWindup(this, SpitTime)) { voiced = data.attack2; Wind("spit", data.id + "_windup", SpitTime); _floor = Tim.body.pos.x; _surf = Arena.I.SurfaceBelow(_floor, Tim.body.pos.y + 0.2f); Mark(_floor - 0.9f, _floor + 0.9f, _surf != null ? _surf.Top : Tim.body.pos.y, _surf); return; }
            bool moves = adx < 3f ? WalkTo(body.pos.x - facing * 2f, data.moveSpeed) : adx > 7f && WalkTo(Tim.body.pos.x, data.moveSpeed); if (!moves) body.vel.x = 0f; Play(moves ? RunAnim : IdleAnim, false);
        }
        protected override void Act(float dt)
        {
            switch (stateName)
            {
                case "windup":
                    Pulse(stateT / WindupTime); body.vel = Vector2.zero; fx.offset = new Vector2(Mathf.Sin(stateT * 60f) * 0.05f, 0f);
                    if (stateT < WindupTime - 0.0005f) return;
                    EndWindup(); fx.offset = Vector2.zero; fx.outline = 0f; _up = false; Thread(false); SetState("drop"); Play(data.id + "_drop"); _vy = 4f; return;
                case "drop":
                    Pulse(1f); _vy += 70f * dt; body.vel = new Vector2(0f, -_vy); body.ignore = null;
                    if (!_hit && body.pos.y < _floor + 1.4f && HitTim(new Rect(body.pos.x - 0.75f, body.pos.y, 1.5f, 0.9f), data.attack) != HitResult.Ignored) _hit = true;
                    if (!body.grounded && stateT < 1.5f) return;
                    body.vel = Vector2.zero; fx.Squash(1.4f, 0.6f); Fx.I?.Shake(0.2f, Vector2.down); Fx.I?.Spawn("vfx_dust", body.pos, 0f, 1.1f, 1, 18); Sfx.I?.Play("slime_land", 0.9f, 0.8f, x: body.pos.x); Punish(data.id + "_back"); return;
                case "spit":
                    body.vel.x = 0f; Pulse(stateT / SpitTime);
                    if (stateT < SpitTime - 0.0005f) return;
                    EndWindup(); fx.outline = 0f; ClearMarks(); SetState("spat"); Play(data.id + "_spit"); Sfx.I?.Play("web_spit", 0.8f, x: body.pos.x);
                    for (int i = elite ? -1 : 0; i <= (elite ? 1 : 0); i++)
                    {
                        var from = body.pos + new Vector2(facing * 0.5f, 0.9f); float x = _floor + i * 2.4f, g = 26f, up = 10f, fly = 2f * up / g + 0.05f; var p = Projectile.Lob(from, new Vector2((x - from.x) / fly, up), g, data.attack2, this);
                        p.Dress(Content.Spr("web_ball"), 1f, at => { var s = Arena.I.SurfaceBelow(at.x, at.y + 0.5f); Patch.Put(Patch.Kind.Honey, new Vector2(at.x, s != null ? s.Top : at.y), 2.2f, 5f); Sfx.I?.Play("slime_land", 0.4f, 1.5f, x: at.x); }); p.Mark(new Vector2(x, Tim.body.pos.y));
                    }
                    return;
                case "spat": body.vel.x = 0f; if (stateT > 0.3f) { _cooldown = 1.4f; GoOn(); } return;
            }
        }
        protected override void OnInterrupted() { base.OnInterrupted(); fx.offset = Vector2.zero; _up = false; Thread(false); }
        protected override void OnDespawn() { base.OnDespawn(); Thread(false); }
    }
}
