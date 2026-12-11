using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>What every dish does. Tim, the gadgets and the statuses call these hooks; each hook asks which dishes of the run
    /// care. The numbers come from the dish asset times the dish's power (rarity and second helpings).</summary>
    public static class DishEffects
    {
        static RunSave Run => Game.Run;
        static float _hotUntil = -99f, _wasabiUntil = -99f, _syrupT; static int _kills, _bursts;
        static readonly Dictionary<string, float> _next = new();   // internal cooldowns, game time

        public static void Reset() { _next.Clear(); _hotUntil = _wasabiUntil = -99f; _syrupT = 0f; _kills = _bursts = 0; _rolled.Clear(); _firePt = new Vector2(-999f, 0f); }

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

        public static float DamageTaken(float dmg) => Run != null && Run.curse > 0 ? dmg * 2f : dmg;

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
            bool fire = Has("hot_roll"), sweet = Has("taffy"), wet = Has("slippery_roll");
            if (!fire && !sweet && !wet) return;
            var at = Feet(p);
            if (Mathf.Abs(p.body.pos.y - at.y) > 0.5f || (at - _firePt).sqrMagnitude < 0.7f * 0.7f) return;
            _firePt = at;
            if (fire) { Patch.Put(Patch.Kind.Fire, at, 1.1f, B("hot_roll"), A("hot_roll")); Proc("hot_roll"); }
            else if (wet) { Patch.Put(Patch.Kind.Oil, at, 1.4f, A("slippery_roll")); Proc("slippery_roll"); }
            else { Patch.Put(Patch.Kind.Caramel, at, 1.3f, A("taffy")); Proc("taffy"); }
        }
        static int _rollId = -1; static readonly HashSet<Enemy> _rolled = new();

        // ------------------------------------------------------------------ Snack, gadgets
        public static float SnackBonus() => (Has("kombucha") ? A("kombucha") : 0f) + (Has("donut") ? A("donut") : 0f) + (Has("sushi") ? A("sushi") : 0f) + (Has("ice_cream") ? A("ice_cream") : 0f) + (Game.Meta != null ? 10f * Game.Meta.Upgrade("tusk") : 0f);
        public static void Snack(Player p)
        {
            if (Has("kombucha")) { Patch.Put(Patch.Kind.Ferment, Feet(p), 4.2f, 1.6f, 1f); Proc("kombucha"); }
            if (Has("sushi")) { Utensils.Blast(p.Center, 3.4f, 0f, 0f, 0, e => { e.status.Wetten(5f); e.Push(e.Center.x >= p.Center.x ? 1 : -1, 1.6f); }); Fx.I?.Spawn("vfx_wave", Feet(p), 0f, 1.6f, 1, 42); Sfx.I?.Play("splash", 0.8f); Proc("sushi"); }
            if (Has("ice_cream")) { Utensils.Blast(p.Center, 3f, 0f, 0f, 0, e => e.status.Chill(Status.FrostMax)); Fx.I?.Spawn("vfx_ice", p.Center, 0f, 2f, 1, 42); Proc("ice_cream"); }
            if (Has("donut")) { p.Sugar(B("donut") * Cookbook.Power("donut"), 8f); Proc("donut"); }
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
            if (Has("frozen_veg")) { Utensils.Blast(at + new Vector2(0f, 0.5f), 3f, 0f, 0f, 0, e => e.status.Chill(A("frozen_veg"))); Fx.I?.Spawn("vfx_ice", at + new Vector2(0f, 0.5f), 0f, 1.6f, 1, 24); Proc("frozen_veg"); }
            if (Has("mustard")) { Patch.Put(Patch.Kind.Fire, at, 3f, B("mustard"), A("mustard")); Proc("mustard"); }
            if (Has("cotton_candy")) { Utensils.Blast(at + new Vector2(0f, 0.5f), 3f, 0f, 0f, 0, e => e.status.Caramelize(A("cotton_candy"), 0.5f)); var f = Fx.I?.Spawn("vfx_caramel", at + new Vector2(0f, 0.6f), 0f, 2.4f, 1, 24); if (f != null) f.life = 0.6f; Proc("cotton_candy"); }
        }

        /// <summary>Cod-liver oil: with a wet beast about the roll comes back sooner.</summary>
        public static float RollRest() { if (!Has("fish_oil")) return 1f; foreach (var e in Combat.Enemies) if (!e.dead && !e.asleep && e.status.Wet) { Proc("fish_oil"); return 1f - Mathf.Min(0.75f, A("fish_oil") / 100f); } return 1f; }

        // ------------------------------------------------------------------ every frame, frozen, burst
        public static void Tick(Player p, float dt)
        {
            if (Run == null || dt <= 0f || p.state == Player.State.Dead || !Has("syrup")) return;
            if (Combat.Near > 0 && p.Glaze <= 0f) { _syrupT += dt; if (_syrupT >= B("syrup")) { _syrupT = 0f; p.Sugar(A("syrup"), 20f); Proc("syrup"); } }
        }

        public static void Frozen(Enemy e) { if (Has("sundae") && Combat.Player) { var t = Combat.Player; t.hp = Mathf.Min(t.MaxHp, t.hp + A("sundae")); Proc("sundae"); } }
        public static float FrozenTime => Has("crushed_ice") ? 1f + A("crushed_ice") / 100f : 1f;
        public static void Shattered(Enemy e) { if (!Has("iceberg")) return; var at = e.Center; Proc("iceberg"); foreach (var o in Combat.Enemies.ToArray()) if (o != e && !o.dead && o.Targetable && (o.Center - at).sqrMagnitude < 9f) o.TakeHit(new HitInfo { team = Team.Player, damage = A("iceberg"), point = o.Center, dir = o.Center.x >= at.x ? 1 : -1, knockDistance = 0.4f, knockTime = 0.12f, stun = 0.3f, power = 1, hitstopFrames = 2, source = "ice" }); }
        /// <summary>Steam: fire meets water on one body.</summary>
        public static void Steam(Enemy e) { if (!Has("fire_ukha") || !Ready("ukha" + e.GetInstanceID(), 1f)) return; var at = e.Center; Proc("fire_ukha"); Fx.I?.Spawn("vfx_steam", at, 0f, 2.4f, 1, 42); Sfx.I?.Play("sizzle", 0.8f, 1.3f, x: at.x); Utensils.Blast(at, 2.4f, A("fire_ukha"), 0.4f, 1, null, 0.8f); }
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
