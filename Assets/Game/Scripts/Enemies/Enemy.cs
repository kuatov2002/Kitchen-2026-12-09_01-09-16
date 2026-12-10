using UnityEngine;

namespace Kitchen
{
    /// <summary>Base for Cellar fauna: body, hit reaction by weight (light flies back, heavy sags in place),
    /// stun with stars, death "pop" with a provision portion. Each species is a small state machine.</summary>
    public abstract class Enemy : MonoBehaviour, IHittable
    {
        public EnemyData data;
        public AnimLibrary lib;
        public SpriteRenderer spriteRenderer;

        public Body body = new();
        public SpriteFx fx;
        public FramePlayer anim;
        public float hp;
        public int facing = -1;
        public bool dead;
        public bool dummy;          // tests: a passive target that never acts
        public float stateT;
        public string stateName = "";

        // hit reaction
        protected float hitstunLeft, stunLeft;
        public bool CanBeNudged => !dead && !dummy && !InWindup && !InPunish && body.grounded && stateName != "attack" && stunLeft <= 0f && hitstunLeft <= 0f;
        public bool Stunned => stunLeft > 0f || InPunish;   // dazed by a heavy hit or spent after its own attack
        float _knockDist, _knockTime, _knockT, _knockDir;
        Effect _stars;
        float _deathT;
        float _jitterUntil = -1f;
        bool _jittering;
        bool _popped;
        protected bool attackInterrupted;

        // telegraph bookkeeping (measured by tests and the review table)
        public float LastWindupStart { get; protected set; } = -1f;
        public float LastWindupDuration { get; protected set; } = -1f;
        public float LastPunishStart { get; protected set; } = -1f;
        public float LastPunishDuration { get; protected set; } = -1f;
        public float LastDamageWindowStart { get; protected set; } = -1f;
        public float LastDamageWindowEnd { get; protected set; } = -1f;
        public bool InWindup { get; protected set; }
        public bool InPunish { get; protected set; }

        protected FeelSettings F => FeelSettings.I;
        protected Player Tim => Combat.Player;
        public Team Team => Team.Enemy;
        public virtual bool Targetable => !dead;
        public virtual bool Solid => !dead;
        public Vector2 Center => body.pos + new Vector2(0, body.size.y * 0.5f);
        public virtual Rect Hurtbox => body.Rect;

        public virtual void Init(Vector2 pos)
        {
            if (fx == null) { fx = new SpriteFx(spriteRenderer); anim = new FramePlayer(spriteRenderer); }
            body.size = data.bodySize;
            body.pos = pos; body.vel = Vector2.zero;
            hp = data.hp; dead = false; _popped = false; dummy = false;
            stateT = 0f; hitstunLeft = stunLeft = 0f; _knockT = _knockTime = 0f;
            fx.baseScale = data.scale; fx.alpha = 1f; fx.outline = 0f; fx.outlineWidth = 34f; fx.tint = Color.white; fx.offset = Vector2.zero; _jitterUntil = -1f; _jittering = false; fx.squash = fx.hold = Vector2.one;
            spriteRenderer.enabled = true;
            Combat.Enemies.Add(this);
            if (!Combat.Ticking.Contains(this)) Combat.Ticking.Add(this);
            OnInit();
            fx.facing = facing;
            transform.position = body.pos;
            fx.Tick();
        }

        protected abstract void OnInit();
        protected abstract void Think(float dt);
        protected virtual void OnInterrupted() { }

        protected void Play(string n, bool restart = true) { var a = lib.Get(n); if (a) anim.Play(a, restart); }
        protected void PlayFit(string n, float seconds) { var a = lib.Get(n); if (a) anim.PlayFit(a, seconds); }

        protected void SetState(string s) { stateName = s; stateT = 0f; if (CombatLog.Enabled) CombatLog.Add(data.id, s); }

        protected float TimDx => Tim ? Tim.body.pos.x - body.pos.x : 999f;
        protected float TimDy => Tim ? Tim.body.pos.y - body.pos.y : 999f;
        protected bool TimAlive => Tim && Tim.state != Player.State.Dead;

        protected void FaceTim() { if (Tim && Mathf.Abs(TimDx) > 0.05f) facing = TimDx > 0 ? 1 : -1; }

        protected void Gravity(float dt, float g = 30f) { body.vel.y = Mathf.Max(body.vel.y - g * dt, -20f); }

        public void Tick(float dt)
        {
            if (dt > 0f)
            {
                stateT += dt;
                if (dead) TickDeath(dt);
                else if (stunLeft > 0f)
                {
                    stunLeft -= dt;
                    KnockMove(dt);
                    if (stunLeft <= 0f) EndStun();
                }
                else if (hitstunLeft > 0f)
                {
                    hitstunLeft -= dt;
                    KnockMove(dt);
                    if (hitstunLeft <= 0f) OnRecoverFromHit();
                }
                else if (dummy) { body.vel.x = 0f; Gravity(dt); Arena.I.Move(body, body.vel * dt); }
                else Think(dt);
                anim.Tick(dt);
            }
            // the struck body shudders through the hit-stop freeze
            if (GameTime.Frozen && GameTime.RealNow < _jitterUntil)
            {
                _jittering = true;
                fx.offset = new Vector2(((int)(GameTime.RealNow * 60f) & 1) == 0 ? 0.045f : -0.045f, 0f);
            }
            else if (_jittering) { _jittering = false; fx.offset = Vector2.zero; }
            fx.facing = facing;
            transform.position = body.pos;
            fx.Tick();
            if (_stars != null && _stars.active) _stars.go.transform.position = (Vector3)(body.pos + new Vector2(0, body.size.y + 0.25f));
        }

