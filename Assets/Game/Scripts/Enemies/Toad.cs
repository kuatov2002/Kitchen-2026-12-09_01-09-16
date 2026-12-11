using UnityEngine;

namespace Kitchen
{
    /// <summary>Spore toad (wiki entities/spore-toad): catches flies until it notices Tim, then puffs its cheeks in
    /// offence and turns to him. "Spore exhale": 0.8 s inflate (spore puff over the mushrooms + throat outline +
    /// stripe where the cloud will land), then a cloud 1.5 Tim lengths long that hurts only for 0.3 s and melts
    /// over 1 s. Open for 1 s after. Heavy: sags in place. Puffs up in offence before it dies.</summary>
    public class Toad : Enemy
    {
        public Sprite flySprite0, flySprite1, tongueSprite;
        public Material spriteMaterial;

        SpriteRenderer _fly, _tongue;
        Vector2 _flyCenter;
        float _flyT, _tongueT = -1f, _nextLick, _hopT;
        Effect _puff, _cloud;
        DangerShape _tall, _tallBack;      // how high the cloud will stand
        DangerShape _stripe, _stripeBack;   // garnished: breathes out of both cheeks, behind its back is no longer safe
        Effect _cloudBack;
        bool _hitDone;
        float _cloudX0, _cloudX1;

        public const float CloudLength = 2.7f;    // 1.5 x Tim height (1.8)
        public const float CloudHeight = 1.7f;
        public const float DamageWindow = 0.3f;
        public const float CloudFade = 0.6f;

        protected override float PrePopTime => 0.05f;   // the offended puff before the pop, short so the kill reads at once
        protected override string PrePopAnim => data.id + "_death";

        protected override void OnInit()
        {
            if (!_fly)
            {
                _fly = NewChild("fly", flySprite0, 21);
                _tongue = NewChild("tongue", tongueSprite, 19);
            }
            _fly.gameObject.SetActive(true); _tongue.gameObject.SetActive(false);
            _flyCenter = body.pos + new Vector2(facing * 1.3f, 1.6f);
            _nextLick = Random.Range(1.5f, 3f);
            SetState("idle");
            Play(data.id + "_idle");
        }

        SpriteRenderer NewChild(string n, Sprite s, int order)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform.parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.sortingOrder = order; sr.sharedMaterial = spriteMaterial;
            return sr;
        }

        Vector4 Throat => new(-0.2f, -0.2f, 2.4f, 1.9f);   // the whole front of the swelling body, where the throat is

        protected override void Think(float dt)
        {
            switch (stateName)
            {
                case "idle": Idle(dt); break;
                case "notice":
                    if (stateT >= 0.55f) { SetState("ready"); Play(data.id + "_idle"); }
                    break;
                case "ready": Ready(dt); break;
                case "hop": Hop(dt); break;
                case "crouch": Crouch(dt); break;
                case "flop": Flop(dt); break;
                case "windup": Windup(dt); break;
                case "attack": Exhale(dt); break;
                case "punish":
                    if (stateT >= data.attack.punishWindow - 0.0005f) { EndPunish(); _cooldown = 0.9f; SetState("ready"); Play(data.id + "_idle"); }
                    break;
            }
            TickCloud();
            Gravity(dt);
            if (stateName is not ("hop" or "flop")) body.vel.x = 0f;
            Arena.I.Move(body, body.vel * dt);
        }

        void Idle(float dt)
        {
            _flyT += dt;
            var fp = _flyCenter + new Vector2(Mathf.Sin(_flyT * 2.3f) * 0.6f, Mathf.Sin(_flyT * 3.7f) * 0.35f);
            _fly.transform.position = fp;
            _fly.sprite = Mathf.Repeat(_flyT * 20f, 1f) < 0.5f ? flySprite0 : flySprite1;
            facing = fp.x > body.pos.x ? 1 : -1;
            _nextLick -= dt;
            if (_nextLick <= 0f && _tongueT < 0f) { _tongueT = 0f; Sfx.I?.Play("toad_lick", 0.35f, x: body.pos.x); }
            if (_tongueT >= 0f)
            {
                _tongueT += dt;
                var mouth = body.pos + new Vector2(facing * 0.75f, 0.95f);
                float k = Mathf.Sin(Mathf.Clamp01(_tongueT / 0.22f) * Mathf.PI);
                var tip = Vector2.Lerp(mouth, fp, k);
                PlaceTongue(mouth, tip);
                if (_tongueT >= 0.22f)
                {
                    _tongueT = -1f; _tongue.gameObject.SetActive(false);
                    _nextLick = Random.Range(1.6f, 3.2f);
                    _flyCenter = body.pos + new Vector2(Random.Range(-1.6f, 1.6f), Random.Range(1.3f, 2.1f));
                    fx.Squash(1.08f, 0.94f);
                }
            }
            if (TimAlive && Mathf.Abs(TimDx) < data.noticeRange && Mathf.Abs(TimDy) < 6f)
            {
                _tongue.gameObject.SetActive(false); _tongueT = -1f;
                _fly.gameObject.SetActive(false);
                FaceTim();
                SetState("notice");
                Play(data.id + "_notice");
                fx.Squash(1.15f, 0.9f);
                Sfx.I?.Play("toad_croak", 0.8f, x: body.pos.x);
            }
        }

