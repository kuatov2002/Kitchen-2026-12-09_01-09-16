using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Ice shrimp (wiki entities/ice-shrimp): curls up and ricochets. The whole path is drawn before it goes: straight stretches from
    /// wall to wall. The Bong sends it back spinning into its neighbours.</summary>
    public class Shrimp : Beast
    {
        readonly List<Vector2> _path = new(); readonly List<DangerShape> _lines = new(); int _leg; bool _hit, _mine; const float Speed = 13f;
        protected override bool Falls => stateName is not ("windup" or "attack");
        protected override string RunAnim => data.id + "_crawl";
        protected override void Live(float dt) { body.vel.x = 0f; }
        protected override void Chase(float dt)
        {
            FaceTim(); if (ChangeLevel()) return;
            float adx = Mathf.Abs(TimDx);
            if (_cooldown <= 0f && body.grounded && adx < data.attackRange && Combat.CanStartWindup(this, WindupTime)) { Aim(); return; }
            bool moves = adx < 4f && WalkTo(body.pos.x - facing * 2f, data.moveSpeed); if (!moves) body.vel.x = 0f;
            Play(moves ? RunAnim : IdleAnim, false);
        }

        void Aim()
        {
            _hit = _mine = false; _leg = 0; Wind("windup", data.id + "_windup", WindupTime);
            // straight at Tim, then off the walls, the floor and the ceiling like a ball
            Vector2 p = body.pos + new Vector2(0f, 0.4f), d = (Tim.Center - p).normalized; if (Mathf.Abs(d.x) < 0.35f) d = new Vector2(Mathf.Sign(d.x == 0f ? 1f : d.x) * 0.35f, d.y).normalized;
            _path.Clear(); _path.Add(p);
            for (int k = 0; k < (elite ? 5 : 3); k++)
            {
                Vector2 step = d * 0.12f; float len = 0f; bool hx = false, hy = false;
                while (len < 9f)
                {
                    hx = Wall(p + new Vector2(step.x, 0f)); hy = Wall(p + new Vector2(0f, step.y));
                    if (hx || hy) break;
                    p += step; len += 0.12f;
                }
                _path.Add(p); if (!hx && !hy) break;
                d = new Vector2(hx ? -d.x : d.x, hy ? -d.y : d.y);
            }
            for (int k = 1; k < _path.Count; k++)
            {
                var s = Telegraphs.I?.Stripe(0f, 1f, 0f, null); if (s == null) continue;
                Vector2 a = _path[k - 1], b = _path[k]; float l = Vector2.Distance(a, b);
                Telegraphs.I.Place(s, new Rect((a + b) * 0.5f - new Vector2(l * 0.5f, 0.09f), new Vector2(l, 0.18f)), 26); s.go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg); _lines.Add(s);
            }
        }
        bool Wall(Vector2 p) => Arena.I.Blocked(p) || p.x < zone.xMin + 0.3f || p.x > zone.xMax - 0.3f || p.y < body.pos.y - 8f;

        protected override void Act(float dt)
        {
            if (stateName == "windup")
            {
                body.vel = Vector2.zero; float k = stateT / WindupTime; foreach (var s in _lines) if (s != null) Telegraphs.I.Pulse(s, k); fx.hold = Vector2.one * (1f - 0.12f * k);
                if (stateT < WindupTime - 0.0005f) return;
                EndWindup(); fx.hold = Vector2.one; SetState("attack"); Play(data.id + "_spin"); body.collide = false; _leg = 1; Sfx.I?.Play("shrimp_go", 0.8f, x: body.pos.x); return;
            }
            var at = body.pos + new Vector2(0f, 0.4f); var to = _path[Mathf.Min(_leg, _path.Count - 1)] - at;
            if (to.magnitude < Speed * dt * 1.2f)
            {
                if (_leg < _path.Count - 1) { Sfx.I?.Play("shrimp_bounce", 0.7f, 1f + 0.08f * _leg, x: at.x); Fx.I?.Spawn("vfx_impact", at, 0f, 0.5f, 1, 24); fx.Squash(0.7f, 1.3f); }
                if (_leg - 1 < _lines.Count && _lines[_leg - 1] != null) { Release(_leg - 1); }
                if (++_leg >= _path.Count) { body.collide = true; body.vel = Vector2.zero; Punish(data.id + "_dizzy"); return; }
                to = _path[_leg] - at; _hit = false;
            }
            body.vel = to.normalized * Speed; facing = body.vel.x >= 0f ? 1 : -1;
            var box = new Rect(at.x - 0.4f, at.y - 0.4f, 0.8f, 0.8f);
            if (_mine) { foreach (var e in Combat.Enemies) if (e != this && e.Targetable && box.Overlaps(e.Hurtbox)) { e.TakeHit(new HitInfo { team = Team.Player, damage = 15f, point = e.Center, dir = facing, knockDistance = 0.8f, knockTime = 0.2f, stun = 1f, stunsHeavy = true, power = 2, hitstopFrames = 5, source = this }); body.collide = true; Punish(data.id + "_dizzy"); return; } return; }
            if (_hit) return;
            var r = HitTim(box, data.attack);
            if (r == HitResult.Ignored) return;
            _hit = true;
            if (r != HitResult.Blocked) return;
            // off the pan: back where it came from, now as Tim's own ball
            stunLeft = hitstunLeft = 0f; _mine = true; SetState("attack"); Play(data.id + "_spin"); body.collide = false; ClearMarks();
            var away = at + new Vector2(Tim.facing * 8f, 1f); _path.Clear(); _path.Add(at); _path.Add(away); _leg = 1; Sfx.I?.Play("reflect", 0.8f, x: at.x);
        }
        void Release(int i) { var s = _lines[i]; s.go.transform.rotation = Quaternion.identity; Telegraphs.I?.Release(s); _lines[i] = null; }
        protected override void ClearMarks() { base.ClearMarks(); for (int i = 0; i < _lines.Count; i++) if (_lines[i] != null) Release(i); _lines.Clear(); }
        protected override void OnInterrupted() { base.OnInterrupted(); body.collide = true; }
    }
}