        void KnockMove(float dt)
        {
            if (_knockT < _knockTime)
            {
                var c = F.knockCurve;
                float t0 = _knockT / _knockTime;
                _knockT += dt;
                float t1 = Mathf.Min(1f, _knockT / _knockTime);
                body.vel.x = _knockDir * _knockDist * (c.Evaluate(t1) - c.Evaluate(t0)) / dt;
            }
            else body.vel.x = 0f;
            Gravity(dt);
            Arena.I.Move(body, body.vel * dt);
        }

        public virtual HitResult TakeHit(in HitInfo h)
        {
            if (dead || !Targetable) return HitResult.Ignored;
            hp -= h.damage;
            fx.Flash(F.impactFlashFrames);
            _jitterUntil = GameTime.RealNow + (Mathf.Max(h.hitstopFrames, 4) + 2) / 60f;
            bool heavy = data.weight == Weight.Heavy;
            if (hp <= 0f)
            {
                Die(h);
                return HitResult.Killed;
            }
            if (heavy)
            {
                // heavy: sags in place; only stun-type hits break its attack
                fx.Squash(1.14f, 0.8f);
                if (h.stunsHeavy) { Interrupt(); Stun(h.stun); StartKnock(h.dir, h.knockDistance * 0.25f, h.knockTime); }
                else
                {
                    // armoured through its attack: squeezed away from the pan with a dull clank, the attack goes on
                    StartKnock(h.dir, 0.04f, 0.08f);
                    fx.Squash(0.84f, 1.06f);
                    if (InWindup || stateName == "attack") Sfx.I?.Play("armor_clank", 0.8f, x: body.pos.x);
                }
            }
            else
            {
                // light: flies back along the knock curve, attack interrupted
                Interrupt();
                fx.Squash(0.78f, 1.2f);
                StartKnock(h.dir, h.knockDistance, h.knockTime);
                if (h.stunsHeavy) { Stun(h.stun); body.vel.y = 4.5f; }
                else { hitstunLeft = Mathf.Max(hitstunLeft, h.stun); Play(data.id + "_hurt"); body.vel.y = 1.5f; }
                body.grounded = false;
            }
            if (CombatLog.Enabled) CombatLog.Add(data.id, "hit hp=" + hp.ToString("0"));
            return HitResult.Hit;
        }

        void StartKnock(float dir, float dist, float time) { _knockDir = dir; _knockDist = dist; _knockTime = Mathf.Max(0.01f, time); _knockT = 0f; }

        protected void Interrupt()
        {
            bool wasWindup = InWindup;
            if (wasWindup) EndWindup(true);
            if (wasWindup || stateName == "attack") { attackInterrupted = true; OnInterrupted(); }
            InWindup = false;
        }

        protected void Stun(float t)
        {
            stunLeft = Mathf.Max(stunLeft, t);
            if (_stars == null || !_stars.active)
            {
                _stars = Fx.I?.Spawn("vfx_stun-stars", body.pos + new Vector2(0, body.size.y + 0.25f), 0, 0.6f, 1, 44);
                if (_stars != null) _stars.life = t;
            }
            else _stars.life = _stars.t + t;
            Sfx.I?.Play("stun", 0.6f, x: body.pos.x);
            OnStunned();
        }

        protected virtual void OnStunned() { Play(data.id + "_hurt"); }

        /// <summary>A neighbour was popped: an enemy that hasn't noticed Tim yet does now.</summary>
        public virtual void Alert() { }

        void EndStun()
        {
            if (_stars != null && _stars.active) Fx.I.Release(_stars);
            _stars = null;
            fx.offset = Vector2.zero;
            OnRecoverFromHit();
        }

        protected virtual void OnRecoverFromHit() { fx.offset = Vector2.zero; }

        /// <summary>Bong block: the attacker is pushed back.</summary>
        public void BlockPush(float dx)
        {
            Interrupt();
            StartKnock(Mathf.Sign(dx), Mathf.Abs(dx) * (data.weight == Weight.Heavy ? 0.4f : 1f), 0.2f);
            hitstunLeft = Mathf.Max(hitstunLeft, 0.35f);
            fx.Squash(0.85f, 1.12f);
        }

        // ------------------------------------------------------------------ death
        protected virtual float PrePopTime => 0f;
        protected virtual string PrePopAnim => null;

