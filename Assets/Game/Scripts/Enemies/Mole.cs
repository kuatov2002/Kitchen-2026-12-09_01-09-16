using UnityEngine;

namespace Kitchen
{
    /// <summary>Moss mole (wiki entities/moss-mole): digs and throws earth until it notices Tim, then goes under;
    /// a moss mound crawls toward him. "Undermine": the mound freezes under Tim, a stripe burns on the platform for
    /// 0.5 s, the mole jumps straight up. Stunned on the surface for 0.8 s after (punish). Light.</summary>
    public class Mole : Enemy
    {
        float _dirtT, _rumbleT;
        DangerShape _stripe, _rise;   // the mark, and the column that grows out of it: full height = out it comes
        bool _hitDone;
        int _bursts;                 // garnished: undermines twice in a row
        float _awayT;                // how long Tim has been out of reach of the floor
        public AttackData thorns;    // the garden's mole comes out with five of them in a fan
        public AttackData clod;      // a clod of earth lobbed at Tim when he sits on a shelf or the ledge
        const float ClodGravity = 16f;
        public bool Underground { get; private set; }

        public const float EmergeHeight = 2.3f;

        /// <summary>A swing or plop on the mound: earth flies and it thuds, so it reads "under the floor, out of reach", not "missed".</summary>
        public void KnockOnMound()
        {
            Fx.I?.Spawn("vfx_dirt", body.pos, 0, 0.7f, facing, 17);
            Sfx.I?.Play("body_thud_heavy", 0.55f, 0.7f, x: body.pos.x);
            if (CombatLog.Enabled) CombatLog.Add(data.id, "mound_knock");
        }

        public override bool Targetable => !dead && !Underground;
        public override bool Solid => !dead && !Underground;

        protected override void OnInit()
        {
            Underground = false; _bursts = 0; _awayT = 0f;
            _floor = Arena.I.SurfaceBelow(body.pos.x, body.pos.y + 0.3f, true);
            body.passOneWay = true;   // playtest: an emerging mole landed on a shelf and stayed up there
            facing = Random.value < 0.5f ? -1 : 1;
            SetState("dig");
            Play(data.id + "_dig");
        }

        // the stone it digs in: it never leaves that stretch of floor
        Solid _floor;
        float FloorTop => _floor != null ? _floor.Top : 0f;
        float FloorMin => _floor != null ? Mathf.Max(_floor.rect.xMin, zone.xMin) : zone.xMin;
        float FloorMax => _floor != null ? Mathf.Min(_floor.rect.xMax, zone.xMax) : zone.xMax;

        bool TimOnFloor => TimAlive && Mathf.Abs(Tim.body.pos.y - FloorTop) < 0.6f && Tim.body.pos.x > FloorMin - 0.5f && Tim.body.pos.x < FloorMax + 0.5f;

        protected override void Think(float dt)
        {
            switch (stateName)
            {
                case "dig": Dig(dt); break;
                case "notice":
                    if (stateT >= 0.4f) Burrow();
                    break;
                case "burrow":
                    if (anim.Finished) { Underground = true; SetState("under"); Play(data.id + "_mound"); }
                    break;
                case "under": Under(dt); break;
                case "windup": Windup(dt); break;
                case "aim": Aim(dt); break;
                case "attack": Emerge(dt); break;
                case "punish":
                    if (stateT >= data.attack.punishWindow - 0.0005f) { EndPunish(); _cooldown = 0.6f; Burrow(); }
                    break;
            }
            if (stateName != "attack") Gravity(dt);
            Arena.I.Move(body, body.vel * dt);
        }

