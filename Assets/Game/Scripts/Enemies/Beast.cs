using UnityEngine;

namespace Kitchen
{
    /// <summary>What the beasts past the Cellar share: danger marks that clean up after themselves, getting to Tim's level,
    /// and the plain cycle notice, chase, windup, attack, punish.</summary>
    public abstract class Beast : Enemy
    {
        protected DangerShape stripe, column;
        protected virtual float NoticeTime => 0.45f;
        protected virtual float AfterPunish => 0.7f;
        protected virtual string RunAnim => data.id + "_run";
        protected virtual string NoticeAnim => data.id + "_notice";
        protected virtual string IdleAnim => data.id + "_idle";
        bool _stuck; float _hopT;

        protected override void OnInit() { ClearMarks(); body.collide = true; _cooldown = Random.Range(0.1f, 0.5f); Settle(); }

        /// <summary>Back to whatever it does before it has seen Tim.</summary>
        protected virtual void Settle() { SetState("idle"); Play(IdleAnim); }

        protected bool Notices() => TimAlive && Mathf.Abs(TimDx) < data.noticeRange && Mathf.Abs(TimDy) < 6f;

        protected virtual void Notice()
        {
            FaceTim(); body.vel.x = 0f; SetState("notice"); Play(NoticeAnim); fx.hold = Vector2.one; fx.Squash(1.15f, 0.88f);
            Sfx.I?.Play("notice_" + data.id, 0.7f, x: body.pos.x);
        }

        public override void Alert() { if (stateName == "idle" && TimAlive) Notice(); }

        protected abstract void Live(float dt);       // before it has seen Tim
        protected abstract void Chase(float dt);
        protected abstract void Act(float dt);        // windup and attack
        protected virtual bool Falls => true;
        protected virtual void GoOn() { SetState("chase"); Play(RunAnim); }

        protected override void Think(float dt)
        {
            switch (stateName)
            {
                case "idle": Live(dt); if (stateName == "idle" && Notices()) Notice(); break;
                case "notice": body.vel.x = 0f; if (stateT >= NoticeTime) GoOn(); break;
                case "chase": _cooldown -= dt; if (!TimAlive) { body.vel.x = 0f; break; }
                    if (TimAway && !IsBoss && Falls && body.grounded) { bool home = Mathf.Abs(body.pos.x - zone.center.x) > 2f && WalkTo(zone.center.x, data.moveSpeed * 0.7f); if (!home) body.vel.x = 0f; Play(home ? RunAnim : IdleAnim, false); break; }      // he has gone next door: back to its own business
                    if (TimAway && !IsBoss && !Falls) { var home = zone.center - body.pos; body.vel = home.magnitude > 1.5f ? home.normalized * data.moveSpeed * 0.7f : Vector2.zero; Play(IdleAnim, false); break; }
                    Chase(dt); break;
                case "hop": Hopping(dt); break;
                case "punish":
                    body.vel.x = Mathf.MoveTowards(body.vel.x, 0f, 30f * dt);
                    if (stateT >= PunishTime - 0.0005f) { EndPunish(); _cooldown = AfterPunish; fx.hold = Vector2.one; GoOn(); }
                    break;
                default: Act(dt); break;
            }
            if (Falls) Gravity(dt);
            Arena.I.Move(body, body.vel * dt);
        }

        // ------------------------------------------------------------------ getting around
        /// <summary>Tim is on another level: up onto the ledge or shelf, or down through the shelf. True when it set off.</summary>
        protected bool ChangeLevel(float near = 3f)
        {
            if (!body.grounded || Mathf.Abs(TimDy) < 1.2f || Mathf.Abs(TimDx) > near && body.wallDir == 0 && !_stuck) return false;
            _stuck = false;
            if (TimDy > 0f) { HopOff(Mathf.Sqrt(60f * (Mathf.Min(TimDy, 2.7f) + 0.5f))); return true; }
            if (body.ground != null && body.ground.oneWay && !body.ground.hatch) { body.ignore = body.ground; body.ignoreTimer = 0.25f; HopOff(0f); return true; }
            return false;
        }

        protected void HopOff(float up)
        {
            SetState("hop"); _hopT = 0f; FaceTim();
            body.vel = new Vector2(facing * data.moveSpeed, up); body.grounded = false;
            fx.Squash(0.85f, 1.15f);
        }

        void Hopping(float dt)
        {
            _hopT += dt;
            if (body.wallDir != 0) _stuck = true;
            if (!body.grounded || _hopT < 0.1f) return;
            body.vel.x = 0f; fx.Squash(1.2f, 0.82f); _cooldown = Mathf.Max(_cooldown, 0.2f);
            GoOn();
        }

