using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>The Glutton King (wiki entities/glutton-king): sits at the end of his table and never gets up. Throws trays, bangs his ladle, sucks the
    /// whole hall in, orders a dish and means it. He does not pop: with no strength left he sits with his mouth open and waits to be fed.</summary>
    public class King : Boss
    {
        public AttackData ladle, inhale; public EnemyData[] helpers;
        protected override float[] PhaseAt => new[] { 2f / 3f, 1f / 3f };
        public bool Waiting => stateName == "waiting";
        protected override bool Guarded => Waiting;
        protected override bool Bursts => false;
        readonly List<DangerShape> _marks = new(); readonly List<(float y, int speed)> _trays = new(); readonly List<(SpriteRenderer look, Vector2 pos, float vx, bool back)> _fly = new(); readonly List<FallingDish> _dishes = new();
        readonly Enemy[] _crew = new Enemy[2]; int _last = -1, _turn, _bangs; float _to, _callAt, _pull, _fedT; bool _hit; Cuisine _wish; SpriteRenderer _bubble, _icon;

        protected override void OnInit() { base.OnInit(); _last = -1; _turn = 0; _callAt = -99f; _bangs = 0; _crew[0] = _crew[1] = null; Show(false); }
        protected override void Live(float dt) { body.vel.x = 0f; }
        protected override Vector4 OutlinePart(string state) => state switch { "ladle-windup" => Part(0.55f, 0.2f, 1f, 1f), "trays-windup" or "inhale-windup" => Part(0.5f, 0.45f, 1f, 1f), _ => base.OutlinePart(state) };      // the ladle arm, the mouth
        protected override void PhaseBegan(int phase) { _turn = 0; _cooldown = 0.3f; }
        float FloorY => body.pos.y;
        Solid FloorSolid => Arena.I.SurfaceBelow(Field.center.x, FloorY + 0.1f, true);
        Vector2 Mouth => body.pos + new Vector2(facing * 1.8f, 2.4f);

        protected override void Choose(float dt)
        {
            facing = body.pos.x > Field.center.x ? -1 : 1; body.vel.x = 0f; Play(IdleAnim, false); if (_cooldown > 0f) return; _turn++; _hit = false;
            if (Phase == 2 && GameTime.Now - _callAt > 18f && Crew() < 2) { _callAt = GameTime.Now; Crumbs(); return; }
            int pick = Phase switch { 1 => _last == 0 ? 1 : 0, 2 => _turn % 2 == 1 ? 2 : _last == 0 ? 1 : 0, _ => _turn % 3 == 1 ? 3 : _last == 0 ? 2 : 0 };
            _last = pick; switch (pick) { case 0: StartTrays(); break; case 1: _bangs = Phase == 1 && _turn % 4 == 0 ? 1 : 0; StartLadle(); break;      // every other time in the first phase the ladle comes down twice
                case 2: StartInhale(); break; default: Order(); break; }
        }
        int Crew() { int n = 0; foreach (var e in _crew) if (e && !e.dead && e.gameObject.activeSelf) n++; return n; }

        protected override void Think(float dt)
        {
            Trays(dt);
            if (Waiting) { body.vel = Vector2.zero; fx.hold = new Vector2(1f, 1f + 0.015f * Mathf.Sin(stateT * 2f)); return; }
            // he fills the end of the hall: nobody gets behind the chair
            float front = body.pos.x + facing * 1.3f; if (stateName != "asleep" && Tim && (Tim.body.pos.x - front) * facing < 0f) Tim.body.pos.x = front;
            foreach (var e in _crew) if (e && !e.dead && e.gameObject.activeSelf && stateName != "inhale" && (e.body.pos.x - body.pos.x) * facing < 3f) e.body.pos.x = body.pos.x + facing * 3f;      // his servants are not hidden behind him
            base.Think(dt);
        }

        protected override void Act(float dt)
        {
            body.vel.x = 0f; float k = stateT / Mathf.Max(0.01f, LastPlanned); bool ready = stateT >= LastPlanned - 0.0005f;
            switch (stateName)
            {
                case "trays-windup": foreach (var m in _marks) Telegraphs.I.Pulse(m, k); if (ready) Throw(); break;
                case "ladle-windup": if (!Committed) AimLadle(); Pulse(k); if (ready) Bang(); break;
                case "inhale-windup": if (ready) { EndWindup(); fx.outline = 0f; SetState("inhale"); Play(data.id + "_inhale"); _pull = 2.5f; Sfx.I?.Play("inhale", 1f, x: body.pos.x); } break;
                case "inhale": Inhale(dt); break;
                case "order": Ordering(); break;
                case "chew": if (stateT > 3f) { EndPunish(); _cooldown = 0.6f; GoOn(); } break;
            }
        }

        // ------------------------------------------------------------------ three trays along the hall: one at the head, two at the knees
        void StartTrays()
        {
            Wind("trays-windup", data.id + "_tray-windup", Windup(data.attack)); _trays.Clear(); float a = facing > 0 ? body.pos.x + 2f : Field.xMin, b = facing > 0 ? Field.xMax : body.pos.x - 2f; int high = Random.Range(0, 3);
            for (int i = 0; i < 3; i++) { float y = FloorY + (i == high ? 1.5f : 0.35f); _trays.Add((y, i)); var m = Telegraphs.I.Stripe(a, b, y, null); Telegraphs.I.Place(m, new Rect(a, y - 0.12f, b - a, 0.24f), 26); _marks.Add(m); }
        }
        void Throw()
        {
            EndWindup(); fx.outline = 0f; ClearMarks(); Play(data.id + "_tray"); SetState("punish"); Sfx.I?.Play("tray", 1f, x: body.pos.x);
            foreach (var (y, i) in _trays) { var s = LevelDecor.Put(Level.I.transform, "tray_flying", Vector2.zero, 36); _fly.Add((s, new Vector2(body.pos.x + facing * (1.2f - i * 5.5f), y), facing * 15f, false)); }
            if (Stars.On("strict")) { StartInhale(); return; }
            Open(data.id + "_tray", 1.5f);
        }
        void Trays(float dt)
        {
            for (int i = _fly.Count - 1; i >= 0; i--)
            {
                var f = _fly[i]; f.pos.x += f.vx * dt; if (f.look) { f.look.transform.position = f.pos; f.look.transform.Rotate(0f, 0f, 900f * dt); f.look.enabled = (f.pos.x - body.pos.x) * facing > 1f; } bool gone = f.pos.x < Field.xMin - 1f || f.pos.x > Field.xMax + 1f;
                if (f.look && f.look.enabled && !f.back && dt > 0f)
                {
                    var r = HitTim(new Rect(f.pos.x - 0.5f, f.pos.y - 0.2f, 1f, 0.4f), data.attack);
                    if (r == HitResult.Blocked) { f.vx = -f.vx * 1.3f; f.back = true; Sfx.I?.Play("reflect", 1f, x: f.pos.x); }
                }
                if (f.back && Mathf.Abs(f.pos.x - body.pos.x) < 2f) { base.TakeHit(new HitInfo { team = Team.Player, damage = 150f, point = f.pos, dir = -facing, power = 3 }); gone = true; Sfx.I?.Play("pan_bong", 1f, 0.8f, x: f.pos.x); }
                if (gone) { if (f.look) Destroy(f.look.gameObject); _fly.RemoveAt(i); } else _fly[i] = f;
            }
        }

        // ------------------------------------------------------------------ the ladle on the table
        void StartLadle() { Wind("ladle-windup", data.id + "_ladle-windup", Windup(ladle)); AimLadle(); }
        void AimLadle() { _to = body.pos.x + facing * Mathf.Clamp(Mathf.Abs(TimDx), 3f, 13f); Mark(_to - 2f, _to + 2f, FloorY, FloorSolid); if (column == null) column = Telegraphs.I?.Column(_to, 3.4f, FloorY, FloorY + 5f); else Telegraphs.I.Place(column, new Rect(_to - 1.7f, FloorY, 3.4f, 5f), 6); }
        void Bang()
        {
            EndWindup(); fx.outline = 0f; ClearMarks(); Play(data.id + "_ladle"); Fx.I?.Shake(0.9f, Vector2.down); Sfx.I?.Play("gong", 0.7f, 0.7f, x: _to); Sfx.I?.Play("claw_slam", 1f, 0.6f, x: _to); TimeManager.I?.HitStop(3);
            for (int s = -1; s <= 1; s += 2) Fx.I?.Spawn("vfx_dust", new Vector2(_to + s * 1.5f, FloorY), 0f, 1.7f, s, 18);
            HitTim(new Rect(_to - 1.75f, FloorY, 3.5f, 2.8f), ladle);
            if (_bangs > 0) { _bangs--; StartLadle(); return; }
            Open(data.id + "_ladle", 1.3f);
        }
        /// <summary>The arm with the ladle lies on the cloth while he is open.</summary>
        public override Rect Hurtbox { get { var r = body.Rect; if (InPunish && _last == 1) { float a = Mathf.Min(r.xMin, _to - 1f), b = Mathf.Max(r.xMax, _to + 1f); return new Rect(a, r.yMin, b - a, r.height); } return r; } }

        // ------------------------------------------------------------------ everything into the mouth
        void StartInhale() { Wind("inhale-windup", data.id + "_inhale-windup", Windup(inhale)); Sfx.I?.Play("warn_inhale", 1f, x: body.pos.x); float a = body.pos.x + facing * 1f, b = a + facing * 2f; Mark(Mathf.Min(a, b), Mathf.Max(a, b), FloorY, FloorSolid); column = Telegraphs.I?.Column((a + b) * 0.5f, 2f, FloorY, FloorY + 3.4f); }
        void Inhale(float dt)
        {
            _pull -= dt; Pulse(0.8f); var m = Mouth;
            if ((int)(stateT * 14f) != (int)((stateT - dt) * 14f)) { float x = m.x + facing * Random.Range(4f, 14f); var e = Fx.I?.Spawn("vfx_crumbs", new Vector2(x, FloorY + Random.Range(0.4f, 3.6f)), 0f, 0.7f, facing, 24); if (e != null) { e.velocity = new Vector2(-facing * 14f, 0f); e.life = 0.5f; } }
            if (Tim.state != Player.State.Dead) Tim.Pull(-facing * 4.4f);
            foreach (var e in _crew) if (e && !e.dead && e.gameObject.activeSelf) { e.body.pos.x -= facing * 2.5f * dt; if (Mathf.Abs(e.body.pos.x - m.x) < 1f) e.Scald(9999f); }
            if (Utensils.Swallow(new Rect(Mathf.Min(m.x, m.x + facing * 14f), FloorY - 0.5f, 14f, 5f), m, 9f * dt) is { } eaten)
            {
                ClearMarks(); bool bomb = eaten == "pressure_cooker"; Sfx.I?.Play("gulp", 1f, 0.6f, x: m.x); Fx.I?.Shake(0.8f, Vector2.up); for (int i = 0; i < 4; i++) Fx.I?.Spawn("vfx_steam", m + Random.insideUnitCircle, 0f, 1.8f, 1, Fx.CloudOrder); base.TakeHit(new HitInfo { team = Team.Player, damage = bomb ? 800f : 300f, point = m, dir = -facing, power = 3 }); if (!Waiting && stateName != "react") Open(data.id + "_dazed", bomb ? 2f : 1.2f); return;
            }
            if (!_hit && HitTim(new Rect(m.x - 0.75f, FloorY, 1.6f, 3.4f), inhale) != HitResult.Ignored) { _hit = true; ClearMarks(); Tim.body.vel = new Vector2(facing * 9f, 9f); }
            if (_pull <= 0f) Open(data.id + "_spent", 1.2f);
        }

        // ------------------------------------------------------------------ crumbs off the cloth
        void Crumbs()
        {
            Open(data.id + "_spent", 0.7f); Fx.I?.Shake(0.5f, Vector2.up);
            for (int i = 0; i < 2 && Crew() < 2; i++)
            {
                int slot = _crew[0] && !_crew[0].dead && _crew[0].gameObject.activeSelf ? 1 : 0; var e = EnemyPool.I.Take(helpers[Random.Range(0, helpers.Length)]); if (!e) return;
                e.zone = Field; e.beyond = 2.5f; e.elite = false; e.spawnId = -1; e.facing = -facing; float far = facing > 0 ? Field.xMax - 2f : Field.xMin + 2f; e.Init(new Vector2(slot == 0 ? far : Field.center.x, FloorY + 0.1f)); e.Alert(); _crew[slot] = e; Fx.I?.Spawn("vfx_crumbs", e.body.pos, 0f, 1.6f, 1, 24);
            }
        }

        // ------------------------------------------------------------------ "Serve!": four dishes come down on napkins, one of them is the one he wants
        void Order()
        {
            SetState("order"); Play(data.id + "_order"); Sfx.I?.Play("king_order", 1f, x: body.pos.x); var all = new List<Cuisine> { Cuisine.Spicy, Cuisine.Sea, Cuisine.Sweet, Cuisine.Ferment, Cuisine.Ice }; var got = new List<Cuisine>();
            for (int i = 0; i < 4; i++) { var c = all[Random.Range(0, all.Count)]; all.Remove(c); got.Add(c); }
            _wish = got[Random.Range(0, 4)]; _dishes.Clear();
            for (int i = 0; i < 4; i++) { float x = facing > 0 ? Mathf.Lerp(body.pos.x + 5f, Field.xMax - 1.5f, i / 3f) : Mathf.Lerp(Field.xMin + 1.5f, body.pos.x - 5f, i / 3f); var d = new FallingDish(Level.I, this, new Vector2(x, FloorY + 6f + i * 0.5f), got[i]); _dishes.Add(d); Level.I.things.Add(d); }
            if (!_bubble) { _bubble = LevelDecor.Put(Level.I.transform, "fire_bubble", Vector2.zero, 44); if (_bubble) { _icon = new GameObject("wish").AddComponent<SpriteRenderer>(); _icon.transform.SetParent(_bubble.transform, false); _icon.transform.localPosition = new Vector3(0f, 0.98f, 0f); _icon.sharedMaterial = _bubble.sharedMaterial; _icon.sortingOrder = 45; } }
            if (_icon) { _icon.sprite = Content.Spr("cuisine_" + _wish.ToString().ToLowerInvariant()); if (_icon.sprite) _icon.transform.localScale = Vector3.one * (1f / _icon.sprite.bounds.size.y); } Show(true);
        }
        void Show(bool on) { if (_bubble) { _bubble.enabled = _icon.enabled = on; _bubble.transform.localScale = Vector3.one * 1.5f; _bubble.transform.position = body.pos + new Vector2(facing * 1f, body.size.y + 1.8f); } }
        void Ordering() { if (stateT < 9f && _dishes.Exists(d => !d.gone)) return; Wrong(); }
        /// <summary>A dish has flown into his mouth.</summary>
        public void Fed(Cuisine c)
        {
            if (stateName != "order") return; foreach (var d in _dishes) if (!d.gone) d.Fall();
            if (c != _wish) { Wrong(); return; }
            Show(false); Sfx.I?.Play("gulp", 1f, 0.7f, x: body.pos.x); Fx.I?.Spawn("vfx_steam", Mouth, 0f, 2f, 1, Fx.CloudOrder); base.TakeHit(new HitInfo { team = Team.Player, damage = 800f, point = Mouth, dir = -facing, power = 1 }); if (Waiting || stateName == "react") return;
            SetState("chew"); BeginPunish(); Play(data.id + "_chew");
        }
        void Wrong() { Show(false); foreach (var d in _dishes) if (!d.gone) d.Fall(); Sfx.I?.Play("boss_roar", 1f, 1.2f, x: body.pos.x); Fx.I?.Shake(0.6f, Vector2.up); _bangs = 1; _last = 1; StartLadle(); }

        // ------------------------------------------------------------------ the end: nobody kills a hungry man
        public override HitResult TakeHit(in HitInfo h)
        {
            if (Waiting) return HitResult.Ignored; if (dead || !Targetable) return HitResult.Ignored;
            var soft = h; if (DishEffects.DamageTo(this, h.damage) >= hp - 1f) { soft.damage = 0f; Sit(); return HitResult.Hit; }
            var r = base.TakeHit(soft); if (hp <= 1f && !dead) Sit(); return r;
        }
        public override void Scald(float dmg) { if (Waiting) return; if (dmg >= hp - 1f) { Sit(); return; } base.Scald(dmg); }
        void Sit()
        {
            hp = 1f; Interrupt(); OnInterrupted(); EndPunish(); Show(false); Telegraphs.I?.ClearAll(); foreach (var d in _dishes) if (!d.gone) d.Remove(); foreach (var e in _crew) if (e && !e.dead && e.gameObject.activeSelf) e.Scald(9999f); foreach (var f in _fly) if (f.look) Destroy(f.look.gameObject); _fly.Clear();
            SetState("waiting"); Play(data.id + "_waiting"); Sfx.I?.Play("king_sigh", 1f, x: body.pos.x); Level.I.things.Add(new KingsPlate(Level.I, this, new Vector2(body.pos.x + facing * 3.2f, FloorY))); Game.I.KingWaits();
        }
        /// <summary>He has eaten. Slowly, for the first time.</summary>
        public void Sleep() { SetState("asleep"); Play(data.id + "_asleep"); Die(new HitInfo { team = Team.Player, dir = -facing }); }
        protected override void Popped() { base.Popped(); spriteRenderer.enabled = false; var e = Fx.I?.Spawn(data.id + "_asleep", body.pos, 0f, 1f, facing, 10); if (e != null) { e.life = 9999f; e.fx.baseScale = fx.baseScale; } }

        protected override void ClearMarks() { base.ClearMarks(); foreach (var m in _marks) if (m != null) Telegraphs.I?.Release(m); _marks.Clear(); }
        protected override void OnDespawn() { base.OnDespawn(); Show(false); foreach (var f in _fly) if (f.look) Destroy(f.look.gameObject); _fly.Clear(); }
    }

    /// <summary>A dish on a napkin parachute. Any blow bats it at the King.</summary>
    public class FallingDish : Thing
    {
        readonly King _king; readonly Cuisine _c; Vector2 _v = new(0f, -1.6f); bool _hit; float _down;
        public FallingDish(Level l, King k, Vector2 at, Cuisine c) : base(l, l.Current, -1, at) { _king = k; _c = c; Look("cuisine_" + c.ToString().ToLowerInvariant(), 34, 1.4f); fx.Cream(); fx.outline = 1f; }      // outlined like everything that answers a touch
        public override bool Struck(Rect hb, AttackData a, int dir)
        {
            if (_hit || gone || !hb.Overlaps(new Rect(pos.x - 0.6f, pos.y - 0.2f, 1.2f, 1.3f))) return false;
            _hit = true; var to = _king.body.pos + new Vector2(0f, 2.2f) - pos; float time = Mathf.Max(0.3f, to.magnitude / 18f); _v = to / time; Sfx.I?.Play("reflect", 0.9f, x: pos.x); return true;
        }
        public void Fall() { _down = 0.01f; }
        public override void Tick(float dt)
        {
            base.Tick(dt); if (dt <= 0f) return; pos += _v * dt; if (!_hit) fx.offset = new Vector2(0.25f * Mathf.Sin(t * 2.4f), 0f);
            if (_hit && Mathf.Abs(pos.x - _king.body.pos.x) < 1f) { Remove(); _king.Fed(_c); return; }
            if (_down > 0f) { _down += dt; _v.y -= 20f * dt; fx.alpha = Mathf.Clamp01(1f - _down); if (_down > 1f) Remove(); return; }
            var s = Arena.I.SurfaceBelow(pos.x, pos.y + 0.2f); if (!_hit && s != null && pos.y <= s.Top + 0.05f) { Fx.I?.Spawn("vfx_crumbs", pos, 0f, 0.8f, 1, 24); Remove(); }
        }
    }

    /// <summary>The empty plate before a King who waits: B serves him.</summary>
    public class KingsPlate : Thing
    {
        readonly King _king;
        public KingsPlate(Level l, King k, Vector2 at) : base(l, l.Current, -1, at) { _king = k; reach = 1.8f; Look("king_plate", 7); }
        bool _full;
        public override bool Usable => !gone && !_full && _king && _king.Waiting;
        public void Serve(string what) { _full = true; SetFocus(false); LevelDecor.Put(level.transform, what, pos + new Vector2(0f, 0.35f), 8, 1f); for (int i = -1; i <= 1; i++) Fx.I?.Spawn("vfx_steam", pos + new Vector2(i * 0.4f, 1f), 0f, 1f, 1, Fx.CloudOrder); }
        public override void Tick(float dt) { base.Tick(dt); Beckon(Usable && !Modal.Any, Content.Spr(Game.I.BestDish), 1.2f, dt); }
        public override void Use(Player p) => Game.I.ServeKing(_king, this);
    }
}
