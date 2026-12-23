using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Tim's two slots and the gadgets standing in the world.</summary>
    public static class Utensils
    {
        public static readonly float[] Ready = new float[2];       // game time when the slot is ready again
        static readonly List<Gadget> Active = new();
        static readonly Stack<Gadget> Free = new();
        public static Transform root;
        public static Material material;
        public static int Used;

        public static void Reset() { Ready[0] = Ready[1] = -1f; ClearAll(); }
        public static void ResetStatics() { Active.Clear(); Free.Clear(); Ready[0] = Ready[1] = -1f; Used = 0; }
        public static void ClearAll() { foreach (var g in Active) { g.Hide(); Free.Push(g); } Active.Clear(); }

        public static float Cooldown(int slot)
        {
            var u = In(slot);
            return u == null ? 0f : Mathf.Clamp01((Ready[slot] - GameTime.Now) / u.cooldown);
        }

        public static UtensilData In(int slot)
        {
            var r = Game.Run;
            return r == null || string.IsNullOrEmpty(r.utensils[slot]) ? null : Content.Utensil(r.utensils[slot]);
        }

        public static bool Any => Game.Run != null && (Game.Run.utensils[0] != "" || Game.Run.utensils[1] != "");

        /// <summary>Uses a slot. False when it is empty or still cooling down (the HUD shakes the icon then).</summary>
        public static bool Use(int slot, Player p)
        {
            var u = In(slot);
            if (u == null || GameTime.Now < Ready[slot]) return false;
            Ready[slot] = GameTime.Now + u.cooldown * DishEffects.UtensilRest();
            Used++;
            if (u.id == "grater")
            {
                // never leaves the hand: a shield in front for three seconds
                p.GraterUntil = GameTime.Now + u.time; p.GraterBite = u.damage;
                GraterLook.Show(p, u.time); Sfx.I?.Play("bong_up", 0.8f, 1.3f); DishEffects.UtensilUsed(p.body.pos);
            }
            else if (u.id == "whisk")
            {
                // the whisk never lands: it flies out, grinds whoever it meets and comes back
                Boomerang.Throw(p.Center + new Vector2(p.facing * 0.5f, 0f), p.facing, 7f, u.time, u.blow, Content.Spr("gadget_whisk") ?? u.icon, 1f, 6, 0.14f, false);
                Sfx.I?.Play("whisk", 0.8f); p.fx.Squash(1.1f, 0.92f);
                DishEffects.UtensilUsed(p.body.pos + new Vector2(p.facing * 2.5f, 0f));
            }
            else
            {
                var g = Free.Count > 0 ? Free.Pop() : new Gadget();
                g.Start(u, p);
                Active.Add(g);
            }
            Telemetry.Log("utensil", u.id);
            return true;
        }

        /// <summary>The King draws breath: whatever lies in this area goes into his mouth. Says what he has swallowed.</summary>
        public static string Swallow(Rect area, Vector2 mouth, float step)
        {
            foreach (var g in Active)
            {
                if (g.done || !area.Contains(g.At)) continue;
                g.At = Vector2.MoveTowards(g.At, mouth, step); if ((g.At - mouth).sqrMagnitude < 0.8f) { g.done = true; return g.Id; }
            }
            return null;
        }

        public static void TickAll(float dt)
        {
            if (dt <= 0f) return;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                if (i >= Active.Count) continue;
                var g = Active[i];
                g.Tick(dt);
                if (!g.done) continue;
                g.Hide(); Active.RemoveAt(i); Free.Push(g);
            }
        }

        static UtensilData _bun, _keg;
        /// <summary>The king's barrel (signature): put down by the snack, rolled by a swing.</summary>
        public static void SpawnBarrel(Vector2 at, int dir)
        {
            if (Active.Any(g => g.Idle)) return;
            if (!_keg) { _keg = ScriptableObject.CreateInstance<UtensilData>(); _keg.id = "barrel"; _keg.time = 12f; }
            var g = Free.Count > 0 ? Free.Pop() : new Gadget();
            g.StartAt(_keg, at, dir, 0); Active.Add(g);
        }
        /// <summary>A swing next to a standing barrel sends it off the way Tim faces.</summary>
        public static bool KickBarrel(Vector2 from, int dir)
        {
            foreach (var g in Active) if (g.Idle && Mathf.Abs(g.Pos.x - from.x) < 1.8f && Mathf.Abs(g.Pos.y - from.y) < 1.2f) { g.Kick(dir); return true; }
            return false;
        }
        public static int Buns => Active.Count(g => g.Id == "kolobok");
        /// <summary>A bun of the bakery: rolls up to the nearest beast and draws it off Tim until it is bitten three times. Three at most.</summary>
        public static void SpawnKolobok(Vector2 at, int dir, float life, int bites)
        {
            if (Buns >= 3) return;
            if (!_bun) { _bun = ScriptableObject.CreateInstance<UtensilData>(); _bun.id = "kolobok"; _bun.cooldown = 0f; _bun.damage = 0f; }
            _bun.time = life;
            var g = Free.Count > 0 ? Free.Pop() : new Gadget();
            g.StartAt(_bun, at, dir, bites); Active.Add(g);
        }

        public static void Blast(Vector2 at, float radius, float damage, float stun, int power, System.Action<Enemy> then = null, float knock = 1.2f)
        {
            for (int i = Combat.Enemies.Count - 1; i >= 0; i--)
            {
                if (i >= Combat.Enemies.Count) continue;
                var e = Combat.Enemies[i];
                if (e.dead || !e.Targetable) continue;
                var c = e.Hurtbox; float dx = Mathf.Max(c.xMin - at.x, 0f, at.x - c.xMax), dy = Mathf.Max(c.yMin - at.y, 0f, at.y - c.yMax);
                if (dx * dx + dy * dy > radius * radius) continue;
                if (damage > 0f) e.TakeHit(new HitInfo { team = Team.Player, damage = damage, point = e.Center, dir = e.Center.x >= at.x ? 1 : -1, knockDistance = knock, knockTime = 0.22f, stun = stun, stunsHeavy = power >= 2, power = power, hitstopFrames = 4, source = "utensil" });
                if (!e.dead) then?.Invoke(e);
            }
        }

        class Gadget
        {
            UtensilData _u; GameObject _go; SpriteRenderer _sr; SpriteFx _fx;
            Vector2 _pos, _vel; int _dir; float _t, _next; bool _armed; int _stage;
            public bool done;
            public Vector2 At { get => _pos; set { _pos = value; _armed = true; } }
            public string Id => _u.id;

            public void Start(UtensilData u, Player p)
            {
                if (_go == null)
                {
                    _go = new GameObject("gadget");
                    if (root) _go.transform.SetParent(root, false);
                    var child = new GameObject("sprite"); child.transform.SetParent(_go.transform, false);
                    _sr = child.AddComponent<SpriteRenderer>(); _sr.sharedMaterial = material; _sr.sortingOrder = 15;
                    _fx = new SpriteFx(_sr);
                }
                _u = u; _dir = p.facing; _t = 0f; _next = 0f; done = false; _armed = false; _stage = 0;
                _pos = p.body.pos + new Vector2(_dir * 0.7f, 0.7f);
                _vel = new Vector2(_dir * 6f, 4.5f);
                if (u.id == "tureen") _vel.x = _dir * 2f;      // soup is for oneself: it stays within reach
                else if (GameSettings.AutoAim)
                {
                    // the throw lands at the feet of the nearest enemy ahead, when it is within a throw's reach
                    float best = 8f;
                    foreach (var e in Combat.Enemies)
                    {
                        float dx = (e.body.pos.x - _pos.x) * _dir;
                        if (e.dead || dx < 0.6f || dx > best || Mathf.Abs(e.body.pos.y - p.body.pos.y) > 1.2f) continue;
                        best = dx; _vel.x = _dir * Mathf.Clamp(dx / 0.42f, 3f, 17f);      // the arc lasts about 0.42 s
                    }
                }
                _sr.sprite = Content.Spr("gadget_" + u.id) ?? u.icon;
                _fx.baseScale = 1f; _fx.facing = _dir; _fx.alpha = 1f; _fx.tint = Color.white; _fx.hold = _fx.squash = Vector2.one; _fx.offset = Vector2.zero;
                _go.SetActive(true);
                Sfx.I?.Play("swing", 0.6f, 1.2f);
                p.fx.Squash(1.1f, 0.92f);
            }

            public void StartAt(UtensilData u, Vector2 at, int dir, int bites)
            {
                if (_go == null)
                {
                    _go = new GameObject("gadget");
                    if (root) _go.transform.SetParent(root, false);
                    var child = new GameObject("sprite"); child.transform.SetParent(_go.transform, false);
                    _sr = child.AddComponent<SpriteRenderer>(); _sr.sharedMaterial = material; _sr.sortingOrder = 15;
                    _fx = new SpriteFx(_sr);
                }
                _u = u; _dir = dir; _t = 0f; _next = 0f; done = false; _stage = 0; _bites = bites; _biteT = 0f;
                var s = Arena.I.SurfaceBelow(at.x, at.y + 0.5f); _pos = new Vector2(at.x, s != null ? s.Top : at.y); _vel = Vector2.zero; _armed = true;
                _sr.sprite = Content.Spr("gadget_" + u.id) ?? Content.Spr("gadget_dough_ball"); _sr.transform.localRotation = Quaternion.identity;
                _fx.baseScale = 1f; _fx.facing = _dir; _fx.alpha = 1f; _fx.tint = Color.white; _fx.hold = Vector2.one; _fx.squash = Vector2.one; _fx.offset = Vector2.zero;
                _go.SetActive(true); _go.transform.position = _pos; _fx.Squash(1.3f, 0.7f);
                Fx.I?.Spawn("vfx_pop-cloud", _pos + new Vector2(0f, 0.4f), 0f, 0.6f, 1, Fx.CloudOrder); Sfx.I?.Play("pop", 0.6f, 1.3f, x: _pos.x);
            }
            int _bites; float _biteT;

            public void Hide() { if (_go) _go.SetActive(false); if (_wall != null) { Arena.I?.Remove(_wall); _wall = null; } }

            /// <summary>Flies in a short arc, lands, then does its work where it stands.</summary>
            public void Tick(float dt)
            {
                _t += dt;
                if (!_armed)
                {
                    _vel.y -= 30f * dt;
                    var from = _pos;
                    _pos += _vel * dt;
                    if (Arena.I.Blocked(_pos + new Vector2(_dir * 0.25f, 0.3f))) { _pos.x = from.x; _vel.x = 0f; }
                    var s = Arena.I.SurfaceBelow(_pos.x, from.y + 0.05f);
                    if (s != null && _pos.y <= s.Top && _vel.y < 0f)
                    {
                        _pos.y = s.Top; _armed = true; _t = 0f;
                        _fx.Squash(1.35f, 0.65f);
                        Sfx.I?.Play("land", 0.6f, 1.3f, x: _pos.x);
                        Fx.I?.Spawn("vfx_dust", _pos, 0, 0.7f, _dir, 18);
                        DishEffects.UtensilUsed(_pos);
                    }
                    if (_t > 3f) done = true;
                }
                else Work();
                _go.transform.position = _pos;
                _fx.Tick();
            }

            Vector2 Mid => _pos + new Vector2(0f, 0.5f);

            void Work()
            {
                switch (_u.id)
                {
                    case "mousetrap": Mousetrap(); break;
                    case "pressure_cooker": PressureCooker(); break;
                    case "toaster": Toaster(); break;
                    case "flour_bag": FlourBag(); break;
                    case "gong": Gong(); break;
                    case "mixer": Mixer(); break;
                    case "freezer_box": FreezerBox(); break;
                    case "skewers": Skewers(); break;
                    case "mustard_jar": MustardJar(); break;
                    case "kitchen_timer": KitchenTimer(); break;
                    case "jam_bomb": JamBomb(); break;
                    case "popcorn": Popcorn(); break;
                    case "dough_ball": DoughBall(); break;
                    case "kolobok": Kolobok(); break;
                    case "barrel": Barrel(); break;
                    case "cheese": Cheese(); break;
                    case "fan": Fan(); break;
                    case "tureen": Tureen(); break;
                    case "meat_grinder": Grinder(); break;
                    case "tray_wall": TrayWall(); break;
                    default: done = true; break;
                }
            }

            void Mousetrap()
            {
                if (_stage == 1) { if (_t > _u.time + 0.2f) done = true; return; }
                if (_t > 12f) { done = true; return; }
                foreach (var e in Combat.Enemies)
                {
                    if (e.dead || !e.Targetable || !new Rect(_pos.x - 0.5f, _pos.y - 0.1f, 1f, 0.7f).Overlaps(e.Hurtbox)) continue;
                    _stage = 1; _t = 0f;
                    _sr.sprite = Content.Spr("gadget_mousetrap_shut") ?? _sr.sprite;
                    _fx.Squash(0.7f, 1.5f);
                    Sfx.I?.Play("trap_snap", 1f, x: _pos.x);
                    Fx.I?.Shake(0.2f, Vector2.down); TimeManager.I?.HitStop(4);
                    e.TakeHit(new HitInfo { team = Team.Player, damage = _u.damage, point = Mid, dir = e.Center.x >= _pos.x ? 1 : -1, knockDistance = 0.02f, knockTime = 0.05f, stun = _u.time, stunsHeavy = true, power = 2, hitstopFrames = 4, source = "utensil" });
                    if (!e.dead) e.StunFor(_u.time);
                    return;
                }
            }

            void PressureCooker()
            {
                float k = Mathf.Clamp01(_t / _u.time);
                _fx.hold = Vector2.one * (1f + 0.3f * k);
                _fx.offset = new Vector2(Mathf.Sin(_t * 90f) * 0.05f * k, 0f);
                if (_stage == 0) { _stage = 1; Sfx.I?.Play("cooker_whistle", 0.8f, x: _pos.x); }
                if (_t >= _next) { _next = _t + 0.12f; Fx.I?.Spawn("vfx_dust", _pos + new Vector2(Random.Range(-0.2f, 0.2f), 0.9f), 0, 0.5f, 1, 42); }
                if (_t < _u.time) return;
                done = true; _fx.hold = Vector2.one; _fx.offset = Vector2.zero;
                Fx.I?.Spawn("vfx_pop-cloud", Mid, 0, 1.9f, 1, Fx.CloudOrder);
                for (int i = 0; i < 5; i++) Fx.I?.Spawn("vfx_impact", Mid + Random.insideUnitCircle * 1.3f, Random.Range(0f, 360f), 0.9f, 1, 45);
                Fx.I?.Shake(0.8f, Vector2.up); Fx.I?.Rumble(0.6f, 0.9f, 0.2f);
                Sfx.I?.Play("cooker_boom", 1f, x: _pos.x);
                TimeManager.I?.HitStop(6);
                Blast(Mid, 2.8f, _u.damage, 0.8f, 2);
            }

            // a vortex: drags everyone in and knocks them about while it spins
            void Mixer()
            {
                if (_stage == 0) { _stage = 1; Sfx.I?.Play("whisk", 0.9f, 0.7f, x: _pos.x); }
                _fx.offset = new Vector2(Mathf.Sin(_t * 60f) * 0.06f, 0f);
                foreach (var e in Combat.Enemies) if (!e.dead && e.Targetable && !e.IsBoss && Mathf.Abs(e.Center.x - _pos.x) < 4.5f && Mathf.Abs(e.Center.y - Mid.y) < 2f) e.body.pos.x = Mathf.MoveTowards(e.body.pos.x, _pos.x, (e.data.weight == Weight.Heavy ? 1.2f : 3.4f) * GameTime.Delta);
                if (_t >= _next) { _next = _t + 0.3f; Blast(Mid, 1.3f, _u.damage, 0.2f, 0, null, 0.1f); var f = Fx.I?.Spawn("vfx_dust", _pos + new Vector2(Random.Range(-1.6f, 1.6f), 0.4f), 0f, 1f, Random.value < 0.5f ? 1 : -1, 42); if (f != null) f.velocity = new Vector2((_pos.x - f.go.transform.position.x) * 3f, 1f); }
                if (_t >= _u.time) { done = true; _fx.offset = Vector2.zero; Fx.I?.Spawn("vfx_pop-cloud", Mid, 0f, 0.7f, 1, Fx.CloudOrder); }
            }

            void FreezerBox()
            {
                if (_stage == 0) { _stage = 1; Sfx.I?.Play("frost_breath", 0.8f, x: _pos.x); }
                if (_t >= _next) { _next = _t + 0.5f; Blast(Mid, 2.8f, 0f, 0f, 0, e => e.status.Chill(_u.damage)); Fx.I?.Spawn("vfx_frost-dust", Mid + Random.insideUnitCircle * 1.6f, 0f, 1.1f, 1, 24); }
                if (_t >= _u.time) { done = true; Fx.I?.Spawn("vfx_ice", Mid, 0f, 1f, 1, 24); Sfx.I?.Play("shatter", 0.5f, x: _pos.x); }
            }

            // a palisade: whoever runs through it is pricked again and again
            void Skewers()
            {
                if (_t >= _next) { _next = _t + 0.45f; foreach (var e in Combat.Enemies.ToArray()) if (!e.dead && e.Targetable && new Rect(_pos.x - 1.1f, _pos.y, 2.2f, 1f).Overlaps(e.Hurtbox)) { e.TakeHit(new HitInfo { team = Team.Player, damage = _u.damage, point = e.Center, dir = e.Center.x >= _pos.x ? 1 : -1, knockDistance = 0.35f, knockTime = 0.1f, stun = 0.2f, hitstopFrames = 1, source = "utensil" }); _fx.Squash(1.1f, 0.9f); Sfx.I?.Play("cleaver_hit", 0.4f, 1.3f, x: _pos.x); } }
                if (_t >= _u.time) { done = true; Fx.I?.Spawn("vfx_pop-cloud", Mid, 0f, 0.7f, 1, Fx.CloudOrder); }
            }

            void MustardJar()
            {
                done = true; Patch.Put(Patch.Kind.Fire, _pos, 3.4f, _u.time, 8f); Blast(Mid, 2.2f, _u.damage, 0.4f, 1, e => e.status.Burn(8f, 3f));
                for (int i = -1; i <= 1; i++) Fx.I?.Spawn("vfx_impact", Mid + new Vector2(i * 0.9f, 0f), 0f, 1f, 1, 45);
                Sfx.I?.Play("jar_break", 1f, x: _pos.x); Sfx.I?.Play("fire_land", 0.8f, x: _pos.x); Fx.I?.Shake(0.4f, Vector2.up); TimeManager.I?.HitStop(4);
            }

            void KitchenTimer()
            {
                if ((int)(_t * 4f) != (int)((_t - GameTime.Delta) * 4f)) { Sfx.I?.Play("ui_move", 0.4f, (int)(_t * 4f) % 2 == 0 ? 1f : 1.2f); _fx.Squash(1.06f, 0.95f); }
                foreach (var e in Combat.Enemies) if (!e.dead && Mathf.Abs(e.Center.x - _pos.x) < 4f && Mathf.Abs(e.Center.y - Mid.y) < 2.6f) e.status.Slow(0.2f, 0.45f);
                if (_t >= _u.time) { done = true; Sfx.I?.Play("counter_ready", 0.8f, 1.2f); Fx.I?.Spawn("vfx_pop-cloud", Mid, 0f, 0.6f, 1, Fx.CloudOrder); }
            }

            void JamBomb()
            {
                done = true; Patch.Put(Patch.Kind.Jam, _pos, 5f, _u.time); Blast(Mid, 2.4f, _u.damage, 0.4f, 1);
                Fx.I?.Spawn("vfx_jam-splash", Mid, 0f, 2.2f, 1, 42); Sfx.I?.Play("jar_break", 1f, x: _pos.x); Fx.I?.Shake(0.3f, Vector2.up); TimeManager.I?.HitStop(3);
            }

            // a pan of corn over a burner: grains jump out on every side
            void Popcorn()
            {
                if (_t >= _u.time) { Vanish(); return; }
                _fx.offset = new Vector2(Mathf.Sin(_t * 70f) * 0.03f, 0f); if (_t < _next) return; _next = _t + 0.16f;
                _fx.Squash(1.1f, 0.9f); Sfx.I?.Play("pop", 0.4f, Random.Range(1.3f, 1.8f), x: _pos.x);
                var grain = Projectile.Shoot(Mid + new Vector2(0f, 0.4f), Quaternion.Euler(0f, 0f, Random.Range(-70f, 70f)) * new Vector2(Random.value < 0.5f ? -11f : 11f, 2f), _u.damage, Content.Spr("popcorn_grain"), 0.7f);
                if (DishEffects.Has("sh_pop_caramel")) grain.onHit = e => e.status.Caramelize(2f);
                if (DishEffects.Has("sh_pop_follow") && Combat.Player) _pos.x = Mathf.MoveTowards(_pos.x, Combat.Player.body.pos.x, 4f * 0.16f);      // it trots after Tim
            }

            // rolls along the floor until a wall and grows as it goes
            void DoughBall()
            {
                float dt = GameTime.Delta; if (_stage == 0) { _stage = 1; _hit.Clear(); Sfx.I?.Play("pin_roll", 0.8f, 0.8f, x: _pos.x); }
                _pos.x += _dir * 8.5f * dt; float k = 1f + Mathf.Min(0.9f, _t * 0.6f); _fx.hold = Vector2.one * k; if (_go) _sr.transform.Rotate(0f, 0f, -_dir * 420f * dt);
                var s = Arena.I.SurfaceBelow(_pos.x, _pos.y + 0.4f); if (s == null) { _vel.y -= 30f * dt; _pos.y += _vel.y * dt; } else if (s.Top < _pos.y - 0.05f) { _vel.y -= 30f * dt; _pos.y = Mathf.Max(s.Top, _pos.y + _vel.y * dt); } else { _pos.y = s.Top; _vel.y = 0f; }
                foreach (var e in Combat.Enemies.ToArray())
                    if (!e.dead && e.Targetable && !_hit.Contains(e) && new Rect(_pos.x - 0.6f * k, _pos.y, 1.2f * k, 1.1f * k).Overlaps(e.Hurtbox)) { _hit.Add(e); e.TakeHit(new HitInfo { team = Team.Player, damage = _u.damage * k, point = e.Center, dir = _dir, knockDistance = 1.6f, knockTime = 0.25f, stun = 0.8f, stunsHeavy = true, power = 2, bowls = true, hitstopFrames = 4, source = "utensil" }); Sfx.I?.Play("pin_hit", 0.8f, x: _pos.x); }
                if (Arena.I.Blocked(_pos + new Vector2(_dir * 0.7f, 0.5f)) || _t > _u.time) { _sr.transform.localRotation = Quaternion.identity; _fx.hold = Vector2.one; Vanish(); Patch.Put(Patch.Kind.Dough, _pos, 2.6f, 4f); }
            }

            // rolls to the nearest beast; beasts near it lose Tim and turn to it; three bites (or shots, with rusks) and it is eaten
            void Kolobok()
            {
                float dt = GameTime.Delta; Enemy near = null; float bd = 99f;
                foreach (var e in Combat.Enemies) if (!e.dead && e.Targetable && !e.IsBoss && Mathf.Abs(e.Center.y - Mid.y) < 2.5f) { float d = Mathf.Abs(e.Center.x - _pos.x); if (d < bd) { bd = d; near = e; } }
                if (near && bd > 0.9f)
                {
                    _dir = near.Center.x >= _pos.x ? 1 : -1; float nx = _pos.x + _dir * 3f * dt;
                    if (!Arena.I.Blocked(new Vector2(nx + _dir * 0.4f, _pos.y + 0.4f))) _pos.x = nx;
                    _sr.transform.Rotate(0f, 0f, -_dir * 300f * dt);
                }
                var s = Arena.I.SurfaceBelow(_pos.x, _pos.y + 0.4f); if (s == null) { _vel.y -= 30f * dt; _pos.y += _vel.y * dt; } else if (s.Top < _pos.y - 0.05f) { _vel.y -= 30f * dt; _pos.y = Mathf.Max(s.Top, _pos.y + _vel.y * dt); } else { _pos.y = s.Top; _vel.y = 0f; }
                bool bitten = false; var me = new Rect(_pos.x - 0.4f, _pos.y, 0.8f, 0.8f);
                foreach (var e in Combat.Enemies)
                {
                    if (e.dead || e.IsBoss || !e.Targetable || Mathf.Abs(e.Center.x - _pos.x) > 6f || Mathf.Abs(e.Center.y - Mid.y) > 2.5f) continue;
                    e.status.Blinded(0.3f); if (Mathf.Abs(e.Center.x - _pos.x) > 0.8f && !e.InWindup) e.body.pos.x = Mathf.MoveTowards(e.body.pos.x, _pos.x, 2.6f * dt);
                    bitten |= e.Hurtbox.Overlaps(me);
                }
                // rusks: the beasts' shots turn to the bun and are caught by it
                if (DishEffects.Has("rusks")) foreach (var p in Projectile.Active) if (p.team == Team.Enemy) { var to = Mid - p.pos; if (to.sqrMagnitude < 0.5f) { p.Absorb(); bitten = true; } else if (to.sqrMagnitude < DishEffects.RuskReach * DishEffects.RuskReach) p.vel = Vector3.RotateTowards(p.vel, to.normalized * p.vel.magnitude, 6f * dt, 0f); }
                // fish pie: a wet beast it bumps into slides off it hard; okroshka: a bun that rolls through a cloud swells and goes off
                if (DishEffects.Has("fish_pie")) foreach (var e in Combat.Enemies.ToArray()) if (!e.dead && e.status.Wet && !e.IsBoss && e.Hurtbox.Overlaps(me) && DishEffects.Once("pie" + e.GetInstanceID(), 1f)) e.Push(e.Center.x >= _pos.x ? 1 : -1, 3.2f);
                if (DishEffects.Has("okroshka") && Patch.Active.Any(c => c.kind == Patch.Kind.Ferment && Mathf.Abs(c.pos.x - _pos.x) < c.width * 0.5f && Mathf.Abs(c.pos.y - _pos.y) < 1f)) { Patch.Burst(null, Mid, 1.6f); _bites = 0; }
                if (bitten && _t >= _biteT) { _biteT = _t + 0.7f; _bites--; _fx.Squash(0.8f, 1.15f); Sfx.I?.Play("snack_munch", 0.5f, 1.3f, x: _pos.x); Fx.I?.Spawn("vfx_crumbs", Mid, 0f, 0.8f, 1, 42); }
                if (_bites <= 0 || _t >= _u.time) { _sr.transform.localRotation = Quaternion.identity; Vanish(); DishEffects.BunGone(Mid); }
            }

            // the king's barrel: stands where Tim ate until a swing sends it rolling; it leaves clouds and goes off in a cascade
            void Barrel()
            {
                float dt = GameTime.Delta;
                if (_stage == 0) { if (_t >= _u.time) Vanish(); return; }
                _pos.x += _dir * 7.5f * dt; _sr.transform.Rotate(0f, 0f, -_dir * 380f * dt);
                if (_t >= _next) { _next = _t + 0.22f; Patch.Put(Patch.Kind.Ferment, _pos, 2.4f, 1.6f, 1.2f); }
                if (Arena.I.Blocked(_pos + new Vector2(_dir * 0.6f, 0.4f)) || _t > 1.3f) { _sr.transform.localRotation = Quaternion.identity; for (int i = -1; i <= 1; i++) Patch.Burst(null, _pos + new Vector2(i * 1.6f, 0.5f), 1.4f); Vanish(); }
            }
            public bool Idle => _u && _u.id == "barrel" && _stage == 0;
            public Vector2 Pos => _pos;
            public void Kick(int dir) { _stage = 1; _dir = dir; _t = 0f; _next = 0f; Sfx.I?.Play("pin_roll", 0.8f, 0.7f, x: _pos.x); }

            // beasts leave Tim and go to the smell
            void Cheese()
            {
                foreach (var e in Combat.Enemies)
                {
                    if (e.dead || e.IsBoss || !e.Targetable || e.Stunned || Mathf.Abs(e.Center.x - _pos.x) > 8f || Mathf.Abs(e.Center.y - Mid.y) > 2.5f) continue;
                    e.status.Blinded(0.3f); if (Mathf.Abs(e.Center.x - _pos.x) > 0.8f && !e.InWindup) e.body.pos.x = Mathf.MoveTowards(e.body.pos.x, _pos.x, 2.6f * GameTime.Delta);
                }
                if (_t >= _next) { _next = _t + 0.6f; Fx.I?.Spawn("vfx_bubbles", Mid, 0f, 0.8f, 1, 24); } if (_t >= _u.time) Vanish();
            }

            void Fan()
            {
                if (_stage == 0) { _stage = 1; Sfx.I?.Play("frost_breath", 0.7f, 0.7f, x: _pos.x); } _fx.offset = new Vector2(Mathf.Sin(_t * 50f) * 0.03f, 0f);
                foreach (var e in Combat.Enemies) if (!e.dead && e.Targetable && !e.IsBoss && (e.Center.x - _pos.x) * _dir is > 0f and < 7f && Mathf.Abs(e.Center.y - Mid.y) < 1.6f) Arena.I.Move(e.body, new Vector2(_dir * (e.data.weight == Weight.Heavy ? 2.4f : 6f) * GameTime.Delta, 0f));
                if (_t >= _next) { _next = _t + 0.12f; Projectile.HitByPlayer(new Rect(_dir > 0 ? _pos.x : _pos.x - 6f, _pos.y, 6f, 1.6f), _dir); var f = Fx.I?.Spawn("vfx_dust", _pos + new Vector2(_dir * 0.7f, Random.Range(0.2f, 1.2f)), 0f, 0.8f, _dir, 24); if (f != null) { f.velocity = new Vector2(_dir * 12f, 0f); f.life = 0.45f; } }
                if (_t >= _u.time) Vanish();
            }

            // a tureen of soup: whoever stands by it mends
            void Tureen()
            {
                var tim = Combat.Player; if (_t >= _next) { _next = _t + 0.5f; Fx.I?.Spawn("vfx_steam", Mid + new Vector2(0f, 0.4f), 0f, 1f, 1, Fx.CloudOrder); if (tim && tim.state != Player.State.Dead && Mathf.Abs(tim.body.pos.x - _pos.x) < 3.2f && Mathf.Abs(tim.body.pos.y - _pos.y) < 1.5f && tim.hp < tim.MaxHp) { tim.hp = Mathf.Min(tim.MaxHp, tim.hp + _u.damage); Sfx.I?.Play("snack_done", 0.4f, 1.3f); } }
                if (_t >= _u.time) Vanish();
            }

            void Grinder()
            {
                if (_t >= _next) { _next = _t + 0.2f; _fx.Squash(1.08f, 0.94f); Sfx.I?.Play("whisk", 0.35f, 0.6f, x: _pos.x); foreach (var e in Combat.Enemies.ToArray()) if (!e.dead && e.Targetable && new Rect(_dir > 0 ? _pos.x : _pos.x - 1.8f, _pos.y, 1.8f, 1.6f).Overlaps(e.Hurtbox)) { e.TakeHit(new HitInfo { team = Team.Player, damage = _u.damage, point = e.Center, dir = -_dir, knockDistance = 0.08f, knockTime = 0.06f, stun = 0.15f, hitstopFrames = 1, source = "utensil" }); DishEffects.Ground(e, Mid, _dir); } }
                if (_t >= _u.time) Vanish();
            }

            // a tray stood on its edge: nobody and nothing passes
            void TrayWall()
            {
                if (_wall == null) { _wall = Arena.I.Add(new Rect(_pos.x - 0.15f, _pos.y, 0.3f, 1.9f), false, false, "tray"); Sfx.I?.Play("gong", 0.5f, 1.4f, x: _pos.x); Blast(Mid, 1.2f, _u.damage, 0.4f, 1); }
                if (_t >= _u.time) { Arena.I.Remove(_wall); _wall = null; Vanish(); }
            }
            Solid _wall; readonly HashSet<Enemy> _hit = new();
            void Vanish() { done = true; _fx.offset = Vector2.zero; Fx.I?.Spawn("vfx_pop-cloud", Mid, 0f, 0.7f, 1, Fx.CloudOrder); Sfx.I?.Play("pop", 0.5f, x: _pos.x); }

            void FlourBag()
            {
                done = true;
                Patch.Put(Patch.Kind.Flour, _pos, 4.4f, _u.time);
                Fx.I?.Spawn("vfx_pop-cloud", Mid, 0, 1.4f, 1, Fx.CloudOrder);
                Sfx.I?.Play("flour_poof", 0.9f, x: _pos.x); Fx.I?.Shake(0.15f, Vector2.up);
                Blast(Mid, 2.2f, 0f, 0f, 0, e => e.Lose());
            }

            void Gong()
            {
                if (_stage == 0)
                {
                    _stage = 1;
                    Sfx.I?.Play("gong", 1f, x: _pos.x); Fx.I?.Shake(0.5f, Vector2.right); Fx.I?.Rumble(0.5f, 0.7f, 0.25f); TimeManager.I?.HitStop(5);
                    Fx.I?.Spawn("vfx_gong", Mid, 0, 2.6f, 1, 42);
                    Blast(Mid, 3f, _u.damage, _u.time, 2, e => e.StunFor(_u.time), 0.3f);
                }
                _fx.offset = new Vector2(Mathf.Sin(_t * 80f) * 0.07f * Mathf.Max(0f, 1f - _t * 1.4f), 0f);
                if (_t > 0.9f) { done = true; _fx.offset = Vector2.zero; Fx.I?.Spawn("vfx_pop-cloud", Mid, 0, 0.6f, 1, Fx.CloudOrder); }
            }

            void Toaster()
            {
                if (_t >= _u.time) { done = true; Fx.I?.Spawn("vfx_pop-cloud", Mid, 0, 0.6f, 1, Fx.CloudOrder); Sfx.I?.Play("pop", 0.5f, x: _pos.x); return; }
                if (_t < _next) return;
                Enemy best = null; float bd = 9f;
                foreach (var e in Combat.Enemies) { if (e.dead || !e.Targetable) continue; float d = Vector2.Distance(e.Center, Mid); if (d < bd && Mathf.Abs(e.Center.y - Mid.y) < 3.2f) { bd = d; best = e; } }
                if (!best) { _next = _t + 0.1f; return; }
                _next = _t + 0.55f;
                _dir = best.Center.x >= _pos.x ? 1 : -1; _fx.facing = _dir;
                _fx.Squash(1.2f, 0.75f);
                Sfx.I?.Play("toaster", 0.7f, x: _pos.x);
                var toast = Projectile.Shoot(Mid + new Vector2(0f, 0.35f), (best.Center - Mid - new Vector2(0f, 0.35f)).normalized * 15f, _u.damage, Content.Spr("toast"), 0.8f);
                toast.onHit = DishEffects.Toasted;
            }
        }
    }
}