        void PlaceTongue(Vector2 a, Vector2 b)
        {
            _tongue.gameObject.SetActive(true);
            var d = b - a;
            float len = Mathf.Max(0.05f, d.magnitude);
            float w = _tongue.sprite.rect.width / _tongue.sprite.pixelsPerUnit;
            _tongue.transform.position = (a + b) * 0.5f;
            _tongue.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            _tongue.transform.localScale = new Vector3(len / w, 0.6f, 1f);
        }

        void Ready(float dt)
        {
            if (!TimAlive) return;
            FaceTim();
            _cooldown -= dt;
            float adx = Mathf.Abs(TimDx);
            if (_cooldown <= 0f && Game.I && data.attack2 && _breaths >= 2 && adx < 6f && Mathf.Abs(TimDy) < 1.2f && body.grounded && Combat.CanStartWindup(this, FlopTime)) { StartFlop(); return; }
            if (_cooldown <= 0f && adx <= data.attackRange && Mathf.Abs(TimDy) < 1.2f && Combat.CanStartWindup(this, WindupTime)) { _breaths++; StartWindup(); return; }
            if (_cooldown <= 0f && body.grounded && Mathf.Abs(TimDy) >= 1.2f && (adx < 3f || body.wallDir != 0 || _blocked))
            {
                // Tim is on another level: leap up onto the ledge or shelf, or drop off the shelf toward him
                _blocked = false;
                if (TimDy > 0f) { HopOff(Mathf.Sqrt(60f * (Mathf.Min(TimDy, 2.6f) + 0.5f))); return; }
                if (body.ground != null && body.ground.oneWay) { body.ignore = body.ground; body.ignoreTimer = 0.25f; HopOff(0f); return; }
            }
            if (_cooldown <= 0f && body.grounded && (adx > data.attackRange || Mathf.Abs(TimDy) >= 1.2f))
            {
                // heavy slow hop toward Tim
                HopOff(6f);
            }
        }

        bool _blocked;   // the last hop ended against a wall
        int _vain; float _fromY;      // hops that changed nothing
        void HopOff(float up)
        {
            SetState("hop"); _hopT = 0f; _fromY = body.pos.y;
            body.vel = new Vector2(facing * data.moveSpeed, up);
            body.grounded = false;
            fx.Squash(0.85f, 1.15f);
            Sfx.I?.Play("toad_hop", 0.45f, x: body.pos.x);
        }

        void Hop(float dt)
        {
            _hopT += dt;
            if (body.wallDir != 0) _blocked = true;
            if (body.grounded && _hopT > 0.1f)
            {
                body.vel.x = 0f;
                fx.Squash(1.2f, 0.82f);
                Fx.I?.Spawn("vfx_dust", body.pos, 0, 0.9f, facing, 18);
                Fx.I?.Shake(0.06f, Vector2.down);
                Sfx.I?.Play("toad_land", 0.6f, x: body.pos.x);
                _cooldown = Mathf.Abs(TimDx) > 5f ? 0.15f : 0.4f;   // far away it does not stop to think
                _vain = _blocked && Mathf.Abs(body.pos.y - _fromY) < 0.3f ? _vain + 1 : 0;
                if (_vain >= 2) { _vain = 0; _blocked = false; _cooldown = 2.5f; }      // the wall is too high: sits and waits, offended
                SetState("ready");
            }
        }

