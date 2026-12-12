using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>What every dish does. Tim, the gadgets and the statuses call these hooks; each hook asks which dishes of the run
    /// care. The numbers come from the dish asset times the dish's power (rarity and second helpings).</summary>
    public static class DishEffects
    {
        static RunSave Run => Game.Run;
        static float _hotUntil = -99f, _wasabiUntil = -99f, _syrupT, _tomUntil = -99f, _kefirUntil = -99f, _frappeUntil = -99f, _waveT; static int _kills, _bursts, _freezes;
        static readonly Dictionary<string, float> _next = new();   // internal cooldowns, game time

        public static void Reset() { _next.Clear(); _hotUntil = _wasabiUntil = -99f; _tomUntil = _kefirUntil = _frappeUntil = -99f; _syrupT = _waveT = 0f; _kills = _bursts = _freezes = 0; _rolled.Clear(); _firePt = new Vector2(-999f, 0f); }

        public static bool Has(string id) => Run != null && Run.Dish(id) != null;

        /// <summary>First number of the dish at its power, 0 when it is not cooked.</summary>
        static float A(string id) { var d = Run?.Dish(id); return d == null ? 0f : Content.Dish(id).a * Cookbook.Power(d); }
        static float B(string id) => Content.Dish(id).b;
        static bool Ready(string key, float cooldown)
        {
            if (_next.TryGetValue(key, out float t) && GameTime.Now < t && t - GameTime.Now < 60f) return false;
            _next[key] = GameTime.Now + cooldown;
            return true;
        }

        static bool On(float until) => GameTime.Now < until && until - GameTime.Now < 60f;      // a moment left from another run is in the far future
        static void Heal(float n) { var t = Combat.Player; if (t && t.state != Player.State.Dead) t.hp = Mathf.Min(t.MaxHp, t.hp + n); }
        static void Proc(string id) { if (CombatLog.Enabled) CombatLog.Add("dish", id); }

        // ------------------------------------------------------------------ damage
        /// <summary>Damage of one blow of Tim's on this enemy.</summary>
        public static float DamageTo(Enemy e, float dmg)
        {
            if (Run == null) return dmg;
            float m = 1f;
            if (e.status.Burning && Has("fiery_wings")) m += A("fiery_wings") / 100f;
            m += 0.05f * Game.Meta.Upgrade("whetstone");
            if (Has("tikka")) { int n = 0; foreach (var o in Combat.Enemies) if (!o.dead && !o.asleep && o.status.Burning) n++; m += Mathf.Min(n, 5) * A("tikka") / 100f; }
            if (GameTime.Now < _wasabiUntil && _wasabiUntil - GameTime.Now < 60f) m += A("wasabi") / 100f;
            if (GameTime.Now < _hotUntil && _hotUntil - GameTime.Now < 60f) m += B("kharcho") / 100f;
            return dmg * m;
        }

        public static float DamageTaken(float dmg, object source = null)
        {
            if (Run == null) return dmg;
            if (Has("eskimo") && source is Enemy e && e.status.Chilled) { dmg *= 1f - Mathf.Min(0.6f, A("eskimo") / 100f); Proc("eskimo"); }
            return Run.curse > 0 ? dmg * 2f : dmg;
        }

        // ------------------------------------------------------------------ Strike
        public static void SwingHit(Player p, AttackData a, Enemy e, HitResult r)
        {
            if (Run == null || e == null || r == HitResult.Killed || e.IsBoss && e.Bounced) return;      // a shut door does not burn
            if (a.power >= 1 && Has("pepper_steak")) { e.status.Burn(A("pepper_steak"), 3f); Proc("pepper_steak"); }
            if (Has("sauerkraut")) { e.status.AddFerment(a.power >= 1 ? 2 : 1, A("sauerkraut") / 10f); Proc("sauerkraut"); }
            if (Has("fish_slap")) { e.status.Wetten(A("fish_slap")); Proc("fish_slap"); }
            if (Has("seaweed") && e.status.Wet) { e.status.Slow(A("seaweed"), 0.5f); Proc("seaweed"); }
            if (Has("frost_strike")) { e.status.Chill(A("frost_strike") * (a.power >= 1 ? 2f : 1f)); Proc("frost_strike"); }
            if (a.power >= 1 && Has("aspic") && e.status.Chilled) { e.status.Chill(Status.FrostMax * 2f); Proc("aspic"); }
            if (a.power >= 1 && Has("stinky_tofu")) { Patch.Put(Patch.Kind.Ferment, e.body.pos, 2.6f, 1.6f, A("stinky_tofu") / 10f); Proc("stinky_tofu"); }
            if (GameTime.Now < _wasabiUntil && _wasabiUntil - GameTime.Now < 60f) { _wasabiUntil = -99f; e.status.Burn(B("wasabi"), 3f); Proc("wasabi"); }
            if (On(_kefirUntil)) e.status.AddFerment(1, A("kefir") / 10f);
            if (On(_frappeUntil)) e.status.Chill(A("frappe"));
            if (a.power >= 1 && Has("shashlik") && e.status.Burning && Ready("shashlik", 0.4f))
            {
                // sparks off the skewer: the fire goes round
                Proc("shashlik"); var at = e.Center; var f = Fx.I?.Spawn("vfx_flame", at, 0f, 2f, 1, 42); if (f != null) { f.life = 0.4f; f.fadeFrom = 0.2f; }
                Utensils.Blast(at, 2.6f, A("shashlik"), 0.2f, 0, o => o.status.Burn(6f, 3f), 0.5f);
            }
            if (a.power >= 1 && Has("gingerbread") && e.status.Sticky) { Proc("gingerbread"); e.Scald(A("gingerbread")); Heal(B("gingerbread")); Fx.I?.Spawn("vfx_crumbs", e.Center, 0f, 1.2f, 1, 42); if (e.dead) return; }
            if (a.power >= 1 && Has("natto") && e.status.Ferment > 0)
            {
                Enemy to = null; float bd = 25f; foreach (var o in Combat.Enemies) if (o != e && !o.dead && o.Targetable && (o.Center - e.Center).sqrMagnitude < bd) { bd = (o.Center - e.Center).sqrMagnitude; to = o; }
                if (to) { to.status.AddFerment(e.status.Ferment, A("natto") / 10f); if (!to.IsBoss) to.Push(e.Center.x >= to.Center.x ? 1 : -1, 1.2f); Proc("natto"); }
            }
            if (a.power >= 1 && Has("icicle_candy") && Ready("icicle_candy", 0.5f))
            {
                Proc("icicle_candy"); var s = Projectile.Shoot(p.Center + new Vector2(p.facing * 0.8f, 0.2f), new Vector2(p.facing * 18f, 0f), A("icicle_candy"), Content.Spr("icicle_small"), 0.9f); s.onHit = o => o.status.Chill(B("icicle_candy"));
                Sfx.I?.Play("shatter", 0.4f, 1.5f);
            }
            if (Has("glazed_chili") && e.status.Burning && e.status.Sticky && Ready("glazed_chili", 0.8f)) { Proc("glazed_chili"); var at = e.Center; Fx.I?.Spawn("vfx_jam-splash", at, 0f, 1.6f, 1, 42); Sfx.I?.Play("fire_land", 0.7f, 1.2f, x: at.x); Utensils.Blast(at, 2.6f, A("glazed_chili"), 0.2f, 0, o => { o.status.Caramelize(3f); o.status.Burn(5f, 2f); }, 0.5f); }
            if (a.power >= 1 && Has("caramel_apple")) { e.status.Caramelize(A("caramel_apple"), 0.5f); Proc("caramel_apple"); }
        }

        // ------------------------------------------------------------------ Special
        /// <summary>The weapon's special move went off (the Bong was raised, the cleaver thrown…).</summary>
        public static void Special(Player p)
        {
            if (Run == null) return;
            if (Has("adjika") && Ready("adjika", 1.6f))
            {
                Proc("adjika");
                var r = new Rect(p.facing > 0 ? p.body.pos.x : p.body.pos.x - B("adjika"), p.body.pos.y, B("adjika"), 1.9f);
                for (int i = 0; i < 3; i++)
                {
                    var f = Fx.I?.Spawn("vfx_flame", new Vector2(p.body.pos.x + p.facing * (0.8f + i * 0.75f), p.body.pos.y + 0.5f), 0f, 1.1f + 0.35f * i, p.facing, 42);
                    if (f != null) { f.life = 0.35f + 0.07f * i; f.fadeFrom = 0.22f; f.velocity = new Vector2(p.facing * 2.5f, 0.4f); }
                }
                Sfx.I?.Play("fire_breath", 0.8f);
                Hit(r, 6f, p, e => e.status.Burn(A("adjika"), 3f));
            }
            if (Has("kvass") && Ready("kvass", 1.6f))
            {
                Proc("kvass");
                Patch.Put(Patch.Kind.Ferment, Feet(p) + new Vector2(p.facing * 1.6f, 0f), 2.8f, 1.7f, A("kvass") / 10f);
                Sfx.I?.Play("bubble", 0.7f, 0.8f);
            }
            if (Has("broth_wave") && Ready("broth_wave", 1.6f))
            {
                Proc("broth_wave"); var r = new Rect(p.facing > 0 ? p.body.pos.x : p.body.pos.x - B("broth_wave"), p.body.pos.y, B("broth_wave"), 1.8f);
                for (int i = 0; i < 4; i++) { var f = Fx.I?.Spawn("vfx_wave", Feet(p) + new Vector2(p.facing * (0.8f + i * 1.1f), 0f), 0f, 1f, p.facing, 42); if (f != null) { f.life = 0.3f + 0.08f * i; f.fadeFrom = 0.2f; f.velocity = new Vector2(p.facing * 4f, 0f); } }
                Sfx.I?.Play("splash", 0.9f, 0.9f); Hit(r, A("broth_wave"), p, e => { e.status.Wetten(4f); e.Push(p.facing, 1.8f); });
            }
            if (Has("compote") && Ready("compote", 1.6f))
            {
                Proc("compote"); var r = new Rect(p.facing > 0 ? p.body.pos.x : p.body.pos.x - 3.4f, p.body.pos.y, 3.4f, 1.9f);
                for (int i = 0; i < 3; i++) Fx.I?.Spawn("vfx_ice", p.Center + new Vector2(p.facing * (0.9f + i), 0f), 0f, 1f + 0.2f * i, p.facing, 42);
                Sfx.I?.Play("freeze", 0.9f); Hit(r, 5f, p, e => e.status.Chill(A("compote")));
            }
            if (Has("fishing_net") && Ready("fishing_net", 2f))
            {
                // everyone wet is drawn up to the pan
                bool any = false; foreach (var e in Combat.Enemies.ToArray()) if (!e.dead && e.Targetable && !e.IsBoss && e.status.Wet && (e.Center - p.Center).sqrMagnitude < 49f) { e.Push(p.Center.x >= e.Center.x ? 1 : -1, Mathf.Max(0f, Mathf.Abs(p.Center.x - e.Center.x) - 1.1f)); e.Scald(A("fishing_net")); if (!e.dead) e.StunFor(0.35f); any = true; }
                Utensils.Blast(p.Center, 2.4f, 0f, 0f, 0, o => o.status.Wetten(4f)); if (any) Sfx.I?.Play("thread", 0.8f); Proc("fishing_net");
            }
            if (Has("pickles") && Ready("pickles", 1.6f)) { Proc("pickles"); Utensils.Blast(p.Center, 3f, 0f, 0f, 0, o => o.status.AddFerment(1, A("pickles") / 10f)); Fx.I?.Spawn("vfx_jam-splash", p.Center, 0f, 1.8f, 1, 42); Sfx.I?.Play("bubble", 0.8f, 1.1f); }
            if (Has("honey_cake") && Ready("honey_cake", 3f)) { Patch.Put(Patch.Kind.Caramel, Feet(p), 4.4f, A("honey_cake")); Sfx.I?.Play("bubble", 0.7f, 0.7f); Proc("honey_cake"); }
            if (Has("lollipop") && Ready("lollipop", 6f)) { p.Sugar(A("lollipop"), B("lollipop")); Proc("lollipop"); }
        }

        /// <summary>A blow that does not come from the pan itself: light, no freeze of its own beyond a frame or two.</summary>
        static void Hit(Rect r, float damage, Player p, System.Action<Enemy> then)
        {
            for (int i = Combat.Enemies.Count - 1; i >= 0; i--)
            {
                if (i >= Combat.Enemies.Count) continue;
                var e = Combat.Enemies[i];
                if (e.dead || !e.Targetable || !r.Overlaps(e.Hurtbox)) continue;
                e.TakeHit(new HitInfo { team = Team.Player, damage = damage, point = e.Center, dir = p.facing, knockDistance = 0.3f, knockTime = 0.12f, stun = 0.2f, hitstopFrames = 2, source = p });
                if (!e.dead) then?.Invoke(e);
            }
        }

        static Vector2 Feet(Player p)
        {
            var s = Arena.I.SurfaceBelow(p.body.pos.x, p.body.pos.y + 0.1f);
            return new Vector2(p.body.pos.x, s != null ? s.Top : p.body.pos.y);
        }

        // ------------------------------------------------------------------ Roll
        static Vector2 _firePt = new(-999f, 0f);
        public static void RollTick(Player p)
        {
            if (Has("wasabi") && p.stateT < 0.02f) _wasabiUntil = GameTime.Now + 2.5f;
            if (Has("brine") || Has("popsicle"))
            {
                // once per roll for every body Tim goes through
                if (_rollId != p.RollCount) { _rollId = p.RollCount; _rolled.Clear(); }
                for (int i = Combat.Enemies.Count - 1; i >= 0; i--)
                {
                    if (i >= Combat.Enemies.Count) continue;
                    var e = Combat.Enemies[i];
                    if (e.dead || !e.Targetable || _rolled.Contains(e) || !e.Hurtbox.Overlaps(p.Hurtbox)) continue;
                    _rolled.Add(e);
                    if (Has("brine")) { e.status.AddFerment(1, A("brine") / 10f); Proc("brine"); } else { e.status.Chill(A("popsicle")); Proc("popsicle"); }
                }
            }
            bool sea = Has("sea_breeze"), jelly = Has("jelly"), cone = Has("snow_cone");
            if ((sea || jelly || cone) && _endRoll != p.RollCount && p.stateT > 0.28f)
            {
                _endRoll = p.RollCount;
                if (sea) { Proc("sea_breeze"); Utensils.Blast(p.Center, 2.6f, A("sea_breeze"), 0.1f, 0, o => { o.status.Wetten(4f); o.Push(o.Center.x >= p.Center.x ? 1 : -1, 1.2f); }); Fx.I?.Spawn("vfx_wave", Feet(p), 0f, 1.2f, p.facing, 42); Sfx.I?.Play("splash", 0.5f, 1.2f); }
                else if (cone) { Proc("snow_cone"); Utensils.Blast(p.Center, 2.6f, 0f, 0f, 0, o => o.status.Chill(A("snow_cone"))); Fx.I?.Spawn("vfx_frost-dust", p.Center, 0f, 1.2f, 1, 42); }
                else if (Ready("jelly", 3f)) { Proc("jelly"); p.Sugar(A("jelly"), 5f); }
            }
            bool fire = Has("hot_roll"), sweet = Has("taffy"), wet = Has("slippery_roll");
            if (!fire && !sweet && !wet) return;
            var at = Feet(p);
            if (Mathf.Abs(p.body.pos.y - at.y) > 0.5f || (at - _firePt).sqrMagnitude < 0.7f * 0.7f) return;
            _firePt = at;
            if (fire) { Patch.Put(Patch.Kind.Fire, at, 1.1f, B("hot_roll"), A("hot_roll")); Proc("hot_roll"); }
            else if (wet) { Patch.Put(Patch.Kind.Oil, at, 1.4f, A("slippery_roll")); Proc("slippery_roll"); }
            else { Patch.Put(Patch.Kind.Caramel, at, 1.3f, A("taffy")); Proc("taffy"); }
        }
        static int _endRoll = -1, _rollId = -1; static readonly HashSet<Enemy> _rolled = new();

        // ------------------------------------------------------------------ Snack, gadgets
        public static float SnackBonus() => (Has("kombucha") ? A("kombucha") : 0f) + (Has("donut") ? A("donut") : 0f) + (Has("sushi") ? A("sushi") : 0f) + (Has("ice_cream") ? A("ice_cream") : 0f) + (Game.Meta != null ? 10f * Game.Meta.Upgrade("tusk") : 0f) + (Game.Meta != null ? 8f * Game.Meta.Upgrade("beet_jam") : 0f);
        public static void Snack(Player p)
        {
            if (Has("kombucha")) { Patch.Put(Patch.Kind.Ferment, Feet(p), 4.2f, 1.6f, 1f); Proc("kombucha"); }
            if (Has("sushi")) { Utensils.Blast(p.Center, 3.4f, 0f, 0f, 0, e => { e.status.Wetten(5f); e.Push(e.Center.x >= p.Center.x ? 1 : -1, 1.6f); }); Fx.I?.Spawn("vfx_wave", Feet(p), 0f, 1.6f, 1, 42); Sfx.I?.Play("splash", 0.8f); Proc("sushi"); }
            if (Has("ice_cream")) { Utensils.Blast(p.Center, 3f, 0f, 0f, 0, e => e.status.Chill(Status.FrostMax)); Fx.I?.Spawn("vfx_ice", p.Center, 0f, 2f, 1, 42); Proc("ice_cream"); }
            if (Has("donut")) { p.Sugar(B("donut") * Cookbook.Power("donut"), 8f); Proc("donut"); }
            if (Has("tom_yam")) { _tomUntil = GameTime.Now + 8f; Proc("tom_yam"); }
            if (Has("kefir")) { _kefirUntil = GameTime.Now + 8f; Proc("kefir"); }
            if (Has("frappe")) { _frappeUntil = GameTime.Now + 8f; Proc("frappe"); }
            if (Has("kharcho"))
            {
                _hotUntil = GameTime.Now + Content.Dish("kharcho").c;
                Utensils.Blast(p.Center, 3f, 0f, 0f, 0, e => e.status.Burn(A("kharcho"), 3f));
                for (int i = -1; i <= 1; i++) { var f = Fx.I?.Spawn("vfx_flame", p.body.pos + new Vector2(i * 1.1f, 0.6f), 0f, 1.2f, 1, 42); if (f != null) { f.life = 0.5f; f.fadeFrom = 0.3f; f.velocity = new Vector2(i * 2.2f, 0.4f); } }
                Sfx.I?.Play("fire_breath", 0.7f, 1.1f); Proc("kharcho");
            }
        }

        public static void UtensilUsed(Vector2 at)
        {
            if (Has("pickled_utensil")) { Patch.Put(Patch.Kind.Ferment, at, 3.2f, 2f, A("pickled_utensil") / 10f); Proc("pickled_utensil"); }
            if (Has("octopus")) { foreach (var e in Combat.Enemies.ToArray()) if (!e.dead && e.Targetable && (e.Center - at).sqrMagnitude < 25f) { e.Push(at.x >= e.Center.x ? 1 : -1, Mathf.Min(A("octopus"), Mathf.Abs(at.x - e.Center.x))); e.status.Wetten(3f); } Proc("octopus"); }
            if (Has("fishballs")) { Proc("fishballs"); foreach (int s in new[] { -1, 1 }) { var f = Fx.I?.Spawn("vfx_wave", at + new Vector2(s * 1.2f, 0f), 0f, 1.2f, s, 42); if (f != null) { f.velocity = new Vector2(s * 6f, 0f); f.life = 0.5f; f.fadeFrom = 0.3f; } } Utensils.Blast(at + new Vector2(0f, 0.5f), 3.4f, A("fishballs"), 0.2f, 0, o => o.status.Wetten(5f), 0.9f); Sfx.I?.Play("splash", 0.7f, x: at.x); }
            if (Has("jam_tart")) { Patch.Put(Patch.Kind.Jam, at, 3.6f, 5f); Heal(A("jam_tart")); Proc("jam_tart"); }
            if (Has("flambe")) { Utensils.Blast(at + new Vector2(0f, 0.5f), 2.8f, 0f, 0f, 0, o => { if (o.status.Burning) { o.Scald(A("flambe")); if (!o.dead) o.status.Burn(9f, 3f); } else o.status.Burn(5f, 2f); }); Proc("flambe"); }
            if (Has("frozen_veg")) { Utensils.Blast(at + new Vector2(0f, 0.5f), 3f, 0f, 0f, 0, e => e.status.Chill(A("frozen_veg"))); Fx.I?.Spawn("vfx_ice", at + new Vector2(0f, 0.5f), 0f, 1.6f, 1, 24); Proc("frozen_veg"); }
            if (Has("mustard")) { Patch.Put(Patch.Kind.Fire, at, 3f, B("mustard"), A("mustard")); Proc("mustard"); }
            if (Has("cotton_candy")) { Utensils.Blast(at + new Vector2(0f, 0.5f), 3f, 0f, 0f, 0, e => e.status.Caramelize(A("cotton_candy"), 0.5f)); var f = Fx.I?.Spawn("vfx_caramel", at + new Vector2(0f, 0.6f), 0f, 2.4f, 1, 24); if (f != null) f.life = 0.6f; Proc("cotton_candy"); }
        }

        /// <summary>Cod-liver oil: with a wet beast about the roll comes back sooner.</summary>
        public static float RollRest() { if (!Has("fish_oil")) return 1f; foreach (var e in Combat.Enemies) if (!e.dead && !e.asleep && e.status.Wet) { Proc("fish_oil"); return 1f - Mathf.Min(0.75f, A("fish_oil") / 100f); } return 1f; }

        // ------------------------------------------------------------------ every frame, frozen, burst
        public static void Tick(Player p, float dt)
        {
            if (Run == null || dt <= 0f || p.state == Player.State.Dead) return;
            if (On(_tomUntil) && p.Grounded && Mathf.Abs(p.body.vel.x) > 1f && Ready("tom_step", 0.22f)) Patch.Put(Patch.Kind.Fire, Feet(p), 1.1f, 2.2f, A("tom_yam"));
            if (Has("jubilee_cake") && p.hp < p.MaxHp * 0.3f && Combat.Near > 0 && Ready("jubilee_cake", 30f)) { Proc("jubilee_cake"); p.Sugar(A("jubilee_cake"), 12f); Utensils.Blast(p.Center, 4f, 0f, 0f, 0, o => o.status.Caramelize(5f, 0.4f)); Fx.I?.Spawn("vfx_caramel", p.Center, 0f, 3f, 1, 42); Sfx.I?.Play("glaze_on", 1f, 0.8f); }
            if (Has("leviathan") && Combat.Near > 0)
            {
                _waveT += dt; bool wet = false; foreach (var e in Combat.Enemies) wet |= !e.dead && !e.asleep && e.status.Wet;
                if (_waveT > 8f && wet)
                {
                    _waveT = 0f; Proc("leviathan"); Sfx.I?.Play("splash", 1f, 0.6f); Fx.I?.Shake(0.6f, new Vector2(p.facing, 0f));
                    for (int i = 0; i < 7; i++) { var f = Fx.I?.Spawn("vfx_wave", Feet(p) + new Vector2((i - 3) * 2f, 0f), 0f, 1.9f, p.facing, 42); if (f != null) { f.velocity = new Vector2(p.facing * 9f, 0f); f.life = 0.7f; f.fadeFrom = 0.4f; } }
                    Utensils.Blast(p.Center, 9f, A("leviathan"), 0.5f, 1, o => { o.status.Wetten(5f); o.Push(p.facing, 2.4f); });
                }
            }
            if (!Has("syrup")) return;
            if (Combat.Near > 0 && p.Glaze <= 0f) { _syrupT += dt; if (_syrupT >= B("syrup")) { _syrupT = 0f; p.Sugar(A("syrup"), 20f); Proc("syrup"); } }
        }

        public static void Frozen(Enemy e) { if (Has("permafrost") && !_spreading && ++_freezes % 4 == 0) { Proc("permafrost"); _spreading = true; Sfx.I?.Play("freeze", 1f, 0.6f); Fx.I?.Shake(0.4f, Vector2.up); foreach (var o in Combat.Enemies.ToArray()) if (o != e && !o.dead && !o.asleep && (o.Center - e.Center).sqrMagnitude < 144f) { o.Scald(A("permafrost")); if (!o.dead) o.status.Chill(Status.FrostMax * 2f); } _spreading = false; } if (Has("sundae") && Combat.Player) { var t = Combat.Player; t.hp = Mathf.Min(t.MaxHp, t.hp + A("sundae")); Proc("sundae"); } }
        static bool _spreading;
        /// <summary>The sugar crust is broken, by a blow or by itself.</summary>
        public static void GlazeBroke(Player p) { if (!Has("marshmallow")) return; Proc("marshmallow"); Utensils.Blast(p.Center, 2.8f, A("marshmallow"), 0.3f, 0, o => o.status.Caramelize(3f), 0.8f); Fx.I?.Spawn("vfx_jam-splash", p.Center, 0f, 1.8f, 1, 42); }
        public static float FireTime => Has("chili_oil") ? 1f + A("chili_oil") / 100f : 1f;
        public static float FrozenTime => Has("crushed_ice") ? 1f + A("crushed_ice") / 100f : 1f;
        public static void Shattered(Enemy e) { if (!Has("iceberg")) return; var at = e.Center; Proc("iceberg"); foreach (var o in Combat.Enemies.ToArray()) if (o != e && !o.dead && o.Targetable && (o.Center - at).sqrMagnitude < 9f) o.TakeHit(new HitInfo { team = Team.Player, damage = A("iceberg"), point = o.Center, dir = o.Center.x >= at.x ? 1 : -1, knockDistance = 0.4f, knockTime = 0.12f, stun = 0.3f, power = 1, hitstopFrames = 2, source = "ice" }); }
        /// <summary>Steam: fire meets water on one body.</summary>
        public static void Steam(Enemy e) { if (!Has("fire_ukha") || !Ready("ukha" + e.GetInstanceID(), 1f)) return; var at = e.Center; Proc("fire_ukha"); Fx.I?.Spawn("vfx_steam", at, 0f, 2.4f, 1, Fx.CloudOrder); Sfx.I?.Play("sizzle", 0.8f, 1.3f, x: at.x); Utensils.Blast(at, 2.4f, A("fire_ukha"), 0.4f, 1, null, 0.8f); }
        public static void Popped(Vector2 at)
        {
            if (Has("blue_cheese") && Random.value < 0.35f) { Provision.Spawn(at); Proc("blue_cheese"); }
            if (!Has("king_barrel") || ++_bursts % 5 != 0) return;
            Proc("king_barrel"); Sfx.I?.Play("ferment_pop", 1f, 0.6f, x: at.x); Fx.I?.Shake(0.6f, Vector2.up);
            foreach (var o in Combat.Enemies.ToArray()) if (!o.dead && !o.asleep && Mathf.Abs(o.Center.x - at.x) < 14f) o.status.AddFerment(2, A("king_barrel") / 10f);
        }

        // ------------------------------------------------------------------ kills and statuses
        public static void Killed(Enemy e)
        {
            if (Run == null) return;
            if (e.status.Burning && Has("fiery_wings"))
            {
                bool any = false;
                foreach (var o in Combat.Enemies)
                    if (o != e && !o.dead && (o.Center - e.Center).sqrMagnitude < 9f) { o.status.Burn(5f, 2.5f); any = true; }
                if (any) { Proc("fiery_wings"); var f = Fx.I?.Spawn("vfx_flame", e.Center, 0, 1.8f, 1, 41); if (f != null) { f.life = 0.4f; f.fadeFrom = 0.2f; } }
            }
            if (e.status.Wet && Has("caviar") && Random.value < A("caviar") / 100f) { Provision.Spawn(e.Center + new Vector2(0f, 0.2f)); Proc("caviar"); }
            if (e.status.Wet && Has("salted_caramel") && Combat.Player) { Combat.Player.Sugar(A("salted_caramel"), 6f); Proc("salted_caramel"); }
            if (e.status.Wet && Has("oysters")) { var at = e.Center; Utensils.Blast(at, 2.8f, A("oysters"), 0.2f, 0, o => o.status.Wetten(3f), 0.4f); Fx.I?.Spawn("vfx_wave", e.body.pos, 0f, 1.3f, 1, 42); Proc("oysters"); }
            if (Has("dragon_chili") && ++_kills % 3 == 0 && Combat.Player)
            {
                var t = Combat.Player; Proc("dragon_chili"); Sfx.I?.Play("fire_breath", 1f, 0.7f); Fx.I?.Shake(0.4f, Vector2.up);
                for (int i = -2; i <= 2; i++) { if (i == 0) continue; var f = Fx.I?.Spawn("vfx_flame", t.Center + new Vector2(i * 0.7f, 0f), 0f, 1.8f, i > 0 ? 1 : -1, 42); if (f != null) { f.life = 0.5f; f.fadeFrom = 0.3f; f.velocity = new Vector2(i * 4f, 0.5f); } }
                Utensils.Blast(t.Center, 4.5f, A("dragon_chili"), 0.3f, 1, o => o.status.Burn(9f, 3f));
            }
            if (e.status.Sticky && Has("meringue") && Combat.Player) { var t = Combat.Player; t.hp = Mathf.Min(t.MaxHp, t.hp + A("meringue")); Proc("meringue"); }
            if (e.status.Ferment > 0) e.status.Burst();
        }

    }
}