        void Dig(float dt)
        {
            body.vel.x = 0f;
            _dirtT -= dt;
            if (_dirtT <= 0f)
            {
                _dirtT = 0.55f;
                Fx.I?.Spawn("vfx_dirt", body.pos + new Vector2(-facing * 0.3f, 0.1f), 0, 0.8f, -facing, 17);
                Sfx.I?.Play("mole_dig", 0.3f, x: body.pos.x);
            }
            if (TimAlive && Mathf.Abs(TimDx) < data.noticeRange && Mathf.Abs(TimDy) < 3f)
            {
                FaceTim();
                SetState("notice");
                Play(data.id + "_notice");
                fx.Squash(0.85f, 1.2f);
                Sfx.I?.Play("mole_notice", 0.7f, x: body.pos.x);
            }
        }

        void Burrow()
        {
            SetState("burrow");
            Play(data.id + "_burrow");
            Fx.I?.Spawn("vfx_dirt", body.pos, 0, 1f, facing, 17);
            Sfx.I?.Play("mole_dig", 0.6f, x: body.pos.x);
        }

        void Under(float dt)
        {
            _cooldown -= dt;
            if (!TimAlive) { body.vel.x = 0f; return; }
            _awayT = TimOnFloor || !Tim.Grounded && _awayT <= 0f ? 0f : _awayT + dt;
            if (_awayT > 1.8f && _cooldown <= 0f && (GameTime.Now >= _nextClod || _nextClod > GameTime.Now + 3f) && Clod && Combat.CanStartWindup(this, Clod.Windup)) { StartAim(); return; }
            if (data.attack2 && _cooldown <= 0f && Mathf.Abs(TimDx) is > 4f and < 10f && Combat.CanStartWindup(this, ClodWindup)) { StartAim(); return; }
            float dx = TimDx;
            // the mound only crawls along the stone floor; if Tim is up on a shelf it waits under him
            float tx = Mathf.Clamp(Tim.body.pos.x, FloorMin + body.size.x * 0.5f, FloorMax - body.size.x * 0.5f);
            float ddx = tx - body.pos.x;
            facing = ddx >= 0 ? 1 : -1;
            body.vel.x = Mathf.Abs(ddx) < 0.12f ? 0f : facing * Mathf.Min(data.moveSpeed, Mathf.Abs(ddx) / Mathf.Max(dt, 0.001f));
            _rumbleT -= dt;
            if (_rumbleT <= 0f && Mathf.Abs(body.vel.x) > 0.1f && body.wallDir == 0)   // silent while stuck against the ledge
            {
                _rumbleT = 0.22f;
                Fx.I?.Spawn("vfx_dust", body.pos, 0, 0.5f, -facing, 17);
                Sfx.I?.Play("mole_dig", 0.35f, 0.8f, x: body.pos.x);   // the mound is heard as well as seen
            }
            bool atEnd = body.pos.x < FloorMin + body.size.x * 0.5f + 0.15f || body.pos.x > FloorMax - body.size.x * 0.5f - 0.15f;
            float slack = body.wallDir == facing || atEnd ? 0.6f : 0f;   // Tim pressed against a wall: the mound cannot get fully under him, close is enough
            if (_cooldown <= 0f && Mathf.Abs(ddx) < 0.15f + slack && TimOnFloor && Mathf.Abs(dx) < 0.3f + slack && Combat.CanStartWindup(this, WindupTime, 0.9f)) StartWindup();   // both burst from under Tim: one at a time
        }

        void StartWindup()
        {
            SetState("windup");
            body.vel.x = 0f;
            float w = WindupTime;
            BeginWindup(w);
            ClearStripe();      // a new windup never leaves the last one's mark behind on the floor (feel round 2: orphaned stripes)
            _stripe = Telegraphs.I?.Stripe(body.pos.x - 0.75f, body.pos.x + 0.75f, FloorTop, _floor);
            if (_stripe != null) Telegraphs.I.Place(_stripe, new Rect(body.pos.x - 0.75f, FloorTop - 0.03f, 1.5f, 0.32f), 26);   // no body above ground: a taller footprint
        }

