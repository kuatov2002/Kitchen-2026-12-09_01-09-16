using UnityEngine;

namespace Kitchen
{
    /// <summary>Oven salamander (wiki entities/oven-salamander): backs off for a run-up, lies flat with its tail on fire and tears along the
    /// floor; the trail burns behind it. Jump over it. Runs into the Bong or a wall and is dazed.</summary>
    public class Salamander : Beast
    {
        int _runs; float _x1, _x0, _time; bool _hit; Blaze _trail;
        const float Far = 7f, Speed = 14f;
        protected override string RunAnim => data.id + "_walk";
        protected override float AfterPunish => 0.9f;

        protected override void Live(float dt)
        {
            body.vel.x = 0f;
            fx.hold = new Vector2(1f + 0.03f * Mathf.Sin(stateT * 2f), 1f - 0.03f * Mathf.Sin(stateT * 2f));
        }

        protected override void Chase(float dt)
        {
            FaceTim();
            if (ChangeLevel()) return;
            float adx = Mathf.Abs(TimDx);
            if (_cooldown <= 0f && body.grounded && Mathf.Abs(TimDy) < 1.6f && adx < 8f && (adx > 4f || stateT > 1.4f) && Reach(facing, 2f) > 1.5f && Combat.CanStartWindup(this, WindupTime)) { Windup(facing); return; }
            // backs away for the run-up, comes closer from afar
            float want = adx < 4.8f ? body.pos.x - facing * 2f : adx > 7f ? Tim.body.pos.x : body.pos.x;
            bool moves = WalkTo(want, data.moveSpeed);
            Play(!moves ? IdleAnim : body.vel.x * facing > 0f ? RunAnim : data.id + "_back", false);
        }

        void Windup(int dir)
        {
            facing = dir; _hit = false;
            Wind("windup", data.id + "_windup", WindupTime);
            _x0 = body.pos.x; _x1 = _x0 + dir * Mathf.Max(1f, Reach(dir, Far));
            float a = _x0 + dir * body.size.x * 0.4f, b = _x1 + dir * body.size.x * 0.5f;
            Mark(Mathf.Min(a, b), Mathf.Max(a, b), body.pos.y, body.ground);
        }

        protected override void Act(float dt)
        {
            if (stateName == "windup")
            {
                body.vel.x = 0f; float k = stateT / WindupTime; Pulse(k); fx.hold = new Vector2(1f + 0.14f * k, 1f - 0.18f * k);
                if (stateT < WindupTime - 0.0005f) return;
                EndWindup(); fx.hold = new Vector2(1.15f, 0.9f);
                SetState("attack"); Play(data.id + "_dash"); _time = Mathf.Abs(_x1 - _x0) / Speed;
                _trail = Blaze.Put(body.pos.x - 0.3f, body.pos.x + 0.3f, body.pos.y, _time + 1.4f, 6f, body.ground);
                Sfx.I?.Play("salamander_dash", 0.9f, x: body.pos.x); Fx.I?.Shake(0.12f, new Vector2(facing, 0f));
                return;
            }
            Pulse(1f);
            body.vel.x = facing * Speed;
            float tail = body.pos.x - facing * 0.9f;
            if ((tail - _x0) * facing > 0f) _trail?.Grow(Mathf.Min(_x0, tail), Mathf.Max(_x0, tail));
            if (!_hit)
            {
                var r = HitTim(new Rect(body.pos.x - body.size.x * 0.45f, body.pos.y, body.size.x * 0.9f, 0.6f), data.attack);
                if (r == HitResult.Blocked) { _hit = true; _runs = 0; Stun(1.2f); Play(data.id + "_bonk"); return; }      // head first into the pan
                if (r != HitResult.Ignored) _hit = true;
            }
            bool wall = body.wallDir == facing;
            if (stateT < _time && !wall) return;
            body.vel.x = 0f; _trail = null;
            if (wall) { Fx.I?.Shake(0.25f, new Vector2(facing, 0f)); Sfx.I?.Play("body_thud_heavy", 0.8f, x: body.pos.x); }
            if (elite && ++_runs < 2 && TimAlive) { ClearMarks(); Windup(-facing); return; }      // garnished: turns round on the spot and runs back
            _runs = 0; _bonked = wall; Punish(data.id + (wall ? "_bonk" : "_spent"));
            Fx.I?.Spawn("vfx_steam", body.pos + new Vector2(0f, 0.6f), 0f, 0.9f, 1, Fx.CloudOrder);
        }

        bool _bonked; protected override float PunishTime => _bonked ? 1.3f : base.PunishTime;      // head first into the wall: longer to come round
        protected override void OnInterrupted() { base.OnInterrupted(); _runs = 0; _trail = null; }
    }
}
