using UnityEngine;

namespace Kitchen
{
    /// <summary>Truffle slime (wiki entities/truffle-slime): rolls between truffles, freezes on noticing Tim, hops
    /// toward him; "plop" attack = 0.5 s squash with the bottom edge outlined, then a leap onto Tim's spot;
    /// lies as a pancake for 0.6 s (punish). Light: flies back from hits.</summary>
    public class Slime : Enemy
    {
        float _targetX, _targetY, _leapT, _leapDur, _sniffLeft, _hopPhase;
        int _truffle;
        DangerShape _column;
        bool _landHit;
        static float _groupWindup = -99f;
        float _punishBonus;
        int _leaps;                 // elite: two leaps in a row
        Solid _lockSurf; float _lockX;
        protected override bool PopsItself => true;
        protected override string TossedAnim => data.id + "_leap";   // stretched in flight, not flat as if on an invisible shelf

        protected override void OnInit()
        {
            facing = Random.value < 0.5f ? -1 : 1;
            _truffle = Random.Range(0, 8);
            SetState("wander"); _leaps = 0;
            Play(data.id + "_hop");
        }

        Rect BottomEdge => new(-0.9f, -0.05f, 1.8f, 0.42f);   // object space of the sprite (units)

        protected override void Think(float dt)
        {
            switch (stateName)
            {
                case "wander": Wander(dt); break;
                case "notice":
                    body.vel.x = 0f;
                    if (stateT >= 0.45f) { SetState("chase"); Play(data.id + "_hop"); }
                    break;
                case "chase": Chase(dt); break;
                case "windup": Windup(dt); break;
                case "spit": Spit(dt); break;
                case "attack": Leap(dt); break;
                case "punish":
                    body.vel.x = 0f;
                    if (stateT >= data.attack.punishWindow + _punishBonus - 0.0005f) { EndPunish(); _punishBonus = 0f; _cooldown = 0.7f; fx.hold = Vector2.one; fx.Squash(0.8f, 1.2f); SetState("chase"); Play(data.id + "_hop"); }
                    break;
            }
            if (stateName != "attack") { Gravity(dt); Arena.I.Move(body, body.vel * dt); }
        }

        void Wander(float dt)
        {
            float tx = Stage.I != null ? Stage.I.SniffX(this, _truffle) : body.pos.x;
            if (_sniffLeft > 0f)
            {
                _sniffLeft -= dt; body.vel.x = 0f;
                fx.hold = new Vector2(1f + 0.05f * Mathf.Sin(stateT * 18f), 1f - 0.05f * Mathf.Sin(stateT * 18f));
                if (_sniffLeft <= 0f) { _truffle = (_truffle + 1 + Random.Range(0, 3)) % 8; fx.hold = Vector2.one; }
            }
            else
            {
                float dx = tx - body.pos.x;
                facing = dx > 0 ? 1 : -1;
                body.vel.x = Mathf.Abs(dx) < 0.3f ? 0f : facing * data.moveSpeed * 0.45f;
                if (Mathf.Abs(dx) < 0.3f) { _sniffLeft = Random.Range(0.8f, 1.6f); Sfx.I?.Play("slime_sniff", 0.25f, x: body.pos.x); }
            }
            if (Notices()) { SetState("notice"); fx.hold = Vector2.one; FaceTim(); Play(data.id + "_notice"); fx.Squash(1.15f, 0.85f); Sfx.I?.Play("slime_notice", 0.7f, x: body.pos.x); }
        }

        /// <summary>At Tim's own level it creeps close first; at another level it cannot walk to him, so it leaps from further off
        /// (playtest: slimes jammed against the ledge and gave up the fight).</summary>
        float Reach => Mathf.Abs(TimDy) > 1f ? 7.5f : data.attackRange;

        bool Notices() => TimAlive && Mathf.Abs(TimDx) < data.noticeRange && Mathf.Abs(TimDy) < 6f;

        void Chase(float dt)
        {
            if (!TimAlive) { body.vel.x = 0f; return; }
            FaceTim();
            _cooldown -= dt;
            // move only on the airborne frames of the hop cycle: short hops
            int f = anim.Frame;
            bool air = f == 2 || f == 3;
            body.vel.x = air ? facing * data.moveSpeed * (Mathf.Abs(TimDx) > 5f ? 3.4f : 1.6f) : 0f;   // long hops from across the room, short ones up close
            if (anim.Frame != (int)_hopPhase) { _hopPhase = anim.Frame; if (f == 4) Sfx.I?.Play("slime_hop", 0.3f, x: body.pos.x); }
            if (Honey(dt, air)) return;
            // slimes take turns: no two windups start within 0.35 s of each other
            if (_cooldown <= 0f && body.grounded && !air && Mathf.Abs(TimDx) <= Reach && Mathf.Abs(TimDy) < 6f && GameTime.Now - _groupWindup >= 0.35f && Combat.CanStartWindup(this, WindupTime))
            { _groupWindup = GameTime.Now; StartWindup(); }
        }

