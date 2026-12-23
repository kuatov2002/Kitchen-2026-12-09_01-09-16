using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kitchen
{
    /// <summary>What every dish does. Tim, the gadgets and the statuses call these hooks; each hook asks which dishes of the run
    /// care. The numbers come from the dish asset times the dish's power (rarity and second helpings).</summary>
    public static class DishEffects
    {
        static RunSave Run => Game.Run;
        static float _kefirUntil = -99f, _frappeUntil = -99f, _waveT; static int _bursts, _freezes;
        static readonly Dictionary<string, float> _next = new();   // internal cooldowns, game time

        public static void Reset() { _next.Clear(); _kefirUntil = _frappeUntil = -99f; _waveT = 0f; _bursts = _freezes = 0; _rolled.Clear(); _firePt = new Vector2(-999f, 0f); Vigor = 0; _vigorT = 0f; _strikes = _beans = _wraps = 0; _pieAt = -99f; _rollEndT = -99f; }

        public static bool Has(string id) => Run != null && Run.Dish(id) != null;

        /// <summary>First number of the dish at its power, 0 when it is not cooked.</summary>
        static float A(string id) { var d = Run?.Dish(id); return d == null ? 0f : Content.Dish(id).a * Cookbook.Power(d); }
        static float B(string id) => Content.Dish(id).b;
        static float C(string id) => Content.Dish(id).c;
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
            m += 0.05f * Game.Meta.Upgrade("whetstone");
            if (e && e.status.Tied && Has("mousetrap_cheese")) m += A("mousetrap_cheese") / 100f;      // the cheese risk: the string takes more
            if (e && e.status.Any && Seasoned("season_salt")) m += 0.04f * Cookbook.Tastes(Flavor.Salty, Run);      // salt on the wound
            if (e && Kinds(e) >= 2 && Seasoned("season_umami")) m += 0.25f;      // umami bomb
            return dmg * m;
        }

        public static float DamageTaken(float dmg, object source = null)
        {
            if (Run == null) return dmg;
            // syrnik: the cheese wrap takes half of a blow and ties the one who struck to its neighbour
            if (_wraps > 0) { _wraps--; dmg *= 0.5f; Proc("syrnik"); if (source is Enemy w) Status.Bind(w, Nearest(w, 4f, true)); }
            // cold brew: vigor is a shield; the fifth cup: too much of it and every blow bites harder
            if (Has("cold_brew") && Vigor >= B("cold_brew")) { Vigor -= Mathf.RoundToInt(B("cold_brew")); dmg *= 1f - Mathf.Min(0.75f, A("cold_brew") / 100f); Proc("cold_brew"); }
            if (Has("fifth_cup") && Vigor > 5) { dmg *= 1f + B("fifth_cup") / 100f; Proc("fifth_cup"); }
            return Run.curse > 0 ? dmg * 2f : dmg;
        }

        // ------------------------------------------------------------------ Strike
        public static void SwingHit(Player p, AttackData a, Enemy e, HitResult r)
        {
            if (Run == null || e == null || r == HitResult.Killed || e.IsBoss && e.Bounced) return;      // a shut door does not burn
            // pepper steak: the heavy blow lays heat on, and on a body already hot (3+) it sets it off at once
            if (a.power >= 1 && Has("pepper_steak")) { if (e.status.Heat >= 3) e.status.Flare(B("pepper_steak") * e.status.Heat); else e.status.AddHeat(N("pepper_steak")); Proc("pepper_steak"); }
            if (a.power >= 1 && Has("dragon_chili") && Ready("dragon_chili", 0.5f)) DragonBreath(p);
            if (Has("sauerkraut")) { e.status.AddFerment(a.power >= 1 ? 2 : 1, A("sauerkraut") / 10f); Proc("sauerkraut"); }
            if (Has("fish_slap")) { e.status.Wetten(A("fish_slap")); Proc("fish_slap"); }
            if (Has("frost_strike")) { e.status.Chill(A("frost_strike") * (a.power >= 1 ? 2f : 1f)); Proc("frost_strike"); }
            if (a.power >= 1 && Has("aspic") && e.status.Frost >= Status.FrostMax * 0.5f) { e.status.Chill(Status.FrostMax * 2f); Proc("aspic"); }
            if (a.power >= 1 && Has("stinky_tofu")) { Patch.Put(Patch.Kind.Ferment, e.body.pos, 2.6f, 1.6f, A("stinky_tofu") / 10f); Proc("stinky_tofu"); }
            if (On(_kefirUntil)) e.status.AddFerment(1, A("kefir") / 10f);
            if (On(_frappeUntil)) e.status.Chill(A("frappe"));
            // shashlik: a hot body knocked by a heavy blow flies like a skewer and hands its heat (and one more) to whoever it hits
            if (a.power >= 1 && Has("shashlik") && e.status.Burning && !e.Armoured && !e.IsBoss && Ready("shashlik", 0.3f))
            {
                Proc("shashlik"); var f = Fx.I?.Spawn("vfx_flame", e.Center, 0f, 1.6f, 1, 42); if (f != null) { f.life = 0.4f; f.fadeFrom = 0.2f; }
                e.Hurl(p.facing, B("shashlik"), A("shashlik"), true); e.status.Skewer();
            }
            // gingerbread: the heavy blow breaks the caramel off a stuck beast, and the crumbs set into a crust on Tim
            if (a.power >= 1 && Has("gingerbread") && e.status.Sticky) { Proc("gingerbread"); e.status.Unstick(); e.Scald(A("gingerbread")); Crust(p, B("gingerbread"), 6f); Fx.I?.Spawn("vfx_crumbs", e.Center, 0f, 1.2f, 1, 42); if (e.dead) return; }
            // the donut: while the crust holds, the heavy blow comes down harder
            if (a.power >= 1 && Has("donut") && p.Glaze > 0f) { Proc("donut"); e.Scald(C("donut")); if (e.dead) return; }
            if (a.power >= 1 && Has("natto") && e.status.Ferment > 0)
            {
                Enemy to = null; float bd = 25f; foreach (var o in Combat.Enemies) if (o != e && !o.dead && o.Targetable && (o.Center - e.Center).sqrMagnitude < bd) { bd = (o.Center - e.Center).sqrMagnitude; to = o; }
                if (to) { to.status.AddFerment(e.status.Ferment, A("natto") / 10f); if (!to.IsBoss) to.Push(e.Center.x >= to.Center.x ? 1 : -1, 1.2f); Proc("natto"); }
            }
            // the puck: the heavy blow that cracked a light ice block sends it flying ahead, knocking down whoever it meets
            if (a.power >= 1 && Has("icicle_candy") && e.status.JustShattered && !e.IsBoss && !e.Armoured && e.data.weight != Weight.Heavy && Ready("icicle_candy", 0.3f))
            {
                Proc("icicle_candy"); e.Hurl(p.facing, B("icicle_candy"), A("icicle_candy"), false);
                Fx.I?.Spawn("vfx_ice", e.Center, 0f, 1.3f, p.facing, 42); Sfx.I?.Play("shatter", 0.6f, 1.3f);
            }
            if (Has("glazed_chili") && e.status.Burning && e.status.Sticky && Ready("glazed_chili" + e.GetInstanceID(), 2f)) { Proc("glazed_chili"); var at = e.Center; Fx.I?.Spawn("vfx_jam-splash", at, 0f, 1.6f, 1, 42); Sfx.I?.Play("fire_land", 0.7f, 1.2f, x: at.x); foreach (var o in Combat.Enemies.ToArray()) if (o != e && !o.dead && o.Targetable && (o.Center - at).sqrMagnitude < 2.6f * 2.6f) { o.Scald(A("glazed_chili")); if (!o.dead) { o.status.Caramelize(3f); o.status.AddHeat(2); } } }      // the glaze bursts over the neighbours, not over itself
            if (a.power >= 1 && Has("caramel_apple")) { e.status.Caramelize(A("caramel_apple"), 0.5f); Proc("caramel_apple"); }
            if (e.dead) return;
            // ---- the sea against a boss: nothing throws it, so a heavy blow on a wet boss beside a wall is the slam
            if (a.power >= 1 && e.IsBoss && e.status.Wet && Arena.I.Blocked(new Vector2(e.Hurtbox.center.x + p.facing * (e.Hurtbox.width * 0.5f + 0.6f), e.Hurtbox.center.y))) { Slam(e, null); if (e.dead) return; }
            // ---- the sea: fried squid tosses a wet one twice as high and drives it into the floor with the plop
            if (Has("fried_squid") && e.status.Wet && !e.IsBoss)
            {
                if (a == p.toss) { e.body.vel.y *= A("fried_squid"); Proc("fried_squid"); }
                else if (a == p.plop) { Proc("fried_squid"); Slam(e, null, 2.5f); Utensils.Blast(e.body.pos + new Vector2(0f, 0.4f), 2.8f, 0f, 0f, 0, o => { o.status.Wetten(4f); o.Push(o.Center.x >= e.Center.x ? 1 : -1, 2f); }); Fx.I?.Spawn("vfx_wave", e.body.pos, 0f, 1.6f, 1, 42); if (e.dead) return; }
            }
            // ---- stroganina: any blow on a light ice block sends it off like a puck
            if (Has("stroganina") && e.status.JustShattered && !e.IsBoss && !e.Armoured && e.data.weight != Weight.Heavy && Ready("stroganina", 0.3f)) { Proc("stroganina"); e.Hurl(p.facing, 5f, 20f, false); }
            // ---- eternal frost: the toss freezes a light beast in the air, the plop on an ice block runs an ice wave along the floor
            if (Has("permafrost"))
            {
                if (a == p.toss && !e.IsBoss && e.data.weight == Weight.Light) { e.status.Chill(Status.FrostMax); Proc("permafrost"); }
                else if (a == p.plop && e.status.JustShattered) { Proc("permafrost"); IceWave(p); }
            }
            // ---- chili challenge: Tim's own blows heat him; on the fifth he flares round himself and pays a tenth of his soup
            if (Has("chili_challenge") && Ready("chili_ch", 0.15f)) { _timHeat = Mathf.Min(5, _timHeat + 1); _timHeatT = 3f; if (_timHeat >= 5) { _timHeat = 0; Proc("chili_challenge"); Flame(p.Center, 3.5f, 0.6f); Sfx.I?.Play("fire_land", 1f, 0.9f); Fx.I?.Shake(0.4f, Vector2.up); Utensils.Blast(p.Center, 3.5f, A("chili_challenge"), 0.4f, 1, o => o.status.AddHeat(2)); p.hp = Mathf.Max(Mathf.Min(p.hp, 1f), p.hp - p.MaxHp * 0.1f); if (e.dead) return; } }
            // ---- sour seasoning: a beast with any state takes more from the heavy blow and the answer
            if ((a.power >= 1 || a == p.counter) && e.status.Any && Seasoned("season_sour")) { e.Scald(e.LastDamage * 0.2f); if (e.dead) return; }
            // ---- sharpenings of the weapon styles
            if (a.power >= 1 && Has("sh_iron_hot")) e.status.AddHeat(1);
            if (a == p.plop && Has("sh_iron_weight")) Utensils.Blast(p.body.pos + new Vector2(0f, 0.5f), 3f, 0f, 1f, 2);
            if (Has("sh_marble_bowl") && e.data.weight == Weight.Light && !e.IsBoss) e.Bowls();
            if (Has("sh_marble_cold")) e.status.Chill(15f);
            if (Has("sh_bread_dough") && e.Stunned) e.status.Knead();
            if (p.weapon && a == p.weapon.stream) { if (Has("sh_chili_smoke")) e.status.Blinded(1.5f); if (Has("sh_chili_flare") && e.status.Heat >= 3) e.status.Flare(); }
            if (Has("sh_dumpling_flat") && ++_pinHits % 3 == 0 && !e.IsBoss) e.Flatten(1f);
            if (a.power >= 1 && Has("sh_dumpling_throw") && Ready("sh_dumpling_throw", 0.4f)) Projectile.Shoot(p.Center + new Vector2(p.facing * 0.8f, 0.2f), new Vector2(p.facing * 14f, 0f), 12f, Content.Spr("toast"), 0.6f);
            if (e.dead) return;
            // ---- the cheese cuisine
            if (Has("mozzarella") && ++_strikes % 3 == 0) { var o = Nearest(e, A("mozzarella"), true); if (o) { Status.Bind(e, o); Proc("mozzarella"); } }
            if (Has("cheese_sticks") && e.status.Tied && (a == p.toss || a == p.plop))
            {
                // the toss lifts the whole string, the plop comes down on every one in it
                Proc("cheese_sticks");
                foreach (var o in e.status.Tie.ToArray()) if (o != e && !o.dead)
                {
                    if (a == p.plop) o.Scald(e.LastDamage * A("cheese_sticks") / 100f);
                    else if (!o.IsBoss && o.data.weight == Weight.Light) o.TakeHit(new HitInfo { team = Team.Player, damage = 1f, point = o.Center, dir = p.facing, knockDistance = 0.1f, knockTime = 0.1f, stun = 0.5f, launch = a.launch, hitstopFrames = 1, source = p });
                }
            }
            // ---- the coffee cuisine
            if (a.power >= 1 && Has("espresso") && GameTime.Now - _rollEndT < 1f) Perk(1, "espresso");
            if (Has("choco_beans") && Vigor >= 5 && ++_beans % 3 == 0 && !e.dead) { e.Scald(e.LastDamage * A("choco_beans") / 100f); Proc("choco_beans"); }
            // ---- the bakery
            if (a.power >= 1 && Has("meat_pie")) { e.status.Knead(); Proc("meat_pie"); }
            if (a == p.counter && Has("baguette") && !e.dead) { e.status.Knead(); e.status.Rise(e.LastDamage * (A("baguette") - 1f)); Proc("baguette"); }      // the answer's own damage went in before the dough: it goes in again
        }

        // ------------------------------------------------------------------ Special
        /// <summary>The weapon's special move went off (the Bong was raised, the cleaver thrown…).</summary>
        public static void Special(Player p)
        {
            if (Run == null) return;
            if (Has("adjika") && Ready("adjika", 2.5f))
            {
                // the bellows: every hot body near Tim is fanned up by a step or more
                bool any = false;
                foreach (var e in Combat.Enemies.ToArray()) if (!e.dead && !e.asleep && (e.Center - p.Center).sqrMagnitude < B("adjika") * B("adjika")) { Flame(e.Center, 1.3f, 0.3f); e.status.AddHeat(e.status.Burning ? N("adjika") : 1); any = true; }
                if (any) { Sfx.I?.Play("fire_breath", 0.8f, 1.2f); Proc("adjika"); }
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
                Sfx.I?.Play("splash", 0.9f, 0.9f); Hit(r, A("broth_wave"), p, e => { e.status.Wetten(4f); e.Push(p.facing, 3.6f); });      // far enough to hit the wall or the next one: a slam
            }
            if (Has("compote") && Ready("compote", 1.6f))
            {
                Proc("compote"); var r = new Rect(p.facing > 0 ? p.body.pos.x : p.body.pos.x - 3.4f, p.body.pos.y, 3.4f, 1.9f);
                for (int i = 0; i < 3; i++) Fx.I?.Spawn("vfx_ice", p.Center + new Vector2(p.facing * (0.9f + i), 0f), 0f, 1f + 0.2f * i, p.facing, 42);
                Sfx.I?.Play("freeze", 0.9f); Hit(r, 5f, p, e => e.status.Chill(A("compote")));
            }
            if (Has("fishing_net") && Ready("fishing_net", 2f))
            {
                // everyone wet is drawn into one heap in front of the pan: the ones that meet on the way slam into each other
                Utensils.Blast(p.Center, 2.4f, 0f, 0f, 0, o => o.status.Wetten(4f));
                float to = p.Center.x + p.facing * 1.6f; bool any = false;
                foreach (var e in Combat.Enemies.ToArray()) if (!e.dead && e.Targetable && !e.IsBoss && e.status.Wet && (e.Center - p.Center).sqrMagnitude < A("fishing_net") * A("fishing_net")) { e.Push(to >= e.Center.x ? 1 : -1, Mathf.Abs(to - e.Center.x)); any = true; }
                if (any) Sfx.I?.Play("thread", 0.8f); Proc("fishing_net");
            }
            if (Has("pickles") && Ready("pickles", 2f))
            {
                // brine splashed round: the near ones swell, every fermenting beast in reach is drawn up in front of the pan, ready to go off together
                Proc("pickles"); Utensils.Blast(p.Center, 3f, 0f, 0f, 0, o => o.status.AddFerment(1, A("pickles") / 10f));
                float to = p.Center.x + p.facing * 1.4f;
                foreach (var e in Combat.Enemies.ToArray()) if (!e.dead && e.Targetable && !e.IsBoss && e.status.Ferment > 0 && (e.Center - p.Center).sqrMagnitude < B("pickles") * B("pickles")) e.Push(to >= e.Center.x ? 1 : -1, Mathf.Abs(to - e.Center.x));
                Fx.I?.Spawn("vfx_jam-splash", p.Center, 0f, 1.8f, 1, 42); Sfx.I?.Play("bubble", 0.8f, 1.1f);
            }
            if (Has("fondue") && Ready("fondue", 3f))
            {
                // everyone within reach dips into one pot: one string, the nearest first
                var near = Combat.Enemies.Where(e => !e.dead && e.Targetable && (e.Center - p.Center).sqrMagnitude < A("fondue") * A("fondue")).OrderBy(e => (e.Center - p.Center).sqrMagnitude).Take(Status.TieMax).ToList();
                for (int i = 1; i < near.Count; i++) Status.Bind(near[0], near[i]);
                Fx.I?.Spawn("vfx_bubbles", p.Center, 0f, 1.6f, 1, 42); Sfx.I?.Play("bubble", 0.8f, 0.7f); Proc("fondue");
            }
            if (Has("turka") && Vigor > 0 && Ready("turka", 0.8f))
            {
                // all the vigor at once: one wide blow, the stronger the more there was
                float len = 3.4f; var r = new Rect(p.facing > 0 ? p.body.pos.x - 0.6f : p.body.pos.x - len + 0.6f, p.body.pos.y - 0.2f, len, 2.2f);
                float dmg = A("turka") * Vigor; Vigor = 0; Proc("turka");
                Fx.I?.Spawn("vfx_steam", p.Center + new Vector2(p.facing * 1.4f, 0f), 0f, 2f, p.facing, Fx.CloudOrder); Sfx.I?.Play("sizzle", 0.9f, 0.9f); Fx.I?.Shake(0.3f, new Vector2(p.facing, 0f));
                Hit(r, dmg, p, null);
            }
            if (Has("karavai") && Ready("karavai", 2f))
            {
                bool any = false; float k = 1f + A("karavai") / 100f;
                foreach (var e in Combat.Enemies.ToArray()) if (!e.dead && e.status.Dough) { e.status.Bake(k); any = true; }
                if (any) { Sfx.I?.Play("fire_land", 0.8f, 1.3f); Proc("karavai"); }
            }
            if (Has("honey_cake") && Ready("honey_cake", 3f)) { Patch.Put(Patch.Kind.Caramel, Feet(p), 4.4f, A("honey_cake")); Sfx.I?.Play("bubble", 0.7f, 0.7f); Proc("honey_cake"); }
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
            if (Has("brine") || Has("popsicle") || Has("hot_roll") || Has("khachapuri_boat") || Has("cheese_wheel"))
            {
                // once per roll for every body Tim goes through
                if (_rollId != p.RollCount) { _rollId = p.RollCount; _rolled.Clear(); }
                for (int i = Combat.Enemies.Count - 1; i >= 0; i--)
                {
                    if (i >= Combat.Enemies.Count) continue;
                    var e = Combat.Enemies[i];
                    if (e.dead || !e.Targetable || _rolled.Contains(e) || !e.Hurtbox.Overlaps(p.Hurtbox)) continue;
                    _rolled.Add(e);
                    if (Has("cheese_wheel")) { var first = _rolled.FirstOrDefault(o => o && !o.dead && o != e); if (first) { Status.Bind(first, e); Proc("cheese_wheel"); } }
                    if (Has("brine")) { e.status.AddFerment(1, A("brine") / 10f); Proc("brine"); } else if (Has("popsicle")) { e.status.Chill(A("popsicle")); Proc("popsicle"); }
                }
                // the hot roll threads them like a skewer: each one gets as much heat as there were bodies on it
                if (Has("hot_roll") && p.stateT > 0.28f && _threaded != p.RollCount && _rolled.Count > 0)
                {
                    _threaded = p.RollCount; int n = Mathf.Min(3, Mathf.RoundToInt(_rolled.Count * A("hot_roll")));      // three at most: a crowd no longer heats itself by the square
                    foreach (var e in _rolled) if (e && !e.dead) { Flame(e.Center, 1f + 0.15f * n, 0.3f); e.status.AddHeat(n); }
                    Sfx.I?.Play("fire_breath", 0.5f + 0.1f * n, 1.3f); Proc("hot_roll");
                }
                // the cheese boat: everyone rolled through is tied together (one alone, to its nearest neighbour)
                if (Has("khachapuri_boat") && p.stateT > 0.28f && _boat != p.RollCount && _rolled.Count > 0)
                {
                    _boat = p.RollCount; var list = _rolled.Where(e => e && !e.dead).ToList();
                    if (list.Count == 1) Status.Bind(list[0], Nearest(list[0], A("khachapuri_boat"), true)); else for (int i = 1; i < list.Count; i++) Status.Bind(list[0], list[i]);
                    Proc("khachapuri_boat");
                }
            }
            if (Has("bagel") && _bagel != p.RollCount && p.stateT > 0.28f && p.Grounded) { _bagel = p.RollCount; Patch.Put(Patch.Kind.Bagel, Feet(p), 1.3f, 6f, A("bagel")); Proc("bagel"); }      // a ring of dough left behind: the first beast to step in is stuck
            bool sea = Has("sea_breeze"), jelly = Has("jelly"), cone = Has("snow_cone");
            if ((sea || jelly || cone) && _endRoll != p.RollCount && p.stateT > 0.28f)
            {
                _endRoll = p.RollCount;
                if (sea) { Proc("sea_breeze"); Utensils.Blast(p.Center, 2.6f, A("sea_breeze"), 0.1f, 0, o => { o.status.Wetten(4f); o.Push(o.Center.x >= p.Center.x ? 1 : -1, 2.4f); }); Fx.I?.Spawn("vfx_wave", Feet(p), 0f, 1.2f, p.facing, 42); Sfx.I?.Play("splash", 0.5f, 1.2f); }
                else if (cone) { Proc("snow_cone"); Utensils.Blast(p.Center, 2.6f, 0f, 0f, 0, o => o.status.Chill(A("snow_cone"))); Fx.I?.Spawn("vfx_frost-dust", p.Center, 0f, 1.2f, 1, 42); }
                else if (Ready("jelly", 3f)) { Proc("jelly"); Crust(p, A("jelly"), 5f); }
            }
            bool sweet = Has("taffy"), wet = Has("slippery_roll"), hot = Has("fire_espresso") && Vigor >= 5;
            if (!sweet && !wet && !hot) return;
            var at = Feet(p);
            if (Mathf.Abs(p.body.pos.y - at.y) > 0.5f || (at - _firePt).sqrMagnitude < 0.7f * 0.7f) return;
            _firePt = at;
            if (hot) { Patch.Put(Patch.Kind.Fire, at, 1.3f, 2f, 8f); Proc("fire_espresso"); }      // fire espresso: at full vigor the roll leaves fire
            if (wet) { Patch.Put(Patch.Kind.Oil, at, 1.4f, A("slippery_roll")); Proc("slippery_roll"); }
            else { Patch.Put(Patch.Kind.Caramel, at, 1.3f, A("taffy")); Proc("taffy"); }
        }
        static int _endRoll = -1, _rollId = -1, _threaded = -1, _boat = -1, _bagel = -1; static readonly HashSet<Enemy> _rolled = new();

        // ------------------------------------------------------------------ Snack, gadgets
        public static float SnackBonus() => (Has("kombucha") ? A("kombucha") : 0f) + (Has("donut") ? A("donut") : 0f) + (Has("sushi") ? A("sushi") : 0f) + (Has("ice_cream") ? A("ice_cream") : 0f) + (Game.Meta != null ? 10f * Game.Meta.Upgrade("tusk") : 0f) + (Game.Meta != null ? 8f * Game.Meta.Upgrade("beet_jam") : 0f);
        /// <summary>Kulebyaka: half the meal now, the whole of it again later if nothing hits him.</summary>
        public static float SnackNow => Has("kulebyaka") ? 0.5f : 1f;
        public static int ExtraSnacks => Seasoned("season_sweet") ? 1 : 0;
        public static void Snack(Player p, float heal)
        {
            if (Has("king_barrel")) { Utensils.SpawnBarrel(p.body.pos + new Vector2(p.facing * 0.9f, 0f), p.facing); Proc("king_barrel"); }
            if (Has("kombucha")) { Patch.Put(Patch.Kind.Ferment, Feet(p), 4.2f, 1.6f, 1f); Proc("kombucha"); }
            if (Has("sushi")) { Utensils.Blast(p.Center, 3.4f, 0f, 0f, 0, e => { e.status.Wetten(5f); e.Push(e.Center.x >= p.Center.x ? 1 : -1, 1.6f); }); Fx.I?.Spawn("vfx_wave", Feet(p), 0f, 1.6f, 1, 42); Sfx.I?.Play("splash", 0.8f); Proc("sushi"); }
            if (Has("ice_cream")) { Utensils.Blast(p.Center, 3f, 0f, 0f, 0, e => e.status.Chill(Status.FrostMax)); Fx.I?.Spawn("vfx_ice", p.Center, 0f, 2f, 1, 42); Proc("ice_cream"); }
            if (Has("donut")) { Crust(p, B("donut") * Cookbook.Power("donut"), 10f); Proc("donut"); }
            if (Has("kefir")) { _kefirUntil = GameTime.Now + 8f; Proc("kefir"); }
            if (Has("frappe")) { _frappeUntil = GameTime.Now + 8f; Proc("frappe"); }
            if (Has("coffee_to_go")) Perk(Mathf.RoundToInt(A("coffee_to_go")), "coffee_to_go");
            if (Has("syrnik")) { _wraps = Mathf.RoundToInt(A("syrnik")); Proc("syrnik"); }
            if (Has("kulebyaka")) { _pieAt = GameTime.Now + B("kulebyaka"); _pieHurt = p.HurtCount; _pieHeal = heal; Proc("kulebyaka"); }
            if (Has("kharcho"))
            {
                // the first spoonful is breathed out: everyone close is thrown back hot, the rest of the bowl is eaten in peace
                Utensils.Blast(p.Center, 3f, 0f, 0f, 0, e => { e.status.AddHeat(N("kharcho")); if (!e.IsBoss) e.Push(e.Center.x >= p.Center.x ? 1 : -1, B("kharcho")); });
                for (int i = -1; i <= 1; i++) { var f = Fx.I?.Spawn("vfx_flame", p.body.pos + new Vector2(i * 1.1f, 0.6f), 0f, 1.2f, 1, 42); if (f != null) { f.life = 0.5f; f.fadeFrom = 0.3f; f.velocity = new Vector2(i * 2.2f, 0.4f); } }
                Sfx.I?.Play("fire_breath", 0.7f, 1.1f); Proc("kharcho");
            }
        }

        public static void UtensilUsed(Vector2 at)
        {
            if (Has("pickled_utensil"))
            {
                // the jar is a fuse: everyone fermenting near it goes off at once, the more swollen the harder
                bool any = false;
                foreach (var o in Combat.Enemies.ToArray()) if (!o.dead && o.Targetable && o.status.Ferment > 0 && (o.Center - at).sqrMagnitude < B("pickled_utensil") * B("pickled_utensil")) { o.Scald(o.status.Ferment * A("pickled_utensil")); if (!o.dead) o.status.Burst(); any = true; }
                if (any) Proc("pickled_utensil");
            }
            if (Has("octopus")) { foreach (var e in Combat.Enemies.ToArray()) if (!e.dead && e.Targetable && (e.Center - at).sqrMagnitude < 25f) { e.Push(at.x >= e.Center.x ? 1 : -1, Mathf.Min(A("octopus"), Mathf.Abs(at.x - e.Center.x))); e.status.Wetten(3f); } Proc("octopus"); }
            if (Has("fishballs")) { Proc("fishballs"); foreach (int s in new[] { -1, 1 }) { var f = Fx.I?.Spawn("vfx_wave", at + new Vector2(s * 1.2f, 0f), 0f, 1.2f, s, 42); if (f != null) { f.velocity = new Vector2(s * 6f, 0f); f.life = 0.5f; f.fadeFrom = 0.3f; } } Utensils.Blast(at + new Vector2(0f, 0.5f), 3.4f, A("fishballs"), 0.2f, 0, o => { o.status.Wetten(5f); o.Push(o.Center.x >= at.x ? 1 : -1, 2.8f); }, 0.9f); Sfx.I?.Play("splash", 0.7f, x: at.x); }
            if (Has("jam_tart")) { Patch.Put(Patch.Kind.Jam, at, 3.6f, 5f); Heal(A("jam_tart")); Proc("jam_tart"); }
            if (Has("flambe")) { Patch.Put(Patch.Kind.Fire, at, 2.8f, A("flambe"), 8f); Utensils.Blast(at + new Vector2(0f, 0.5f), 2.8f, 0f, 0f, 0, o => o.status.AddHeat(1)); Flame(at + new Vector2(0f, 0.6f), 2f, 0.5f); Proc("flambe"); }
            if (Has("frozen_veg")) { Utensils.Blast(at + new Vector2(0f, 0.5f), 3f, 0f, 0f, 0, e => e.status.Chill(A("frozen_veg"))); Fx.I?.Spawn("vfx_ice", at + new Vector2(0f, 0.5f), 0f, 1.6f, 1, 24); Proc("frozen_veg"); }
            if (Has("mustard"))
            {
                // the mustard pot is a fuse: it takes all the heat of everyone near and pays it out as damage at once
                bool any = false;
                foreach (var o in Combat.Enemies.ToArray()) if (!o.dead && o.Targetable && (o.Center - at).sqrMagnitude < B("mustard") * B("mustard")) { int h = o.status.TakeHeat(); if (h <= 0) continue; Flame(o.Center, 1f + 0.25f * h, 0.4f); o.Scald(h * A("mustard")); any = true; }
                if (any) { Sfx.I?.Play("fire_land", 0.9f, 1.1f, x: at.x); Fx.I?.Shake(0.3f, Vector2.up); Proc("mustard"); }
            }
            if (Has("raclette")) { foreach (var e in Combat.Enemies.ToArray()) if (!e.dead && e.status.Tied && !e.IsBoss && (e.Center - at).sqrMagnitude < A("raclette") * A("raclette")) e.Push(at.x >= e.Center.x ? 1 : -1, Mathf.Max(0f, Mathf.Abs(at.x - e.Center.x) - 0.6f)); Fx.I?.Spawn("vfx_bubbles", at + new Vector2(0f, 0.5f), 0f, 1.4f, 1, 24); Proc("raclette"); }      // the melting wheel draws its strings in
            if (Has("kolobok")) { Utensils.SpawnKolobok(at, Combat.Player ? Combat.Player.facing : 1, A("kolobok"), Mathf.RoundToInt(B("kolobok"))); Proc("kolobok"); }
            if (Has("cotton_candy")) { Utensils.Blast(at + new Vector2(0f, 0.5f), 3f, 0f, 0f, 0, e => e.status.Caramelize(A("cotton_candy"), 0.5f)); var f = Fx.I?.Spawn("vfx_caramel", at + new Vector2(0f, 0.6f), 0f, 2.4f, 1, 24); if (f != null) f.life = 0.6f; Proc("cotton_candy"); }
        }

        // ------------------------------------------------------------------ the sea cuisine: the slam
        /// <summary>Шмяк: a wet body knocked into a wall or into another beast. Both take it; the slam itself knocks nobody on, so it never chains.</summary>
        public static void Slam(Enemy e, Enemy other, float boost = 1f)
        {
            if (Run == null || !Ready("slam" + e.GetInstanceID(), 0.5f)) return;
            var at = other ? (e.Center + other.Center) * 0.5f : e.Center + new Vector2(e.body.wallDir * e.body.size.x * 0.5f, 0f);
            float k = (Has("oysters") ? Mathf.Min(3f, A("oysters")) : 1f) * boost;      // boost: the fried squid drives it into the floor
            Fx.I?.Spawn("vfx_impact", at, 0f, 1.2f, 1, 45); Fx.I?.Spawn("vfx_wave", new Vector2(at.x, e.body.pos.y), 0f, 1.1f, 1, 42);
            Sfx.I?.Play("splash", 0.9f, 0.8f, x: at.x); Sfx.I?.Play("body_thud_heavy", 0.9f, x: at.x); TimeManager.I?.HitStop(3);
            if (CombatLog.Enabled) CombatLog.Add("dish", "slam");
            foreach (var o in other ? new[] { e, other } : new[] { e })
            {
                if (o.dead) continue;
                float max = o.data.hp * (o.elite ? Enemy.EliteHp : 1f) * Enemy.HpMult;
                o.fx.Flash(3); o.Scald(k * (14f + (o.IsBoss ? 0.015f : 0.04f) * max));
                if (o.dead) { if (Has("caviar") && Random.value < A("caviar") / 100f) { Provision.Spawn(o.Center + new Vector2(0f, 0.2f)); Proc("caviar"); } continue; }
                if (Has("seaweed")) { o.status.Slow(A("seaweed"), 0.4f); Proc("seaweed"); }
            }
            if (Has("oysters")) { Proc("oysters"); Utensils.Blast(at, 2.8f, 0f, 0f, 0, o => o.status.Wetten(4f)); }
        }

        /// <summary>Fish oil, the sea's risk: every blow throws a beast further, and the beasts' blows throw Tim further too.</summary>
        public static float Knock => Has("fish_oil") ? Mathf.Min(3f, A("fish_oil")) : 1f;
        public static float TimKnock => Has("fish_oil") ? B("fish_oil") : 1f;

        // ------------------------------------------------------------------ the sweet cuisine: the crust
        /// <summary>Every crust of a dish goes through here: syrup, the sweet risk, doubles it.</summary>
        static void Crust(Player p, float amount, float time) => p.Sugar(amount * SyrupK, time);
        static float SyrupK => Has("syrup") ? Mathf.Min(3f, A("syrup")) : 1f;
        /// <summary>Syrup: while the crust holds, Tim walks slower.</summary>
        public static float SugarStride(Player p) => p.Glaze > 0f && Has("syrup") ? B("syrup") : 1f;
        /// <summary>The answer went off. The lollipop sets a layer of crust on Tim, up to three.</summary>
        public static void Answered(Player p)
        {
            if (Run == null) return;
            if (Has("cappuccino")) Perk(Mathf.RoundToInt(A("cappuccino")), "cappuccino");
            if (!Has("lollipop")) return;
            float layer = A("lollipop") * SyrupK;
            p.Sugar(Mathf.Min(3f * layer, p.Glaze + layer), B("lollipop")); Proc("lollipop");
        }

        // ------------------------------------------------------------------ the ice and fermented risks
        /// <summary>How much a blow on an ice block pays: twice, crushed ice more.</summary>
        public static float ShatterMult => Has("crushed_ice") ? 4f : 2f;      // crushed ice doubles the crack; its price is the slide after a roll (Player)
        /// <summary>Eskimo: a chilled beast winds up slower still.</summary>
        public static float ChillPace => Has("eskimo") ? 1f - Mathf.Min(0.5f, A("eskimo") / 100f) : 1f;
        public static float BurstMult => Has("blue_cheese") ? Mathf.Min(3f, A("blue_cheese")) : 1f;
        /// <summary>Blue cheese: its clouds sting Tim a little, never down to nothing and never knocking him about.</summary>
        public static void Sting(Player t) { if (!Has("blue_cheese") || t.state == Player.State.Dead) return; t.hp = Mathf.Max(Mathf.Min(t.hp, 1f), t.hp - B("blue_cheese")); t.fx.Flash(1); Proc("blue_cheese"); }

        // ------------------------------------------------------------------ the cheese cuisine: the string
        static bool _sharing;
        /// <summary>Any damage to a beast: dough rises with it, and a tied beast passes a share on to the rest of its string (never on again).</summary>
        public static void Hurt(Enemy e, float dmg)
        {
            if (Run == null || dmg <= 0f || !e) return;
            e.status.Rise(dmg);
            var tie = e.status.Tie; if (tie == null || _sharing) return;
            float k = Has("four_cheese") && tie.Count >= Status.TieMax ? A("four_cheese") / 100f : 0.35f;
            _sharing = true;
            foreach (var o in tie.ToArray()) if (o != e && !o.dead) o.Scald(dmg * k);
            _sharing = false;
            // the mousetrap: Tim is in the string too; it never takes him below one
            var t = Combat.Player; if (Has("mousetrap_cheese") && t && t.state != Player.State.Dead) { t.hp = Mathf.Max(Mathf.Min(t.hp, 1f), t.hp - dmg * B("mousetrap_cheese") / 100f); Proc("mousetrap_cheese"); }
        }
        /// <summary>A tied beast is gone. With suluguni the string jumps to the nearest free one.</summary>
        public static void Untied(Enemy e)
        {
            if (!Has("suluguni") || e.status.Tie == null) return;
            var keep = e.status.Tie.FirstOrDefault(o => o != e && !o.dead); if (!keep) return;
            var to = Nearest(e, A("suluguni"), true); if (to) { Status.Bind(keep, to); Proc("suluguni"); }
        }
        /// <summary>Cottage-cheese casserole: a tied beast winds up longer.</summary>
        public static float TiedPace => Has("cheese_casserole") ? 1f - Mathf.Min(0.5f, A("cheese_casserole") / 100f) : 1f;
        /// <summary>The nearest other beast within reach; untied ones only if asked.</summary>
        static Enemy Nearest(Enemy from, float reach, bool free)
        {
            Enemy best = null; float bd = reach * reach;
            if (!from) return null;
            foreach (var o in Combat.Enemies) if (o != from && !o.dead && o.Targetable && (!free || !o.status.Tied || o.status.Tie != from.status.Tie) && (o.Center - from.Center).sqrMagnitude < bd) { bd = (o.Center - from.Center).sqrMagnitude; best = o; }
            return best;
        }

        // ------------------------------------------------------------------ the coffee cuisine: vigor on Tim
        /// <summary>Vigor, 0 to 5 (8 with the fifth cup): only coffee dishes pour it, it goes off without them. Seen as steam over the mug on Tim's belt.</summary>
        public static int Vigor { get; private set; }
        static float _vigorT; static int _strikes, _beans, _wraps; static float _pieAt = -99f, _rollEndT = -99f; static int _pieHurt, _timHeat, _pinHits; static float _pieHeal, _timHeatT, _nightUntil = -99f;
        static int VigorMax => Has("fifth_cup") ? 8 : 5;
        static void Perk(int n, string id) { if (n <= 0) return; Vigor = Mathf.Min(VigorMax, Vigor + n); _vigorT = Has("americano") ? 8f : 4f; Proc(id); }
        /// <summary>Espresso: with 3 or more vigor the string goes faster.</summary>
        public static float Tempo => Has("espresso") && Vigor >= 3 ? 1f + A("espresso") / 100f : 1f;
        public static void RollEnded(Player p) { _rollEndT = GameTime.Now; if (On(_nightUntil)) p.OpenAnswer(null); }      // night shift: an answer after any roll
        /// <summary>Latte: the roll dashes along a cheese string to the tied beast ahead.</summary>
        public static void RollStarted(Player p)
        {
            if (!Has("latte")) return;
            Enemy to = null; float bd = 64f;
            foreach (var e in Combat.Enemies) if (!e.dead && e.status.Tied && (e.Center.x - p.body.pos.x) * p.facing > 1f && Mathf.Abs(e.Center.y - p.Center.y) < 2f && (e.Center - p.Center).sqrMagnitude < bd) { bd = (e.Center - p.Center).sqrMagnitude; to = e; }
            if (!to) return;
            Proc("latte"); Fx.I?.Spawn("vfx_dust", p.body.pos, 0f, 1f, p.facing, 18);
            Arena.I.Move(p.body, new Vector2(to.body.pos.x - p.facing * 0.9f - p.body.pos.x, 0f));
        }
        /// <summary>The cheese wheel: every roll is a wheel for two seconds, steered all the way.</summary>
        public static float RollTime(float normal) => Has("cheese_wheel") ? 2f : normal;
        /// <summary>Double ristretto: with 3 or more vigor a second roll is ready at once, every couple of seconds.</summary>
        public static float RollRest() => On(_nightUntil) ? 0.5f : Has("ristretto") && Vigor >= 3 && Ready("ristretto", B("ristretto")) ? Rest("ristretto") : 1f;
        static float Rest(string id) { Proc(id); return 0f; }
        public static void Blocked() { if (Has("cappuccino")) Perk(Mathf.RoundToInt(B("cappuccino")), "cappuccino"); if (Has("jubilee_cake") && Combat.Player) { Crust(Combat.Player, A("jubilee_cake"), 6f); Proc("jubilee_cake"); } }      // the jubilee cake: a block sets a crust
        /// <summary>Coffee to go: Tim eats on the run.</summary>
        public static float SnackStride => Has("coffee_to_go") ? 0.8f : 0f;
        /// <summary>Raf: every drop of vigor shortens the gadget's cooling; at five it burns all of it and the gadget is ready at once.</summary>
        public static float UtensilRest()
        {
            float bitter = Seasoned("season_bitter") ? 1f - Mathf.Min(0.6f, 0.06f * Cookbook.Tastes(Flavor.Bitter, Run)) : 1f;      // bitter seasoning
            return bitter * Raf();
        }
        static float Raf()
        {
            if (!Has("raf")) return 1f;
            Proc("raf");
            if (Vigor >= 5) { Vigor = 0; return 0f; }
            return 1f - Mathf.Min(0.6f, A("raf") / 100f * Vigor);
        }
        static readonly SpriteRenderer[] _steam = new SpriteRenderer[8], _fire = new SpriteRenderer[5];
        static void Steam(Player p) => Pips(p, _steam, Vigor, new Color(1f, 0.98f, 0.94f, 0.75f), -1);
        /// <summary>Little marks on Tim himself: steam over the mug at his belt (vigor), flames over the other hip (the chili challenge).</summary>
        static void Pips(Player p, SpriteRenderer[] pips, int n, Color c, int side)
        {
            for (int i = 0; i < pips.Length; i++)
            {
                if (i >= n) { if (pips[i]) pips[i].enabled = false; continue; }
                if (!pips[i])
                {
                    var go = new GameObject("pip"); go.transform.SetParent(p.transform, false);
                    pips[i] = go.AddComponent<SpriteRenderer>(); pips[i].sprite = CombatWorld.I.projectileSprite; pips[i].sharedMaterial = p.spriteRenderer.sharedMaterial;
                }
                var s = pips[i]; var b = s.sprite.bounds.size; float size = 0.13f, t = GameTime.Now * 3f + i;
                s.enabled = true; s.sortingOrder = p.spriteRenderer.sortingOrder + 1; s.color = i >= 5 ? new Color(c.r, c.g, c.b, 1f) : c;      // past five the steam is thicker: the fifth cup's risk
                s.transform.localPosition = new Vector3(side * p.facing * 0.32f + Mathf.Sin(t) * 0.04f, 0.72f + i * 0.13f, 0f);
                s.transform.localScale = new Vector3(size / b.x, size * 1.4f / b.y, 1f);
            }
        }

        // ------------------------------------------------------------------ seasonings
        /// <summary>A seasoning of the run that has reached its need.</summary>
        static bool Seasoned(string id) => Has(id) && Cookbook.Seasoned(Content.Dish(id), Run);
        public static bool Balanced => Run != null && Run.Dish("season_balance") != null && Cookbook.Seasoned(Content.Dish("season_balance"), Run);
        /// <summary>The heat smoulders (a lasting burn): hot seasoning leaves it as it is.</summary>
        public static bool Dot;
        /// <summary>Hot seasoning: any damage of a dish is at least a heavy blow's.</summary>
        public static float Spice(float dmg) => dmg > 0f && !Dot && !_sharing && Seasoned("season_hot") ? Mathf.Max(dmg, 20f) : dmg;
        static int Kinds(Enemy e) { var s = e.status; return (s.Burning ? 1 : 0) + (s.Wet ? 1 : 0) + (s.Sticky ? 1 : 0) + (s.Frozen || s.Chilled ? 1 : 0) + (s.Ferment > 0 ? 1 : 0) + (s.Tied ? 1 : 0) + (s.Dough ? 1 : 0); }
        public static float ChillMult => Has("ice_latte") && Vigor >= 5 ? 2f : 1f;
        public static bool Once(string key, float cooldown) => Ready(key, cooldown);

        // ------------------------------------------------------------------ signatures and fusions that change a verb
        /// <summary>The plop has landed: the Leviathan's soup turns it into a wave over the whole floor.</summary>
        public static void Plopped(Player p)
        {
            if (!Has("leviathan")) return;
            Proc("leviathan"); Sfx.I?.Play("splash", 1f, 0.6f); Fx.I?.Shake(0.6f, Vector2.down);
            for (int i = -3; i <= 3; i++) { if (i == 0) continue; var f = Fx.I?.Spawn("vfx_wave", Feet(p) + new Vector2(i * 1.2f, 0f), 0f, 1.6f, i > 0 ? 1 : -1, 42); if (f != null) { f.velocity = new Vector2(Mathf.Sign(i) * 9f, 0f); f.life = 0.7f; f.fadeFrom = 0.4f; } }
            foreach (var o in Combat.Enemies.ToArray()) if (!o.dead && o.Targetable && Mathf.Abs(o.Center.x - p.body.pos.x) < 12f && Mathf.Abs(o.body.pos.y - p.body.pos.y) < 1.2f) { o.Scald(A("leviathan")); if (o.dead) continue; o.status.Wetten(5f); o.Push(o.Center.x >= p.body.pos.x ? 1 : -1, 4f); }      // far enough to slam into the walls
        }
        /// <summary>Eternal frost: an ice wave along the floor from the plop.</summary>
        static void IceWave(Player p)
        {
            Sfx.I?.Play("freeze", 1f, 0.7f); Fx.I?.Shake(0.4f, Vector2.down);
            for (int i = -2; i <= 2; i++) Fx.I?.Spawn("vfx_ice", Feet(p) + new Vector2(i * 1.3f, 0.3f), 0f, 1.2f, 1, 42);
            foreach (var o in Combat.Enemies.ToArray()) if (!o.dead && o.Targetable && Mathf.Abs(o.Center.x - p.body.pos.x) < 4f && Mathf.Abs(o.body.pos.y - p.body.pos.y) < 1.2f) { o.Scald(A("permafrost")); if (!o.dead) o.status.Chill(Status.FrostMax * 0.6f); }
        }
        /// <summary>A swing: the king's barrel standing by rolls off.</summary>
        public static void Swung(Player p) { if (Has("king_barrel") && Utensils.KickBarrel(p.body.pos, p.facing)) Proc("king_barrel"); }
        /// <summary>Salted caramel: a stuck beast knocked into a wall sticks there and becomes a caramel trap.</summary>
        public static void StuckToWall(Enemy e)
        {
            Proc("salted_caramel"); e.StunFor(A("salted_caramel")); Patch.Put(Patch.Kind.Caramel, e.body.pos, 2.4f, 4f);
            Fx.I?.Spawn("vfx_caramel", e.Center, 0f, 1.4f, 1, 42); Sfx.I?.Play("slime_land", 0.8f, 0.7f, x: e.body.pos.x);
        }
        /// <summary>A beast thrown off the peel has landed: the bread peel's sharpening stuns those it lands among.</summary>
        public static void Landed(Enemy e) { if (Has("sh_bread_crust")) foreach (var o in Combat.Enemies.ToArray()) if (o != e && !o.dead && o.Targetable && (o.Center - e.Center).sqrMagnitude < 2.2f * 2.2f) o.StunFor(1f); }
        /// <summary>The cut-glass pin's wave struck: the sharpening leaves notches.</summary>
        public static void Waved(Enemy e) { if (Has("sh_glass_cuts") && !e.dead) e.status.Cut(2); }
        /// <summary>The pepper mill's sneeze: black pepper's sharpenings pull the beasts in or keep them stunned longer.</summary>
        public static void Sneezed(Player p, Vector2 at)
        {
            foreach (var e in Combat.Enemies.ToArray())
            {
                if (e.dead || !e.Targetable || e.IsBoss || (e.Center - at).sqrMagnitude > 16f) continue;
                if (Has("sh_black_pull")) e.Push(at.x >= e.Center.x ? 1 : -1, Mathf.Max(0f, Mathf.Abs(at.x - e.Center.x) - 0.5f));
                if (Has("sh_black_stun")) e.StunFor(1f);
            }
        }
        /// <summary>The whisk: foam wets whoever it touches, the drag pulls them back to Tim on its way home.</summary>
        public static void Whisked(AttackData atk, Enemy e, bool back)
        {
            if (e.dead || !atk || atk != Content.Utensil("whisk")?.blow) return;
            if (Has("sh_whisk_foam")) e.status.Wetten(4f);
            if (back && Has("sh_whisk_drag") && Combat.Player && !e.IsBoss) e.Push(Combat.Player.body.pos.x >= e.Center.x ? 1 : -1, 1.6f);
        }
        /// <summary>The toaster's toast: the spring tosses a light beast, the burnt one lays heat.</summary>
        public static void Toasted(Enemy e)
        {
            if (Has("sh_toast_lift") && !e.IsBoss && e.data.weight == Weight.Light) e.TakeHit(new HitInfo { team = Team.Player, damage = 1f, point = e.Center, dir = 1f, knockDistance = 0.1f, knockTime = 0.1f, stun = 0.5f, launch = 10f, hitstopFrames = 1, source = "utensil" });
            if (Has("sh_toast_burn") && !e.dead) e.status.AddHeat(2);
        }
        /// <summary>The meat grinder bit: mince shoots out ahead; a beast ground to the end drops a cutlet (provision).</summary>
        public static void Ground(Enemy e, Vector2 at, int dir)
        {
            if (Has("sh_grind_spit") && Ready("sh_grind_spit", 0.5f)) Projectile.Shoot(at + new Vector2(dir * 1f, 0.2f), new Vector2(dir * 13f, 0f), 10f, Content.Spr("toast"), 0.55f);
            if (Has("sh_grind_cutlet") && e.dead && Ready("cutlet" + e.GetInstanceID(), 5f)) Provision.Spawn(e.Center);
        }
        /// <summary>A bun is gone: under the giant loaf it bakes and bursts among the beasts.</summary>
        public static void BunGone(Vector2 at) { if (Has("giant_karavai")) { Utensils.Blast(at, 2.2f, 20f, 0.3f, 0, null, 0.8f); Fx.I?.Spawn("vfx_crumbs", at, 0f, 1.6f, 1, 42); } }

        // ------------------------------------------------------------------ the bakery: dough and buns
        public static float DoughTime => Has("burnt") ? B("burnt") : 2f;
        public static int LayerMax => Has("puff_pastry") ? Mathf.RoundToInt(A("puff_pastry")) : 1;
        public static float RuskReach => Has("rusks") ? A("rusks") : 0f;
        /// <summary>The dough baked: a share of the damage it rose with, times its layers; burnt doubles it. Each bake can leave a bun.</summary>
        public static void Baked(Enemy e, float rose, int layers)
        {
            float pct = Mathf.Max(30f, A("meat_pie"), A("baguette") > 0f ? 30f : 0f) / 100f;
            float dmg = rose * pct * Mathf.Max(1, layers) * (Has("burnt") ? Mathf.Min(3f, A("burnt")) : 1f);
            Fx.I?.Spawn("vfx_crumbs", e.Center, 0f, 1.2f + 0.2f * layers, 1, 42); Sfx.I?.Play("pop", 0.7f, 0.8f, x: e.body.pos.x); e.fx.Squash(1.2f, 0.85f);
            if (CombatLog.Enabled) CombatLog.Add("dish", "bake");
            if (dmg > 0f) e.Scald(dmg);
            // adjarian khachapuri: the whole string bakes with it
            if (dmg > 0f && Has("adjarian_khachapuri") && e.status.Tied && !_sharing) { Proc("adjarian_khachapuri"); _sharing = true; foreach (var o in e.status.Tie.ToArray()) if (o != e && !o.dead) o.Scald(dmg); _sharing = false; }
            if (Has("kolobok_buns") && Utensils.Buns < Mathf.RoundToInt(A("kolobok_buns"))) { Utensils.SpawnKolobok(e.body.pos, e.Center.x >= (Combat.Player ? Combat.Player.body.pos.x : 0f) ? 1 : -1, 10f, 3); Proc("kolobok_buns"); }
        }

        // ------------------------------------------------------------------ every frame, frozen, burst
        public static void Tick(Player p, float dt)
        {
            if (Run == null || dt <= 0f || p.state == Player.State.Dead) return;
            if (Vigor > 0 && (_vigorT -= dt) <= 0f) { Vigor--; _vigorT = Has("americano") ? 4f : 2f; }
            Steam(p);
            if (_pieAt > 0f && GameTime.Now >= _pieAt) { if (p.HurtCount == _pieHurt) { Heal(_pieHeal * A("kulebyaka") / 100f); Proc("kulebyaka"); Fx.I?.Spawn("vfx_crumbs", p.Center, 0f, 1f, 1, 42); } _pieAt = -99f; }      // the second half of the pie only if nothing hit him
            if (_timHeat > 0 && (_timHeatT -= dt) <= 0f) { _timHeat--; _timHeatT = 2f; }
            Pips(p, _fire, _timHeat, new Color(1f, 0.45f, 0.2f, 0.9f), 1);
            // tiramisu: at full vigor the crust grows by itself
            if (Has("tiramisu") && Vigor >= 5) Crust(p, Mathf.Min(A("tiramisu"), p.Glaze / SyrupK + 20f * dt), 3f);
            // night shift: full vigor starts three seconds where every cooling runs twice as fast
            if (Has("night_shift") && Vigor >= 5 && !On(_nightUntil)) { _nightUntil = GameTime.Now + 3f; Vigor = 0; Proc("night_shift"); Fx.I?.Spawn("vfx_steam", p.Center, 0f, 1.6f, 1, Fx.CloudOrder); }
            if (On(_nightUntil)) for (int i = 0; i < 2; i++) Utensils.Ready[i] -= dt;
            // the giant loaf: the oven bakes a bun every four seconds of a fight
            if (Has("giant_karavai") && Combat.Near > 0 && Ready("giant_karavai", 4f)) { Utensils.SpawnKolobok(p.body.pos + new Vector2(p.facing * 0.8f, 0f), p.facing, 10f, 3); Proc("giant_karavai"); }
        }

        public static void Frozen(Enemy e) { }
        /// <summary>The sugar crust is broken, by a blow or by itself.</summary>
        public static void GlazeBroke(Player p) { if (Has("tiramisu")) Perk(Mathf.RoundToInt(B("tiramisu")), "tiramisu"); if (!Has("marshmallow")) return; Proc("marshmallow"); Utensils.Blast(p.Center, 2.8f, A("marshmallow"), 0.3f, 0, o => o.status.Caramelize(3f), 0.8f); Fx.I?.Spawn("vfx_jam-splash", p.Center, 0f, 1.8f, 1, 42); }
        public static float FireTime => 1f;
        public static void Shattered(Enemy e) { if (Has("ice_latte")) Perk(2, "ice_latte"); if (!Has("iceberg")) return; var at = e.Center; Proc("iceberg"); foreach (var o in Combat.Enemies.ToArray()) if (o != e && !o.dead && o.Targetable && (o.Center - at).sqrMagnitude < 9f) o.TakeHit(new HitInfo { team = Team.Player, damage = A("iceberg"), point = o.Center, dir = o.Center.x >= at.x ? 1 : -1, knockDistance = 0.4f, knockTime = 0.12f, stun = 0.3f, power = 1, hitstopFrames = 2, source = "ice" }); }
        /// <summary>Steam: fire meets water on one body.</summary>
        public static void Steam(Enemy e) { if (!Has("fire_ukha") || !Ready("ukha" + e.GetInstanceID(), 1f)) return; var at = e.Center; Proc("fire_ukha"); Fx.I?.Spawn("vfx_steam", at, 0f, 2.4f, 1, Fx.CloudOrder); Sfx.I?.Play("sizzle", 0.8f, 1.3f, x: at.x); Utensils.Blast(at, 2.4f, 0f, 0f, 0, o => o.status.Blinded(B("fire_ukha"))); }      // a cloud of steam: who is in it loses Tim
        public static void Popped(Vector2 at)
        {
            // the aging barrel: every tenth pop pays out provisions
            if (!Has("aging_barrel") || ++_bursts % 10 != 0) return;
            Proc("aging_barrel"); for (int i = 0; i < Mathf.RoundToInt(A("aging_barrel")); i++) Provision.Spawn(at + new Vector2((i - 2) * 0.3f, 0.3f));
        }

        // ------------------------------------------------------------------ the spicy cuisine: heat and its flare
        static int N(string id) => Mathf.Max(1, Mathf.RoundToInt(A(id)));
        static void Flame(Vector2 at, float size, float life) { var f = Fx.I?.Spawn("vfx_flame", at, 0f, size, 1, 42); if (f != null) { f.life = life; f.fadeFrom = life * 0.6f; } }

        /// <summary>Heat reached its top: a burst on the body (a good share of a beast's soup, a sliver of a boss's) that warms the neighbours.</summary>
        public static void Flared(Enemy e, float extra = 0f)
        {
            var at = e.Center;
            float max = e.data.hp * (e.elite ? Enemy.EliteHp : 1f) * Enemy.HpMult;
            float dmg = 22f + (e.IsBoss ? 0.02f : 0.06f) * max + extra;
            bool cold = e.status.Chilled || e.status.Frozen;
            Flame(at, 2.2f + 0.6f * e.body.size.x, 0.65f);
            Sfx.I?.Play("fire_land", 0.8f, 1.15f, x: at.x); Fx.I?.Shake(0.25f, Vector2.up);
            e.Scald(dmg);
            if (CombatLog.Enabled) CombatLog.Add("dish", "flare");
            // pepper ice cream: the flare does not spend the ice, the beast freezes halfway again
            if (cold && !e.dead && Has("pepper_ice_cream")) { if (!e.status.Frozen) e.status.Chill(Status.FrostMax * 0.5f); Proc("pepper_ice_cream"); }
            // kimchi bomb: the flare swells the neighbours at half strength (the burst lights it in Patch.Burst)
            if (Has("kimchi_bomb")) { Proc("kimchi_bomb"); foreach (var o in Combat.Enemies.ToArray()) if (o != e && !o.dead && (o.Center - at).sqrMagnitude < 2.6f * 2.6f) o.status.AddFerment(1, 0.5f); }
            // nachos: the whole flare runs down the cheese string, undivided
            if (Has("nachos") && e.status.Tied && !_sharing) { Proc("nachos"); _sharing = true; foreach (var o in e.status.Tie.ToArray()) if (o != e && !o.dead) o.Scald(dmg); _sharing = false; }
            if (Has("fire_espresso")) Perk(1, "fire_espresso");
            foreach (var o in Combat.Enemies.ToArray()) if (o != e && !o.dead && !o.asleep && (o.Center - at).sqrMagnitude < 2.6f * 2.6f) o.status.AddHeat(2);
            // fiery wings: the flare leaps on to the nearest body within reach and sets it off too
            if (Has("fiery_wings") && !_leaping)
            {
                Enemy to = null; float bd = A("fiery_wings") * A("fiery_wings");
                foreach (var o in Combat.Enemies) if (o != e && !o.dead && !o.asleep && (o.Center - at).sqrMagnitude < bd) { bd = (o.Center - at).sqrMagnitude; to = o; }
                if (to) { Proc("fiery_wings"); _leaping = true; Flame((at + to.Center) * 0.5f, 1.4f, 0.4f); to.status.AddHeat(Status.HeatMax); _leaping = false; }
            }
            var t = Combat.Player;
            if (t && Has("tikka") && (at - t.Center).sqrMagnitude < A("tikka") * A("tikka")) { t.OpenAnswer(e.dead ? null : e); Proc("tikka"); }
        }

        static bool _leaping;

        /// <summary>Wasabi: an attack gone through the roll leaves the attacker burning up.</summary>
        public static void Dodged(Enemy src)
        {
            if (Run == null || !src || src.dead || !Has("wasabi")) return;
            Flame(src.Center, 1.4f, 0.3f); src.status.AddHeat(N("wasabi")); Proc("wasabi");
        }

        /// <summary>Dragon chili: the heavy blow of the string breathes fire ahead; whoever is already hot in it flares.</summary>
        static void DragonBreath(Player p)
        {
            Proc("dragon_chili"); float len = B("dragon_chili");
            var r = new Rect(p.facing > 0 ? p.body.pos.x : p.body.pos.x - len, p.body.pos.y - 0.2f, len, 2.2f);
            for (int i = 0; i < 4; i++) { var f = Fx.I?.Spawn("vfx_flame", new Vector2(p.body.pos.x + p.facing * (0.9f + i * 0.85f), p.body.pos.y + 0.6f), 0f, 1.2f + 0.3f * i, p.facing, 42); if (f != null) { f.life = 0.35f + 0.06f * i; f.fadeFrom = 0.2f; f.velocity = new Vector2(p.facing * 3f, 0.3f); } }
            Sfx.I?.Play("fire_breath", 1f, 0.8f);
            Hit(r, A("dragon_chili"), p, e => { if (e.status.Heat >= 3) e.status.Flare(); else e.status.AddHeat(3); });
        }

        // ------------------------------------------------------------------ kills and statuses
        public static void Killed(Enemy e)
        {
            if (Run == null) return;
            if (e.status.Tied) { Untied(e); e.status.Untie(); }
            if (e.status.Wet && Has("salted_caramel") && Combat.Player) { Crust(Combat.Player, A("salted_caramel"), 6f); Proc("salted_caramel"); }
            if (e.status.Sticky && Has("meringue") && Combat.Player) { var t = Combat.Player; t.hp = Mathf.Min(t.MaxHp, t.hp + A("meringue")); Proc("meringue"); }
            if (e.status.Ferment > 0) e.status.Burst();
        }

    }
}