        void Windup(float dt)
        {
            float w = WindupTime;
            body.vel.x = 0f;
            fx.offset = new Vector2(Mathf.Sin(stateT * 70f) * 0.04f, 0f);
            if (_stripe != null) Telegraphs.I.Pulse(_stripe, stateT / w);
            float top = FloorTop;
            _rise ??= Telegraphs.I?.Column(body.pos.x, 1.5f, top, top + 0.1f);
            if (_rise != null) { Telegraphs.I.Place(_rise, new Rect(body.pos.x - 0.75f, top, 1.5f, 0.1f + EmergeHeight * Mathf.Clamp01(stateT / w)), 6); Telegraphs.I.Pulse(_rise, stateT / w); }
            if (stateT >= w - 0.0005f) StartEmerge();
        }

        // ------------------------------------------------------------------ the clod: no place in the room is out of reach
        static float _nextClod;      // one clod in the air at a time, whoever throws
        AttackData Clod => data.attack2 ? data.attack2 : clod; int _balls;
        float ClodWindup => elite ? Mathf.Max(EliteWindup, Clod.windup) * GameSettings.TelegraphMult : Clod.Windup;
        void StartAim()
        {
            SetState("aim");
            body.vel.x = 0f;
            voiced = Clod; BeginWindup(ClodWindup);
            fx.outlineRect = new Vector4(-100, -100, 100, 100);
        }

        void Aim(float dt)
        {
            body.vel.x = 0f;
            fx.outline = 1f;
            fx.hold = new Vector2(1.15f, 0.8f);
            FaceTim();
            if (stateT < ClodWindup - 0.0005f) return;
            EndWindup();
            fx.outline = 0f; fx.hold = Vector2.one; fx.Squash(0.7f, 1.5f);
            // a lob that comes down on the spot where Tim stands now; the Bong sends it back
            var from = body.pos + new Vector2(0f, 0.7f);
            var to = Tim.body.pos + new Vector2(0f, 0.8f);
            float up = Mathf.Sqrt(2f * ClodGravity * (Mathf.Max(0f, to.y - from.y) + 1.2f));
            float fly = up / ClodGravity + Mathf.Sqrt(2f * Mathf.Max(0.1f, from.y + up * up / (2f * ClodGravity) - to.y) / ClodGravity);
            var p = Projectile.Lob(from, new Vector2((to.x - from.x) / fly, up), ClodGravity, Clod, this);
            if (data.attack2) p.Dress(Content.Spr("snowball"), 1.2f, at => { Fx.I?.Spawn("vfx_drops", at, 0f, 1f, 1, 24); Sfx.I?.Play("snow_poof", 0.6f, x: at.x); });
            p.Mark(Tim.body.pos);
            Fx.I?.Spawn("vfx_dirt", body.pos, 0, 1f, facing, 17);
            Sfx.I?.Play("toad_lick", 0.8f, 0.5f, x: body.pos.x);
            _cooldown = 2.2f; _awayT = 0.6f; if (!data.attack2) _nextClod = GameTime.Now + 2.4f;
            if (data.attack2 && elite && ++_balls % 3 != 0) _cooldown = 0.15f;
            SetState("under"); Play(data.id + "_mound");
        }

        /// <summary>Its own clod came back: knocked out of the ground, dazed on the surface.</summary>
        public void Unearth()
        {
            if (dead || !Underground) return;
            if (InWindup) Interrupt();
            ClearStripe();
            Underground = false; _bursts = 0;
            fx.outline = 0f; fx.hold = Vector2.one;
            body.vel = new Vector2(0f, 6f); body.grounded = false;
            SetState("attack"); Play(data.id + "_emerge");
            _hitDone = true;         // thrown out, not attacking
            LastDamageWindowStart = LastDamageWindowEnd = GameTime.Now;
            Fx.I?.Spawn("vfx_dirt", body.pos, 0, 1.2f, 1, 17);
        }