        // ------------------------------------------------------------------ the flop: it has breathed twice, now it comes down on him
        int _breaths; float _flopX; bool _flopped;
        float FlopTime => elite ? Mathf.Max(EliteWindup, data.attack2.windup) * GameSettings.TelegraphMult : data.attack2.Windup;
        void StartFlop()
        {
            ClearStripe(); _breaths = 0; FaceTim(); SetState("crouch"); BeginWindup(FlopTime); Play(data.id + "_notice");
            Sfx.I?.Play(data.attack2.warnSfx, 0.9f, 1f, 0.03f, 1.4f, x: body.pos.x);
            fx.outlineRect = new Vector4(-100, -100, 100, 100);
            _flopX = Mathf.Clamp(Tim.body.pos.x, zone.xMin + 1f, zone.xMax - 1f);
            var surf = body.ground ?? Arena.I.SurfaceBelow(body.pos.x, body.pos.y + 0.1f);
            _stripe = Telegraphs.I?.Stripe(_flopX - 1.2f, _flopX + 1.2f, surf != null ? surf.Top : body.pos.y, surf);
            _tall = Telegraphs.I?.Column(_flopX, 2f, body.pos.y, body.pos.y + 2.4f);
        }
        void Crouch(float dt)
        {
            float k = stateT / FlopTime; fx.outline = 1f; fx.hold = new Vector2(1f + 0.18f * k, 1f - 0.3f * k);
            if (_stripe != null) Telegraphs.I.Pulse(_stripe, k); if (_tall != null) Telegraphs.I.Pulse(_tall, k);
            if (stateT < FlopTime - 0.0005f) return;
            EndWindup(); fx.outline = 0f; fx.hold = Vector2.one; fx.Squash(0.75f, 1.35f); SetState("flop"); _flopped = false;
            body.vel = new Vector2((_flopX - body.pos.x) / 0.62f, 30f * 0.31f); body.grounded = false;
            Sfx.I?.Play("toad_hop", 0.8f, 0.8f, x: body.pos.x);
        }
        void Flop(float dt)
        {
            if (!body.grounded || stateT < 0.1f) { if (stateT > 1.6f) { ClearStripe(); SetState("ready"); } return; }
            if (!_flopped)
            {
                _flopped = true; ClearStripe(); body.vel = Vector2.zero; fx.Squash(1.4f, 0.6f);
                Fx.I?.Spawn("vfx_dust", body.pos, 0, 1.5f, facing, 18); Fx.I?.Shake(0.3f, Vector2.down); Sfx.I?.Play("toad_land", 1f, 0.8f, x: body.pos.x);
                HitTim(new Rect(body.pos.x - 1f, body.pos.y, 2f, 1f), data.attack2);
                SetState("punish"); BeginPunish(); Play(data.id + "_deflate");
            }
        }

        void StartWindup()
        {
            ClearStripe();
            SetState("windup");
            float w = WindupTime;
            PlayFit(data.id + "_inflate", w);
            BeginWindup(w);
            fx.outlineRect = new Vector4(-100, -100, 100, 100);   // the whole swollen body: half an outline read as a cut-off picture
            _puff = Fx.I?.Spawn("vfx_spore-puff", body.pos + new Vector2(-facing * 0.2f, 1.9f), 0, 0.8f, facing, 22);
            if (_puff != null) { _puff.life = w; _puff.follow = transform; _puff.followOffset = new Vector2(-facing * 0.2f, 1.9f); }
            CloudSpan(out _cloudX0, out _cloudX1);
            var surf = body.ground ?? Arena.I.SurfaceBelow(body.pos.x, body.pos.y + 0.1f);
            float top = surf != null ? surf.Top : body.pos.y;
            _stripe = Telegraphs.I?.Stripe(_cloudX0, _cloudX1, top, surf);
            _tall = Telegraphs.I?.Column((_cloudX0 + _cloudX1) * 0.5f, CloudLength, top, top + CloudHeight);
            if (elite) { Back(out float b0, out float b1); _stripeBack = Telegraphs.I?.Stripe(b0, b1, top, surf); _tallBack = Telegraphs.I?.Column((b0 + b1) * 0.5f, CloudLength, top, top + CloudHeight); }
        }

        void Back(out float x0, out float x1) { x0 = 2f * body.pos.x - _cloudX1; x1 = 2f * body.pos.x - _cloudX0; }

        Effect Cloud(int dir)
        {
            var c = Fx.I?.Spawn("vfx_spore-cloud", new Vector2(body.pos.x + dir * 0.6f, body.pos.y + 0.05f), 0, 0.92f, dir, 41);
            if (c != null) { c.life = DamageWindow + CloudFade; c.fadeFrom = DamageWindow; c.fadeStartAlpha = 0.45f; c.fx.outline = 1f; c.fx.outlineWidth = 10f; }
            return c;
        }

        void CloudSpan(out float x0, out float x1)
        {
            float front = body.pos.x + facing * 0.7f;
            x0 = facing > 0 ? front : front - CloudLength;
            x1 = facing > 0 ? front + CloudLength : front;
        }

        void Windup(float dt)
        {
            float w = WindupTime;
            fx.outline = 1f;
            if (_stripe != null) Telegraphs.I.Pulse(_stripe, stateT / w);
            if (_stripeBack != null) Telegraphs.I.Pulse(_stripeBack, stateT / w);
            if (_tall != null) Telegraphs.I.Pulse(_tall, stateT / w);
            if (_tallBack != null) Telegraphs.I.Pulse(_tallBack, stateT / w);
            if (stateT >= w - 0.0005f) StartExhale();
        }