        // ------------------------------------------------------------------ the honey slime: spits from afar, leaps only up close
        const float SpitGravity = 18f;
        float SpitWindup => elite ? Mathf.Max(EliteWindup, data.attack2.windup) * GameSettings.TelegraphMult : data.attack2.Windup;

        /// <summary>Keeps its distance and waits for a clear shot. True when this frame is spoken for.</summary>
        bool Honey(float dt, bool air)
        {
            if (!data.attack2) return false;
            float adx = Mathf.Abs(TimDx);
            if (adx < 2.4f) return false;                       // cornered: an ordinary leap
            if (adx < 4.2f && air) body.vel.x = -facing * data.moveSpeed * 1.5f;   // hops back to its range
            else if (adx < 6.5f) body.vel.x = 0f;
            if (_cooldown <= 0f && body.grounded && !air && adx < 9f && Mathf.Abs(TimDy) < 5f && Combat.CanStartWindup(this, SpitWindup))
            {
                SetState("spit"); body.vel.x = 0f;
                PlayFit(data.id + "_windup", SpitWindup);
                voiced = data.attack2; BeginWindup(SpitWindup);
                fx.outlineRect = new Vector4(-100, -100, 100, 100);
                UpdateFootprint();
            }
            return true;
        }

        void Spit(float dt)
        {
            body.vel.x = 0f;
            float k = Mathf.Clamp01(stateT / SpitWindup);
            fx.hold = new Vector2(1f - 0.12f * k, 1f + 0.22f * k);   // swells upward: a throw, not a leap
            fx.outline = 1f;
            FaceTim(); UpdateFootprint();
            if (_footprint != null) Telegraphs.I.Pulse(_footprint, k);
            if (stateT < SpitWindup - 0.0005f) return;
            EndWindup();
            var from = body.pos + new Vector2(facing * 0.3f, 0.8f);
            for (int i = 0; i < (elite ? 3 : 1); i++)           // garnished: three gobs fan out
            {
                var to = new Vector2(_lockX + (i == 0 ? 0f : i == 1 ? 2f : -2f), _lockSurf != null ? _lockSurf.Top + 0.3f : body.pos.y);
                float up = Mathf.Sqrt(2f * SpitGravity * (Mathf.Max(0f, to.y - from.y) + 1.6f));
                float fly = up / SpitGravity + Mathf.Sqrt(2f * Mathf.Max(0.1f, from.y + up * up / (2f * SpitGravity) - to.y) / SpitGravity);
                Projectile.Honey(from, new Vector2((to.x - from.x) / fly, up), SpitGravity, data.attack2, this).Mark(to);      // the footprint goes with the throw: the gob's own stripe says where and when
            }
            ClearColumn();
            fx.outline = 0f; fx.hold = Vector2.one; fx.Squash(1.35f, 0.6f);
            Sfx.I?.Play("spit", 0.8f, x: body.pos.x);
            SetState("punish"); BeginPunish(); Play(data.id + "_pancake");   // spent: flat for a moment, like after a leap
        }

        void StartWindup()
        {
            SetState("windup");
            body.vel.x = 0f;
            float w = WindupTime;
            PlayFit(data.id + "_windup", w);
            BeginWindup(w);
            fx.outlineRect = new Vector4(BottomEdge.xMin, BottomEdge.yMin, BottomEdge.xMax, BottomEdge.yMax);
            _footprint = null;
            UpdateFootprint();
        }

        // the stripe follows Tim only until the point of no return, then stays: that is where the leap lands, and leaving it is safe
        DangerShape _footprint;
        void UpdateFootprint()
        {
            if (!TimAlive || Telegraphs.I == null || (_footprint != null && Committed)) return;
            float past = stateName == "spit" ? 3f : -1f;      // a gob flies into the doorway, the slime itself stays in its room
            float x = Mathf.Clamp(Tim.body.pos.x, zone.xMin - past, zone.xMax + past);
            var surf = Tim.body.grounded && Tim.body.ground != null ? Tim.body.ground : Arena.I.SurfaceBelow(x, Tim.body.pos.y + 0.1f);
            float top = surf != null ? surf.Top : 0f;
            _lockX = x; _lockSurf = surf;
            float half = body.size.x * 0.6f;
            float x0 = x - half, x1 = x + half;
            Telegraphs.Clip(ref x0, ref x1, surf);
            if (_footprint == null) _footprint = Telegraphs.I.Stripe(x0, x1, top, surf);
            else Telegraphs.I.Place(_footprint, new Rect(x0, top - 0.03f, x1 - x0, Telegraphs.I.stripeHeight), 26);
        }

        void Windup(float dt)
        {
            body.vel.x = 0f;
            float w = WindupTime;
            float k = Mathf.Clamp01(stateT / w);
            fx.hold = new Vector2(1f + 0.32f * k, 1f - 0.36f * k);
            fx.outline = 1f;
            FaceTim();
            UpdateFootprint();
            if (_footprint != null) Telegraphs.I.Pulse(_footprint, stateT / w);
            if (stateT >= w - 0.0005f) Launch();
        }

