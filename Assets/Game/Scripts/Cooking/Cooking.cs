using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Kitchen
{
    public enum Cuisine { Spicy, Sea, Sweet, Ferment, Ice, Cheese, Coffee, Bakery }
    public enum DishSlot { Strike, Special, Roll, Utensil, Snack, Passive }
    public enum Flavor { None, Hot, Salty, Sweet, Sour, Bitter, Umami }

    /// <summary>The menu rules of a run (wiki design/run-menu, design/campfires): which dishes a campfire offers.</summary>
    public static class Cookbook
    {
        public static readonly float[] RarityPower = { 1f, 1.5f, 2f };
        public const int MaxLevel = 3;
        public const int DishPrice = 10, SecondPrice = 15;

        public static float Power(RunDish d) => RarityPower[Mathf.Clamp(d.rarity, 0, 2)] * (1f + 0.5f * (d.level - 1 + (DishEffects.Balanced ? 1 : 0)));      // the chef's balance: one more helping of everything
        public static float Power(string id) { var d = Game.Run?.Dish(id); return d == null ? 0f : Power(d); }

        /// <summary>The card's line, with the numbers this very card has.</summary>
        public static string Describe(DishData d, int rarity = 0, int level = 1)
        {
            float p = RarityPower[rarity] * (1f + 0.5f * (level - 1));
            var line = Loc.T($"dish.{d.id}.desc", Round(d.a * p), Round(d.b), Round(d.c));
            return d.flavor == Flavor.None ? line : line + " · " + Loc.T("flavor." + d.flavor);
        }
        static string Round(float v) => (v >= 10f ? Mathf.Round(v) : Mathf.Round(v * 10f) / 10f).ToString("0.#");

        static bool IsMain(DishSlot s) => s is DishSlot.Strike or DishSlot.Special or DishSlot.Roll;

        /// <summary>Cards for a campfire: cuisines of the menu and a new one while the menu has room, one dish of each once it is full,
        /// something for an empty main slot, heavier odds for dishes that go on with what is already cooked.</summary>
        public static List<RunDish> Offer(RunSave run, IReadOnlyList<DishData> all, ICollection<string> pool, System.Random rng, int count, ICollection<string> seen = null)
        {
            var can = all.Where(d => !d.fusion && !d.signature && !d.seasoning && d.sharpen == "" && pool.Contains(d.id) && run.Dish(d.id) == null).ToList();
            // a gadget dish without a gadget is an empty promise: only when there is nothing else
            if (run.utensils.All(u => u == "") && can.Count(d => d.slot != DishSlot.Utensil) >= count) can.RemoveAll(d => d.slot == DishSlot.Utensil);
            var picks = new List<DishData>();
            var menu = run.menu.Select(m => (Cuisine)m).ToList();

            DishData Draw(Func<DishData, bool> ok)
            {
                var from = can.Where(d => !picks.Contains(d) && ok(d)).ToList();
                if (from.Count == 0) return null;
                float Weight(DishData d)
                {
                    float w = 1f;
                    if (menu.Contains(d.cuisine)) w += 1f;
                    if (d.slot != DishSlot.Passive && run.dishes.Any(o => all.FirstOrDefault(x => x.id == o.id)?.slot == d.slot)) w *= 0.45f;   // would replace a dish
                    if (picks.Any(p => p.cuisine == d.cuisine)) w *= 0.25f;
                    if (picks.Any(p => p.slot == d.slot)) w *= 0.5f;
                    if (seen != null && seen.Contains(d.id)) w *= 0.02f;       // spice was paid for other dishes
                    return w;
                }
                float total = from.Sum(Weight), r = (float)rng.NextDouble() * total;
                foreach (var d in from) { r -= Weight(d); if (r <= 0f) return d; }
                return from[^1];
            }

            bool NewCuisine(DishData d) => picks.All(p => p.cuisine != d.cuisine);
            if (menu.Count >= 3) foreach (var c in menu.Take(count)) { var d = Draw(x => x.cuisine == c); if (d != null) picks.Add(d); }
            else
            {
                if (menu.Count > 0) { var d = Draw(x => menu.Contains(x.cuisine)); if (d != null) picks.Add(d); }
                var fresh = Draw(x => !menu.Contains(x.cuisine)); if (fresh != null) picks.Add(fresh);
            }
            while (picks.Count < count) { var d = Draw(NewCuisine) ?? Draw(_ => true); if (d == null) break; picks.Add(d); }

            // an empty main slot: at least one card for it
            bool mainFree = new[] { DishSlot.Strike, DishSlot.Special, DishSlot.Roll }.Any(s => run.dishes.All(o => all.FirstOrDefault(x => x.id == o.id)?.slot != s));
            bool Fills(DishData d) => IsMain(d.slot) && run.dishes.All(o => all.FirstOrDefault(x => x.id == o.id)?.slot != d.slot);
            if (mainFree && picks.Count > 0 && !picks.Any(Fills))
            {
                int last = picks.Count - 1;
                var old = picks[last]; picks.RemoveAt(last);
                picks.Add(Draw(d => Fills(d) && d.cuisine == old.cuisine) ?? Draw(Fills) ?? old);
            }

            // a fusion or a signature dish takes the place of one card
            var special = all.Where(d => (d.fusion || d.signature || d.seasoning || d.sharpen != "") && pool.Contains(d.id) && run.Dish(d.id) == null && Ready(d, run, all)).ToList();
            if (special.Count > 0 && picks.Count > 0 && rng.NextDouble() < 0.65)
            {
                // never the only card for an empty main slot
                var free = Enumerable.Range(0, picks.Count).Where(i => !mainFree || picks.Where((_, k) => k != i).Any(Fills)).ToList();
                if (free.Count > 0) picks[free[rng.Next(free.Count)]] = special[rng.Next(special.Count)];
            }

            bool spiced = seen != null && seen.Count > 0;
            var offer = picks.Select(d => new RunDish { id = d.id, rarity = Rarity(run, rng, spiced) }).ToList();
            // the pool is nearly eaten through: the same dish made better fills the empty place
            foreach (var own in run.dishes.Where(o => o.rarity < 2 && all.Any(d => d.id == o.id && !d.fusion && !d.signature && !d.seasoning && d.sharpen == "")).OrderBy(_ => rng.Next()))
            {
                if (offer.Count >= count && !(spiced && offer.All(o => seen.Contains(o.id)))) break;
                if (offer.Count >= count) offer.RemoveAt(offer.Count - 1);
                offer.Add(new RunDish { id = own.id, rarity = own.rarity + 1, level = own.level });
                if (offer.Count >= count) break;
            }
            return offer;
        }

        static int Rarity(RunSave run, System.Random rng, bool spiced)
        {
            double r = rng.NextDouble(), luck = 0.08 * run.route.Count + (spiced ? 0.2 : 0.0);
            return r < 0.06 + luck * 0.5 ? 2 : r < 0.28 + luck ? 1 : 0;
        }

        static int CountOf(Cuisine c, RunSave run, IReadOnlyList<DishData> all) => run.dishes.Count(o => { var d = all.FirstOrDefault(x => x.id == o.id); return d != null && !d.fusion && !d.signature && !d.seasoning && d.sharpen == "" && d.cuisine == c; });
        /// <summary>How many dishes of the run taste of this.</summary>
        public static int Tastes(Flavor f, RunSave run) => run == null ? 0 : run.dishes.Count(o => { var d = Content.Dish(o.id); return d && !d.seasoning && d.flavor == f; });
        /// <summary>A seasoning works once its flavor reaches the need; the chef's balance wants two each of four flavors.</summary>
        public static bool Seasoned(DishData d, RunSave run, float share = 1f) => d.flavor != Flavor.None ? Tastes(d.flavor, run) >= Mathf.CeilToInt(d.need * share)
            : System.Enum.GetValues(typeof(Flavor)).Cast<Flavor>().Count(f => f != Flavor.None && Tastes(f, run) >= Mathf.CeilToInt(d.need * share)) >= 4;
        /// <summary>A sharpening is for what Tim holds: a gadget in a slot or the weapon style he came with.</summary>
        public static bool Holds(string what, RunSave run) => what.Contains('/') ? run.weapon + "/" + run.aspect == what : run.utensils.Contains(what);

        /// <summary>Which dishes put a beast in which state. Two cuisines are not enough for a fusion: something has to light, wet or freeze.</summary>
        static readonly Dictionary<string, string[]> Makes = new()
        {
            ["burn"] = new[] { "pepper_steak", "hot_roll", "adjika", "kharcho", "mustard", "wasabi", "flambe", "dragon_chili" },
            ["ferment"] = new[] { "sauerkraut", "kvass", "pickled_utensil", "kombucha", "brine", "stinky_tofu", "kefir" },
            ["tie"] = new[] { "mozzarella", "fondue", "khachapuri_boat", "syrnik" },
            ["vigor"] = new[] { "espresso", "cappuccino", "coffee_to_go" },
            ["dough"] = new[] { "meat_pie", "baguette" },
            ["bun"] = new[] { "kolobok", "kolobok_buns" },
            ["caramel"] = new[] { "caramel_apple", "taffy", "cotton_candy", "honey_cake", "marshmallow" },
            ["wet"] = new[] { "fish_slap", "broth_wave", "sushi", "octopus", "fishing_net", "sea_breeze", "fried_squid" },
            ["frost"] = new[] { "frost_strike", "compote", "popsicle", "frozen_veg", "ice_cream", "snow_cone", "frappe", "icicle_candy" },
        };
        static string[] Needs(string fusion) => fusion switch
        {
            "fire_ukha" => new[] { "burn", "wet" }, "pepper_ice_cream" => new[] { "burn", "frost" }, "stroganina" => new[] { "wet", "frost" }, "glazed_chili" => new[] { "burn", "caramel" },
            "salted_caramel" => new[] { "caramel" }, "kimchi_bomb" => new[] { "ferment", "burn" }, "nachos" => new[] { "burn", "tie" }, "fire_espresso" => new[] { "burn", "vigor" },
            "fish_pie" => new[] { "wet", "bun" }, "honey_cheese_plate" => new[] { "caramel", "tie" }, "adjarian_khachapuri" => new[] { "dough", "tie" }, "latte" => new[] { "tie", "vigor" },
            "tiramisu" => new[] { "vigor" }, "ice_latte" => new[] { "frost", "vigor" }, "okroshka" => new[] { "ferment", "bun" }, _ => new[] { "ferment" },
        };
        public static bool Ready(DishData d, RunSave run, IReadOnlyList<DishData> all) =>
            d.seasoning ? Seasoned(d, run, 0.5f) : d.sharpen != "" ? Holds(d.sharpen, run) :
            d.fusion ? CountOf(d.cuisine, run, all) > 0 && CountOf(d.second, run, all) > 0 && Needs(d.id).All(n => Makes[n].Any(id => run.Dish(id) != null))
                     : CountOf(d.cuisine, run, all) >= 3 && run.Dish(d.key) != null;

        /// <summary>Takes a dish: it enters its slot (the old one leaves), its cuisine enters the menu.</summary>
        public static DishData Take(RunSave run, RunDish dish, IReadOnlyList<DishData> all)
        {
            var d = all.First(x => x.id == dish.id);
            DishData replaced = null;
            run.dishes.RemoveAll(o => o.id == d.id);      // the same dish made better takes its own place
            if (d.slot != DishSlot.Passive)
            {
                var old = run.dishes.Find(o => all.FirstOrDefault(x => x.id == o.id)?.slot == d.slot);
                if (old != null) { replaced = all.First(x => x.id == old.id); run.dishes.Remove(old); dish.level = Mathf.Max(dish.level, old.level); }      // the new dish takes the old one's helpings
            }
            run.dishes.Add(dish);
            if (d.seasoning || d.sharpen != "") return replaced;      // no cuisine of their own: the menu stays as it is
            foreach (var c in d.fusion ? new[] { d.cuisine, d.second } : new[] { d.cuisine })
                if (run.menu.Count < 3 && !run.menu.Contains((int)c)) run.menu.Add((int)c);
            return replaced;
        }

        public static DishData InSlot(RunSave run, DishSlot slot, IReadOnlyList<DishData> all)
        {
            if (run == null || slot == DishSlot.Passive) return null;
            foreach (var o in run.dishes) foreach (var d in all) if (d.id == o.id && d.slot == slot) return d;
            return null;
        }
    }
}