        void StartExhale()
        {
            EndWindup();
            fx.outline = 0f;
            SetState("attack");
            Play(data.id + "_release");
            _hitDone = false;
            LastDamageWindowStart = GameTime.Now; LastDamageWindowEnd = -1f;
            _cloud = Cloud(facing);
            if (elite) _cloudBack = Cloud(-facing);
            Sfx.I?.Play("toad_exhale", 1f, x: body.pos.x);
            Fx.I?.Shake(0.1f, new Vector2(facing, 0));
            fx.Squash(0.8f, 1.1f);
            Exhale(0f);   // the exhale hurts from its very first frame
        }

        void Exhale(float dt)
        {
            bool live = stateT < DamageWindow - 0.0005f;
            if (live && !_hitDone)
            {
                // a little narrower than the stripe: Tim's body may overlap its edge, standing beside it is safe
                float reach = (CloudLength - 0.5f) * Mathf.Clamp01(0.4f + stateT / 0.12f * 0.6f);   // the hit grows with the drawn cloud
                var r = new Rect(facing > 0 ? _cloudX0 + 0.25f : _cloudX1 - 0.25f - reach, body.pos.y, reach, CloudHeight - 0.15f);
                if (HitTim(r, data.attack) != HitResult.Ignored) _hitDone = true;
                if (elite && !_hitDone)
                {
                    r.x = 2f * body.pos.x - r.xMax;
                    if (HitTim(r, data.attack) != HitResult.Ignored) _hitDone = true;
                }
            }
            if (!live && LastDamageWindowEnd < 0f)
            {
                LastDamageWindowEnd = GameTime.Now;
                ClearStripe();
                if (_cloud != null && _cloud.active) { _cloud.fx.outline = 0f; _cloud.fx.hold = new Vector2(1.05f, 0.55f); }   // harmless now: thins and sinks
                if (_cloudBack != null && _cloudBack.active) { _cloudBack.fx.outline = 0f; _cloudBack.fx.hold = new Vector2(1.05f, 0.55f); }
                SetState("punish");
                BeginPunish();
                Play(data.id + "_deflate");
                fx.Squash(1.1f, 0.85f);
                Sfx.I?.Play("toad_deflate", 0.6f, x: body.pos.x);
            }
        }

        /// <summary>True only while the exhale can hurt (tests read this).</summary>
        public bool CloudHurts => stateName == "attack" && stateT < DamageWindow - 0.0005f;

        void TickCloud() { if (_cloud != null && !_cloud.active) _cloud = null; if (_cloudBack != null && !_cloudBack.active) _cloudBack = null; }

        public override void Alert() { if (stateName == "idle" && TimAlive) { _fly.gameObject.SetActive(false); _tongue.gameObject.SetActive(false); _tongueT = -1f; FaceTim(); SetState("notice"); Play(data.id + "_notice"); } }

        void ClearStripe()
        {
            if (_stripe != null) { Telegraphs.I?.Release(_stripe); _stripe = null; }
            if (_stripeBack != null) { Telegraphs.I?.Release(_stripeBack); _stripeBack = null; }
            if (_tall != null) { Telegraphs.I?.Release(_tall); _tall = null; }
            if (_tallBack != null) { Telegraphs.I?.Release(_tallBack); _tallBack = null; }
        }

        protected override void OnInterrupted()
        {
            ClearStripe();
            if (_puff != null && _puff.active) Fx.I.Release(_puff);
            _puff = null;
            if (_cloud != null && _cloud.active) _cloud.fx.outline = 0f;
            if (_cloudBack != null && _cloudBack.active) _cloudBack.fx.outline = 0f;
            fx.outline = 0f;
            EndWindup(); EndPunish();
            if (_tongue) _tongue.gameObject.SetActive(false);
        }

        protected override void OnStunned() { ClearStripe(); Play(data.id + "_hurt"); }      // struck out of the flop in mid-air too
        protected override void Popped() { base.Popped(); ClearStripe(); }

        protected override void OnRecoverFromHit()
        {
            base.OnRecoverFromHit(); ClearStripe(); fx.hold = Vector2.one;
            if (dead) return;
            _cooldown = Mathf.Max(_cooldown, 0.5f);
            SetState("ready");
            Play(data.id + "_idle");
        }

        protected override void OnDespawn()
        {
            ClearStripe();
            if (_fly) _fly.gameObject.SetActive(false);
            if (_tongue) _tongue.gameObject.SetActive(false);
        }
    }
}
