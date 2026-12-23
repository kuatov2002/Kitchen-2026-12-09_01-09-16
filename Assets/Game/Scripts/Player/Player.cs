using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Tim with the frying pan. Ticked by <see cref="CombatWorld"/> in a fixed order each frame.</summary>
    public class Player : MonoBehaviour, IHittable
    {
        public enum State { Move, Attack, PlopDive, PlopLand, Bong, Snack, Roll, Hurt, Dead, Throw, Spray, Hook }

        [Header("Data")]
        public AnimLibrary lib;
        public AttackData[] combo = new AttackData[3];
        public AttackData plop;
        public AttackData counter;   // X right after a defended attack (rolled through or blocked)
        public AttackData toss;      // stick up + X: throws a light enemy into the air
        public WeaponData weapon;    // null: the prototype's pan
        public SpriteRenderer spriteRenderer;
        public Vector2 bodySize = new(0.6f, 1.6f);

        public Body body = new();
        public SpriteFx fx;
        public FramePlayer anim;
        public GameInput input;

        public State state;
        public float hp;
        public int snacks;
        public int facing = 1;
        public float stateT;
        public int comboIndex;

        // input buffer timestamps (game time, so hit-stop never eats a press)
        float _jumpT = -99f, _attackT = -99f, _rollT = -99f, _snackT = -99f, _specialT = -99f;
        bool _jumpDown;      // the stick was down when A was pressed: a drop through the board, not a jump (read at the press, not when it fires)
        float _lastGroundedT = -99f;
        bool _pulled, _thrownUp, _jumpCut, _airRollUsed, _wasGrounded = true, _bongToggleOn, _anyHit, _missChecked;
        float _rollStartT = -99f, _rollCdUntil = -99f, _invulnUntil = -99f, _rollDir = 1f;
        float _lungeSpeed, _lungeEnd, _knockDist, _knockTime, _knockDir, _knockT, _stepT;
        bool _plopHit, _attackFromAir, _rollDenied;
        bool _nextSwingQueued;   // X pressed during a swing waits for the chain point however long the swing is
        int _tiltX, _pressDir, _rollPressDir;   // a swing or roll goes where the stick pointed at the press (a short tilt just before counts)
        int _lastIx;
        bool _jumpAfterRoll;     // a jump pressed during a roll waits for the roll's cancel point
        float _tiltT = -99f, _tiltStartT = -99f, _attackPressReal = -99f;
        float _contactReal = -1f, _rollDeniedT = -99f;
        float _landT = -99f, _fallTime, _airT;
        readonly List<IHittable> _hitThisSwing = new(8);
        AttackData _atk;
        FeelSettings F => FeelSettings.I;

        // measurements for tests, bots and the review table
        public float LastAttackPressGameTime { get; private set; } = -1f;
        public int LastAttackStartFrame { get; private set; } = -1;
        public float LastAttackStartGameTime { get; private set; } = -1f;
        public float LastHitGameTime { get; private set; } = -1f;
        public int LastHitFrame { get; private set; } = -1;
        public int HitsLanded { get; private set; }
        public int BlockCount { get; private set; }
        public int RollCount { get; private set; }
        public int HurtCount { get; private set; }
        public int CounterCount { get; private set; }
        public float Hurry { get; private set; } = 1f; float _stride; int _strideDir;      // the run between fights
        public float Footing = 1f;   // 0.5-0.6 in honey and jam
        public int portions;         // provision carried toward the next snack basket
        float _counterUntil = -99f, _defendedT = -99f, _counterMult = 1f, _nextTwinkle;
        Enemy _counterTarget;
        bool _dodgedThisRoll, _answerHigh, _pressUp, _bongHeldIntoSwing;
        float _damageMult = 1f, _noBlinkUntil = -99f;
        public bool CounterReady => GameTime.Now < _counterUntil;
        public float RollStartGameTime => _rollStartT;
        public float InvulnUntil => _invulnUntil;
        public event System.Action<string> OnEvent;

        public Team Team => Team.Player;
        public Vector2 Center => body.pos + new Vector2(0f, body.size.y * 0.5f);
        public Rect Hurtbox => new(body.pos.x - 0.28f, body.pos.y, 0.56f, state == State.Roll ? 0.9f : 1.55f);
        public bool Targetable => state != State.Dead;
        public bool Grounded => body.grounded;
        public bool OnFloor => body.grounded && body.ground != null && body.ground.isFloor;

        public bool Invulnerable =>
            state == State.Dead ||
            (state == State.Roll && GameTime.Now - _rollStartT < F.rollInvuln - 0.0005f) ||
            GameTime.Now < _invulnUntil - 0.0005f;

        public void Init(Vector2 pos)
        {
            input ??= new GameInput();
            if (fx == null) { fx = new SpriteFx(spriteRenderer); anim = new FramePlayer(spriteRenderer); }
            body.size = bodySize; body.corner = 0.3f; fx.Cream();
            body.pos = pos; body.vel = Vector2.zero;
            body.grounded = false; body.ground = null; body.ignore = null;   // a teleport is not standing anywhere until the first step
            hp = MaxHp; snacks = Game.Run != null ? Game.Run.snacks : F.snackCharges; portions = 0; Footing = 1f; _counterUntil = -99f;
            state = State.Move; stateT = 0f; facing = 1;
            _jumpT = _attackT = _rollT = _snackT = _specialT = -99f;
            GraterUntil = -99f; _heat = 0f; _hotUntil = -99f; _onPeel = null; Held = Hidden = false; _gluedT = _steadyT = -99f; _pull = 0f; Mired = 1f; fx.offset = Vector2.zero; _coldT = -99f; _water = null; fx.tint = Color.white; Glaze = 0f; _crust = null; _empty = false; _thrownT = -99f;
            _spat = false; _invulnUntil = _trailSafe = _useT = -99f; _rollCdUntil = -99f; _rollStartT = -99f; _lastGroundedT = -99f; _wasGrounded = true; _airRollUsed = false;
            _knockT = _knockTime = 0f; _bongToggleOn = false; comboIndex = 0;
            fx.alpha = 1f; fx.squash = fx.hold = Vector2.one; fx.facing = 1;
            Combat.Player = this;
            PlayAnim("tim_idle");
            fx.Tick();
        }

        public float MaxHp => Game.Run != null ? Game.Run.maxHp : F.maxHp;
        public int SnackMax => (Game.Run != null ? Game.Run.snackMax : F.snackMax) + DishEffects.ExtraSnacks;      // the sweet tooth seasoning: one more basket

        void OnDestroy()
        {
            if (Combat.Player == this) Combat.Player = null;
            input?.Dispose();
        }

        /// <summary>Takes a weapon in hand: its string, answer, toss and plop, its own sheets.</summary>
        public WeaponAspect aspect; public string Rule => aspect != null ? aspect.rule : ""; float Tempo => (aspect != null ? aspect.tempo : 1f) * DishEffects.Tempo;
        public void Equip(WeaponData w, string style = "")
        {
            weapon = w; _empty = false; aspect = w ? System.Array.Find(w.aspects, a => a.id == style) : null;
            if (!w) return;
            combo = w.combo; counter = w.counter; toss = w.toss; plop = w.plop;
        }
        bool Throws => weapon && (weapon.special != "bong" || Rule == "boomerang");      // the special is a press, not a guard
        bool _empty;                 // the weapon is in the air: nothing to swing with until it comes back
        public bool EmptyHanded => _empty;

        string Sheet(string n)
        {
            if (weapon && weapon.prefix == "tim_") return _empty && n is "tim_idle" or "tim_run" ? "tim_cleaver_empty-" + n.Substring(4) : n is "tim_throw" or "tim_catch" ? "tim_cleaver_" + n.Substring(4) : n;
            if (!weapon || n.StartsWith(weapon.prefix)) return n;
            if (_empty && (n == "tim_idle" || n == "tim_run")) return weapon.prefix + "empty-" + n.Substring(4);
            return weapon.prefix + n.Substring(4);
        }

        // the approved run cycle keeps its stride: a faster run plays the same steps faster
        void PlayAnim(string n, bool restart = true) => anim.Play(lib.Get(Sheet(n)), restart, n == "tim_run" ? F.runSpeed * Hurry / F.runStrideSpeed : 1f);

        bool Buffered(float t, float window) => GameTime.Now - t <= window;

        int InputX()
        {
            float x = input.Move.x;
            if (Mathf.Abs(x) < F.stickDeadzone) return GameTime.Now - _useT < 0.7f && state == State.Move ? _useDir : 0;
            return x > 0 ? 1 : -1;
        }

        bool DownHeld => input.Move.y < -0.5f;
        bool UpHeld => input.Move.y > 0.5f;
        float _trailSafe = -99f; object _dodged; AttackData _dodgedAtk;
        float _useT = -99f; int _useDir;      // B pressed a few steps short of a thing: he walks up to it

        void ReadInput()
        {
            float now = GameTime.Now;
            // B beside something to use is not a roll
            bool echo = GameTime.RealNow - Modal.ClosedAt < 0.35f && input.interact.WasPressedThisFrame();      // one tap too many at the end of a talk does not begin the next
            bool used = echo || input.interact.WasPressedThisFrame() && state == State.Move && body.grounded && Stage.I != null && Stage.I.Interact(this);
            if (!used && input.interact.WasPressedThisFrame() && state is State.Move or State.Attack && Stage.I != null && (_useDir = Stage.I.UseAhead(this)) != 0) { _useT = now; used = true; }
            else if (!used && now - _useT < 0.7f && state == State.Move && body.grounded && Stage.I != null && Stage.I.Near(this)) { _useT = -99f; Stage.I.Interact(this); }
            if (used) { _rollT = -99f; _rollDenied = false; }
            int ix = InputX();
            if (ix != 0) { _tiltX = ix; _tiltT = now; if (ix != _lastIx) _tiltStartT = now; }
            _lastIx = ix;
            int tilt = ix != 0 ? ix : (now - _tiltT <= F.attackBuffer * 0.6f ? _tiltX : 0);
            if (input.jump.WasPressedThisFrame()) { _jumpT = now; _jumpDown = DownHeld; if (state == State.Roll) _jumpAfterRoll = true; }
            if (input.attack.WasPressedThisFrame())
            {
                _attackT = now; _attackPressReal = GameTime.RealNow; LastAttackPressGameTime = now; Log(state == State.Move ? "press_attack" : "press_attack_buffered");
                _pressDir = tilt; _pressUp = UpHeld;
                if (state == State.Attack) _nextSwingQueued = true;
                if (_empty) { fx.Squash(0.95f, 1.04f); Sfx.I?.Play("miss", 0.35f, 1.3f); }      // nothing in the hand yet: a shrug, the swing comes with the catch
            }
            if (!used && input.roll.WasPressedThisFrame())
            {
                _rollT = now; _rollPressDir = tilt; _rollShort = !body.grounded && _airRollUsed && state != State.Roll;
                if (state == State.Roll || now < _rollCdUntil - F.rollBuffer) { _rollDenied = true; _rollDeniedT = now; if (state == State.Move) { fx.Squash(1.05f, 0.95f); Sfx.I?.Play("ui_refuse", 0.35f, 1.4f, 0f); } }   // too early even for the buffer
            }
            // the shoulder buttons belong to the gadgets (in the prototype's room, which has none, they are food)
            bool food = Game.Run == null && !Game.I;
            bool g1 = input.utensil1.WasPressedThisFrame(), g2 = input.utensil2.WasPressedThisFrame();
            if (g1 && Utensils.In(0) != null) { _gadgetT = now; _gadget = 0; } else if (g1) { if (food) _snackT = now; else Sfx.I?.Play("ui_refuse", 0.5f, 1.2f, 0f); }
            if (g2 && Utensils.In(1) != null) { _gadgetT = now; _gadget = 1; } else if (g2) { if (food) _snackT = now; else Sfx.I?.Play("ui_refuse", 0.5f, 1.2f, 0f); }
            if (input.snack.WasPressedThisFrame()) { _snackT = now; _attackT = -99f; _nextSwingQueued = false; }      // the last press is the one he means
            if (input.special.WasPressedThisFrame()) { _specialT = now; if (GameSettings.BongToggle) _bongToggleOn = !_bongToggleOn; _attackT = -99f; _nextSwingQueued = false; }      // the last press is the one he means
        }

        float _gadgetT = -99f; int _gadget;
        /// <summary>A gadget is a throw of the free hand: it goes off at once from standing, running, the air and a swing's recovery.</summary>
        bool TryGadget()
        {
            if (!Buffered(_gadgetT, F.attackBuffer)) return false;
            _gadgetT = -99f;
            if (Mathf.Abs(input.Move.x) > 0.2f) facing = input.Move.x > 0f ? 1 : -1;      // it flies where the stick points, however lightly
            if (!Utensils.Use(_gadget, this)) { GadgetRefused?.Invoke(_gadget); Sfx.I?.Play("ui_move", 0.5f, 0.8f); return false; }
            Log("gadget");
            return false;   // the state does not change
        }
        public event System.Action<int> GadgetRefused;

        bool BongWanted => !Throws && (GameSettings.BongToggle ? _bongToggleOn : input.special.IsPressed());

        /// <summary>A press that turns into a roll, Bong or jump once time runs again (mirrors TryDefend).
        /// Death and the plop keep their whole freeze: they commit.</summary>
        bool DefensivePressed()
        {
            if (state == State.Dead || state == State.PlopDive || state == State.PlopLand) return false;
            if (input.roll.WasPressedThisFrame() && GameTime.Now >= _rollCdUntil - F.rollBuffer) return true;
            if (state == State.Hurt || state == State.Snack) return false;
            return (input.special.WasPressedThisFrame() && body.grounded && !Throws) || (input.jump.WasPressedThisFrame() && !DownHeld && CanJumpNow);
        }

        /// <summary>A roll pressed too early in the cooldown (before the buffer can hold it) is not silently lost:
        /// when the roll comes back Tim glints and clicks, so the player sees why nothing happened and that it is ready.</summary>
        void RollReadyCue()
        {
            if (!_rollDenied || state == State.Roll || GameTime.Now < _rollCdUntil) return;   // the cooldown starts when the roll ends
            _rollDenied = false;
            if (state == State.Roll || RollBuffered || GameTime.Now - _rollDeniedT > 0.8f) return;   // a queued roll fires now: no extra click
            fx.Glint(F.rollReadyGlint);
            Sfx.I?.Play("roll_ready", 0.5f, 1f, 0.03f);
            Log("roll_ready");
        }

        // ------------------------------------------------------------------ the answer: defend, then X
        /// <summary>An attack rolled through or blocked opens a short window: the next X is a strong answer that reaches the
        /// attacker. Nobody needs it to win; it is how a player who reads the enemies fights faster than one who mashes.
        /// No timing on the block itself (there is no parry), and a roll counts only if an attack really passed through it.</summary>
        /// <summary>The answer opened by something other than a defended blow (tikka: a flare close by).</summary>
        public void OpenAnswer(Enemy source) => Defended(source, false);

        void Defended(object source, bool rolled)
        {
            _counterTarget = source as Enemy;
            _counterMult = rolled ? F.rollCounterMult : 1f;
            _counterUntil = GameTime.Now + F.counterWindow;
            _nextTwinkle = 0f;
            _defendedT = GameTime.Now;
            Sfx.I?.Play("counter_ready", rolled ? 0.9f : 0.7f, rolled ? 1.12f : 1f, 0f);
            Log(rolled ? "dodged" : "counter_ready");
        }

        void CounterCue()
        {
            // the answer is ready for as long as Tim wears a cream outline: seen at a glance, nothing over him (feel rounds 3-4)
            fx.outline = CounterReady ? 1f : 0f;
            if (!CounterReady) return;
            if (!body.grounded) _counterUntil = Mathf.Max(_counterUntil, GameTime.Now + 0.3f);      // tossed by a blocked blow: the answer waits for the landing (feel round 3)
            // a mole rolled through is still flying overhead: the answer waits for it to come down
            if (_counterTarget && !_counterTarget.dead && _counterTarget.body.pos.y > body.pos.y + 0.9f) _counterUntil = Mathf.Max(_counterUntil, GameTime.Now + 0.6f);
            // a boss that has rushed by is answered when Tim gets to it, not while it is still running away
            if (_counterTarget && _counterTarget.IsBoss && !_counterTarget.dead && GameTime.Now - _defendedT < 3.2f && Mathf.Abs(_counterTarget.Hurtbox.center.x - body.pos.x) - _counterTarget.Hurtbox.width * 0.5f > 1.6f) _counterUntil = Mathf.Max(_counterUntil, GameTime.Now + 0.6f);
            if (GameTime.Now < _nextTwinkle) return;
            _nextTwinkle = GameTime.Now + 9f;      // one spark when the window opens, the outline does the rest
            // only a spark on the pan: a flash of the whole body reads as a hit taken
            var s = Fx.I?.Spawn("vfx_impact", Center + new Vector2(facing * 0.35f, 0.75f), Random.Range(0f, 360f), 0.65f, 1, 46);      // seen, but no cloud over Tim (feel rounds 0-2)
            if (s != null) s.follow = transform;
            if (s != null) s.followOffset = new Vector2(facing * 0.35f, 1.55f);
        }

        float _queasy;
        /// <summary>Indigestion: green bubbles rise from Tim as long as every blow hurts twice.</summary>
        void CurseCue()
        {
            if (Game.Run == null || Game.Run.curse <= 0 || state == State.Dead || GameTime.Now < _queasy) return;
            _queasy = GameTime.Now + 0.7f;
            var e = Fx.I?.Spawn("vfx_bubbles", Center, 0, 0.9f, facing, 23);
            if (e != null) { e.life = 0.75f; e.fadeFrom = 0.4f; e.follow = transform; e.followOffset = new Vector2(0f, 0.9f); }
        }

        void Log(string e)
        {
            OnEvent?.Invoke(e);
            if (CombatLog.Enabled) CombatLog.Add("tim", e);
        }

        // ------------------------------------------------------------------ tick
        public void Tick(float dt)
        {
            if (input == null || (TimeManager.I && TimeManager.I.Paused)) return;
            ReadInput();
            // no freeze adds to the wait for a defensive move: a roll/jump/Bong press cuts it after 3 frames
            if (TimeManager.I && (DefensivePressed() || input.attack.WasPressedThisFrame())) TimeManager.I.EndSlowMo();   // the last kill's slow motion gives way to whoever wants to move on, a blow too
            if (GameTime.Frozen && TimeManager.I && DefensivePressed() && TimeManager.I.CutHitStop(F.freezeCutMinFrames)) Log("freeze_cut");
            RollReadyCue();
            CurseCue();
            CounterCue();
            DishEffects.Tick(this, dt);
            if (_coldT > 0f && GameTime.Now >= _coldT) { _coldT = -99f; fx.tint = Color.white; }
            if (_crust != null && _crust.active && Glaze > 0f && _glazeUntil - GameTime.Now < 1.5f) _crust.fx.alpha = Mathf.Repeat(GameTime.Now * 6f, 1f) < 0.5f ? 0.25f : 1f;
            if (Glaze > 0f && GameTime.Now > _glazeUntil) { Glaze = 0f; if (_crust != null && _crust.active) Fx.I?.Release(_crust); _crust = null; }
            if (dt > 0f)
            {
                stateT += dt;
                switch (state)
                {
                    case State.Move: TickMove(dt); break;
                    case State.Attack: TickAttack(dt); break;
                    case State.PlopDive: TickPlopDive(dt); break;
                    case State.PlopLand: TickPlopLand(dt); break;
                    case State.Bong: TickBong(dt); break;
                    case State.Snack: TickSnack(dt); break;
                    case State.Roll: TickRoll(dt); break;
                    case State.Hurt: TickHurt(dt); break;
                    case State.Dead: TickDead(dt); break;
                    case State.Throw: TickThrow(dt); break;
                    case State.Spray: TickSpray(dt); break;
                    case State.Hook: TickHook(dt); break;
                }
                if (state != State.Spray) _heat = Mathf.Max(0f, _heat - dt * (Hot ? MaxHeat / CoolTime : 3f));
                anim.Tick(dt);
                if (_pull != 0f) { Arena.I.Move(body, new Vector2(_pull * dt, 0f)); _pull = 0f; }
            }
            // invulnerability blink after a hit (not during the roll's own i-frames)
            // no blink when the pan took the mole's blow: blinking means "hurt"
            bool blink = GameTime.Now < _invulnUntil && GameTime.Now >= _noBlinkUntil && state != State.Dead;
            fx.alpha = blink || GameTime.Now < _steadyT ? (Mathf.Repeat(GameTime.Now * F.blinkHz, 1f) < 0.5f ? 0.45f : 1f) : 1f;
            if (Hidden) fx.alpha = 0f;
            fx.facing = facing;
            transform.position = body.pos;
            fx.Tick();
        }

        /// <summary>Carried along a path (Tour): he looks as if he walked it, and nothing else happens.</summary>
        public void Carry(Vector2 at, float dt)
        {
            if (dt <= 0f) return;
            var d = at - body.pos; if (Mathf.Abs(d.x) > 0.001f) facing = d.x > 0f ? 1 : -1;
            body.pos = at; body.vel = Vector2.zero; body.grounded = Mathf.Abs(d.y) < 0.01f; state = State.Move; _invulnUntil = _noBlinkUntil = GameTime.Now + 9f;
            PlayAnim(!body.grounded ? d.y > 0f ? "tim_jump-rise" : "tim_jump-fall" : Mathf.Abs(d.x) > 0.001f ? "tim_run" : "tim_idle", false);
            anim.Tick(dt); fx.alpha = 1f; fx.facing = facing; transform.position = at; fx.Tick();
        }

        // ------------------------------------------------------------------ move
        void TickMove(float dt)
        {
            int x = InputX();
            if (x == 0 && GameTime.Now < _outT) x = _outDir;      // out of the hatch: a step aside onto the floor, or he would drop back in
            if (x != 0) facing = x;
            _stride = x != 0 && x == _strideDir && !Combat.Threat && body.wallDir != x ? _stride + dt : 0f; _strideDir = x;
            Hurry = 1f + F.hurry * Mathf.Clamp01((_stride - 0.4f) / 0.5f);
            float want = x * F.runSpeed * Footing * Cold * Hurry * Mired * DishEffects.SugarStride(this); Mired = 1f;
            if (GameTime.Now < _slideUntil) want = _rollDir * F.runSpeed * 1.3f;      // crushed ice: the roll slides on a little, the stick does not hold him
            if (GameTime.Now < _gluedT) { want = 0f; _jumpT = -99f; }
            if (GameTime.Now < _steadyT) { if (Buffered(_jumpT, F.jumpBuffer)) _steadyT = -99f; else want = 0f; }
            _water = Water.At(body.pos + new Vector2(0f, 0.5f));
            if (_water != null) want = want * 0.7f + _water.current;
            // ice is the only floor with inertia: a third of a second to get going, to stop and to turn round
            bool slides = body.grounded && Stage.I != null && Stage.I.Slippery(body.pos);
            if (Held) { if (TryActions()) return; body.vel.x = 0f; Step(dt, 0); PlayAnim("tim_jump-rise", false); return; }
            body.vel.x = slides ? Mathf.MoveTowards(body.vel.x, want, F.runSpeed / 0.35f * dt) : want;
            if (body.grounded) { _lastGroundedT = GameTime.Now; _airRollUsed = false; }
            else if (_water != null && GameTime.Now - _strokeT > 0.28f) { _lastGroundedT = GameTime.Now; _airRollUsed = false; }      // afloat: every press is a stroke up

            if (TryClimb(dt)) return;
            if (Buffered(_jumpT, F.jumpBuffer))
            {
                if (_jumpDown && body.grounded && body.ground != null && body.ground.oneWay) DropThrough();
                else if (body.grounded || GameTime.Now - _lastGroundedT <= F.coyoteTime) Jump();
            }
            if (TryActions()) return;
            if (weapon && weapon.stream && input.attack.IsPressed() && !Hot && !_empty && (body.grounded || !DownHeld)) { StartSpray(); return; }      // held through a roll or a blow: it goes on pouring
            Gravity(dt, 1f);
            Step(dt, x);
            if (body.grounded)
            {
                if (x != 0 && body.wallDir != x) PlayAnim("tim_run", false); else if (GameTime.RealNow >= _bite) PlayAnim("tim_idle", false);      // at a wall he stands, he does not run on the spot (feel round 5)
                _stepT += dt;
                if (x != 0 && _stepT >= F.stepInterval)
                {
                    _stepT = 0f;
                    Sfx.I?.Play("step", 0.35f);
                    Fx.I?.Spawn("vfx_dust", body.pos + new Vector2(-facing * 0.25f, 0f), 0, 0.45f, facing, 18);
                }
            }
            else PlayAnim(body.vel.y > 0f ? "tim_jump-rise" : "tim_jump-fall", false);
        }

        /// <summary>Roll > attack/plop > snack > bong. Returns true when the state changed.</summary>
        bool TryActions()
        {
            TryGadget();
            if (RollBuffered && CanRoll()) { StartRoll(); return true; }
            if (TryThrow()) return true;
            if (_empty && _attackT > _thrownT) _attackT = GameTime.Now;      // a swing pressed while the weapon flies goes off the moment it is caught
            if (Buffered(_attackT, F.attackBuffer) && !_empty)
            {
                if (!body.grounded && DownHeld && HeightAboveGround() >= F.plopMinHeight) StartPlop();
                else StartAttack(0);
                return true;
            }
            if (TrySnack()) return true;
            // a tap in the air just before the landing raises the pan on landing
            if (!body.grounded && Buffered(_specialT, F.jumpBuffer) && Hook()) return true;
            if ((BongWanted || !Throws && !GameSettings.BongToggle && Buffered(_specialT, F.jumpBuffer)) && body.grounded) { StartBong(); return true; }
            return false;
        }

        public bool Held;             // inside a bubble: hangs, but a swing or a roll gets him out
        [System.NonSerialized] public bool Hidden;           // swallowed whole
        [System.NonSerialized] public float Mired = 1f;      // a bog: how much of a step is left, renewed every frame by the bog itself
        float _gluedT = -99f, _steadyT = -99f, _pull;
        /// <summary>Stuck to something for a moment: the feet do not move, the pan does; a roll tears him off.</summary>
        public void Glue(float time) { _gluedT = GameTime.Now + time; body.vel = new Vector2(0f, Mathf.Min(0f, body.vel.y)); fx.Squash(0.9f, 1.12f); Sfx.I?.Play("slime_land", 0.7f, 1.4f); Log("glued"); }
        /// <summary>Set down after a fall: a moment to look before the feet obey a stick that is still held.</summary>
        public void Steady(float time) { _steadyT = GameTime.Now + time; }
        /// <summary>Dragged along by something, units per second, for this frame.</summary>
        public void Pull(float v) => _pull += v;
        /// <summary>Thrown up by a bud or a pillar of steam; the air roll comes back.</summary>
        public void Bounce(float up) { if (state is State.PlopDive or State.Snack or State.Bong) { state = State.Move; stateT = 0f; fx.hold = Vector2.one; } body.vel.y = up; body.grounded = false; _jumpCut = _thrownUp = true; _pulled = false; _airRollUsed = false; _lastGroundedT = -99f; fx.Squash(0.75f, 1.3f); Log("bounce"); }
        Water _water; float _strokeT = -99f, _coldT = -99f;
        float Cold => GameTime.Now < _coldT ? 0.65f : 1f;
        /// <summary>Frost in the boots: a third slower for a while, pale to look at.</summary>
        public void Chill(float time) { _coldT = Mathf.Max(_coldT, GameTime.Now + time); fx.tint = new Color(0.72f, 0.88f, 1f); Sfx.I?.Play("freeze", 0.4f, 1.2f); }
        public bool Chilled => GameTime.Now < _coldT;

        void Jump()
        {
            _jumpT = -99f; _lastGroundedT = -99f; _strokeT = GameTime.Now;
            body.vel.y = 2f * F.jumpHeight / F.jumpRiseTime;
            body.grounded = false;
            _jumpCut = false;
            fx.Squash(0.82f, F.jumpStretch);
            Sfx.I?.Play("jump", 0.5f);
            Fx.I?.Spawn("vfx_dust", body.pos, 0, 0.6f, facing, 18);
            Log("jump");
        }

        float _rung, _upT, _outT = -99f; int _outDir; public bool Climbing { get; private set; }
        /// <summary>The stick up or down at a ladder of boards: he climbs it himself. A jump, a blow or a roll lets go.</summary>
        bool TryClimb(float dt)
        {
            float y = input.Move.y; bool was = Climbing; Climbing = false; if (was || y < 0.6f) _upT = was ? 1f : 0f;
            if (Mathf.Abs(y) < 0.6f || Mathf.Abs(input.Move.x) > 0.5f || Stage.I == null || Buffered(_jumpT, F.jumpBuffer)) return false;
            var l = Stage.I.Ladder(body.pos, y > 0f); if (l.width <= 0f) return false;
            if (y > 0f && Combat.Threat && (_upT += dt) < 0.12f) return false;      // in a fight a flick up belongs to the blow that tosses
            bool up = y > 0f;
            // the stick down at the edge of a hole with a ladder: a step aside and onto it
            if (!up && body.grounded && body.pos.y > l.yMax - 0.2f && (body.pos.x < l.xMin || body.pos.x > l.xMax || body.ground != null && !body.ground.oneWay && Mathf.Abs(body.pos.x - l.center.x) > 0.6f)) { facing = l.center.x > body.pos.x ? 1 : -1; body.vel = Vector2.zero; Arena.I.Move(body, new Vector2(facing * F.runSpeed * dt, 0f)); PlayAnim("tim_run", false); return true; }
            if (up ? body.pos.y > l.yMax - 0.08f || GameTime.Now < _outT + 0.3f : body.pos.y < l.yMin + 0.03f || body.grounded && body.ground != null && !body.ground.oneWay) return false;
            if (TryActions()) return true;
            float to = Mathf.Clamp(body.pos.x, l.xMin + 0.6f, l.xMax - 0.6f), step = (up ? 6f : -7f) * dt;
            if (up && body.pos.y + step > l.yMax) step = l.yMax + 0.001f - body.pos.y;
            body.vel = Vector2.zero; body.passOneWay = true;
            Arena.I.Move(body, new Vector2(Mathf.Clamp(to - body.pos.x, -7f * dt, 7f * dt), step));
            if (up && body.pos.y > l.yMax - 0.08f && Stage.I.OpenTop(l)) { body.vel.y = 9f; _jumpCut = true; body.grounded = false; _outDir = Stage.I.FloorBeside(l, facing); _outT = GameTime.Now + (l.width * 0.5f + 0.8f) / F.runSpeed; Log("climbed_out"); }
            body.passOneWay = false; _lastGroundedT = GameTime.Now; _airRollUsed = false; _wasGrounded = true; _airT = 0f;
            Climbing = true; PlayAnim("tim_jump-rise", false);
            if ((_rung += Mathf.Abs(step)) > 1f) { _rung = 0f; Sfx.I?.Play("step", 0.45f, 1.2f); fx.Squash(0.95f, 1.05f); }
            return true;
        }

        void DropThrough()
        {
            _jumpT = -99f;
            body.ignore = body.ground; body.ignoreTimer = F.dropThroughTime;
            body.grounded = false; body.pos.y -= 0.05f; body.vel.y = -5f;      // he goes down on the next frame, not after a slow start
            Log("drop");
        }

        void Gravity(float dt, float mult)
        {
            float g = 2f * F.jumpHeight / (F.jumpRiseTime * F.jumpRiseTime);
            if (body.vel.y > 0f && !input.jump.IsPressed() && !_jumpCut) { body.vel.y *= F.jumpCutMult; _jumpCut = true; }
            float maxFall = F.maxFallSpeed;
            if (_water != null) { mult *= 0.5f; maxFall = 3.5f; }      // water holds
            if (body.vel.y <= 0f) g *= F.fallGravityMult;
            if (!body.grounded && DownHeld && state == State.Move) { g *= F.fastFallGravityMult; maxFall = F.fastFallMaxSpeed; }
            body.vel.y = Mathf.Max(body.vel.y - g * mult * dt, -maxFall);
        }

        void Step(float dt, int pushDir)
        {
            body.grip = Mathf.Clamp01((GameTime.Now - _landT - 0.1f) / 0.25f);      // a belt takes hold a moment after the landing
            Arena.I.Move(body, body.vel * dt);
            if (body.grounded && body.vel.y <= 0f) _lastGroundedT = GameTime.Now;
            // auto-grab: pushing into a ledge whose top is within reach snaps Tim onto it. In the air the wall is looked for a little
            // ahead too: a jump that arrives a frame later has already slid past the reach
            var wall = pushDir == 0 ? null : body.wallDir == pushDir ? body.wallSolid : body.grounded ? null : Arena.I.WallAhead(body, pushDir, 0.12f);
            float rise = wall != null ? wall.Top - body.pos.y : 0f;
            // only where he fits on top: under a low ceiling the snap was undone the next frame, every other frame
            bool room = wall != null && rise > 0f && Arena.I.Fits(new Rect(body.pos.x + pushDir * 0.2f - body.size.x * 0.5f, wall.Top + 0.02f, body.size.x, body.size.y));
            if (room && rise <= 0.4f)      // a small step: he just steps up
            {
                body.pos.y = wall.Top + 0.001f;
                body.pos.x += pushDir * 0.2f;
                body.vel.y = 0f;
                Arena.I.Move(body, new Vector2(0f, -0.01f));
                Log("ledge_grab");
            }
            // further up, as far as his hands reach: he pulls himself up over the edge (a jump that will not clear it on its own)
            // taller, up to the snap's reach on foot and the hands' reach in the air: a quick hop over the edge, not a teleport (feel round 3)
            else if (room && !_pulled && state is State.Move or State.Roll && rise <= (body.grounded ? F.ledgeAssistHeight : F.ledgeReach) + (_water != null ? 0.6f : 0f)
                     && (body.vel.y <= 0f || body.pos.y + body.vel.y * body.vel.y / (4f * F.jumpHeight / (F.jumpRiseTime * F.jumpRiseTime)) < wall.Top + 0.05f))
            {
                _pulled = _jumpCut = true;
                body.vel.y = Mathf.Sqrt(4f * F.jumpHeight / (F.jumpRiseTime * F.jumpRiseTime) * (rise + 0.15f));
                fx.Squash(0.88f, 1.14f); Log("pull_up");      // silent: a step sounded like a second landing, a jump like a second jump (feel rounds 2, 5)
            }
            else if (pushDir != 0 && !body.grounded && !DownHeld && body.vel.y < 1.5f)
            {
                var s = Arena.I.ShelfEdge(body, pushDir, F.shelfAssistHeight);
                if (s != null)
                {
                    body.pos = new Vector2(pushDir > 0 ? Mathf.Max(body.pos.x, s.rect.xMin + 0.05f) : Mathf.Min(body.pos.x, s.rect.xMax - 0.05f), s.Top + 0.001f);
                    body.vel.y = 0f;
                    Arena.I.Move(body, new Vector2(0f, -0.01f));
                    Log("ledge_grab");
                }
            }
            // a full jump that ends just under a board: he pulls himself up onto it
            if (body.grounded) _pulled = _thrownUp = false;
            else if (!_pulled && state == State.Move && !DownHeld && (_thrownUp || !_jumpCut && input.jump.IsPressed()) && body.vel.y <= 0f && body.vel.y > -6f && Arena.I.BoardAbove(body, F.pullUpHeight) is { } board)
            {
                _pulled = _jumpCut = true; body.pos.x = Mathf.Clamp(body.pos.x, board.rect.xMin + 0.05f, board.rect.xMax - 0.05f);
                body.vel.y = Mathf.Sqrt(4f * F.jumpHeight / (F.jumpRiseTime * F.jumpRiseTime) * (board.Top - body.pos.y + 0.15f));
                fx.Squash(0.88f, 1.14f); Log("pull_up");      // silent: a step sounded like a second landing, a jump like a second jump (feel rounds 2, 5)
            }
            // the roll passes through enemies; the swing step may press into a body instead of stopping dead at it
            if (state != State.Roll && !(state == State.Attack && stateT <= _lungeEnd)) Separate();
            if (!body.grounded) _airT += GameTime.Delta;
            bool landed = body.grounded && !_wasGrounded;
            if (landed) { _landT = GameTime.Now; _fallTime = _airT; }
            if (body.grounded) _airT = 0f;
            if (landed && state != State.PlopDive)
            {
                fx.Squash(1.22f, F.landSquash);
                Sfx.I?.Play("land", 0.45f);
                Fx.I?.Spawn("vfx_dust", body.pos, 0, 0.8f, facing, 18);
                Log("land");
            }
            _wasGrounded = body.grounded;
        }

        /// <summary>Tim can't walk through enemies (only the roll passes through).</summary>
        void Separate()
        {
            var me = new Rect(body.pos.x - body.size.x * 0.5f, body.pos.y, body.size.x, body.size.y);
            foreach (var e in Combat.Enemies)
            {
                if (!e.Solid) continue;
                var r = e.body.Rect;
                if (!me.Overlaps(r)) continue;
                float push = body.pos.x < e.body.pos.x ? r.xMin - me.xMax : r.xMax - me.xMin;
                if (Mathf.Abs(push) < 0.4f) body.pos.x += push * 0.5f;
                else if (e.IsBoss) body.pos.x += Mathf.Sign(push) * 5f * GameTime.Delta;      // nobody fights from inside a boss
            }
        }

        // ------------------------------------------------------------------ attack
        void StartAttack(int i)
        {
            _attackT = -99f; _nextSwingQueued = false;
            DishEffects.Swung(this);
            int x = InputX();
            if (x == 0) x = _pressDir;
            _pressDir = 0;
            if (x != 0) facing = x;
            else if (NearestInFront(_atkMagnet(i)) == null) { facing = -facing; if (NearestInFront(_atkMagnet(i)) == null) facing = -facing; }   // neutral stick: swing at the enemy behind
            _bongHeldIntoSwing = BongWanted;   // also when Y was held through a hit taken
            _atk = combo[i]; _damageMult = 1f;
            // the answer goes to the attacker even when the stick still points where the roll went; out of reach it is kept, not wasted
            bool answer = CounterReady && counter;
            _answerHigh = false;
            if (answer)
            {
                int was = facing;
                if (_counterTarget && _counterTarget.Targetable) facing = _counterTarget.body.pos.x >= body.pos.x ? 1 : -1;
                _answerHigh = _counterTarget && _counterTarget.Targetable && _counterTarget.Center.y > Center.y + 1f && _counterTarget.Center.y < Center.y + 3.2f
                    && Mathf.Abs(_counterTarget.body.pos.x - body.pos.x) <= F.counterRange;
                if (!_answerHigh && NearestInFront(F.counterRange) == null)
                {
                    facing = was; answer = NearestInFront(F.counterRange) != null;
                    // nobody where he looks: the answer goes to the nearest beast on either side, on the first press (feel round 7)
                    if (!answer) { facing = -facing; answer = NearestInFront(F.counterRange) != null; if (!answer) facing = was; }
                }
            }
            bool up = (UpHeld || _pressUp || NearestInFront(_atkMagnet(i)) == null && Overhead()) && toss;
            _pressUp = false;
            if (answer)
            {
                _atk = counter; i = combo.Length - 1; _damageMult = _counterMult; _counterUntil = -99f; CounterCount++; DishEffects.Answered(this);
            }
            else if (up) { _atk = toss; i = combo.Length - 2; }   // the string goes on with the heavy: toss, then bat it into the others
            state = State.Attack; stateT = 0f; comboIndex = i; _attackFromAir = !body.grounded; _contactReal = -1f;
            anim.Play(lib.Get(answer && _answerHigh ? toss.anim : _atk.anim), true, Tempo);   // a mole overhead is answered with the low-to-high swing
            _hitThisSwing.Clear(); _anyHit = _shot = false; _missChecked = false;
            // small step forward with a soft pull to the enemy in front
            float dist = _atk.lungeDistance;
            var target = NearestInFront(_atk.magnetRange);
            float pull = _atk.lungeDistance * 2.2f;
            if (answer) { target = _answerHigh ? _counterTarget : NearestInFront(F.counterRange); pull = F.counterLunge; }
            else if (target == null)
            {
                // a stunned enemy is pulled from further away: the heavy's own knockback throws it just past the pan
                target = NearestInFront(F.stunnedMagnetRange);
                if (target is Enemy { Stunned: true }) pull = F.stunnedLunge;
                // X on the run, the stick toward an enemy just out of reach: the run carries into the swing
                else if (x != 0 && (target = NearestInFront(F.runMagnetRange)) != null) pull = F.runLunge;
                else target = null;
            }
            if (target == null && x != 0) dist *= 1.8f;   // the stick held forward walks the string toward the enemy
            if (target != null)
            {
                float gap = Mathf.Abs(target.Center.x - body.pos.x) - (target.Hurtbox.width * 0.5f + 0.55f);
                dist = Mathf.Clamp(gap, _atk.lungeDistance * 0.6f, pull);   // always a small step, pulled further toward a target
            }
            // the step never carries Tim through the body in front: the rest of the string would swing at nothing behind it
            if (NearestInFront(F.counterRange) is Enemy ahead) dist = Mathf.Min(dist, Mathf.Max(0f, Mathf.Abs(ahead.Hurtbox.center.x - body.pos.x) - Mathf.Max(0.55f, ahead.Hurtbox.width * 0.5f + 0.15f)));      // at the edge of a wide body, not inside the toad (feel round 7)
            _lungeSpeed = dist / Mathf.Max(0.01f, _atk.lungeMs / 1000f);
            _lungeEnd = _atk.lungeMs / 1000f;
            body.vel.x = 0f;
            if (body.vel.y > 0f) body.vel.y *= 0.5f;
            Sfx.I?.Play(i == combo.Length - 1 ? "swing_heavy" : _atk.swingSfx, 0.7f);
            fx.Squash(1.08f, 0.94f);
            LastAttackStartFrame = Time.frameCount;
            LastAttackStartGameTime = GameTime.Now;
            Log(answer ? "attack_counter" : up ? "attack_toss" : "attack" + (i + 1));
        }

        bool BeastAbout(float r) { foreach (var e in Combat.Enemies) if (e.Targetable && Mathf.Abs(e.Center.x - body.pos.x) < r + e.Hurtbox.width * 0.5f && Mathf.Abs(e.Center.y - Center.y) < 2.2f) return true; return false; }

        float _atkMagnet(int i) => combo[i] ? combo[i].magnetRange : 1.8f;

        bool Overhead() { foreach (var e in Combat.Enemies) if (e.Targetable && !e.body.grounded && Mathf.Abs(e.Center.x - body.pos.x) < 1.5f && e.Center.y - Center.y is > 1.3f and < 3f) return true; return false; }

        IHittable NearestInFront(float range)
        {
            IHittable best = null; float bd = range;
            foreach (var e in Combat.Enemies)
            {
                if (!e.Targetable) continue;
                // a wide body is as near as its side, not as its middle
                float dx = (e.Center.x - body.pos.x) * facing, wide = Mathf.Max(0f, e.Hurtbox.width * 0.5f - 0.6f), tall = Mathf.Max(0f, e.Hurtbox.height * 0.5f - 0.6f);
                if (dx < -0.2f || dx - wide > bd || Mathf.Abs(e.Center.y - Center.y) > 1.3f + tall) continue;
                bd = dx - wide; best = e;
            }
            return best;
        }

        /// <summary>The swing commits only for its active window (contact + 100 ms). Before contact and in recovery a roll,
        /// the Bong or a jump cancels it at once; inside the window they are buffered and fire on its last frame. Turning is
        /// free outside the window; walking ends the swing on its last art frame. In the air Tim keeps half his air control.</summary>
        void TickAttack(float dt)
        {
            int x = InputX();
            float hitT = anim.Anim ? anim.Anim.HitTime / Tempo : 0.134f;
            float activeEnd = hitT + _atk.activeMs / 1000f;
            // the swing commits only for a moment after its contact (Dead Cells keeps light blows at 0-150 ms): jump, roll and Bong wait
            // that long and no longer; the hitbox itself stays out its whole window
            bool active = stateT + dt * 0.5f >= hitT && stateT < Mathf.Min(activeEnd, hitT + F.swingCommit);
            // the lock after contact counts real time from the contact, through the freeze: a freeze never adds to it
            if (active && _contactReal >= 0f && GameTime.RealNow - _contactReal >= F.swingCommit - 0.0005f) active = false;
            bool afterContact = !active && stateT + dt * 0.5f >= hitT;
            if (!active && !afterContact && _atk != counter && x != 0 && x != facing) { facing = x; Log("turn"); }
            // down + X pressed "together" often reads X a frame or two before the stick: an air swing still becomes a plop
            if (_attackFromAir && !body.grounded && DownHeld && stateT <= F.plopLateDown && HeightAboveGround() >= F.plopMinHeight) { StartPlop(); return; }
            // the non-stick pan carries him on after the heavy blow: out of reach or on to the next one
            bool slides = Rule == "slide" && _atk.stunsHeavy && stateT > activeEnd && stateT < activeEnd + 0.3f;
            if (body.grounded)
            {
                float vx = stateT <= _lungeEnd ? facing * _lungeSpeed : slides ? facing * 8f : 0f;
                // the step of a blow never carries him off the board or ledge he swings on
                if (vx != 0f && !Arena.I.GroundAt(body.pos.x + vx * dt, body.pos.y)) vx = 0f;
                // nor into a danger zone he stood outside of (feel round 7)
                if (vx != 0f && Telegraphs.I && Telegraphs.I.DangerAt(new Vector2(body.pos.x + vx * dt + facing * 0.3f, body.pos.y + 0.1f)) && !Telegraphs.I.DangerAt(body.pos + new Vector2(0f, 0.1f))) vx = 0f;
                body.vel.x = vx;
            }
            else body.vel.x = Mathf.Lerp(body.vel.x, x * F.runSpeed, 1f - Mathf.Exp(-F.airControlInAttack * dt));
            // a swing in the air holds him up near what it hits; a swing at nothing lets him fall once its window is over
            Gravity(dt, body.grounded ? 1f : _anyHit || stateT < activeEnd ? 0.35f : 1f);
            Step(dt, 0);
            // contact on the frame closest to the hit time
            if (_atk.shot > 0f) { if (!_shot && stateT + dt * 0.5f >= hitT) { _shot = true; Shoot(); } }
            else if (stateT + dt * 0.5f >= hitT && stateT - dt < activeEnd) ResolveHits(_atk, AttackRect(_atk));
            if (!_missChecked && stateT >= activeEnd)
            {
                _missChecked = true;
                if (!_anyHit && _atk.shot <= 0f) { Sfx.I?.Play(_atk.missSfx, 0.55f); Log("miss"); }
            }
            if (afterContact) TryGadget();
            if (weapon && weapon.stream && input.attack.IsPressed() && !Hot && stateT > 0.14f && state == State.Attack) { StartSpray(); return; }
            if (!active && TryDefend()) { _nextSwingQueued = false; return; }
            // next swing: earlier after a hit than after a whiff; after the heavy the string loops
            float comboFrom = _anyHit || _atk.shot > 0f ? _atk.comboFromMs / 1000f / Tempo : Mathf.Max(_atk.comboFromMs / 1000f / Tempo, activeEnd + F.missComboDelay);
            // the latest intent wins: a stick moved clearly after the last X press means "leave", not "one more swing"
            if (afterContact && x != 0 && _tiltStartT > LastAttackPressGameTime + 0.1f) { _nextSwingQueued = false; _attackT = -99f; }
            // the room is clear and the slow-motion has stretched the wait: a swing at nobody a second later only feels like lag
            if (Combat.Near == 0 && GameTime.RealNow - _attackPressReal > GameTime.Now - LastAttackPressGameTime + 0.25f) { _nextSwingQueued = false; _attackT = -99f; }
            // a press waits for the next blow as long as there is a beast to hit (feel rounds 3, 5: a press in the heavy's windup must not vanish);
            // with nobody about it burns after a moment, so no blow comes out by itself at the air after a kill (feel rounds 2, 5)
            if (_nextSwingQueued && _atk.shot <= 0f && GameTime.RealNow - _attackPressReal > F.swingPressLife && !BeastAbout(3.2f)) { _nextSwingQueued = false; _attackT = -99f; }
            if ((_nextSwingQueued || Buffered(_attackT, F.attackBuffer)) && stateT >= comboFrom) { StartAttack(NextSwing()); return; }
            // outside the active window a snack takes over at once, like a roll: after the last kill the slow-motion outlives its buffer,
            // and a snack pressed in a heavy windup would outlive it too
            if (!active && !_nextSwingQueued && TrySnack()) return;
            // stick against the swing after the active window: turn and run at once (holding forward keeps the follow-through)
            if (afterContact && x != 0 && x != facing)
            {
                facing = x; state = State.Move; stateT = 0f;
                if (body.grounded) { body.vel.x = x * F.runSpeed; PlayAnim("tim_run"); } else PlayAnim(body.vel.y > 0f ? "tim_jump-rise" : "tim_jump-fall");
                _nextSwingQueued = false;
                Log("turn_out");
                return;
            }
            float lastFrame = anim.Anim ? (anim.Anim.Duration - anim.Anim.frameMs[anim.Anim.frameMs.Length - 1] / 1000f) / Tempo : 0.4f;
            // the stick ends the follow-through 0.15 s after the active window (feel round 2: half a second of heavy recovery held him in place)
            bool walkOut = x != 0 && stateT >= Mathf.Min(lastFrame, activeEnd + 0.05f);
            bool landedInRecovery = _attackFromAir && body.grounded && stateT >= activeEnd;
            if (anim.Finished || walkOut || landedInRecovery) { state = State.Move; stateT = 0f; PlayAnim(x != 0 && body.grounded ? "tim_run" : "tim_idle"); }
        }

        bool CanJumpNow => body.grounded || GameTime.Now - _lastGroundedT <= F.coyoteTime;

        /// <summary>Defence and movement escapes, in priority order: roll, Bong, jump. Returns true when one fired.</summary>
        bool TryDefend()
        {
            bool jumpFirst = Buffered(_jumpT, F.jumpBuffer) && _jumpT < _rollT && !_jumpDown && CanJumpNow;      // A then RT in one freeze: a jump, then the air roll
            if (RollBuffered && CanRoll() && !jumpFirst) { _bongToggleOn = false; StartRoll(); return true; }
            if (TryThrow()) return true;
            // X with Y still held is a swing out of the guard: only a new press of Y cancels it back
            _bongHeldIntoSwing &= state == State.Attack && BongWanted;
            if (BongWanted && !_bongHeldIntoSwing && body.grounded && state != State.Bong) { StartBong(); return true; }
            if (Buffered(_jumpT, F.jumpBuffer) && _jumpDown && body.grounded && body.ground != null && body.ground.oneWay)
            {
                _bongToggleOn = false;
                state = State.Move; stateT = 0f;
                DropThrough();
                PlayAnim("tim_jump-fall");
                return true;
            }
            if (Buffered(_jumpT, F.jumpBuffer) && !_jumpDown && CanJumpNow)
            {
                _bongToggleOn = false;
                state = State.Move; stateT = 0f;
                Jump();
                PlayAnim("tim_jump-rise");
                return true;
            }
            return false;
        }

        public Rect AttackRect(AttackData a)
        {
            float cx = body.pos.x + facing * a.hitboxOffset.x;
            float cy = body.pos.y + a.hitboxOffset.y;
            float drop = !body.grounded && state == State.Attack ? F.airHitboxDrop : 0f;
            return new Rect(cx - a.hitboxSize.x * 0.5f, cy - a.hitboxSize.y * 0.5f - drop, a.hitboxSize.x, a.hitboxSize.y + drop + (a == counter && _answerHigh ? 2.2f : 0f));
        }

        void ResolveHits(AttackData a, Rect hb)
        {
            int frameHits = 0;
            for (int i = Combat.Enemies.Count - 1; i >= 0; i--)
            {
                if (i >= Combat.Enemies.Count) continue;      // a blow may pop several at once (a fermented neighbour bursts)
                var e = Combat.Enemies[i];
                if (_hitThisSwing.Contains(e) || !hb.Overlaps(e.Hurtbox)) continue;
                if (e is Mole { Underground: true, dead: false } mole)
                {
                    if (a != plop) { _hitThisSwing.Add(e); _missChecked = true; mole.KnockOnMound(); continue; }   // a thud, not a thud and a miss
                    mole.Unearth();   // a whole cook landing on the mound: the mole pops out, dazed
                }
                if (!e.Targetable) continue;
                _hitThisSwing.Add(e);
                var point = Combat.ContactPoint(hb, e.Hurtbox);
                int dir = state == State.PlopLand ? (e.Center.x >= body.pos.x ? 1 : -1) : facing;
                var info = new HitInfo
                {
                    team = Team.Player, damage = Styled(a, e) * (a == _atk ? _damageMult : 1f) * (a == plop && e.Spiked ? 1.5f : 1f), power = a.power, launch = a.launch, bowls = a.bowls, point = point, dir = dir, knockDistance = a.knockDistance * (aspect?.knock ?? 1f) * (_attackFromAir && !body.grounded && a != plop ? 0.4f : 1f),
                    knockTime = a.knockTime, stun = a.stun * (aspect?.stun ?? 1f), stunsHeavy = a.stunsHeavy, hitstopFrames = a.hitstopFrames,
                    blockable = true, source = this, attack = a
                };
                var r = e.TakeHit(info);
                if (r == HitResult.Ignored) continue;
                _anyHit = true; HitsLanded++; frameHits++;
                if (_contactReal < 0f) _contactReal = GameTime.RealNow;
                LastHitGameTime = GameTime.Now; LastHitFrame = Time.frameCount;
                Combat.PlayerHitFeedback(a, e, r, point, dir);
                DishEffects.SwingHit(this, a, e, r);
                if (Rule == "spin" && a.launch > 0f) { var at = e.Center; Utensils.Blast(at, 2f, 8f, 0.3f, 0, null, 0.8f); Fx.I?.Spawn("vfx_dust", at, 0f, 1.4f, facing, 42); }
            }
            // the cut-glass pin: the third blow runs on along the floor
            if (Rule == "wave" && a == combo[^1] && !_shot)
            {
                _shot = true; for (int i = 1; i <= 3; i++) Fx.I?.Spawn("vfx_dust", body.pos + new Vector2(facing * (1.4f + i), 0f), 0f, 1.1f, facing, 18);
                bool both = DishEffects.Has("sh_glass_double");      // a sharpening: the wave runs both ways
                foreach (var e in Combat.Enemies.ToArray()) if (e.Targetable && !_hitThisSwing.Contains(e) && ((e.Center.x - body.pos.x) * facing is > 0f and < 5f || both && (e.Center.x - body.pos.x) * facing is < 0f and > -5f) && Mathf.Abs(e.body.pos.y - body.pos.y) < 1f) { _hitThisSwing.Add(e); e.TakeHit(new HitInfo { team = Team.Player, damage = Styled(a, e) * 0.6f, point = e.Center, dir = e.Center.x >= body.pos.x ? 1 : -1, knockDistance = 0.8f, knockTime = 0.2f, stun = 0.6f, stunsHeavy = true, power = 1, hitstopFrames = 3, source = this }); _anyHit = true; DishEffects.Waved(e); }
            }
            if (Stage.I != null && Stage.I.Struck(hb, a, facing)) { _anyHit = true; _missChecked = true; }
            // reflected projectiles can be batted too
            Projectile.HitByPlayer(hb, facing); Bubble.Struck(hb);
            if (frameHits > 0 && !body.grounded) body.vel.y = Mathf.Max(body.vel.y, F.airHitHang);   // a hit in the air keeps Tim up for the next swing
            if (frameHits > 1 && a != plop) TimeManager.I?.AddHitStop(Mathf.Min(frameHits - 1, 2));   // more victims, a little more crunch
        }

        // ------------------------------------------------------------------ plop
        float HeightAboveGround()
        {
            var s = Arena.I.SurfaceBelow(body.pos.x, body.pos.y);
            return s != null ? body.pos.y - s.Top : body.pos.y;
        }

        float _plopVx;
        void StartPlop()
        {
            bool fromSwing = state == State.Attack;      // an air swing turned into a plop has already whooshed
            _attackT = -99f;
            state = State.PlopDive; stateT = 0f;
            _plopVx = body.vel.x * 0.7f;      // half of the run or jump goes on: a plop at a moving beast lands on it
            body.vel = new Vector2(0f, F.plopStartHop);
            fx.hold = new Vector2(0.8f, 1.3f);
            PlayAnim("tim_plop-dive");
            if (!fromSwing) Sfx.I?.Play("swing_heavy", 0.7f, 0.85f);
            Log("plop");
        }

        void TickPlopDive(float dt)
        {
            if (stateT > 0.06f) body.vel.y = -F.plopDiveSpeed;
            body.vel.x = _plopVx;
            // a narrow board just beside his feet in this frame's fall catches the plop: aimed at a beast on a shelf, he lands on the shelf (feel rounds 0, 7)
            if (body.vel.y < 0f && Arena.I.BoardUnder(body.pos.x, body.pos.y, body.pos.y + body.vel.y * dt, 0.5f) is { } board)
                body.pos.x = Mathf.Clamp(body.pos.x, board.rect.xMin + 0.16f, board.rect.xMax - 0.16f);
            Step(dt, 0);
            // a light enemy hanging in the air beside him goes down with the plop: the end of an air string
            foreach (var e in Combat.Enemies) if (e.Targetable && !e.body.grounded && Mathf.Abs(e.Center.x - body.pos.x) < 1.3f && Mathf.Abs(e.Center.y - Center.y) < 1.5f) e.Spike(F.plopDiveSpeed);
            if (body.grounded) BeginPlopLand();
        }

        void BeginPlopLand()
        {
            {
                _attackT = -99f;
                state = State.PlopLand; stateT = 0f;
                fx.hold = Vector2.one; fx.Squash(1.45f, 0.6f);
                DishEffects.Plopped(this);
                PlayAnim(plop.anim);
                _hitThisSwing.Clear(); _plopHit = false;
                Fx.I?.Spawn("vfx_dust", body.pos + new Vector2(-0.5f, 0f), 0, 1.4f, -1, 18);
                Fx.I?.Spawn("vfx_dust", body.pos + new Vector2(0.5f, 0f), 0, 1.4f, 1, 18);
                // dust reaches the edges of the shockwave
                Fx.I?.Spawn("vfx_dust", body.pos + new Vector2(-plop.hitboxSize.x * 0.5f, 0f), 0, 0.9f, -1, 18);
                Fx.I?.Spawn("vfx_dust", body.pos + new Vector2(plop.hitboxSize.x * 0.5f, 0f), 0, 0.9f, 1, 18);
                Fx.I?.Shake(plop.shake, Vector2.down);
                Fx.I?.Rumble(plop.rumbleLow, plop.rumbleHigh, plop.rumbleTime);
                Sfx.I?.Play("plop_land", 1f);
                Log("plop_land");
            }
        }

        void TickPlopLand(float dt)
        {
            body.vel.x = 0f;
            Gravity(dt, 1f);
            Step(dt, 0);
            if (!_plopHit) { _plopHit = true; ResolveHits(plop, AttackRect(plop)); }
            if (anim.Finished) { state = State.Move; stateT = 0f; PlayAnim("tim_idle"); }
            else if (RollBuffered && stateT > 0f && CanRoll()) StartRoll();   // as soon as the landing freeze ends
            // and to the stick: he runs off once a blow could follow (feel round 1: he stood half a second with the stick held)
            else if (stateT >= F.plopCancelFrom && InputX() != 0 && !Buffered(_attackT, F.attackBuffer) && !Buffered(_jumpT, F.jumpBuffer)) { facing = InputX(); state = State.Move; stateT = 0f; PlayAnim("tim_run"); }
            else if (stateT >= F.plopCancelFrom && TryDefend()) { }
            else if (!_empty && Buffered(_attackT, F.attackBuffer) && stateT >= F.plopCancelFrom) StartAttack(0);
        }

        // ------------------------------------------------------------------ the pepper mill: a cone of fire for as long as the button is held
        const float MaxHeat = 2.2f, CoolTime = 1.2f; float _heat, _hotUntil = -99f, _sprayT; int _puffs;
        public bool Hot => GameTime.Now < _hotUntil && _hotUntil - GameTime.Now < 10f;
        public float Heat => Hot ? 1f : _heat / MaxHeat;
        void StartSpray()
        {
            state = State.Spray; stateT = 0f; _sprayT = 0f; _puffs = 0; _attackT = -99f; _nextSwingQueued = false; PlayAnim("tim_spray"); Sfx.I?.Play("fire_breath", 0.6f, 1.3f); Log("spray");
        }
        void TickSpray(float dt)
        {
            int x = InputX(); if (x != 0) facing = x;
            body.vel.x = x * F.runSpeed * 0.55f * Footing; Gravity(dt, body.grounded ? 1f : 0.5f); Step(dt, 0); _heat += dt;
            fx.tint = Color.Lerp(Color.white, new Color(1f, 0.72f, 0.6f), _heat / MaxHeat);
            if ((_sprayT -= dt) <= 0f) { _sprayT += 1f / 6f; Pour(); }
            TryGadget();
            bool over = _heat >= MaxHeat;
            if (over) { _hotUntil = GameTime.Now + CoolTime; Sfx.I?.Play("overheat", 0.9f); for (int i = 0; i < 3; i++) Fx.I?.Spawn("vfx_steam", Center + new Vector2(facing * 0.5f, 0.2f * i), 0f, 1.1f, facing, 42); Log("overheat"); }
            if (!over && input.attack.IsPressed() && !RollBuffered && !Buffered(_jumpT, F.jumpBuffer) && !Buffered(_specialT, F.attackBuffer)) return;
            fx.tint = Color.white; _attackT = -99f; if (TryDefend()) return;
            state = State.Move; stateT = 0f; PlayAnim(x != 0 && body.grounded ? "tim_run" : "tim_idle");
        }
        void Pour()
        {
            float reach = 3.4f * (aspect?.reach ?? 1f), high = Rule == "white" ? 1f : 1.6f; var a = weapon.stream; _puffs++;
            for (int i = 0; i < 2; i++) { var f = Fx.I?.Spawn("vfx_flame", Center + new Vector2(facing * 0.7f, 0.1f), 0f, 0.9f + 0.3f * i, facing, 42); if (f != null) { f.velocity = new Vector2(facing * reach / 0.36f, Random.Range(-1f, 1f) * high); f.life = 0.34f; f.fadeFrom = 0.2f; } }
            var r = new Rect(facing > 0 ? body.pos.x + 0.2f : body.pos.x - 0.2f - reach, body.pos.y + 0.75f - high * 0.5f, reach, high); bool any = false;
            for (int i = Combat.Enemies.Count - 1; i >= 0; i--)
            {
                if (i >= Combat.Enemies.Count) continue;
                var e = Combat.Enemies[i]; if (!e.Targetable || !r.Overlaps(e.Hurtbox)) continue;
                any = true; HitsLanded++; LastHitGameTime = GameTime.Now;
                if (_puffs % 3 == 1) { var h = e.TakeHit(new HitInfo { team = Team.Player, damage = Styled(a, e), point = e.Center, dir = facing, knockDistance = 0.12f, knockTime = 0.08f, stun = 0.18f, hitstopFrames = 1, source = this, attack = a }); if (h != HitResult.Ignored) DishEffects.SwingHit(this, a, e, h); }
                else e.Scald(Styled(a, e));
                if (!e.dead && !(e.IsBoss && e.Bounced)) e.status.Burn(5f * (Rule == "chili" ? 1.5f : 1f), 2.5f);
            }
            if (_puffs % 3 == 1) { Sfx.I?.Play(any ? "burn" : "fire_breath", 0.4f, 1.5f); Stage.I?.Struck(r, a, facing); Fx.I?.Rumble(0.1f, 0.25f, 0.1f); }
        }
        /// <summary>A cloud of pepper: for a moment nobody in it can do anything but sneeze.</summary>
        void Sneeze()
        {
            _jetReady = GameTime.Now + 5f; var at = Center + new Vector2(facing * 2f, 0f); float time = Rule == "black" ? 1.8f : 1f;
            for (int i = 0; i < 4; i++) { var f = Fx.I?.Spawn("vfx_dust", Center + new Vector2(facing * (0.8f + 0.7f * i), Random.Range(-0.3f, 0.5f)), 0f, 1.5f, facing, 42); if (f != null) { f.velocity = new Vector2(facing * 2f, 0.3f); f.life = 0.6f; f.fadeFrom = 0.3f; } }
            Sfx.I?.Play("sneeze", 0.9f); Fx.I?.Shake(0.2f, new Vector2(facing, 0f));
            foreach (var e in Combat.Enemies.ToArray()) if (!e.dead && e.Targetable && (e.Center.x - body.pos.x) * facing is > -0.3f and < 3.6f && Mathf.Abs(e.Center.y - Center.y) < 1.8f) { e.TakeHit(new HitInfo { team = Team.Player, damage = weapon.throwing.damage, point = e.Center, dir = facing, knockDistance = 0.3f, knockTime = 0.12f, stun = time, stunsHeavy = true, power = 2, hitstopFrames = 3, source = this, attack = weapon.throwing }); if (!e.dead) e.StunFor(time); }
            DishEffects.Sneezed(this, at);
        }

        // ------------------------------------------------------------------ the pizza peel: into the oven with you
        Enemy _onPeel;
        void Scoop()
        {
            _onPeel = null; float bd = 2.3f;
            foreach (var e in Combat.Enemies) { if (!e.Targetable || e.IsBoss) continue; float d = (e.Center.x - body.pos.x) * facing; if (d < -0.3f || d > bd || Mathf.Abs(e.Center.y - Center.y) > 1.5f) continue; bd = d; _onPeel = e; }
            if (!_onPeel) return;
            if (_onPeel.data.weight == Weight.Heavy) { _onPeel.Push(facing, 4.3f); _onPeel.Scald(8f); Sfx.I?.Play("body_thud_heavy", 0.8f); _onPeel = null; return; }
            _onPeel.StunFor(0.5f); Sfx.I?.Play("swing_heavy", 0.7f, 1.2f);
        }

        int _long; bool _shot;
        /// <summary>The fillet cleaver's string goes round its first two cuts once more before the heavy one.</summary>
        int NextSwing()
        {
            // in the air the string loops the quick blows: the heavy's long windup only falls past what it was swung at (feel round 4)
            if (comboIndex == combo.Length - 2 && Rule != "long" && !body.grounded) return 0;
            if (Rule == "long" && comboIndex == combo.Length - 2 && _long == 0) { _long = 1; return 0; }
            if (comboIndex >= combo.Length - 2) _long = 0;
            return comboIndex < combo.Length - 1 ? comboIndex + 1 : 0;
        }

        /// <summary>The blow's damage in this style: the butcher's cleaver on a stunned body, the fillet one in the back.</summary>
        float Styled(AttackData a, Enemy e)
        {
            float m = aspect?.damage ?? 1f;
            if (Rule == "crit" && e.Stunned) m *= 1.5f;
            if (Rule == "long" && e.facing == facing) m *= 1.35f;      // a boss's back counts too
            return a.damage * m;
        }

        /// <summary>A bottle cap: flat, or up to 30 degrees up and down toward the nearest beast ahead.</summary>
        void Shoot()
        {
            // a cap leaves at the height of a slime's back: it must not sail over the low ones
            var from = Center + new Vector2(facing * 0.6f, -0.05f); Vector2 to = new(facing, UpHeld || _pressUp ? 0.5f : DownHeld && !body.grounded ? -0.5f : 0f); float bd = 12f;
            foreach (var e in Combat.Enemies)
            {
                if (!e.Targetable) continue;
                var d = e.Center - from; if (d.x * facing < 0.2f || d.magnitude > bd || Mathf.Abs(d.y) > Mathf.Max(Mathf.Abs(d.x) * 0.58f, 0.9f)) continue;      // close by, a low beast is aimed at too
                bd = d.magnitude; to = d;
            }
            var cap = Projectile.Shoot(from, to.normalized * _atk.shot, _atk.damage * (aspect?.damage ?? 1f) * _damageMult, Content.Spr(_atk.stunsHeavy ? "cap_big" : "cap"), 1f, _atk, Rule == "tonic");
            if (Rule == "cider") cap.onHit = e => { var s = Arena.I.SurfaceBelow(e.body.pos.x, e.body.pos.y + 0.2f); if (s != null) Patch.Put(Patch.Kind.Caramel, new Vector2(e.body.pos.x, s.Top), 1.8f, 3f); };
            Fx.I?.Spawn("vfx_drops", from, 0f, 0.6f, facing, 24); Sfx.I?.Play(_atk.hitSfx, 0.8f);
            if (!body.grounded) body.vel.y = Mathf.Max(body.vel.y, 1.5f);
            if (_atk.stunsHeavy) body.pos.x -= facing * 0.12f;
        }

        // ------------------------------------------------------------------ the throw (cleaver), the jet (siphon), the rolling pin
        Tile _tile; SpriteRenderer _rope;
        /// <summary>The plunger on a string: off to a white tile, and Tim after it.</summary>
        bool Hook()
        {
            if (Game.Meta == null || !Game.Meta.keys.Contains("plunger") || (_tile = Tile.For(this)) == null) return false;
            _specialT = -99f; state = State.Hook; stateT = 0f; facing = _tile.pos.x >= body.pos.x ? 1 : -1; PlayAnim("tim_jump-rise"); Sfx.I?.Play("thread", 0.8f, 1.2f); _tile.Nudge();
            if (!_rope) { _rope = new GameObject("rope").AddComponent<SpriteRenderer>(); _rope.sprite = CombatWorld.I.projectileSprite; _rope.sharedMaterial = spriteRenderer.sharedMaterial; _rope.sortingOrder = 19; _rope.color = new Color(0.85f, 0.75f, 0.58f); }
            Log("hook"); return true;
        }
        void TickHook(float dt)
        {
            var to = _tile.pos - new Vector2(0f, 1.1f) - body.pos; float left = to.magnitude; body.vel = to.normalized * 17f; Arena.I.Move(body, Vector2.ClampMagnitude(body.vel * dt, left)); body.grounded = false;
            var a = Center + new Vector2(facing * 0.2f, 0.5f); var d = _tile.pos - a; _rope.enabled = true; _rope.transform.position = a + d * 0.5f; _rope.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg); _rope.transform.localScale = new Vector3(d.magnitude / _rope.sprite.bounds.size.x, 0.07f / _rope.sprite.bounds.size.y, 1f);
            if (left > 0.35f && stateT < 0.6f && !Buffered(_jumpT, F.jumpBuffer)) return;
            _rope.enabled = false; state = State.Move; stateT = 0f; _airRollUsed = false; body.vel = new Vector2(facing * 4f, 10f); _jumpCut = true; Sfx.I?.Play("cap_pop", 0.6f, 0.8f); PlayAnim("tim_jump-rise");
        }

        float _thrownT = -99f; bool _released;
        /// <summary>The weapon leaves the hand 6 units ahead and comes back by itself. Tim keeps running, jumping and rolling; only swinging waits.</summary>
        bool TryThrow()
        {
            if (!body.grounded && Buffered(_specialT, F.attackBuffer) && Hook()) return true;
            if (!Throws || _empty || !Buffered(_specialT, F.attackBuffer) || GameTime.Now < _jetReady) return false;
            _specialT = -99f;
            int x = InputX(); if (x != 0) facing = x; else if (GameSettings.AutoAim && NearestInFront(7f) == null) { facing = -facing; if (NearestInFront(7f) == null) facing = -facing; }
            state = State.Throw; stateT = 0f; _released = false; _jetT = 0f;
            PlayAnim("tim_throw");
            Sfx.I?.Play("swing", 0.7f, 0.9f);
            fx.Squash(1.1f, 0.92f);
            if (weapon.special == "oven") Scoop();
            Log("throw");
            return true;
        }

        void TickThrow(float dt)
        {
            int x = InputX();
            body.vel.x = x * F.runSpeed * 0.7f * Footing;
            Gravity(dt, body.grounded ? 1f : 0.6f);
            Step(dt, 0);
            if (!_released && _onPeel && !_onPeel.dead) { _onPeel.body.pos = Vector2.Lerp(_onPeel.body.pos, body.pos + new Vector2(facing * 0.5f, 1.7f), 0.35f); _onPeel.body.vel = Vector2.zero; }
            if (!_released && stateT + dt * 0.5f >= (anim.Anim ? anim.Anim.HitTime : 0.1f))
            {
                _released = true;
                if (weapon.special == "jet") { Jet(); DishEffects.Special(this); return; }
                if (weapon.special == "sneeze") { Sneeze(); DishEffects.Special(this); return; }
                if (weapon.special == "oven") { if (_onPeel && !_onPeel.dead) { _onPeel.Hurl(facing, 7f, weapon.throwing.damage * (aspect?.damage ?? 1f), Rule == "baker"); Fx.I?.Shake(0.3f, new Vector2(facing, 0.3f)); } _onPeel = null; _jetReady = GameTime.Now + 0.7f; Sfx.I?.Play("swing_heavy", 0.9f); DishEffects.Special(this); return; }
                _empty = true; _thrownT = GameTime.Now;
                if (weapon.special == "roll") { Boomerang.Roll(body.pos + new Vector2(facing * 0.6f, 0f), facing, 9f * (aspect?.reach ?? 1f), weapon.throwing, Content.Spr("rolling_pin"), Caught); Sfx.I?.Play("pin_roll", 0.9f); DishEffects.Special(this); }
                else
                Boomerang.Throw(Center + new Vector2(facing * 0.5f, 0.1f), facing, 6f, 0.8f, weapon.throwing, Content.Spr(weapon.special == "throw" ? "cleaver" : "weapon_pan"), 1f, 99, 0.6f, true, Caught);
                if (weapon.special is "throw" or "bong") { Sfx.I?.Play("cleaver_throw", 0.8f); DishEffects.Special(this); }
            }
            if (RollBuffered && CanRoll()) { StartRoll(); return; }
            if (_released && Buffered(_jumpT, F.jumpBuffer) && CanJumpNow) { state = State.Move; stateT = 0f; Jump(); PlayAnim("tim_jump-rise"); return; }
            if (_jetT > 0f) { _jetT -= dt; body.vel = new Vector2(-facing * (_jetUp ? 6f : 11f) * Mathf.Clamp01(_jetT / 0.3f), _jetUp ? Mathf.Min(body.vel.y, 0f) : Mathf.Max(body.vel.y, 0f)); Step(dt, 0); if (_jetT > 0f) return; }
            if (anim.Finished || stateT > (weapon.special == "jet" ? 0.9f : 0.35f)) { state = State.Move; stateT = 0f; PlayAnim("tim_idle"); }
        }

        float _jetT, _jetReady; bool _jetUp;
        /// <summary>Shaken and let go: foam 4 units ahead, wet and thrown back, while Tim flies the other way. The way out of a crowd.</summary>
        void Jet()
        {
            _jetT = 0.34f; _jetReady = GameTime.Now + 1.4f; body.grounded = false; bool cola = Rule == "cola";
            // the stick up (or the auto-aim, with a flier ahead and above) points the jet up and forward: the siphon reaches what flies
            bool up = UpHeld || GameSettings.AutoAim && Combat.Enemies.Exists(o => !o.dead && o.data.flies && (o.Center.x - body.pos.x) * facing is > 0f and < 4.5f && o.Center.y - Center.y is > 1.2f and < 4.5f);
            _jetUp = up;
            var r = up ? new Rect(facing > 0 ? body.pos.x : body.pos.x - 3.6f, body.pos.y + 1.2f, 3.6f, 3.6f) : new Rect(facing > 0 ? body.pos.x : body.pos.x - 4.2f, body.pos.y - 0.2f, 4.2f, 2f);
            var way = up ? new Vector2(facing * 0.7f, 0.7f) : new Vector2(facing, 0.03f);
            for (int i = 0; i < 5; i++) { var e = Fx.I?.Spawn("vfx_foam", Center + way * (0.8f + i * 0.5f), up ? facing * 45f : 0f, 1f + 0.2f * i, facing, 42); if (e != null) { e.velocity = way * 6f; e.life = 0.4f; e.fadeFrom = 0.2f; if (cola) e.fx.tint = new Color(0.62f, 0.4f, 0.3f); } }
            Sfx.I?.Play("siphon_jet", 0.9f); Fx.I?.Shake(0.25f, new Vector2(-facing, 0f)); Fx.I?.Rumble(0.3f, 0.6f, 0.2f);
            Projectile.HitByPlayer(r, facing); Bubble.Struck(r); Stage.I?.Struck(r, weapon.throwing, facing);
            for (int i = Combat.Enemies.Count - 1; i >= 0; i--)
            {
                if (i >= Combat.Enemies.Count) continue;
                var e = Combat.Enemies[i]; if (!e.Targetable || !r.Overlaps(e.Hurtbox)) continue;
                var a = weapon.throwing;
                e.TakeHit(new HitInfo { team = Team.Player, damage = a.damage * (aspect?.damage ?? 1f), point = e.Center, dir = facing, knockDistance = a.knockDistance * (cola ? 2.4f : 1f), knockTime = a.knockTime, stun = a.stun, stunsHeavy = a.stunsHeavy, power = a.power, hitstopFrames = a.hitstopFrames, source = this, attack = a });
                if (!e.dead) e.status.Wetten(a.wets);
            }
        }

        void Caught()
        {
            _empty = false; if (weapon.special is "throw" or "bong") _jetReady = GameTime.Now + 0.5f;
            if (state == State.Dead) return;
            Sfx.I?.Play("cleaver_catch", 0.7f);
            fx.Squash(0.94f, 1.06f);
            if (state == State.Move && body.grounded && Mathf.Abs(body.vel.x) < 0.1f) { PlayAnim("tim_catch"); _bite = GameTime.RealNow + 0.12f; }
            Log("caught");
        }

        // ------------------------------------------------------------------ bong
        void StartBong()
        {
            state = State.Bong; stateT = 0f; body.vel.x = 0f; _specialT = -99f;
            PlayAnim("tim_bong");
            Sfx.I?.Play("bong_up", 0.5f);
            Log("bong");
            DishEffects.Special(this);
        }

        void TickBong(float dt)
        {
            int x = InputX();
            if (x != 0) facing = x;
            body.vel.x = 0f;
            Knock(dt);
            Gravity(dt, 1f);
            Step(dt, 0);
            if (TryDefend()) return;
            if (Buffered(_attackT, F.attackBuffer)) { _bongToggleOn = false; StartAttack(0); return; }
            // toggle mode: a short tilt turns the pan, holding the stick walks off and lowers it
            if (GameSettings.BongToggle && x != 0 && GameTime.Now - _tiltStartT >= F.bongWalkOut && stateT >= F.bongWalkOut) _bongToggleOn = false;
            bool wanted = BongWanted || stateT < F.bongMinHold;   // a quick tap still shows a block, not a flicker
            if (!wanted || !body.grounded) { state = State.Move; stateT = 0f; PlayAnim("tim_idle"); }
            else if (anim.Anim && anim.Anim.animName.EndsWith("bong-hit") && anim.Finished) PlayAnim("tim_bong");
        }

        /// <summary>The grater held out in front: whoever strikes from there scrapes himself.</summary>
        public float GraterUntil = -99f; public float GraterBite;
        bool Grated => GameTime.Now < GraterUntil;
        bool BlocksFrom(float attackerX) => (state == State.Bong || Grated) && (Mathf.Sign(attackerX - body.pos.x) == facing || state == State.Bong && DishEffects.Has("jubilee_cake"));      // the jubilee cake: the Bong covers his back too

        void Blocked(in HitInfo hit, float attackerX)
        {
            BlockCount++;
            if (state == State.Bong) PlayAnim("tim_bong-hit");
            var p = new Vector2(body.pos.x + facing * 0.55f, body.pos.y + 1.0f);
            var sp = Fx.I?.Spawn("vfx_impact", p, facing > 0 ? 180f : 0f, 1.1f, 1, 45);      // a block taken is seen, not only heard (feel round 3)
            if (sp != null) sp.unscaled = true;
            Fx.I?.Shake(F.bongShake, new Vector2(-facing, 0));
            Fx.I?.Rumble(0.2f, 0.6f, 0.1f);
            // a blocked body thuds on the pan; a returned shot rings (its own departing ping comes from the projectile)
            Sfx.I?.Play(hit.source is Projectile ? "block_clang" : "armor_clank", 1f, 1f, -1f, 1.3f);
            TimeManager.I?.HitStop(F.bongHitstopFrames);
            if (CombatLog.Enabled) CombatLog.Add("tim", "block hitstop=" + F.bongHitstopFrames);
            _knockDir = -facing; _knockDist = F.bongPushTim; _knockTime = 0.15f; _knockT = 0f;
            if (hit.source is Enemy en) { en.BlockPush(facing * F.bongPushAttacker); if (Grated && state != State.Bong) en.Scald(GraterBite); }
            fx.Squash(0.9f, 1.08f);
            Log("block");
        }

        /// <summary>A mole under a raised pan: the pan takes the blow, but there is nothing under Tim's feet to stand on. No damage,
        /// no answer either: he is thrown up and loses his guard, so leaving the mark is still the better move.</summary>
        void Tossed(in HitInfo hit)
        {
            BlockCount++;
            _attackT = _jumpT = _rollT = _snackT = -99f; _nextSwingQueued = false; _bongToggleOn = false;
            TimeManager.I?.HitStop(F.bongHitstopFrames);
            Sfx.I?.Play("block_clang", 1f, 0.8f, -1f, 1.3f);
            Fx.I?.Shake(F.bongShake, Vector2.up);
            Fx.I?.Rumble(0.5f, 0.5f, 0.15f);
            _invulnUntil = _noBlinkUntil = GameTime.Now + 0.6f;
            var sp = Fx.I?.Spawn("vfx_impact", body.pos + new Vector2(0f, 0.25f), 90f, 0.9f, 1, 45);   // the blow lands on the pan under his feet
            if (sp != null) sp.unscaled = true;
            // a blow from under his feet throws him up; one from the side only slides him back on the ground, the answer stays in reach (feel round 3)
            bool below = hit.source is Mole || hit.source is Boss;      // the mole comes up under the pan; a boss keeps its big throw
            _knockDir = -facing; _knockDist = below ? 0.6f : 1.1f; _knockTime = F.hurtKnockTime; _knockT = 0f;
            body.vel = new Vector2(0f, below ? 13f : 2.5f); body.grounded = false; _jumpCut = true;   // thrown, not jumped: no early cut
            state = State.Hurt; stateT = 0f;
            PlayAnim("tim_bong-hit");
            fx.Squash(0.75f, 1.3f);
            Log("bong_tossed");
        }

        // ------------------------------------------------------------------ provision
        /// <summary>Every few portions fill one more snack basket (the HUD shows the basket filling up).</summary>
        public void AddPortion()
        {
            if (Game.Run != null) { Game.Run.provision++; return; }   // in a run a portion is what the campfires cook with
            if (snacks >= F.snackMax) { if (state != State.Dead) hp = Mathf.Min(F.maxHp, hp + F.portionSip); return; }   // all baskets full: straight into the soup
            if (++portions < F.portionsPerSnack) return;
            portions = 0; snacks++;
            Sfx.I?.Play("snack_done", 0.8f, 1.2f);
            Log("basket_filled");
        }

        // ------------------------------------------------------------------ snack
        int _crumbs;
        bool TrySnack()
        {
            if (!Buffered(_snackT, F.rollBuffer) || !body.grounded) return false;
            if (snacks <= 0) { _snackT = -99f; Sfx.I?.Play("ui_refuse", 0.7f, 1f, 0f); if (Hud.I) Hud.I.NoSnack(); return false; }
            if (hp < MaxHp - (Game.Run != null ? MaxHp * 0.1f : 0.5f)) { StartSnack(); return true; }      // not for a scratch
            _snackT = -99f;   // full: Tim shrugs it off and keeps the basket
            fx.Squash(0.94f, 1.05f);
            Sfx.I?.Play("ui_refuse", 0.55f, 1.3f, 0f);      // the soft "no" of an empty basket, higher: feel round 1 missed the quiet click
            return false;
        }

        /// <summary>Eats what was just cooked: the snack's pose, no charge, no commitment.</summary>
        public void Bite() { if (state == State.Move) PlayAnim("tim_snack"); _bite = GameTime.RealNow + 0.6f; }
        float _bite;

        void StartSnack()
        {
            _snackT = -99f;
            state = State.Snack; stateT = 0f; body.vel.x = 0f;
            PlayAnim("tim_snack");
            Sfx.I?.Play("snack_munch", 0.8f);
            _crumbs = 0;
            Log("snack_start");
        }

        void TickSnack(float dt)
        {
            body.vel.x = InputX() * F.runSpeed * DishEffects.SnackStride;      // coffee to go: eaten on the run
            Gravity(dt, 1f);
            Step(dt, 0);
            // three bites, crumbs fly with each (the sound's rhythm): the meal is seen, not only heard
            if (_crumbs < 3 && stateT >= _crumbs * 0.18f)
            {
                _crumbs++;
                fx.Squash(1.1f, 0.92f);
                Fx.I?.Spawn("vfx_dust", Center + new Vector2(facing * 0.35f, 0.55f), 0, 0.5f, facing, 42);
            }
            // the only committed action, except for the roll: dodging out costs time, not the charge
            if (RollBuffered && CanRoll()) { Log("snack_cancelled"); StartRoll(); return; }
            if (stateT >= F.snackDuration - 0.0005f)
            {
                snacks--;
                float heal = F.snackHeal / 100f * MaxHp + DishEffects.SnackBonus();
                hp = Mathf.Min(MaxHp, hp + heal * DishEffects.SnackNow);
                DishEffects.Snack(this, heal);
                Sfx.I?.Play("snack_done", 0.9f);
                Fx.I?.Spawn("vfx_pop-cloud", Center + new Vector2(0, 0.5f), 0, 0.35f, 1, 42);
                fx.Squash(1.1f, 1.1f);
                state = State.Move; stateT = 0f; PlayAnim("tim_idle");
                if (Buffered(_jumpT, F.rollBuffer)) _jumpT = GameTime.Now;   // a jump pressed over the last bites follows them
                Log("snack_done");
            }
        }

        // ------------------------------------------------------------------ roll
        bool CanRoll() => GameTime.Now >= _rollCdUntil && (body.grounded || !_airRollUsed);

        void StartRoll()
        {
            _rollT = -99f; _attackT = -99f; _nextSwingQueued = false;      // the roll drops the queued blow: no X fires by itself after it (feel round 6)
            int x = InputX();
            if (x == 0) x = _rollPressDir;
            _rollPressDir = 0;
            _rollDir = x != 0 ? x : facing;
            facing = (int)_rollDir;
            if (!body.grounded) _airRollUsed = true;
            state = State.Roll; stateT = 0f; _rollStartT = GameTime.Now; _jumpAfterRoll = false; _dodgedThisRoll = false;
            RollCount++;
            DishEffects.RollStarted(this);
            PlayAnim("tim_roll");
            Sfx.I?.Play("roll", 0.7f);
            Fx.I?.Spawn("vfx_dust", body.pos + new Vector2(-_rollDir * 0.3f, 0f), 0, 0.9f, -(int)_rollDir, 18);
            fx.Squash(1.15f, 0.88f);
            if (!body.grounded) body.vel.y = Mathf.Max(body.vel.y, 0f);
            Log("roll");
        }

        void TickRoll(float dt)
        {
            // front-loaded push-off: fast start easing out, same total distance
            // RT read a frame or two before the stick: the first 3 frames of the roll still turn it (feel round 2: rolled into the crocodile)
            float dur = DishEffects.RollTime(F.rollDuration);      // the cheese wheel: two seconds, steered all the way
            if ((stateT < 0.05f || dur > F.rollDuration) && InputX() != 0 && InputX() != (int)_rollDir) { _rollDir = InputX(); facing = (int)_rollDir; }
            float k = Mathf.Clamp01(stateT / dur);
            body.vel.x = _rollDir * F.rollDistance / F.rollDuration * (1f + F.rollFrontLoad * (1f - 2f * k));
            DishEffects.RollTick(this);
            if (!body.grounded && stateT < 0.25f) { Gravity(dt, 0.3f); body.vel.y = Mathf.Max(body.vel.y, -4f); }      // a shallow arc, not a rail
            else Gravity(dt, 1f);
            Step(dt, facing);      // rolling into a ledge or off an edge toward one, the grab works as it does on foot
            if (_empty && _attackT > _thrownT) _attackT = GameTime.Now;
            if (stateT >= F.rollAttackCancelFrom && !_empty && Buffered(_attackT, F.attackBuffer))
            {
                EndRoll();
                if (!body.grounded && DownHeld && HeightAboveGround() >= F.plopMinHeight) StartPlop(); else StartAttack(0);
                return;
            }
            if (stateT >= F.rollAttackCancelFrom && (_jumpAfterRoll || Buffered(_jumpT, F.jumpBuffer)) && !_jumpDown && CanJumpNow)
            {
                EndRoll();
                state = State.Move; stateT = 0f;
                Jump();
                PlayAnim("tim_jump-rise");
                return;
            }
            if (stateT >= dur - 0.0005f) { EndRoll(); state = State.Move; stateT = 0f; PlayAnim("tim_idle"); }
        }

        float _slideUntil = -99f;
        void EndRoll() { _rollCdUntil = GameTime.Now + F.rollCooldown * DishEffects.RollRest(); DishEffects.RollEnded(this); if (DishEffects.Has("crushed_ice") && body.grounded) _slideUntil = GameTime.Now + 0.3f; if (body.grounded) _airRollUsed = false; }

        public float RollCooldownUntil => _rollCdUntil;
        public bool AirRollUsed => _airRollUsed;
        // a roll pressed in the air with the air roll spent waits only a moment for the landing: an extra press must not roll by itself a quarter second later (feel round 6)
        bool _rollShort;
        bool RollBuffered => Buffered(_rollT, _rollShort ? 0.12f : F.rollBuffer);

        // ------------------------------------------------------------------ getting hit
        public HitResult TakeHit(in HitInfo hit)
        {
            if (state == State.Dead) return HitResult.Ignored;
            float ax = hit.source is Enemy en ? en.body.pos.x : hit.point.x - hit.dir;
            // the raised pan covers a blow from straight above too, as its pose promises (feel round 6)
            bool fromAbove = state == State.Bong && hit.source is Enemy over && over.Center.y > Center.y + 0.5f && Mathf.Abs(over.Center.x - body.pos.x) < 1.2f;
            // a beast that starts its rush already on top of him is in front of the pan, not behind it (feel round 8: a rabbit's dash went through the guard)
            bool onTop = state == State.Bong && Mathf.Abs(ax - body.pos.x) < 0.6f;
            if (hit.blockable && (BlocksFrom(ax) || fromAbove || onTop)) { Blocked(hit, ax); Defended(hit.source, false); DishEffects.Blocked(); return HitResult.Blocked; }
            if (GameTime.Now < _trailSafe && (hit.source is "fire" or "frost" || hit.attack && hit.attack == _dodgedAtk && ReferenceEquals(hit.source, _dodged))) return HitResult.Ignored;      // the trail of the beast he has just gone through
            if (Invulnerable)
            {
                if (state == State.Roll && !_dodgedThisRoll && GameTime.Now - _rollStartT < F.rollInvuln) { _dodgedThisRoll = true; _dodged = hit.source; _dodgedAtk = hit.attack; Defended(hit.source, true); DishEffects.Dodged(hit.source as Enemy); _trailSafe = GameTime.Now + F.rollDuration - stateT + 0.25f; }
                return HitResult.Ignored;
            }
            if (state == State.Bong && !hit.blockable) { Tossed(hit); if (hit.source is Boss) Defended(hit.source, false); return HitResult.Blocked; }
            float dmg = DishEffects.DamageTaken(GameSettings.IncomingDamage(hit.damage * BiteMult), hit.source);
            if (hit.source is "fire" && Game.Run != null && Game.Meta.Upgrade("helmet") > 0) dmg *= 0.7f;
            if (Glaze > 0f)
            {
                // the sugar crust takes the blow first: whatever it holds never reaches the soup
                float held = Mathf.Min(Glaze, dmg); dmg -= held; Glaze -= held;
                if (Glaze <= 0.01f) CrackGlaze(); else { Sfx.I?.Play("glaze_hit", 0.8f); fx.Squash(0.92f, 1.06f); }
                if (dmg <= 0.01f) { _invulnUntil = _noBlinkUntil = GameTime.Now + 0.45f; TimeManager.I?.HitStop(4); Log("glaze_held"); return HitResult.Hit; }
            }
            if (hit.attack && hit.attack.chill > 0f) Chill(hit.attack.chill);
            hp -= dmg; HurtCount++; if (Level.I) Vip.Spoiled(Level.I); LastHurtBy = hit.source; _counterUntil = -99f;
            Hurt?.Invoke(hit, dmg);
            bool interruptedSnack = state == State.Snack;
            _attackT = _jumpT = _rollT = _snackT = -99f; _nextSwingQueued = false;
            TimeManager.I?.HitStop(F.hurtHitstopFrames);
            fx.Flash(F.impactFlashFrames + 1);
            fx.Squash(0.85f, 1.12f);
            var hs = Fx.I?.Spawn("vfx_impact", Center, Random.Range(0f, 360f), 0.7f, 1, 45);
            if (hs != null) hs.unscaled = true;
            Fx.I?.Shake(F.hurtShake, new Vector2(hit.dir, 0.15f));
            Fx.I?.Rumble(0.7f, 0.9f, 0.25f);
            Sfx.I?.Play("tim_hurt", 1f, 1f, 0.03f, 1.6f);
            Sfx.I?.Play("hurt_crunch", 1f, 1f, 0.05f, 1.6f);
            Sfx.I?.Play("sub_thud", 0.9f);
            _invulnUntil = GameTime.Now + F.invulnAfterHit;
            _knockDir = hit.dir; _knockDist = F.hurtKnockDistance * DishEffects.TimKnock; _knockTime = F.hurtKnockTime; _knockT = 0f;
            body.vel = new Vector2(0f, body.grounded ? 3f : Mathf.Max(body.vel.y, 2f));
            body.grounded = false;
            Log(interruptedSnack ? "snack_interrupted" : "hurt");
            if (CombatLog.Enabled) CombatLog.Add("tim", "hurt hitstop=" + F.hurtHitstopFrames);
            Sfx.I?.Duck(0.25f, 0.4f);
            if (CombatLog.Enabled) CombatLog.Add("tim_hp", hp.ToString("0"));
            if (hp <= 0f) { Die(); return HitResult.Killed; }
            state = State.Hurt; stateT = 0f;
            PlayAnim("tim_hurt");
            return HitResult.Hit;
        }

        public float Glaze { get; private set; }
        float _glazeUntil = -99f; Effect _crust;
        /// <summary>A crust of sugar: takes this much damage for this long.</summary>
        public void Sugar(float amount, float time)
        {
            Glaze = Mathf.Max(Glaze, amount); _glazeUntil = Mathf.Max(_glazeUntil, GameTime.Now + time);
            if (_crust == null || !_crust.active) { _crust = Fx.I?.Spawn("vfx_glaze", body.pos, 0f, 1f, facing, 19); if (_crust != null) _crust.follow = transform; }      // behind Tim: an aura, not a raised guard (feel round 6)
            if (_crust != null) _crust.life = _crust.t + time;
            Sfx.I?.Play("glaze_on", 0.7f);
            Log("glaze");
        }
        void CrackGlaze()
        {
            Glaze = 0f; _glazeUntil = -99f;
            if (_crust != null && _crust.active) Fx.I?.Release(_crust);
            _crust = null;
            Fx.I?.Spawn("vfx_glaze-break", Center, 0f, 1.2f, facing, 43);
            Sfx.I?.Play("glaze_break", 0.9f); DishEffects.GlazeBroke(this);
        }

        public object LastHurtBy { get; private set; }
        public static event System.Action<HitInfo, float> Hurt;
        /// <summary>The deeper the floor, the harder its beasts bite (the base of the game: assists make it softer, stars harder).</summary>
        public static float BiteMult => Level.I && Level.I.Biome != null ? 1f + BitePerTier * Mathf.Max(0, Level.I.Biome.tier - 1) : 1f;
        public static float BitePerTier = 0.04f;     // bots and the sandbox count what hurt Tim

        bool _spat;
        static readonly string[] SpatPose = { "tim_death", "tim_hurt", "tim_plop-land", "tim_roll", "tim_plop-dive" };
        /// <summary>The tavern's lift throws Tim out: another pose each time.</summary>
        public void Spat(int n, bool proud)
        {
            _spat = true; state = State.Hurt; stateT = 0f; _knockT = 0f; _knockTime = 0.7f; _knockDist = 3.2f; _knockDir = facing;
            body.vel = new Vector2(0f, 7f); body.grounded = false;
            PlayAnim(proud ? "tim_snack" : SpatPose[n % SpatPose.Length]);
            fx.Squash(0.7f, 1.4f);
            Fx.I?.Spawn("vfx_pop-cloud", Center, 0, 1.2f, 1, 42);
        }

        void TickHurt(float dt)
        {
            Knock(dt);
            Gravity(dt, 1f);
            Step(dt, 0);
            if (RollBuffered && CanRoll()) { Log("hurt_roll"); StartRoll(); return; }
            if (_spat && !body.grounded) return;
            if (stateT >= (_spat ? 1.1f : F.hurtDuration) - 0.0005f) { _spat = false; state = State.Move; stateT = 0f; PlayAnim("tim_idle"); }
        }

        void Knock(float dt)
        {
            if (_knockT >= _knockTime) { body.vel.x = 0f; return; }
            var c = F.knockCurve;
            float t0 = _knockT / _knockTime;
            _knockT += dt;
            float t1 = Mathf.Min(1f, _knockT / _knockTime);
            body.vel.x = _knockDir * _knockDist * (c.Evaluate(t1) - c.Evaluate(t0)) / dt;
            // a block's or a blow's push never throws him off the board he stands on (feel rounds 0, 7: the answer was lost below the shelf)
            if (body.grounded && !Arena.I.GroundAt(body.pos.x + body.vel.x * dt, body.pos.y)) body.vel.x = 0f;
        }

        void Die()
        {
            state = State.Dead; stateT = 0f;
            hp = 0f; Held = Hidden = false;
            // the fall is Tim's moment: he is drawn over whatever swallowed or covered him, and the frame flashes once
            if (spriteRenderer) spriteRenderer.sortingOrder = Mathf.Max(spriteRenderer.sortingOrder, 60);
            fx.Flash(6);
            PlayAnim("tim_death");
            Sfx.I?.Play("tim_death", 1f);
            TimeManager.I?.SlowMo(0.4f, 0.5f);
            GameSettings.Deaths++;
            Game.I?.Fallen();
            Log("death");
        }

        void TickDead(float dt)
        {
            Knock(dt);
            Gravity(dt, 1f);
            body.vel.x *= 0.9f;
            Arena.I.Move(body, body.vel * dt);
            if (stateT >= F.deathRestartDelay) Stage.I?.OnTimDied();
        }

        /// <summary>Spikes: a small hurt, then back on the last firm ground. No block, no roll goes through them.</summary>
        public void Pricked(float damage)
        {
            if (state == State.Dead) return;
            _invulnUntil = -99f; if (state is State.Roll or State.Bong) state = State.Move;
            TakeHit(new HitInfo { team = Team.Enemy, damage = damage, point = body.pos, dir = -facing, hitstopFrames = 6, source = "spikes" });
        }

        /// <summary>Puts Tim somewhere else without touching his health or the fight's state.</summary>
        public void Relocate(Vector2 at)
        {
            body.pos = at; body.vel = Vector2.zero; body.grounded = false; body.ground = null; body.ignore = null;
            _knockT = _knockTime; _wasGrounded = true; _airT = 0f;
            transform.position = at;
        }

        /// <summary>Test hook: put Tim into a fresh state.</summary>
        public void ForceState(State s) { state = s; stateT = 0f; }
        public void SetInvulnUntil(float t) => _invulnUntil = t;
    }
}