        /// <summary>Walks to a place on its own level without stepping off an edge; false when there is nowhere to go.</summary>
        int _held, _wayD; float _wayX;
        protected bool WalkTo(float x, float speed)
        {
            float dx = x - body.pos.x;
            int d = dx > 0f ? 1 : -1;
            // legs that go and a body that stays: something is in the way, so it stands for a second and tries again
            _held = d == _wayD && GameTime.Delta > 0f && Mathf.Abs(body.pos.x - _wayX) < speed * GameTime.Delta * 0.2f ? _held + 1 : 0; _wayD = d; _wayX = body.pos.x; if (_held > 60) _held = 0;
            if (Mathf.Abs(dx) < 0.2f || Cliff(d) || body.wallDir == d || _held > 4) { if (_held > 4) _stuck = true; body.vel.x = 0f; return false; }
            body.vel.x = d * speed;
            return true;
        }

        protected bool Cliff(int d)
        {
            if (!body.grounded || body.ground == null) return false;
            float x = body.pos.x + d * (body.size.x * 0.5f + 0.35f);
            if (x > body.ground.rect.xMin && x < body.ground.rect.xMax) return false;
            var s = Arena.I.SurfaceBelow(x, body.pos.y + 0.1f);
            return s == null || s.Top < body.pos.y - 1.2f;
        }

        /// <summary>How far a run along this floor can go before a wall, an edge or the end of its room.</summary>
        protected float Reach(int d, float want)
        {
            float half = body.size.x * 0.5f, far = 0f;
            for (float s = 0.25f; s <= want; s += 0.25f)
            {
                float x = body.pos.x + d * s;
                if (x - half < zone.xMin || x + half > zone.xMax || Arena.I.Blocked(new Vector2(x + d * half, body.pos.y + 0.4f))) break;
                var under = Arena.I.SurfaceBelow(x, body.pos.y + 0.1f);
                if (under == null || under.Top < body.pos.y - 0.2f) break;
                far = s;
            }
            return far;
        }

        // ------------------------------------------------------------------ marks
        protected void Mark(float x0, float x1, float top, Solid on)
        {
            if (stripe == null) { stripe = Telegraphs.I?.Stripe(x0, x1, top, on); return; }
            Telegraphs.Clip(ref x0, ref x1, on);
            Telegraphs.I.Place(stripe, new Rect(x0, top - 0.03f, x1 - x0, Telegraphs.I.stripeHeight), 26);
        }

        protected void Pulse(float k) { if (stripe != null) Telegraphs.I.Pulse(stripe, k); if (column != null) Telegraphs.I.Pulse(column, k); }

        protected virtual float PunishTime => data.attack.punishWindow;
        protected virtual void ClearMarks()
        {
            if (stripe != null) { Telegraphs.I?.Release(stripe); stripe = null; }
            if (column != null) { Telegraphs.I?.Release(column); column = null; }
        }

        /// <summary>Starts a windup; the pose stretches to its length, the whole body is outlined.</summary>
        protected void Wind(string state, string pose, float seconds)
        {
            SetState(state); body.vel.x = 0f; PlayFit(pose, seconds); BeginWindup(seconds);
            fx.outlineRect = OutlinePart(state); fx.outline = 1f;
        }

        /// <summary>Which part of the body a wind-up outlines: the whole body, unless the beast says which part strikes.</summary>
        protected virtual Vector4 OutlinePart(string state) => new(-100, -100, 100, 100);

        /// <summary>A part of the drawing in its own space (the sprites face right): x and y as shares of its bounds, 0 the left/bottom, 1 the right/top.</summary>
        protected Vector4 Part(float x0, float y0, float x1, float y1)
        {
            var s = spriteRenderer ? spriteRenderer.sprite : null; if (!s) return new Vector4(-100, -100, 100, 100);
            var b = s.bounds;
            return new Vector4(Mathf.Lerp(b.min.x, b.max.x, x0), Mathf.Lerp(b.min.y, b.max.y, y0), Mathf.Lerp(b.min.x, b.max.x, x1), Mathf.Lerp(b.min.y, b.max.y, y1));
        }

        protected void Punish(string pose)
        {
            ClearMarks(); fx.outline = 0f; fx.hold = Vector2.one;
            SetState("punish"); BeginPunish(); Play(pose);
        }

        protected override bool Acting => stateName is not ("idle" or "notice" or "chase" or "hop" or "punish" or "react" or "waiting" or "asleep");
        protected override void OnInterrupted() { ClearMarks(); fx.outline = 0f; fx.hold = Vector2.one; EndWindup(); EndPunish(); if (stateName == "attack") body.vel.x = 0f; }

        protected override void OnRecoverFromHit()
        {
            base.OnRecoverFromHit();
            if (dead) return;
            EndPunish(); fx.hold = Vector2.one;
            _cooldown = Mathf.Max(_cooldown, 0.35f);
            if (TimAlive) GoOn(); else Settle();
        }

        protected override void OnDespawn() => ClearMarks();
    }
}