        void Die(in HitInfo h)
        {
            dead = true; _deathT = 0f;
            InWindup = false; InPunish = false;
            OnInterrupted();
            if (_stars != null && _stars.active) Fx.I.Release(_stars);
            _stars = null;
            fx.outline = 0f;
            StartKnock(h.dir, data.weight == Weight.Heavy ? 0.1f : h.knockDistance * 0.6f, h.knockTime);
            if (PrePopAnim != null) { Play(PrePopAnim); anim.SetTime(Mathf.Max(0f, anim.Anim.Duration - 0.12f)); }   // jump straight to the offended full puff
            fx.Squash(1.2f, 0.8f);
            SetState("dying");
            if (PrePopTime <= 0f) Pop();
        }

        void TickDeath(float dt)
        {
            _deathT += dt;
            if (!_popped)
            {
                KnockMove(dt);
                if (data.weight == Weight.Heavy) fx.hold = Vector2.one * (1f + 0.3f * Mathf.Clamp01(_deathT / Mathf.Max(0.01f, PrePopTime)));
                if (((int)(GameTime.RealNow * 30f) & 1) == 0) fx.Flash(1);   // dying: blinks white until the pop
                fx.tint = new Color(0.7f, 0.7f, 0.72f);
                fx.offset = new Vector2(Mathf.Sin(_deathT * 90f) * 0.05f, 0f);
                if (_deathT >= PrePopTime) Pop();
            }
            else if (anim.Finished || _deathT > 1.5f)
            {
                Despawn();
            }
        }

        /// <summary>The cartoon "pop": a cloud, a "pop" sound and a provision portion jumping out toward Tim.</summary>
        void Pop()
        {
            _popped = true; _deathT = 0f;
            fx.hold = Vector2.one;
            var c = Center;
            string own = data.id + "_death";
            var ownAnim = data.id == "truffle-slime" ? lib.Get(own) : null;
            if (ownAnim) { anim.Play(ownAnim); }
            else
            {
                spriteRenderer.enabled = false;
                Fx.I?.Spawn("vfx_pop-cloud", c, 0, 0.9f * data.scale, 1, 42);
            }
            Sfx.I?.Play("pop", 1f, x: body.pos.x);
            for (int i = 0; i < data.provision; i++) Provision.Spawn(c + new Vector2(0, 0.2f));
            Combat.Enemies.Remove(this);
            RoomDirector.I?.OnEnemyKilled(this);
            if (CombatLog.Enabled) CombatLog.Add(data.id, "pop");
        }

        void Despawn()
        {
            Combat.Enemies.Remove(this);
            Combat.Ticking.Remove(this);
            OnDespawn();
            gameObject.SetActive(false);
        }

        protected virtual void OnDespawn() { }

        public void ForceRemove()
        {
            OnInterrupted();
            if (_stars != null && _stars.active) Fx.I?.Release(_stars);
            _stars = null;
            Combat.Enemies.Remove(this);
            Combat.Ticking.Remove(this);
            OnDespawn();
            gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ attack helpers
        /// <summary>Damage Tim if this rect touches him. Returns the result.</summary>
        protected HitResult HitTim(Rect r, AttackData a)
        {
            if (!Tim || !r.Overlaps(Tim.Hurtbox)) return HitResult.Ignored;
            var info = new HitInfo
            {
                team = Team.Enemy, damage = a.damage, point = Combat.ContactPoint(r, Tim.Hurtbox),
                dir = Tim.body.pos.x >= body.pos.x ? 1 : -1, knockDistance = a.knockDistance, knockTime = a.knockTime,
                hitstopFrames = a.hitstopFrames, blockable = a.blockable, source = this, attack = a
            };
            var res = Tim.TakeHit(info);
            if (CombatLog.Enabled && res != HitResult.Ignored) CombatLog.Add(data.id, "hit_tim " + res);
            return res;
        }

        protected void BeginWindup(float seconds)
        {
            InWindup = true; LastWindupStart = GameTime.Now; LastWindupDuration = seconds; _plannedWindup = seconds;
            if (CombatLog.Enabled) CombatLog.Add(data.id, "windup_start " + seconds.ToString("0.000"));
            Sfx.I?.Play(data.attack.warnSfx, 0.9f, 1f, 0.03f, 1.4f, x: body.pos.x);
            Sfx.I?.Duck(0.2f);
        }

        public float WindupEndsAt => InWindup ? LastWindupStart + _plannedWindup : -1f;
        float _plannedWindup;

        protected void EndWindup(bool interrupted = false)
        {
            if (InWindup)
            {
                LastWindupDuration = GameTime.Now - LastWindupStart;
                if (CombatLog.Enabled) CombatLog.Add(data.id, (interrupted ? "windup_interrupted " : "windup_end ") + LastWindupDuration.ToString("0.000"));
            }
            InWindup = false;
        }

        protected void BeginPunish() { InPunish = true; LastPunishStart = GameTime.Now; if (CombatLog.Enabled) CombatLog.Add(data.id, "punish_start"); }
        protected void EndPunish()
        {
            if (InPunish)
            {
                LastPunishDuration = GameTime.Now - LastPunishStart;
                if (CombatLog.Enabled) CombatLog.Add(data.id, "punish_end " + LastPunishDuration.ToString("0.000"));
            }
            InPunish = false;
        }
    }
}
