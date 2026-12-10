using UnityEngine;

namespace Kitchen
{
    /// <summary>Dough toad (wiki entities/dough-toad): the spore toad's sheets in raw dough. Sleeps until it notices Tim, swells, leaps above
    /// him and comes down on its belly; where it fell the floor is sticky.</summary>
    public class DoughToad : Beast
    {
        float _x, _top, _dur, _leapT, _bubble; Solid _surf; bool _hit; int _leaps;
        const float G = 46f;
        protected override string RunAnim => data.id + "_idle";
        protected override float NoticeTime => 0.6f;
        protected override float AfterPunish => 1f;
        protected override float PrePopTime => 0.05f;
        protected override string PrePopAnim => data.id + "_death";
        protected override bool Falls => stateName != "attack";

        protected override void Live(float dt)
        {
            body.vel.x = 0f; _bubble += dt;
            float b = Mathf.Sin(_bubble * 1.6f); fx.hold = new Vector2(1f + 0.04f * b, 1f + 0.05f * b);       // asleep: breathes like rising dough
        }

        protected override void Chase(float dt)
        {
            FaceTim(); body.vel.x = 0f;
            float adx = Mathf.Abs(TimDx);
            if (_cooldown > 0f || !body.grounded) return;
            if (adx < data.attackRange && Mathf.Abs(TimDy) < 4f) { if (Combat.CanStartWindup(this, WindupTime)) Windup(); return; }
            if (ChangeLevel()) return;
            HopOff(6f); Sfx.I?.Play("toad_hop", 0.4f, 0.9f, x: body.pos.x);
        }

        void Windup() { _hit = false; Wind("windup", data.id + "_inflate", WindupTime); Aim(); }

        void Aim()
        {
            if (stripe != null && Committed || !TimAlive) return;
            _x = Mathf.Clamp(Tim.body.pos.x, zone.xMin + 1.2f, zone.xMax - 1.2f);
            _surf = Tim.body.grounded && Tim.body.ground != null ? Tim.body.ground : Arena.I.SurfaceBelow(_x, Tim.body.pos.y + 0.1f);
            _top = _surf != null ? _surf.Top : body.pos.y;
            Mark(_x - 1.5f, _x + 1.5f, _top, _surf);
        }

        protected override void Act(float dt)
        {
            if (stateName == "windup")
            {
                body.vel.x = 0f; FaceTim(); Aim(); Pulse(stateT / WindupTime);
                if (stateT < WindupTime - 0.0005f) return;
                EndWindup(); fx.outline = 0f; SetState("attack"); Play(data.id + "_leap"); _leapT = 0f;
                // up above Tim's head, then straight down on the mark
                float peak = Mathf.Max(_top, body.pos.y) + 3.4f, up = Mathf.Sqrt(2f * G * (peak - body.pos.y));
                _dur = up / G + Mathf.Sqrt(2f * (peak - _top) / G);
                body.vel = new Vector2((_x - body.pos.x) / _dur, up); body.ignore = body.ground; body.ignoreTimer = _dur * 0.5f; body.grounded = false;
                column = Telegraphs.I?.Column(_x, 2.2f, _top, _top + 3.4f);
                fx.hold = new Vector2(0.85f, 1.2f); Sfx.I?.Play("dough_leap", 0.9f, x: body.pos.x);
                return;
            }
            _leapT += dt; Pulse(Mathf.Clamp01(_leapT / _dur));
            body.vel.y = Mathf.Max(body.vel.y - G * dt, -24f);
            if (dt > 0f) body.vel.x = _leapT < _dur ? (_x - body.pos.x) / Mathf.Max(dt, _dur - _leapT + dt) : 0f;
            var belly = new Rect(_x - 1.2f, _top, 2.4f, 1.2f);
            if (body.vel.y < 0f && !_hit && body.pos.y < _top + 0.9f && HitTim(belly, data.attack) != HitResult.Ignored) _hit = true;
            if (!body.grounded || _leapT < 0.15f) return;
            if (!_hit && Mathf.Abs(body.pos.y - _top) < 0.4f) HitTim(belly, data.attack);
            body.vel = Vector2.zero; fx.Squash(1.5f, 0.5f);
            Patch.Put(Patch.Kind.Dough, body.pos, 2.8f, 5f);
            Fx.I?.Shake(0.45f, Vector2.down); Sfx.I?.Play("dough_slap", 1f, x: body.pos.x);
            for (int s = -1; s <= 1; s += 2) Fx.I?.Spawn("vfx_dust", body.pos + new Vector2(s * 1.1f, 0f), 0f, 1.3f, s, 18);
            if (elite && ++_leaps < 2 && TimAlive) { ClearMarks(); Windup(); return; }
            _leaps = 0; Punish(data.id + "_pancake");
        }

        protected override void OnInterrupted() { base.OnInterrupted(); _leaps = 0; }
    }
}