        void Launch()
        {
            EndWindup();
            fx.outline = 0f;
            _targetX = _lockX;
            var surf = _lockSurf;
            _targetY = surf != null ? surf.Top : 0f;
            float dx = _targetX - body.pos.x, dy = _targetY - body.pos.y;
            _leapDur = Mathf.Clamp(0.32f + Mathf.Abs(dx) * 0.025f + Mathf.Max(0f, dy) * 0.035f, 0.32f, dy > 3f ? 0.54f : 0.46f);   // the top shelf needs a higher arc to come down on it
            const float g = 52f;
            body.vel = new Vector2(dx / _leapDur, (dy + 0.5f * g * _leapDur * _leapDur) / _leapDur + g / 120f);   // + half a frame of gravity: the fixed step falls that much short
            // leaping down off a shelf: fall through shelves to the marked floor, never back onto the shelf it left
            if (dy < -0.5f) { body.ignore = body.ground; body.ignoreTimer = _leapDur + 0.2f; body.passOneWay = surf != null && surf.isFloor; }
            body.grounded = false; _leapT = 0f; _landHit = false;
            fx.hold = new Vector2(0.82f, 1.25f); fx.Squash(0.7f, 1.4f);
            SetState("attack");
            Play(data.id + "_leap");
            Sfx.I?.Play("slime_leap", 0.8f, x: body.pos.x);
            _column = Telegraphs.I?.Column(_targetX, body.size.x * 1.1f, _targetY, _targetY + 2.6f);
        }

        void Leap(float dt)
        {
            _leapT += dt;
            const float g = 52f;
            body.vel.y -= g * dt;
            if (dt > 0f && _leapT < _leapDur) body.vel.x = (_targetX - body.pos.x) / Mathf.Max(dt, _leapDur - _leapT + dt);   // a wall on the way up costs no distance
            Arena.I.Move(body, body.vel * dt);
            if (_column != null) Telegraphs.I.Pulse(_column, _leapT / _leapDur);
            if (_footprint != null) Telegraphs.I.Pulse(_footprint, 1f);
            // the falling body hurts on the way down and on the landing frame
            if (body.vel.y < 0f && !_landHit)
            {
                // only over the mark and only at the very end: the blow is the landing, so a roll timed to the splash goes through it.
                // Flying past a Tim who stepped out of it must not hurt him
                float x0 = Mathf.Max(body.pos.x - body.size.x * 0.5f, _targetX - 0.6f), x1 = Mathf.Min(body.pos.x + body.size.x * 0.5f, _targetX + 0.6f);
                var r = new Rect(x0, body.pos.y, x1 - x0, body.size.y * 0.7f);
                if (x1 > x0 && body.pos.y <= _targetY + 0.8f && HitTim(r, data.attack) != HitResult.Ignored) _landHit = true;
            }
            if (body.grounded && _leapT > 0.1f)
            {
                if (!_landHit) HitTim(new Rect(body.pos.x - 0.6f, body.pos.y, 1.2f, 0.6f), data.attack);   // narrower than the stripe
                Land();
            }
        }

        void Land()
        {
            ClearColumn();
            body.vel = Vector2.zero;
            fx.hold = new Vector2(1.35f, 0.62f); fx.Squash(1.6f, 0.45f);
            Fx.I?.Spawn("vfx_dust", body.pos + new Vector2(-0.45f, 0), 0, 0.9f, -1, 18);
            Fx.I?.Spawn("vfx_dust", body.pos + new Vector2(0.45f, 0), 0, 0.9f, 1, 18);
            Fx.I?.Shake(0.12f, Vector2.down);
            Sfx.I?.Play("slime_land", 0.9f, x: body.pos.x);
            if (elite && ++_leaps < 2 && TimAlive) { StartWindup(); return; }   // garnished: springs straight into a second leap
            _leaps = 0;
            SetState("punish");
            BeginPunish();
            Play(data.id + "_pancake");
        }

        void ClearColumn()
        {
            body.passOneWay = false;
            if (_column != null) { Telegraphs.I?.Release(_column); _column = null; }
            if (_footprint != null) { Telegraphs.I?.Release(_footprint); _footprint = null; }
        }

        public override void Alert() { if (stateName == "wander" && TimAlive) { SetState("notice"); FaceTim(); Play(data.id + "_notice"); fx.hold = Vector2.one; } }

        protected override void OnInterrupted()
        {
            ClearColumn();
            fx.outline = 0f; fx.hold = Vector2.one; _leaps = 0;
            EndWindup(); EndPunish();
            if (stateName == "attack") { body.vel.x = 0f; }
        }

        protected override void OnRecoverFromHit()
        {
            base.OnRecoverFromHit();
            // hit while lying flat: it stays down a few frames longer so the follow-up isn't cut off
            if (!dead && stateName == "punish" && stateT < data.attack.punishWindow + _punishBonus) { _punishBonus = Mathf.Min(_punishBonus + 0.07f, 0.14f); Play(data.id + "_pancake"); return; }
            EndPunish();
            fx.hold = Vector2.one;
            _cooldown = Mathf.Max(_cooldown, 0.35f);
            if (!dead) { SetState(TimAlive ? "chase" : "wander"); Play(data.id + "_hop"); }
        }

        protected override void OnDespawn() => ClearColumn();
    }
}