        void StartEmerge()
        {
            EndWindup();
            ClearStripe();
            fx.offset = Vector2.zero;
            Underground = false;
            SetState("attack");
            Play(data.id + "_emerge");
            body.vel = new Vector2(0f, Mathf.Sqrt(2f * 30f * EmergeHeight));
            body.grounded = false;
            _hitDone = false;
            if (thorns) for (int i = -2; i <= 2; i++) { var p = Projectile.Lob(body.pos + new Vector2(0f, 1.2f), new Vector2(i * 3.4f, 9f - Mathf.Abs(i)), 22f, thorns, this); p.Dress(Content.Spr("thorn"), 1f, at => Fx.I?.Spawn("vfx_dirt", at, 0f, 0.5f, 1, 17)); p.Mark(body.pos + new Vector2(i * 3.4f * 0.93f, 0.5f)); }
            LastDamageWindowStart = GameTime.Now;
            fx.Squash(0.7f, 1.45f);
            Fx.I?.Spawn("vfx_dirt", body.pos, 0, 1.3f, 1, 17);
            Fx.I?.Spawn("vfx_dirt", body.pos, 0, 1.3f, -1, 17);
            Fx.I?.Shake(0.15f, Vector2.up);
            Sfx.I?.Play("mole_emerge", 1f, x: body.pos.x);
        }

        void Emerge(float dt)
        {
            Gravity(dt);
            // the rising mole hurts (column above the mound)
            if (!_hitDone && body.vel.y > 0f)
            {
                var r = new Rect(body.pos.x - 0.55f, body.pos.y, 1.1f, body.size.y + 0.4f);
                if (HitTim(r, data.attack) != HitResult.Ignored) _hitDone = true;
            }
            if (body.vel.y <= 0f && LastDamageWindowEnd < LastDamageWindowStart) LastDamageWindowEnd = GameTime.Now;
            if (body.grounded && stateT > 0.15f)
            {
                fx.Squash(1.3f, 0.7f);
                Fx.I?.Spawn("vfx_dust", body.pos, 0, 0.9f, 1, 18);
                Sfx.I?.Play("land", 0.6f, 0.8f, x: body.pos.x);
                if (elite && !_hitDone && ++_bursts < 2 && TimAlive) { Burrow(); _cooldown = 0f; return; }   // missed: straight back under for a second try
                _bursts = 0;
                SetState("punish");
                BeginPunish();
                Play(data.id + "_stunned");
                Stars(data.attack.punishWindow);
            }
        }

        Effect _stars;
        void Stars(float t)
        {
            _stars = Fx.I?.Spawn("vfx_stun-stars", body.pos + new Vector2(0, body.size.y + 0.2f), 0, 0.5f, 1, 44);
            if (_stars != null) { _stars.life = t; _stars.follow = transform; _stars.followOffset = new Vector2(0, body.size.y + 0.2f); }
            Sfx.I?.Play("stun", 0.5f, x: body.pos.x);
        }

        void ClearStripe()
        {
            if (_stripe != null) { Telegraphs.I?.Release(_stripe); _stripe = null; }
            if (_rise != null) { Telegraphs.I?.Release(_rise); _rise = null; }
        }

        public override void Alert() { if (stateName == "dig" && TimAlive) { FaceTim(); SetState("notice"); Play(data.id + "_notice"); } }

        protected override void OnInterrupted()
        {
            ClearStripe();
            fx.offset = Vector2.zero; fx.outline = 0f; fx.hold = Vector2.one; _bursts = 0;
            EndWindup();
        }

        protected override void OnRecoverFromHit()
        {
            base.OnRecoverFromHit();
            if (!dead && stateName == "punish" && stateT < data.attack.punishWindow) { Play(data.id + "_stunned"); return; }
            EndPunish();
            if (_stars != null && _stars.active) Fx.I.Release(_stars);
            _stars = null;
            if (dead) return;
            _cooldown = 0.4f;
            Burrow();
        }

        protected override void OnDespawn()
        {
            ClearStripe();
            if (_stars != null && _stars.active) Fx.I?.Release(_stars);
            _stars = null;
        }
    }
}
