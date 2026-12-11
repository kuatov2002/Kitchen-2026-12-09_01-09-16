using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kitchen
{
    /// <summary>What chests and tough beasts give, and the odds of a gadget.</summary>
    public static class Loot
    {
        public static void Chest(Level l, Chest.Kind kind, Vector2 at)
        {
            var run = Game.Run;
            int portions = kind switch { Kitchen.Chest.Kind.Plain => Random.Range(10, 14), Kitchen.Chest.Kind.Secret => Random.Range(12, 17), Kitchen.Chest.Kind.Arena => Random.Range(10, 14), Kitchen.Chest.Kind.Cursed => 20, _ => 0 };
            for (int i = 0; i < portions; i++) Provision.Spawn(at);
            if (kind != Kitchen.Chest.Kind.Timed) Coins.Drop(at, (kind == Kitchen.Chest.Kind.Cursed ? 20 : Random.Range(6, 11)) + (Game.Meta.Upgrade("till") > 0 ? 5 : 0));
            if (kind is Kitchen.Chest.Kind.Secret) Provision.Spawn(at, Provision.Kind.Spice);
            if (kind is Kitchen.Chest.Kind.Arena or Kitchen.Chest.Kind.Cursed) Goods(l, at);
            if (kind == Kitchen.Chest.Kind.Secret && Random.value < 0.5f) Goods(l, at);
            if (kind == Kitchen.Chest.Kind.Plain && Random.value < 0.3f) Provision.Spawn(at, Provision.Kind.Spice);
            if (kind == Kitchen.Chest.Kind.Cursed) { run.curse = 10; Sfx.I?.Play("curse", 0.9f); }
            if (kind == Kitchen.Chest.Kind.Timed) Game.I.OpenGift(2);
        }

        public static void Goods(Level l, Vector2 at)
        {
            var g = l.Biome.goods;
            if (g.Length > 0) Provision.Spawn(at, Provision.Kind.Goods, g[Random.Range(0, g.Length)]);
        }

        public static void EliteBonus(Level l, Enemy e)
        {
            if (Random.value < 0.7f) Goods(l, e.Center);
            else Provision.Spawn(e.Center, Provision.Kind.Spice);
        }

        /// <summary>Both delicacies of the biome before it and the trophy for the storeroom.</summary>
        public static void BossReward(Level l, Enemy e)
        {
            string name = l.Biome.boss;
            foreach (var g in l.Biome.goods) Provision.Spawn(e.Center, Provision.Kind.Goods, g);
            Provision.Spawn(e.Center, Provision.Kind.Goods, "trophy_" + name);
            if (!l.Run.bosses.Contains(name)) l.Run.bosses.Add(name);
            Game.Meta.SetFlag("boss:" + name); Game.Meta.SetFlag("lastboss:" + name);
            Telemetry.Log("boss", name, Mathf.RoundToInt(l.Time).ToString());
        }

        public static string Gadget(System.Random rng, ICollection<string> except = null)
        {
            var can = Game.Meta.utensils.Where(u => Content.Utensil(u) && !Game.Run.utensils.Contains(u) && (except == null || !except.Contains(u))).ToList();
            return can.Count == 0 ? "" : can[rng.Next(can.Count)];
        }
    }

    public static class Coins
    {
        public static void Drop(Vector2 at, int n) { for (int i = 0; i < n; i++) Provision.Spawn(at, Provision.Kind.Coin); }
    }

    /// <summary>A guest's order: three trials, one at a time, the reward is the guest's gift.</summary>
    public static class Vip
    {
        public static readonly string[] Kinds = { "elites", "goods", "clean" };
        public static int Need(string kind) => kind == "goods" ? 2 : 3;

        public static void Accept(string kind, string from) { var r = Game.Run; r.vip = kind; r.vipFrom = from; r.vipLeft = kind == "goods" ? Mathf.Max(1, Need(kind) - SaveSystem.Total(r.goods)) : Need(kind); if (kind == "elites") Level.I.Garnish(); Telemetry.Log("vip", "taken", kind); }
        public static void Killed(Level l, Enemy e) { if (Game.Run.vip == "elites" && e.elite) Step(); }
        public static void Found() { if (Game.Run.vip == "goods") Step(); }
        /// <summary>A blow in a room that had been clean so far: one seal drops, and it is seen at once that this room will not count.</summary>
        public static void Spoiled(Level l)
        {
            if (Game.Run == null || Game.Run.vip != "clean" || l.Current == null || l.Current.cleared || l.Current.hurtMark != Combat.Player.HurtCount - 1) return;
            Floaters.Show(Content.Spr("vip_mark"), Combat.Player.Center + new Vector2(0f, 1.2f), 0.3f); Sfx.I?.Play("ui_refuse", 0.6f, 0.9f, 0f);
        }
        public static void CleanRoom(Level l) { if (Game.Run.vip == "clean") Step(); }

        static void Step()
        {
            var r = Game.Run;
            if (r.vipLeft <= 0) return;
            r.vipLeft--;
            Sfx.I?.Play("pickup", 0.7f, 0.8f + 0.2f * (Need(r.vip) - r.vipLeft));
            int need = Need(r.vip), got = need - r.vipLeft;
            for (int i = 0; i < need; i++) Floaters.Show(Content.Spr("vip_mark"), Combat.Player.Center + new Vector2((i - (need - 1) * 0.5f) * 0.75f, 1.2f), i < got ? 1f : 0.3f);
            if (r.vipLeft > 0) return;
            Telemetry.Log("vip", "done", r.vip);
            string kind = r.vip; r.vip = "";
            Game.I.VipReward(kind);
        }
    }

    /// <summary>Which Michelin stars are on (wiki design/michelin-stars).</summary>
    public static class Stars
    {
        static readonly string[] Early = { "oversalted", "hungry", "garnish", "fussy", "less_snack", "small_portions" }, Late = { "stingy_lift", "empty_purse", "inspection", "while_hot", "no_seconds", "strict" };
        public static IEnumerable<string> All => Content.Biome("king") != null ? Early.Concat(Late) : Early;
        /// <summary>What the stars do to every beast, set once a run begins.</summary>
        public static void Apply() { Enemy.HpMult = On("oversalted") ? 1.3f : 1f; Enemy.PaceMult = On("hungry") ? 1.15f : 1f; }
        /// <summary>Spikes, ovens, icicles and steam under the sanitary inspection.</summary>
        public static float Trap => On("inspection") ? 2f : 1f;
        public static bool On(string id) => Game.Meta != null && Game.Run != null && Game.Meta.stars.Contains(id);
    }

}
