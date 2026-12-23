using System.Collections.Generic;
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
        public readonly Status status;
        protected Enemy() { status = new Status(this); }
        public float Swell = 1f;        // a fermenting body is bigger
        public bool asleep;             // far from Tim: neither moves nor counts
        public int spawnId = -1;        // its place in the biome (a popped enemy stays popped after a reload)
        public SpriteFx fx;
        public FramePlayer anim;
        public float hp;
        public int facing = -1;
        public bool dead;
        public bool dummy;          // tests: a passive target that never acts
        public bool elite;          // "with garnish": bigger, tougher, armoured, one new attack (set before Init)
        public float patience = 1f;  // >1: the first toad of the game winds up slowly enough to be read
        public Sprite garnishSprite;
        SpriteRenderer _garnish;
        public Rect zone = new(-1000f, -1000f, 2000f, 2000f);   // the room it lives in: it never leaves it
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
        bool _bowls; int _airHits;

        public const float EliteHp = 1.7f, EliteSize = 1.22f, EliteWindup = 0.8f;
        /// <summary>Share of the windup after which the attack is coming: the mark on the floor stops moving and light hits no
        /// longer break it. Before it, mashing works; after it, get out, block, or answer with something heavier.</summary>
        public const float CommitAt = 0.6f;
        public bool Committed => stateName == "attack" || InWindup && _windupT >= CommitAt * _plannedWindup - 0.0005f;
        /// <summary>Fed up: once the string has stunned it or broken its windup, the enemy answers. It goes straight for an attack that
        /// only the answer or the plop can stop, and nothing but those stuns it again until that attack is over. Mashing buys one opening, not a lock.</summary>
        public bool FedUp { get; private set; }
        public const float FedUpDamage = 1.5f;   // swinging on through the steam is the one trade that never pays
        protected float _cooldown;
        /// <summary>Caught in the air by Tim's plop: falls with him and takes half as much again on landing.</summary>
        public bool Spiked { get; private set; }
        public void Spike(float speed)
        {
            if (data.weight != Weight.Light || stateName == "attack" && stunLeft <= 0f && hitstunLeft <= 0f) return;
            Spiked = true; body.vel = new Vector2(0f, -speed); _knockT = _knockTime; _bowls = false;
            hitstunLeft = Mathf.Max(hitstunLeft, 0.3f);
        }
        float _nextHuff, _nextSweat, _full;
        /// <summary>The last hit did not stop the attack that is coming.</summary>
        public bool Bounced { get; protected set; }
        public bool Armoured => elite || data.weight == Weight.Heavy;
        public int Portions => elite ? 5 : data.provision;
        /// <summary>This enemy's windup: data x assist, never under 0.8 s for an elite.</summary>
        protected float WindupTime => patience * (elite ? Mathf.Max(EliteWindup, data.attack.windup) * GameSettings.TelegraphMult : data.attack.Windup);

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
            body.size = data.bodySize * (elite ? EliteSize : 1f);
            body.pos = pos; body.vel = Vector2.zero; body.homebody = true;
            status.Reset(); Swell = 1f; asleep = false;
            hp = data.hp * (elite ? EliteHp : 1f) * HpMult; _full = hp; dead = false; FedUp = Spiked = false; _bowls = false; _airHits = 0; _popped = false; dummy = false;
            stateT = 0f; hitstunLeft = stunLeft = 0f; _knockT = _knockTime = 0f;
            fx.baseScale = data.scale * (elite ? EliteSize : 1f); fx.alpha = 1f; fx.flashPower = IsBoss ? 0.45f : 1f; fx.outline = 0f; fx.outlineWidth = 34f; fx.tint = Color.white; fx.offset = Vector2.zero; _jitterUntil = -1f; _jittering = false; fx.squash = fx.hold = Vector2.one;
            spriteRenderer.enabled = true;
            Combat.Enemies.Add(this);
            if (!Combat.Ticking.Contains(this)) Combat.Ticking.Add(this);
            OnInit();
            ShowGarnish();
            fx.facing = facing;
            transform.position = body.pos;
            fx.Tick();
        }

        protected abstract void OnInit();
        protected abstract void Think(float dt);
        protected virtual void OnInterrupted() { }
        protected virtual bool Acting => false;

        protected void Play(string n, bool restart = true) { var a = lib.Get(n); if (a) anim.Play(a, restart); }
        protected void PlayFit(string n, float seconds) { var a = lib.Get(n); if (a) anim.PlayFit(a, seconds); }

        protected void SetState(string s) { stateName = s; stateT = 0f; if (CombatLog.Enabled) CombatLog.Add(data.id, s); }

        protected float TimDx => Tim ? Tim.body.pos.x - body.pos.x : 999f;
        protected float TimDy => Tim ? Tim.body.pos.y - body.pos.y : 999f;
        protected bool TimAlive => Tim && Tim.state != Player.State.Dead && !status.Blind && InReach && !Tour.Active;
        public float beyond = 500f;      // how far past its room's walls it still minds Tim
        public bool InReach => Tim && Tim.body.pos.x > zone.xMin - beyond && Tim.body.pos.x < zone.xMax + beyond && Tim.body.pos.y > zone.yMin - beyond && Tim.body.pos.y < zone.yMax + beyond;

        protected void FaceTim() { if (Tim && Mathf.Abs(TimDx) > 0.05f) facing = TimDx > 0 ? 1 : -1; }

        protected void Gravity(float dt, float g = 30f) { body.vel.y = Mathf.Max(body.vel.y - g * dt, -20f); }

        public void Tick(float dt)
        {
            if (dt > 0f)
            {
                status.Tick(dt);
                float pace = dead ? 1f : status.Pace;
                if (pace <= 0f) { body.vel.x = 0f; Gravity(dt); Arena.I.Move(body, body.vel * dt); goto drawn; }   // ice: nothing moves but the fall
                if (stunLeft <= 0f && hitstunLeft <= 0f) dt *= pace * (InWindup ? 1f : PaceMult);      // hungry beasts are quicker on their feet, never shorter in their warnings
                if (Sweet > 0f) { Sweet -= dt; if (!InWindup && stunLeft <= 0f && hitstunLeft <= 0f) dt *= 1.25f; if ((_sweetFx -= dt) <= 0f) { _sweetFx = 0.4f; var e = Fx.I?.Spawn("vfx_drops", Center + new Vector2(0f, body.size.y * 0.4f), 0f, 0.6f, 1, 42); if (e != null) e.fx.tint = new Color(1f, 0.8f, 0.3f); } }
                if (InWindup) _windupT += dt;
                stateT += dt;
                if (dead) TickDeath(dt);
                else if (stunLeft > 0f)
                {
                    stunLeft -= dt;
                    KnockMove(dt);
                    if (stunLeft <= 0f) { EndStun(); ShowFedUp(); }
                }
                else if (hitstunLeft > 0f)
                {
                    hitstunLeft -= dt;
                    KnockMove(dt);
                    if (hitstunLeft <= 0f) { OnRecoverFromHit(); ShowFedUp(); }
                }
                else if (dummy) { body.vel.x = 0f; Gravity(dt); Arena.I.Move(body, body.vel * dt); }
                else Think(dt);
                if (_flatT > 0f && !dead) { _flatT -= dt; fx.hold = _flatT > 0f && stunLeft > 0f ? new Vector2(1.5f, 0.35f) : Vector2.one; if (stunLeft <= 0f) _flatT = 0f; }
                KeepHome();
                anim.Tick(dt);
            }
            drawn:
            // the struck body shudders through the hit-stop freeze
            if (GameTime.Frozen && GameTime.RealNow < _jitterUntil)
            {
                _jittering = true;
                fx.offset = new Vector2(((int)(GameTime.RealNow * 60f) & 1) == 0 ? 0.045f : -0.045f, 0f);
            }
            else if (_jittering) { _jittering = false; fx.offset = Vector2.zero; }
            // a thick beating outline: this attack is coming whatever the string does. Thin: it can still be broken
            if (FedUp && InWindup && GameTime.Now >= _nextHuff)
            {
                // boiling: steam above the head for as long as nothing but the answer and the plop can stop it
                _nextHuff = GameTime.Now + 0.12f;
                Fx.I?.Spawn("vfx_dust", body.pos + new Vector2(Random.Range(-0.35f, 0.35f) * body.size.x, StarsHeight * fx.squash.y), 0, 0.75f, Random.value < 0.5f ? 1 : -1, 43);
            }
            // nearly done for: drops of sweat fly off it, the only health bar a beast has
            if (!dead && !IsBoss && hp < _full * 0.35f && GameTime.Now >= _nextSweat)
            {
                _nextSweat = GameTime.Now + 0.5f;
                Fx.I?.Spawn("vfx_drops", body.pos + new Vector2(Random.Range(-0.3f, 0.3f) * body.size.x, body.size.y * 0.95f), 0f, 0.55f, Random.value < 0.5f ? 1 : -1, 43);
            }
            fx.outlineWidth = InWindup && !FedUp && !Committed ? 20f : 34f + (InWindup ? 8f * Mathf.Sin(GameTime.Now * 40f) : 0f);
            fx.facing = facing;
            fx.baseScale = data.scale * (elite ? EliteSize : 1f) * Swell;
            transform.position = body.pos;
            fx.Tick();
            if (_stars != null && _stars.active) _stars.go.transform.position = (Vector3)(body.pos + new Vector2(0, StarsHeight));
            if (_garnish && _garnish.enabled)
            {
                _garnish.enabled = spriteRenderer.enabled;
                var tops = anim.Anim ? anim.Anim.tops : null;
                var top = tops != null && anim.Frame < tops.Length ? tops[anim.Frame] : new Vector2(0f, body.size.y);
                _garnish.transform.position = body.pos + fx.offset + Vector2.Scale(top, fx.squash * fx.baseScale * new Vector2(facing, 1f)) + new Vector2(0f, 0.26f);
                _garnish.transform.rotation = Quaternion.Euler(0f, 0f, 8f * Mathf.Sin(GameTime.Now * 5f));
            }
        }

        /// <summary>How near a wall its middle comes: the claws of a boss stay out of the stone.</summary>
        protected virtual float Side => body.size.x * 0.5f;
        /// <summary>Tim has left its room (levels only: the prototype's arena has no doors).</summary>
        public bool TimAway => beyond < 100f && Level.I && Tim && zone.width > 1f && (Tim.Center.x < zone.xMin - 0.8f || Tim.Center.x > zone.xMax + 0.8f || Tim.Center.y < zone.yMin - 1.5f || Tim.Center.y > zone.yMax + 1.5f);
        /// <summary>It lives in its room: the doorway is as far as it goes.</summary>
        void KeepHome()
        {
            float half = Side;
            float door = beyond < 100f ? 0.5f : 0f;      // to the doorway, not through it: the next room is another picture, nobody fights on the seam
            if (zone.width > body.size.x) body.pos.x = Mathf.Clamp(body.pos.x, zone.xMin - door + half, zone.xMax + door - half);
        }

        /// <summary>Breathed nectar: hits harder and moves quicker for this long.</summary>
        public float Sweet { get; private set; } float _sweetFx;
        public void Sweeten(float t) => Sweet = Mathf.Max(Sweet, t);
        public static float HpMult = 1f, PaceMult = 1f;   // Michelin stars

        // the stun stars hang above the silhouette, not inside the toad's mushrooms
        float StarsHeight => data.weight == Weight.Heavy ? body.size.y * 1.75f : body.size.y + 0.25f;

        /// <summary>The elite's sprig of greenery, stuck in the top of the body (a mole's shows on its mound too).</summary>
        void ShowGarnish()
        {
            if (elite && !_garnish)
            {
                var go = new GameObject("garnish");
                go.transform.SetParent(transform, false);
                _garnish = go.AddComponent<SpriteRenderer>();
                _garnish.sprite = garnishSprite; _garnish.sharedMaterial = spriteRenderer.sharedMaterial;
                _garnish.sortingOrder = spriteRenderer.sortingOrder + 1;
            }
            if (_garnish) _garnish.enabled = elite;
        }

        float _hurl; bool _hurlBurns; int _hurlHeat; readonly List<Enemy> _hurled = new();
        /// <summary>Thrown off the pizza peel: flies over the room, hurts whoever it meets and itself where it lands. Spikes, an oven and a flytrap finish it.</summary>
        public void Hurl(int dir, float dist, float dmg, bool burns)
        {
            if (dead || IsBoss) return;
            StunFor(1.1f); _hurl = dmg; _hurlBurns = burns; _hurlHeat = burns ? status.Heat + 1 : 0; _hurled.Clear(); StartKnock(dir, dist, 0.6f); body.vel.y = 5f; body.grounded = false; Play(TossedAnim);
        }
        void Flying()
        {
            foreach (var o in Combat.Enemies.ToArray())
            {
                if (o == this || o.dead || !o.Targetable || _hurled.Contains(o) || !o.Hurtbox.Overlaps(body.Rect)) continue;
                _hurled.Add(o); if (_hurlBurns) o.status.AddHeat(_hurlHeat + 1);      // a hot body hands its heat on
                if (status.Unskewer()) { status.AddHeat(Status.HeatMax); status.Flare(); }      // shashlik: it goes off on the first one it strikes
                o.TakeHit(new HitInfo { team = Team.Player, damage = _hurl, point = o.Center, dir = _knockDir, knockDistance = 0.9f, knockTime = 0.2f, stun = 0.6f, stunsHeavy = true, power = 1, hitstopFrames = 4, source = this });
                Fx.I?.Spawn("vfx_impact", (Center + o.Center) * 0.5f, 0f, 1f, 1, 45); Sfx.I?.Play("body_thud_heavy", 0.9f, x: body.pos.x); TimeManager.I?.HitStop(4);
            }
            bool trap = Level.I && Level.I.DeadlyFor(this);
            if (!body.grounded && !trap) return;
            float dmg = trap ? 9999f : _hurl; _hurl = 0f; if (_hurlBurns) status.Burn(7f, 3f);
            Fx.I?.Spawn("vfx_dust", body.pos, 0f, 1.2f, 1, 18); Sfx.I?.Play("body_thud_heavy", 0.8f, 0.9f, x: body.pos.x); if (!dead) Scald(dmg); DishEffects.Landed(this);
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
            if (_knockT < _knockTime && !_slammed && _knockDist >= 0.9f && status.Wet && !dead) Slammed();
            if (_knockT < _knockTime && !_slammed && status.Sticky && body.wallDir == (int)Mathf.Sign(_knockDir) && !dead && DishEffects.Has("salted_caramel")) { _slammed = true; DishEffects.StuckToWall(this); }
            if (body.grounded) _airHits = 0;
            if (_bowls) Bowl();
            if (_hurl > 0f && !dead) Flying();
        }

        bool _slammed;
        /// <summary>The marble pin's sharpening: this flight knocks over the first one in its way.</summary>
        public void Bowls() => _bowls = true;
        /// <summary>A wet body flying from a blow hits a wall or a beast in its way: the slam of the sea cuisine, once a flight.</summary>
        void Slammed()
        {
            int dir = (int)Mathf.Sign(_knockDir);
            Enemy hit = null;
            if (body.wallDir != dir)
            {
                foreach (var o in Combat.Enemies) if (o != this && !o.dead && o.Targetable && (o.body.pos.x - body.pos.x) * dir > 0f && o.Hurtbox.Overlaps(body.Rect)) { hit = o; break; }
                if (!hit) return;
            }
            _slammed = true; DishEffects.Slam(this, hit);
        }

        /// <summary>Skittles: a light enemy sent flying by a heavy hit knocks over the first one in its way, an armoured one's windup too.</summary>
        void Bowl()
        {
            if (_knockT >= _knockTime) { _bowls = false; return; }
            for (int i = Combat.Enemies.Count - 1; i >= 0; i--)
            {
                var o = Combat.Enemies[i];
                if (o == this || !o.Targetable || (o.body.pos.x - body.pos.x) * _knockDir < 0f || !o.Hurtbox.Overlaps(body.Rect)) continue;
                _bowls = false;
                o.TakeHit(new HitInfo
                {
                    team = Team.Player, damage = 10f, point = o.Center, dir = _knockDir, knockDistance = 0.9f, knockTime = 0.2f, stun = 0.6f,
                    stunsHeavy = true, power = 1, hitstopFrames = 4, source = this
                });
                TimeManager.I?.HitStop(4);
                Fx.I?.Spawn("vfx_impact", (Center + o.Center) * 0.5f, 0f, 0.8f, 1, 45);
                Sfx.I?.Play("body_thud_heavy", 0.9f, x: body.pos.x);
                if (CombatLog.Enabled) CombatLog.Add(data.id, "bowled " + o.data.id);
                return;
            }
        }

        public virtual HitResult TakeHit(in HitInfo h)
        {
            if (dead || !Targetable) return HitResult.Ignored;
            // the string bounces off a boiling enemy: waiting the attack out is faster than hammering through it
            float dealt = h.damage * (FedUp && InWindup && h.power < 2 ? 0.25f : 1f) * status.Shatter();      // the quicker pan (feel rounds) must not make hammering through the steam pay
            if (h.attack && h.attack.cuts > 0) { dealt *= 1f + 0.08f * status.Cuts; status.Cut(h.attack.cuts); }
            if (h.team == Team.Player) dealt = DishEffects.DamageTo(this, dealt);
            hp -= dealt;
            LastDamage = dealt;
            DishEffects.Hurt(this, dealt);
            Direct = true; Damaged?.Invoke(this, dealt); Direct = false;
            fx.Flash(F.impactFlashFrames);
            _jitterUntil = GameTime.RealNow + (Mathf.Max(h.hitstopFrames, 4) + 2) / 60f;
            bool strong = h.power >= 2, calms = h.power >= 3;
            bool stuns = h.stunsHeavy && (calms || !FedUp || strong && InWindup);   // the plop breaks a boiling attack, but only the answer cools the enemy down
            bool breaks = Armoured ? stuns && (!Committed || strong) : strong || !(FedUp && InWindup) && (!Committed || h.power >= 1 || status.Wet);   // a wet one slips out of any attack
            Bounced = !breaks && InWindup;
            bool opened = breaks && !calms && (stuns || InWindup);
            if (hp <= 0f)
            {
                Die(h);
                return HitResult.Killed;
            }
            // even a garnished light one flies from the toss, and while it is in the air it is as light as any other
            bool lifts = data.weight == Weight.Light && (h.launch > 0f && !FedUp && !Committed || !body.grounded && (stunLeft > 0f || hitstunLeft > 0f));
            Spiked = false;
            if ((Armoured || !breaks) && !lifts)
            {
                // heavy, elite, or any enemy past its point of no return: sags in place, the attack goes on unless the hit is strong enough
                fx.Squash(1.14f, 0.8f);
                if (breaks) { Interrupt(); Stun(h.stun * (strong ? 1f : 0.6f)); StartKnock(h.dir, h.knockDistance * 0.25f, h.knockTime); }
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
                StartKnock(h.dir, h.knockDistance * (status.Wet ? 1.6f : 1f) * (h.team == Team.Player ? DishEffects.Knock : 1f), h.knockTime * (status.Wet ? 1.3f : 1f));
                bool airborne = !body.grounded;
                if (stuns) { Stun(h.stun); body.vel.y = 4.5f; }
                else { hitstunLeft = Mathf.Max(hitstunLeft, Mathf.Min(h.stun, 0.8f)); if (h.stunsHeavy) hitstunLeft = 0.35f; Play(data.id + "_hurt"); body.vel.y = 1.5f; }
                if (h.launch > 0f) { body.vel.y = h.launch; _airHits = 0; Play(TossedAnim); }
                // a juggled enemy hangs for the next swing, a little lower every time
                else if (airborne && h.power < 2 && data.weight != Weight.Heavy) { body.vel.y = 6f * Mathf.Pow(0.82f, _airHits++); hitstunLeft = Mathf.Max(hitstunLeft, 0.45f); }
                _bowls = h.bowls;
                body.grounded = false;
            }
            if (breaks && calms) FedUp = false; else FedUp |= opened;
            if (h.attack && h.attack.flatten > 0f && breaks) Flatten(h.attack.flatten);
            if (CombatLog.Enabled) CombatLog.Add(data.id, "hit hp=" + hp.ToString("0"));
            return HitResult.Hit;
        }

        /// <summary>Takes health off and lets the HUD know.</summary>
        protected void Wound(float dmg) { hp -= dmg; LastDamage = dmg; Damaged?.Invoke(this, dmg); DishEffects.Hurt(this, dmg); }      // a boss's damage feeds dough and strings too
        public virtual bool IsBoss => false;
        protected float LastPlanned => _plannedWindup;

        float _flatT;
        /// <summary>Rolled out like dough: lies flat and dazed.</summary>
        public void Flatten(float time) { if (dead || IsBoss) return; StunFor(time); _flatT = time; }

        public float LastDamage { get; private set; }
        public static event System.Action<Enemy, float> Damaged;
        public static bool Direct;    // the damage being reported came from a blow (not from a status or a trap)   // the HUD's damage numbers (off by default)

        /// <summary>Damage over time: no freeze, no flinch, but it can finish the enemy.</summary>
        public virtual void Scald(float dmg)
        {
            if (dead) return;
            dmg = DishEffects.DamageTo(this, DishEffects.Spice(dmg));
            hp -= dmg; Damaged?.Invoke(this, dmg); DishEffects.Hurt(this, dmg);
            fx.Glint(0.06f);
            if (hp <= 0f) Die(new HitInfo { team = Team.Player, dir = facing == 0 ? 1 : -facing, knockDistance = 0.2f, knockTime = 0.1f });
        }

        /// <summary>Shoved aside without a blow: heavy ones barely move.</summary>
        public void Push(int dir, float dist) { if (dead || IsBoss) return; StartKnock(dir, dist * (data.weight == Weight.Heavy ? 0.35f : 1f), 0.25f); hitstunLeft = Mathf.Max(hitstunLeft, 0.26f); if (!Armoured && !Committed) Interrupt(); }

        /// <summary>A trap has it by the leg.</summary>
        public virtual void StunFor(float t) { if (dead) return; Interrupt(); body.vel.x = 0f; stunLeft = 0f; Stun(t); }

        /// <summary>Flour in the eyes: a windup that has not passed its point of no return falls apart, then it gropes about until the cloud settles.</summary>
        public virtual void Lose() { if (dead || !InWindup || Committed || FedUp) return; Interrupt(); hitstunLeft = Mathf.Max(hitstunLeft, 0.3f); }

        /// <summary>Frozen solid: whatever it was doing is over.</summary>
        public virtual void Freeze() { if (dead) return; Interrupt(); fx.Flash(2); fx.Squash(0.9f, 1.1f); }

        protected void StartKnock(float dir, float dist, float time) { _slammed = false; _knockDir = dir; _knockDist = dist; _knockTime = Mathf.Max(0.01f, time); _knockT = 0f; }

        protected void Interrupt()
        {
            bool wasWindup = InWindup;
            if (wasWindup) EndWindup(true);
            if (wasWindup || stateName == "attack") { attackInterrupted = true; OnInterrupted(); }
            else if (Acting) OnInterrupted();      // in the middle of a leap, a wave, a spit: its marks go and stone is stone again
            InWindup = false;
        }

        protected void Stun(float t)
        {
            stunLeft = Mathf.Max(stunLeft, t);
            if (_stars == null || !_stars.active)
            {
                _stars = Fx.I?.Spawn("vfx_stun-stars", body.pos + new Vector2(0, StarsHeight), 0, data.weight == Weight.Heavy ? 0.95f : 0.7f, 1, 44);
                if (_stars != null) _stars.life = t;
            }
            else _stars.life = _stars.t + t;
            Sfx.I?.Play("stun", 0.6f, x: body.pos.x);
            OnStunned();
        }

        protected virtual void OnStunned() { Play(data.id + "_hurt"); }

        /// <summary>A neighbour was popped: an enemy that hasn't noticed Tim yet does now.</summary>
        public virtual void Alert() { }

        void ShowFedUp()
        {
            if (!FedUp || dead) return;
            _cooldown = 0f;
            fx.Squash(1.25f, 0.78f);
            for (int s = -1; s <= 1; s += 2) Fx.I?.Spawn("vfx_dust", body.pos + new Vector2(s * body.size.x * 0.45f, body.size.y * 0.9f), 0, 0.6f, s, 42);   // a huff to both sides
            Sfx.I?.Play("fed_up", 0.8f, x: body.pos.x);
            if (CombatLog.Enabled) CombatLog.Add(data.id, "fed_up");
        }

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
            StartKnock(Mathf.Sign(dx), Mathf.Abs(dx) * (data.weight == Weight.Heavy ? 0.6f : 1f), 0.2f);
            hitstunLeft = Mathf.Max(hitstunLeft, 0.35f);
            fx.Squash(0.78f, 1.2f); fx.Flash(2);      // it bounced off the pan, and it shows (feel round 4: "no recoil on the attacker")
        }

        // ------------------------------------------------------------------ death
        protected virtual bool PopsItself => false;   // its own death sheet draws the cloud
        protected virtual string TossedAnim => data.id + "_hurt";
        protected virtual float PrePopTime => 0f;
        protected virtual string PrePopAnim => null;

        protected void Die(in HitInfo h)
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
                // deflates: swelling is its attack's telegraph, so a death must never swell
                if (data.weight == Weight.Heavy) fx.hold = new Vector2(1.12f, 0.6f);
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

        /// <summary>The moment of the pop, for those who leave something behind.</summary>
        protected virtual void Popped() { }
        protected virtual bool Bursts => true;      // one who has fallen asleep makes no pop

        /// <summary>The cartoon "pop": a cloud, a "pop" sound and a provision portion jumping out toward Tim.</summary>
        void Pop()
        {
            _popped = true; _deathT = 0f;
            fx.hold = Vector2.one;
            var c = Center;
            var ownAnim = PopsItself ? lib.Get(data.id + "_death") : null;
            if (ownAnim) { anim.Play(ownAnim); }
            else
            {
                spriteRenderer.enabled = false;
                Fx.I?.Spawn("vfx_pop-cloud", c, 0, 0.9f * data.scale, 1, Fx.CloudOrder);
            }
            if (Bursts) Sfx.I?.Play("pop", 1f, x: body.pos.x);
            if (_garnish) _garnish.enabled = false;
            for (int i = 0; i < Portions; i++) if (!Stars.On("small_portions") || Random.value > 0.3f) Provision.Spawn(c + new Vector2(0, 0.2f));
            DishEffects.Killed(this); Popped();
            status.Reset();
            Combat.Enemies.Remove(this);
            Stage.I?.OnEnemyKilled(this);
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
            status.Reset();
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
                team = Team.Enemy, damage = a.damage * (FedUp ? FedUpDamage : 1f) * (Sweet > 0f ? 1.4f : 1f), point = Combat.ContactPoint(r, Tim.Hurtbox),
                dir = Tim.body.pos.x >= body.pos.x ? 1 : -1, knockDistance = a.knockDistance, knockTime = a.knockTime,
                hitstopFrames = a.hitstopFrames, blockable = a.blockable, source = this, attack = a
            };
            var res = Tim.TakeHit(info);
            if (CombatLog.Enabled && res != HitResult.Ignored) CombatLog.Add(data.id, "hit_tim " + res);
            return res;
        }

        /// <summary>Which of its attacks is being wound up, when it is not the first one: each has a warning of its own.</summary>
        protected AttackData voiced;
        protected void BeginWindup(float seconds)
        {
            InWindup = true; LastWindupStart = GameTime.Now; LastWindupDuration = seconds; _plannedWindup = seconds; _windupT = 0f;
            if (CombatLog.Enabled) CombatLog.Add(data.id, "windup_start " + seconds.ToString("0.000"));
            string warn = (voiced ? voiced : data.attack).warnSfx; voiced = null; LastWarning = warn;
            Sfx.I?.Play(warn, 0.9f, 1f, 0.03f, 1.4f, x: body.pos.x);
            Sfx.I?.Duck(0.2f);
        }

        public string LastWarning { get; private set; } = "";
        public float WindupEndsAt => InWindup ? GameTime.Now + (_plannedWindup - _windupT) / Mathf.Max(0.2f, status.Pace) : -1f;
        float _plannedWindup, _windupT;

        protected void EndWindup(bool interrupted = false)
        {
            if (InWindup)
            {
                LastWindupDuration = GameTime.Now - LastWindupStart;
                if (CombatLog.Enabled) CombatLog.Add(data.id, (interrupted ? "windup_interrupted " : "windup_end ") + LastWindupDuration.ToString("0.000"));
            }
            InWindup = false;
        }

        protected void BeginPunish() { InPunish = true; FedUp = false; LastPunishStart = GameTime.Now; if (CombatLog.Enabled) CombatLog.Add(data.id, "punish_start"); }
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
