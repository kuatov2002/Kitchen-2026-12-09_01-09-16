using UnityEngine;

namespace Kitchen
{
    /// <summary>Ash mouse (wiki entities/ash-mouse): three at a time. Carries crumbs until it sees Tim, then the pack scatters to both sides
    /// of him and bites in turns with a low leap along the floor. When one pops, the rest freeze upright for a moment.</summary>
    public class Mouse : Beast
    {
        int _side = 1, _bites; bool _bit; float _homeX, _toX, _pause, _leapT, _x1;
        const float LeapLength = 3.6f, LeapTime = 0.34f;

        protected override void OnInit() { _side = Mathf.Max(0, spawnId) / Level.PackId % 2 == 0 ? 1 : -1; base.OnInit(); _homeX = body.pos.x; _toX = _homeX + Random.Range(-3f, 3f); _bites = 0; _pause = 0f; }
        protected override void Settle() { SetState("idle"); Play(data.id + "_carry"); }
        protected override float NoticeTime => 0.3f;
        protected override float AfterPunish => Random.Range(0.5f, 1.1f);

        protected override void Live(float dt)
        {
            if ((_pause -= dt) > 0f) { body.vel.x = 0f; return; }
            facing = _toX > body.pos.x ? 1 : -1;
            if (WalkTo(_toX, 1.8f)) { Play(data.id + "_carry", false); return; }
            // drops the crumb, sniffs at it, runs for another
            _pause = Random.Range(0.5f, 1.1f); _toX = _homeX + Random.Range(-3.5f, 3.5f);
            Fx.I?.Spawn("vfx_crumbs", body.pos + new Vector2(facing * 0.3f, 0.2f), 0f, 0.5f, facing, 17);
            Play(data.id + "_idle");
        }

        protected override void Notice() { base.Notice(); Fx.I?.Spawn("vfx_crumbs", body.pos + new Vector2(facing * 0.3f, 0.3f), 0f, 0.8f, facing, 17); }

        float _scare; bool _upright;
        /// <summary>Upright and round-eyed: a neighbour has just popped. Or away from Tim as fast as it can: the fire alarm.</summary>
        public void Scare(float time, bool run)
        {
            if (dead || Committed || stunLeft > 0f) return;
            Interrupt(); _scare = time; _upright = !run;
            SetState("scared"); Play(data.id + (run ? "_run" : "_cower"));
            if (!run) fx.Squash(0.8f, 1.3f);
            Sfx.I?.Play("mouse_squeak", 0.6f, run ? 1.2f : 1f, x: body.pos.x);
        }

        protected override void Chase(float dt)
        {
            FaceTim();
            if (ChangeLevel(2.6f)) return;
            float want = Tim.body.pos.x + _side * 2.6f, adx = Mathf.Abs(TimDx);
            if (_cooldown <= 0f && body.grounded && adx < data.attackRange && adx > 1f && Mathf.Abs(TimDy) < 1f && Combat.CanStartWindup(this, WindupTime)) { Windup(); return; }
            bool moves = WalkTo(want, data.moveSpeed);
            if (moves) facing = body.vel.x > 0f ? 1 : -1;
            else if (Mathf.Abs(want - body.pos.x) > 0.5f) _side = -_side;       // nowhere to go on this side
            Play(moves ? RunAnim : IdleAnim, false);
        }

        void Windup()
        {
            FaceTim(); _bit = false;
            Wind("windup", data.id + "_windup", WindupTime);
            _x1 = body.pos.x + facing * Mathf.Max(0.6f, Reach(facing, LeapLength));
            float a = body.pos.x + facing * 0.3f, b = _x1 + facing * 0.35f;
            Mark(Mathf.Min(a, b), Mathf.Max(a, b), body.pos.y, body.ground);
        }

        protected override void Act(float dt)
        {
            switch (stateName)
            {
                case "scared":
                    _scare -= dt;
                    if (_upright) body.vel.x = 0f;
                    else { facing = TimDx > 0f ? -1 : 1; WalkTo(body.pos.x + facing * 3f, data.moveSpeed * 1.2f); }
                    if (_scare <= 0f) { _cooldown = 0.3f; GoOn(); }
                    break;
                case "windup":
                    body.vel.x = 0f;
                    float k = stateT / WindupTime; Pulse(k); fx.hold = new Vector2(1f + 0.12f * k, 1f - 0.2f * k);
                    if (stateT < WindupTime - 0.0005f) break;
                    EndWindup(); fx.outline = 0f; fx.hold = new Vector2(1.25f, 0.85f);
                    SetState("attack"); Play(data.id + "_leap"); _leapT = 0f; body.vel.y = 30f * LeapTime * 0.5f; body.grounded = false;
                    Sfx.I?.Play("mouse_bite", 0.8f, x: body.pos.x);
                    break;
                case "attack":
                    _leapT += dt; Pulse(1f);
                    body.vel.x = _leapT < LeapTime ? (_x1 - body.pos.x) / Mathf.Max(dt, LeapTime - _leapT + dt) : 0f;
                    if (!_bit && HitTim(new Rect(body.pos.x - 0.4f, body.pos.y, 0.8f, 0.5f), data.attack) != HitResult.Ignored) _bit = true;
                    if (_leapT < LeapTime || !body.grounded) break;
                    if (elite && ++_bites < 3 && TimAlive) { ClearMarks(); Windup(); break; }
                    _bites = 0; body.vel.x = facing * 2.5f; Punish(data.id + "_skid");
                    Fx.I?.Spawn("vfx_dust", body.pos, 0f, 0.6f, facing, 18);
                    _side = TimDx > 0f ? -1 : 1;
                    break;
            }
        }

        protected override void OnInterrupted() { base.OnInterrupted(); _bites = 0; }
        protected override void OnDespawn() { base.OnDespawn(); if (dead && data.attack2) Puff.Put(body.pos, data.attack2, elite ? 2 : 1); }
    }
}
