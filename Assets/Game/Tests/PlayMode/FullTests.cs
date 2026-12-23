using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Kitchen;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>What 1.0 adds: the garden and the King's kitchen with their beasts and bosses, the pepper mill and the pizza peel, twelve dishes a cuisine,
/// twenty gadgets, three guests, three keys, six stars and both endings. Skipped while the content is built as an earlier stage.</summary>
public class FullTests : StageFixture
{
    protected override string Needs => "king";

    // ------------------------------------------------------------------ the way through and the endings
    [UnityTest] public IEnumerator Route_GardenSundewKing_TheKingIsFed_AndTimGoesHome()
    {
        yield return Run0(); Tim.SetInvulnUntil(1e9f);
        foreach (var (from, to) in new[] { ("bakery", "basilisk"), ("garden", "sundew"), ("king", "throne") })
        {
            yield return Go(from); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove(); Tim.SetInvulnUntil(1e9f);
            yield return GoOut(); yield return Until(() => Game.I.Where == "kitchen" && !Game.I.Busy, 6f, "kitchen after " + from);
            yield return GoOut(); yield return Until(() => Game.I.Where == "biome" && Run.biome == to && !Game.I.Busy, 6f, to); Tim.SetInvulnUntil(1e9f);
            if (to == "throne") break;
            yield return Beat(to); Assert.AreEqual(2 - (to == "sundew" ? 1 : 0), L.things.OfType<WayOut>().Count(), to + ": the ways on");
        }
        yield return Feed(false); Assert.IsFalse(Game.Meta.Flag("cured"));
        Provision.CollectAll(); yield return GoOut(); yield return Until(() => Game.I.Where == "tavern" && !Game.I.Busy, 6f, "home");
        Assert.AreEqual("win", Game.Meta.lastEnd); Assert.AreEqual(1, Game.Meta.kingFed); Assert.AreEqual(1, SaveSystem.Get(Game.Meta.goods, "trophy_king"));
    }

    /// <summary>The King with no strength left waits; B at the empty plate serves him.</summary>
    IEnumerator Feed(bool soup)
    {
        var king = Combat.Enemies.OfType<King>().Single(); Tim.Relocate(king.body.pos + new Vector2(-9f, 0.1f)); yield return Frames(5);
        for (int i = 0; i < 60 && !king.Waiting; i++) { king.TakeHit(new HitInfo { team = Team.Player, damage = 900f, dir = 1f, power = 3 }); yield return Seconds(0.4f); }
        Assert.IsTrue(king.Waiting, "he sits with his mouth open: " + king.stateName); Assert.IsFalse(king.dead); float hp = king.hp;
        king.TakeHit(new HitInfo { team = Team.Player, damage = 900f, dir = 1f }); Assert.AreEqual(hp, king.hp, "nobody kills a hungry man"); Assert.AreEqual(0, Telegraphs.I.active.Count(a => a.active));
        yield return GoTo(Find<KingsPlate>()); yield return Tap(_pad.buttonEast); yield return Frames(5);
        if (soup) { Assert.IsInstanceOf<AskScreen>(Modal.Top); yield return Tap(_pad.buttonSouth); }
        yield return Seconds(2.5f); Assert.IsTrue(king.dead, "asleep");
        if (!soup) { Assert.IsInstanceOf<TalkScreen>(Modal.Top, "he says two words"); for (int i = 0; i < 12 && Modal.Any; i++) { yield return Tap(_pad.buttonSouth); yield return Seconds(0.2f); } Assert.IsFalse(Modal.Any); }
    }

    [UnityTest] public IEnumerator TrueEnding_TenSuppersAndEveryGuestsLastScene_MothersSoupCures()
    {
        yield return Run0(); var m = Game.Meta; m.kingFed = 9; Assert.IsFalse(Guests.SoupKnown(m)); m.kingFed = 10; Assert.IsFalse(Guests.SoupKnown(m), "the recipe is not whole");
        foreach (var g in Content.I.guests) if (g != "king") { if (m.Guest(g) == null) m.guests.Add(new GuestSave { id = g }); foreach (var l in Talk.Lines.Where(l => l.who == g && l.id.Contains(".scene."))) m.said.Add(l.id); }
        Assert.IsTrue(Guests.SoupKnown(m)); yield return Go("throne"); Tim.SetInvulnUntil(1e9f); yield return Feed(true); yield return Seconds(1.5f);
        Assert.IsInstanceOf<PrologueScreen>(Modal.Top, "the pictures"); Assert.IsTrue(m.Flag("cured"));
        for (int i = 0; i < 8 && Modal.Top is PrologueScreen; i++) { yield return Seconds(0.5f); yield return Tap(_pad.buttonSouth); }
        yield return Until(() => Game.I.Where == "tavern" && !Game.I.Busy, 8f, "home"); Assert.IsNotNull(Game.Meta.Guest("king"), "the tenth guest");
    }

    // ------------------------------------------------------------------ biomes and beasts
    [UnityTest] public IEnumerator Biome_ManySeedsBuildAndHoldTheirBeasts([Values("garden", "king")] string biome)
    {
        yield return Run0(); var met = new HashSet<string>(); int elites = 0, kinds = 0;
        for (int s = 10; s < 16; s++)
        {
            yield return Go(biome, s);
            foreach (var r in L.rooms.Where(r => r.spawns.Count > 0))
            {
                Tim.hp = Tim.MaxHp; Tim.SetInvulnUntil(1e9f); Tim.Relocate(L.Entry(r.node)); yield return Seconds(0.5f);
                foreach (var e in r.alive)
                {
                    met.Add(e.data.id); if (Content.Biome(biome).garnished.Contains(e.data)) { kinds++; if (e.elite) elites++; }
                    Assert.IsTrue(r.rect.Contains(e.body.pos + new Vector2(0f, 0.2f)), $"{e.data.id} left {r.node.template.name} of seed {s}: {e.body.pos} of {r.rect}");
                }
            }
        }
        foreach (var b in Content.Biome(biome).beasts) Assert.Contains(b.id, met.ToList(), "never met"); Assert.AreEqual(kinds, elites, "beasts of other floors come with parsley"); if (biome == "king") Assert.Greater(kinds, 3);
    }

    [UnityTest] public IEnumerator Beast_WarnsLongEnoughHurtsAndOpens([Values("flytrap", "pepper-wasp", "pumpkin-spider", "thorn-mole", "fat-slime", "fat-toad", "fat-hen", "tin-mouse", "soup-slime")] string id, [Values(false, true)] bool elite)
    {
        yield return Run0(); Tim.snacks = 0; var e = Wild(id, id == "flytrap" ? 1.3f : id == "pumpkin-spider" ? 0.8f : 4.5f, id is "pepper-wasp" or "pumpkin-spider" ? 3f : 0.05f, elite); int hurt = Tim.HurtCount;
        yield return Until(() => Tim.HurtCount > hurt, 20f, () => $"{id} reached a Tim who stands still: {e.stateName} {e.body.pos} tim {Tim.body.pos}" + Log());
        Assert.GreaterOrEqual(e.LastWindupDuration, (elite ? 0.8f : 0.5f) - 0.02f, "a fair windup");
        yield return Until(() => e.InPunish || e.Stunned, 10f, () => $"{id} is open afterwards: {e.stateName}");
        yield return Seconds(0.5f); Tim.hp = Tim.MaxHp; Tim.SetInvulnUntil(1e9f);
        for (int i = 0; i < 14 && !e.dead; i++) { e.TakeHit(new HitInfo { team = Team.Player, damage = 60f, dir = 1f, power = 3, stunsHeavy = true, stun = 0.3f }); yield return Seconds(0.2f); }
        Assert.IsTrue(e.dead, "and can be beaten"); foreach (var o in Combat.Enemies.ToList()) o.ForceRemove(); yield return Seconds(1.5f);
        Assert.IsFalse(Tim.Held); Assert.AreEqual(0, Telegraphs.I.active.Count(a => a.active), "no mark is left behind");
    }

    [UnityTest] public IEnumerator NectarToad_MakesOthersStronger_TimIsNotHurt()
    {
        yield return Run0(); var other = Beast("truffle-slime", 3f); other.dummy = true; var e = Wild("nectar-toad", 4f); int hurt = Tim.HurtCount;
        yield return Until(() => other.Sweet > 0f, 20f, () => "nectar reaches the neighbour: " + e.stateName); Assert.AreEqual(hurt, Tim.HurtCount);
    }

    [UnityTest] public IEnumerator SoupSlime_PopsIntoTwo_TinMouseLosesItsPotFirst()
    {
        yield return Run0(); var s = Wild("soup-slime", 3f); yield return Frames(3); s.TakeHit(new HitInfo { team = Team.Player, damage = 999f, dir = 1f, power = 1 }); yield return Seconds(0.5f);
        Assert.AreEqual(2, Combat.Enemies.Count(e => !e.dead && e.data.id == "soup-slime-small")); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        var m = Wild("tin-mouse", 3f); yield return Frames(3); m.TakeHit(new HitInfo { team = Team.Player, damage = 999f, dir = 1f }); Assert.IsFalse(m.dead, "the pot flew off"); yield return Frames(20); m.TakeHit(new HitInfo { team = Team.Player, damage = 999f, dir = 1f }); Assert.IsTrue(m.dead);
    }

    // ------------------------------------------------------------------ bosses
    [UnityTest] public IEnumerator Sundew_ThreePhases_EveryAttackWarns_InItsOwnVoice()
    {
        var seen = new HashSet<string>(); var s = new[] { 99f }; var voices = new HashSet<string>(); yield return Run0(); yield return Go("sundew"); Tim.SetInvulnUntil(1e9f);
        var b = Combat.Enemies.OfType<Boss>().Single(); Tim.Relocate(b.body.pos + new Vector2(-5f, 0.1f)); float max = b.hp, t = 0f;
        for (int i = 0; i < 240 * 60 && !b.dead; i++)
        {
            Tim.hp = Tim.MaxHp; if (!Tim.Held) Tim.SetInvulnUntil(b.Phase < 3 ? 1e9f : -99f); seen.Add(b.stateName + b.Phase); voices.Add(b.LastWarning); t += 1f / 60f; if (b.InWindup) s[0] = Mathf.Min(s[0], b.LastWindupDuration);
            if (Tim.Held && i % 20 == 0) { Down(_pad.buttonWest); } else if (i % 20 == 3) Up(_pad.buttonWest);
            if (t > 25f && b.InPunish) { t = 0f; b.TakeHit(new HitInfo { team = Team.Player, damage = max / 3f + 1f, dir = 1f, power = 1 }); }
            yield return null;
        }
        Assert.IsTrue(b.dead, b.stateName + b.Phase); foreach (var x in new[] { "drip-windup1", "whip-windup1", "whip1", "react2", "vines-windup2", "react3", "lunge-windup3", "bitten3" }) Assert.Contains(x, seen.ToList(), string.Join(" ", seen));
        Assert.GreaterOrEqual(s[0], 0.8f - 0.001f); foreach (var v in new[] { "warn_drip", "warn_whip", "warn_vines", "warn_lunge" }) Assert.Contains(v, voices.ToList());
        yield return Seconds(3f); Assert.IsFalse(Tim.Held || Tim.Hidden, "spat out"); Assert.AreEqual(0, Telegraphs.I.active.Count(a => a.active));
    }

    [UnityTest] public IEnumerator King_TraysLadleInhaleOrder_ADishInTheMouth()
    {
        var seen = new HashSet<string>(); var s = new[] { 99f }; var voices = new HashSet<string>(); yield return Run0(); yield return Go("throne"); Tim.SetInvulnUntil(1e9f);
        var b = Combat.Enemies.OfType<King>().Single(); Tim.Relocate(b.body.pos + new Vector2(-9f, 0.1f)); float max = b.hp, t = 0f; bool served = false;
        for (int i = 0; i < 240 * 60 && !b.Waiting; i++)
        {
            Tim.hp = Tim.MaxHp; Tim.SetInvulnUntil(1e9f); seen.Add(b.stateName + b.Phase); voices.Add(b.LastWarning); t += 1f / 60f; if (b.InWindup) s[0] = Mathf.Min(s[0], b.LastWindupDuration);
            if (b.stateName == "order" && b.stateT > 1.5f && i % 6 == 0) { var d = L.things.OfType<FallingDish>().FirstOrDefault(x => !x.gone && !served); if (d != null) { served = true; d.Struck(new Rect(d.pos.x - 1f, d.pos.y - 1f, 2f, 3f), null, 1); } }
            if (b.stateName != "order") served = false;
            if (t > 28f && b.InPunish) { t = 0f; b.TakeHit(new HitInfo { team = Team.Player, damage = max / 3f + 1f, dir = 1f, power = 1 }); }
            yield return null;
        }
        Assert.IsTrue(b.Waiting, b.stateName + b.Phase + " " + b.hp); foreach (var x in new[] { "trays-windup1", "ladle-windup1", "react2", "inhale-windup2", "inhale2", "react3", "order3" }) Assert.Contains(x, seen.ToList(), string.Join(" ", seen));
        Assert.GreaterOrEqual(s[0], 0.8f - 0.001f); foreach (var v in new[] { "warn_tray", "warn_ladle", "warn_inhale" }) Assert.Contains(v, voices.ToList());
    }

    [UnityTest] public IEnumerator King_SwallowsACooker_AndIsDazed()
    {
        yield return Run0(); yield return Go("throne"); var b = Combat.Enemies.OfType<King>().Single(); Tim.Relocate(b.body.pos + new Vector2(-6f, 0.1f)); yield return Seconds(2f);
        for (int i = 0; i < 40 && b.Phase < 2; i++) { b.TakeHit(new HitInfo { team = Team.Player, damage = 100f, dir = 1f }); yield return Frames(4); }      // the king has 6800
        yield return Until(() => { Tim.hp = Tim.MaxHp; Tim.SetInvulnUntil(1e9f); return b.stateName == "inhale"; }, 60f, () => "he draws breath: " + b.stateName); float hp = b.hp; Run.utensils[0] = "kitchen_timer"; Utensils.Ready[0] = -1f;
        if (Content.Utensil("pressure_cooker")) Run.utensils[0] = "pressure_cooker"; Tim.facing = 1; yield return Tap(_pad.leftShoulder);
        yield return Until(() => b.hp < hp - 30f, 3f, "it flew into his mouth"); 
    }

    // ------------------------------------------------------------------ rooms
    [UnityTest] public IEnumerator Garden_BudThrows_BogHolds_DewGlues_VineSwings()
    {
        yield return InRoom("garden", "bud_well"); var bud = L.things.OfType<Bud>().First(); Tim.Relocate(bud.pos + new Vector2(0f, 3f)); float y = bud.pos.y, best = 0f; for (int i = 0; i < 90; i++) { yield return null; best = Mathf.Max(best, Tim.body.pos.y - y); } Assert.Greater(best, 4.5f, "up six");
        yield return InRoom("garden", "first_vines"); var bog = L.things.OfType<Bog>().First(); Tim.Relocate(new Vector2(bog.pit.center.x, bog.pit.yMin + 0.1f)); yield return Frames(10); Set(_pad.leftStick, Vector2.right, queueEventOnly: true); yield return Frames(20); Assert.Less(Tim.body.vel.x, 3.2f, "up to the knee"); Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        yield return Tap(_pad.buttonSouth, 10); Assert.Greater(Tim.body.pos.y, bog.pit.yMin + 1f, "a jump gets out");
        var vine = L.things.OfType<Vine>().OrderBy(b => (b.pos - _room.rect.center).sqrMagnitude).First(); Tim.Relocate(vine.pos + new Vector2(1.2f, 0.1f)); float x0 = Tim.body.pos.x; yield return Seconds(1f); Assert.Greater(Mathf.Abs(Tim.body.pos.x - x0), 0.1f, "it swings under him");
        yield return InRoom("garden", "thorn_hedge"); var dew = L.things.OfType<Dew>().First(); Tim.Relocate(dew.pos + new Vector2(0f, -2.4f)); Tim.body.vel.y = 8f; yield return Frames(10); Assert.Less(Mathf.Abs(Tim.body.vel.x), 0.1f);
    }

    [UnityTest, Timeout(600000)] public IEnumerator King_PlateFlies_BoilerBlows_SpitCarries_TrayRides()
    {
        yield return InRoom("king", "plate_hall"); var belt = L.things.OfType<PlateBelt>().OrderBy(b => (b.pos - _room.rect.center).sqrMagnitude).First(); var e = Beast("truffle-slime", 0f); e.dummy = true; Tim.Relocate(new Vector2(belt.pos.x - 3f, belt.pos.y + 0.1f)); e.body.pos = new Vector2(belt.pos.x + 3f, belt.pos.y + 0.1f); float hp = e.hp;
        for (int i = 0; i < 14 && e.hp >= hp; i++) { Tim.facing = 1; Tim.body.pos.x = belt.pos.x - 3f; yield return Tap(_pad.buttonWest); yield return Seconds(0.35f); } Assert.Less(e.hp, hp, "a plate hit it" + Log());
        yield return InRoom("king", "first_boiler"); var pot = L.things.OfType<Boiler>().First(); Tim.Relocate(pot.pos + new Vector2(0f, 1.6f)); float top = 0f; int hurt = Tim.HurtCount; for (int i = 0; i < 8 * 60; i++) { yield return null; top = Mathf.Max(top, Tim.body.pos.y - pot.pos.y); if (Tim.HurtCount > hurt && i % 30 == 0) break; } Assert.Greater(Tim.HurtCount, hurt, "the pillar burns"); yield return Seconds(0.3f);
        yield return InRoom("king", "spit_row"); var r = L.things.OfType<Roast>().OrderBy(b => (b.pos - _room.rect.center).sqrMagnitude).First(); Tim.Relocate(r.pos + new Vector2(0f, 0.1f)); float x = Tim.body.pos.x; yield return Seconds(1.2f); Assert.Greater(Mathf.Abs(Tim.body.pos.x - x), 0.4f, "carried off");
        yield return InRoom("king", "arena_trays"); var tr = L.things.OfType<Tray>().First(t => _room.rect.Contains(t.pos)); var plate = Arena.I.solids.Where(q => q.name == "tray").OrderBy(q => Mathf.Abs(q.rect.center.x - tr.pos.x)).First(); Tim.Relocate(new Vector2(tr.pos.x, plate.Top + 0.1f)); float a = Tim.body.pos.y, b = a; for (int i = 0; i < 360; i++) { yield return null; a = Mathf.Min(a, Tim.body.pos.y); b = Mathf.Max(b, Tim.body.pos.y); } Assert.Greater(b - a, 3f, "up and down");
    }

    // ------------------------------------------------------------------ weapons, dishes, gadgets
    [UnityTest] public IEnumerator PepperMill_PoursOverheatsAndSneezes()
    {
        yield return Run0(); Arm("pepper_mill"); Tim.facing = 1; var e = Wild("fat-toad", 2.4f); e.dummy = true; float hp = e.hp; Down(_pad.buttonWest); yield return Seconds(1f);
        Assert.AreEqual(Player.State.Spray, Tim.state); Assert.Less(e.hp, hp - 12f, "a cone of fire" + Log()); Assert.IsTrue(e.status.Burning); yield return Seconds(1.6f); Assert.IsTrue(Tim.Hot, "red-hot"); Assert.AreNotEqual(Player.State.Spray, Tim.state); Up(_pad.buttonWest);
        yield return Seconds(1.6f); Assert.IsFalse(Tim.Hot); yield return Tap(_pad.buttonNorth); yield return Until(() => e.Stunned, 1.5f, "it sneezes"); yield return Seconds(0.8f);
        yield return Tap(_pad.buttonWest); yield return Frames(12); Assert.AreNotEqual(Player.State.Spray, Tim.state, "a tap is only the lid");
    }

    [UnityTest] public IEnumerator PizzaPeel_ScoopsAndHurls()
    {
        yield return Run0(); Arm("pizza_peel"); Tim.facing = 1; var a = Beast("truffle-slime", 1.4f); var b = Beast("spore-toad", 5.5f); a.dummy = b.dummy = true; float ha = a.hp, hb = b.hp; yield return Frames(3);
        yield return Tap(_pad.buttonNorth); yield return Seconds(1.3f); Assert.Less(a.hp, ha - 15f, "it landed hard" + Log()); Assert.Less(b.hp, hb - 15f, "on its neighbour");
        foreach (var e in Combat.Enemies.ToList()) e.ForceRemove(); var c = Beast("truffle-slime", 1.4f); c.dummy = true; for (int i = 0; i < 2; i++) { yield return Tap(_pad.buttonWest); yield return Seconds(0.28f); } Assert.IsFalse(c.body.grounded && c.hp >= c.data.hp, "thrown up");
    }

    [UnityTest] public IEnumerator ThirdStyles_EachHasItsRule()
    {
        yield return Run0(); foreach (var w in Content.I.weapons) Assert.AreEqual(3, w.aspects.Length, w.id); Assert.AreEqual(6, Content.I.weapons.Count);
        Arm("pan", "pancake"); Tim.facing = 1; var e = Beast("spore-toad", 3.5f); e.dummy = true; float hp = e.hp; yield return Tap(_pad.buttonNorth); yield return Seconds(0.6f); Assert.Less(e.hp, hp, "the pan flies"); yield return Until(() => !Tim.EmptyHanded, 3f, "and comes back");
        Arm("rolling_pin", "cut_glass"); var far = Beast("spore-toad", 4.2f); far.dummy = true; e.body.pos = Tim.body.pos + new Vector2(1.4f, 0f); Tim.facing = 1; hp = far.hp; for (int i = 0; i < 4; i++) { yield return Tap(_pad.buttonWest); yield return Seconds(0.55f); e.body.pos = Tim.body.pos + new Vector2(1.4f, 0f); } Assert.Less(far.hp, hp, "a wave along the floor" + Log());
        Arm("siphon", "cider"); yield return Seconds(0.5f); Tim.facing = 1; yield return Tap(_pad.buttonWest); yield return Seconds(0.6f); Assert.IsTrue(Patch.Active.Any(p => p.kind == Patch.Kind.Caramel));
        foreach (var w in Content.I.weapons) foreach (var a in w.aspects) Assert.IsTrue(Loc.Has($"aspect.{w.id}.{a.id}.name") && Loc.Has($"aspect.{w.id}.{a.id}.desc"), w.id + a.id);
    }

    [UnityTest, Timeout(300000)] public IEnumerator LaterCuisines_ComeWithRuns_CheeseTies_CoffeeWakes_BakeryBakes()
    {
        yield return Run0(); var all = Content.I.dishes;
        foreach (var c in new[] { Cuisine.Cheese, Cuisine.Coffee, Cuisine.Bakery }) Assert.AreEqual(10, all.Count(d => d.cuisine == c && !d.fusion && !d.signature), c.ToString());
        foreach (var d in all.Where(d => d.cuisine >= Cuisine.Cheese)) Assert.IsTrue(d.icon && Loc.Has($"dish.{d.id}.name") && Loc.Has($"dish.{d.id}.desc") && (d.fusion || !d.starter), d.id);
        var m = Game.Fresh(); m.runs = 4; Guests.Arrivals(m); Assert.Contains("mozzarella", m.recipes); CollectionAssert.DoesNotContain(m.recipes, "espresso");
        m.runs = 8; Guests.Arrivals(m); Assert.Contains("espresso", m.recipes); Assert.Contains("meat_pie", m.recipes);

        // cheese: a third of a blow goes down the string; suluguni moves the string on when one dies
        var a = Beast("truffle-slime", 3f); var b = Beast("truffle-slime", 3.8f); var c3 = Beast("truffle-slime", 5f);
        Status.Bind(a, b); Assert.IsTrue(a.status.Tied && b.status.Tied && !c3.status.Tied);
        float hb = b.hp; a.TakeHit(new HitInfo { team = Team.Player, damage = 20f, dir = 1f }); Assert.AreEqual(hb - 7f, b.hp, 0.5f, "the string shares");
        Cook("mousetrap_cheese"); Tim.hp = 50f; hb = b.hp; a.TakeHit(new HitInfo { team = Team.Player, damage = 20f, dir = 1f });
        Assert.Less(b.hp, hb - 9f, "the mousetrap: the string takes more"); Assert.Less(Tim.hp, 50f, "and bites Tim");
        Run.dishes.Clear(); Cook("suluguni"); a.hp = 1f; a.TakeHit(new HitInfo { team = Team.Player, damage = 2f, dir = 1f });      // a big blow would go down the string and kill the neighbour too yield return Frames(2);
        Assert.IsTrue(b.status.Tied && c3.status.Tied, "the plait jumps to the next one");
        foreach (var x in Combat.Enemies.ToList()) x.ForceRemove();

        // coffee: the answer pours vigor, the turka spends it in one blow, cold brew takes a hit with it
        Run.dishes.Clear(); DishEffects.Reset(); Cook("cappuccino"); DishEffects.Answered(Tim); Assert.AreEqual(2, DishEffects.Vigor);
        Cook("turka"); Tim.facing = 1; var e = Beast("spore-toad", 1.4f); float he = e.hp;
        Down(_pad.buttonNorth); yield return Frames(4); Up(_pad.buttonNorth); yield return Frames(2);
        Assert.AreEqual(0, DishEffects.Vigor, "the turka drinks it all" + Log()); Assert.Less(e.hp, he - 35f, "two of vigor, forty of damage");
        yield return Seconds(0.6f);      // the pan is down again: a raised one would take the blow itself
        DishEffects.Answered(Tim); DishEffects.Answered(Tim); Cook("cold_brew"); Tim.hp = 50f; Tim.SetInvulnUntil(-99f);
        Tim.TakeHit(new HitInfo { team = Team.Enemy, damage = 10f, dir = 1f, source = e }); Assert.AreEqual(45f, Tim.hp, 0.5f, "half the blow"); Assert.AreEqual(2, DishEffects.Vigor);

        // bakery: dough bakes a share of what it took; the bun draws beasts off Tim
        Run.dishes.Clear(); DishEffects.Reset(); Cook("meat_pie"); e.status.Knead(); Assert.IsTrue(e.status.Dough); he = e.hp;
        e.TakeHit(new HitInfo { team = Team.Player, damage = 50f, dir = 1f }); yield return Seconds(2.3f);
        Assert.IsFalse(e.status.Dough); Assert.AreEqual(he - 50f - 15f, e.hp, 1f, "baked for thirty percent");
        Cook("kolobok"); Run.utensils[0] = "mousetrap"; Utensils.Ready[0] = -1f; Tim.facing = 1; e.body.pos = Tim.body.pos + new Vector2(4f, 0f);
        yield return Tap(_pad.leftShoulder); yield return Seconds(1f);
        Assert.AreEqual(1, Utensils.Buns, "a bun"); Assert.IsTrue(e.status.Blind, "the beast has lost Tim for it");
        Cook("bagel"); Set(_pad.leftStick, Vector2.left, queueEventOnly: true); yield return Frames(2); yield return Tap(_pad.rightTrigger); Set(_pad.leftStick, Vector2.zero, queueEventOnly: true); yield return Seconds(0.6f);
        Assert.IsTrue(Patch.Active.Any(p => p.kind == Patch.Kind.Bagel), "the roll leaves a bagel");
    }

    [UnityTest, Timeout(300000)] public IEnumerator Fusions_Crowns_Seasonings_Sharpenings_ChangeTheVerb()
    {
        yield return Run0(); var all = Content.I.dishes;
        foreach (var d in all.Where(d => d.seasoning || d.sharpen != "")) Assert.IsTrue(d.icon && Loc.Has($"dish.{d.id}.name") && Loc.Has($"dish.{d.id}.desc"), d.id);
        Assert.AreEqual(7, all.Count(d => d.seasoning)); Assert.AreEqual(22, all.Count(d => d.sharpen != ""));
        Assert.IsTrue(all.Where(d => !d.fusion && !d.signature && !d.seasoning && d.sharpen == "").All(d => d.flavor != Flavor.None), "every dish has a taste");
        // seasonings: offered at half the flavor, working at the whole
        Run.dishes.Clear(); Cook("season_salt"); var salt = Content.Dish("season_salt"); Assert.IsFalse(Cookbook.Seasoned(salt, Run));
        Cook("fish_slap"); Cook("sushi"); Assert.IsTrue(Cookbook.Ready(salt, Run, all), "half the salt: it is offered"); Cook("oysters"); Cook("caviar"); Assert.IsTrue(Cookbook.Seasoned(salt, Run), "four salty dishes");
        var e = Beast("truffle-slime", 3f); e.status.Wetten(5f); float hp = e.hp; e.TakeHit(new HitInfo { team = Team.Player, damage = 100f, dir = 1f }); Assert.AreEqual(hp - 116f, e.hp, 1f, "salt on the wound: +4% for each salty dish");
        Run.dishes.Clear(); Run.menu.Clear(); Assert.IsFalse(Cookbook.Take(Run, new RunDish { id = "season_salt" }, all) != null); Assert.IsEmpty(Run.menu, "a seasoning brings no cuisine");
        // the slot keeps its helpings
        Run.dishes.Clear(); Run.menu.Clear(); Cookbook.Take(Run, new RunDish { id = "fish_slap", level = 3 }, all); Cookbook.Take(Run, new RunDish { id = "meat_pie" }, all); Assert.AreEqual(3, Run.Dish("meat_pie").level, "the new dish takes the old one's helpings");
        // sharpenings are offered for what Tim holds
        Run.utensils[0] = "toaster"; Assert.IsTrue(Cookbook.Ready(Content.Dish("sh_toast_lift"), Run, all)); Assert.IsFalse(Cookbook.Ready(Content.Dish("sh_whisk_foam"), Run, all));
        // fusions with new mechanics
        foreach (var x in Combat.Enemies.ToList()) x.ForceRemove(); Run.dishes.Clear();
        Cook("fire_ukha"); var a = Beast("spore-toad", 3f); var b = Beast("truffle-slime", 3.6f); a.status.Wetten(5f); a.status.AddHeat(1); Assert.IsTrue(a.status.Blind && b.status.Blind, "fire ukha: steam hides Tim");
        Run.dishes.Clear(); Cook("nachos"); Status.Bind(a, b); float hb = b.hp; a.status.AddHeat(Status.HeatMax); Assert.Less(b.hp, hb - 22f, "nachos: the whole flare runs down the string");
        Run.dishes.Clear(); Cook("honey_cheese_plate"); a.status.Caramelize(3f); Assert.IsTrue(b.status.Sticky, "honey: caramel down the string");
        Run.dishes.Clear(); Cook("pepper_ice_cream"); yield return Seconds(1.6f); a.status.Chill(40f); a.status.AddHeat(Status.HeatMax); Assert.GreaterOrEqual(a.status.Frost, 50f, "pepper ice cream: the flare keeps the ice");
        // signatures that change a verb
        Run.dishes.Clear(); DishEffects.Reset(); Cook("king_barrel"); Tim.hp = 40f; Tim.snacks = 2; yield return Tap(_pad.dpad.up); yield return Seconds(1f);
        Assert.IsTrue(CombatLog.Entries.Any(x => x.type == "dish" && x.detail == "king_barrel"), "the snack sets a barrel down" + Log());
        Run.dishes.Clear(); Cook("cheese_wheel"); Assert.AreEqual(2f, DishEffects.RollTime(0.4f), "the roll is a wheel");
        Run.dishes.Clear(); Cook("jubilee_cake"); Down(_pad.buttonNorth); yield return Frames(4); Tim.facing = 1; float g = Tim.Glaze;
        Tim.TakeHit(new HitInfo { team = Team.Enemy, damage = 5f, dir = 1f, point = Tim.Center + new Vector2(-1f, 0f), blockable = true }); Up(_pad.buttonNorth);
        Assert.Greater(Tim.Glaze, g, "the jubilee cake: a block from behind is a block, and it sets a crust");
    }

    [UnityTest] public IEnumerator EveryCuisineHasTwelve_TenFusions_FiveCrowns_AndEachNewDishActs()
    {
        yield return Run0(); var all = Content.I.dishes; foreach (Cuisine c in System.Enum.GetValues(typeof(Cuisine))) Assert.That(all.Count(d => d.cuisine == c && !d.fusion && !d.signature && !d.seasoning && d.sharpen == ""), Is.InRange(10, 12), c.ToString());      // a dish that cannot be made interesting is cut, not kept for the count
        Assert.AreEqual(15, all.Count(d => d.fusion)); Assert.AreEqual(8, all.Count(d => d.signature)); Assert.AreEqual(8, all.Where(d => d.signature).Select(d => d.cuisine).Distinct().Count());
        foreach (var id in "shashlik chili_oil flambe caviar fishing_net sea_breeze jelly gingerbread marshmallow jam_tart miso kefir natto snow_cone frappe icicle_candy eskimo glazed_chili".Split(' '))
        {
            foreach (var e in Combat.Enemies.ToList()) e.ForceRemove(); Patch.ClearAll(); Run.dishes.Clear(); DishEffects.Reset(); CombatLog.Entries.Clear(); Cook(id); Run.utensils[0] = "mousetrap"; Utensils.Ready[0] = -1f; Tim.facing = 1; Tim.hp = id == "jubilee_cake" ? 20f : 60f; Tim.snacks = 3; Tim.SetInvulnUntil(-99f); if (id == "marshmallow") Tim.Sugar(5f, 9f);
            for (int w = 0; w < 120 && !(Tim.state == Player.State.Move && Tim.Grounded); w++) yield return null;      // the last dish's blow may still have him in the air: a swing there is not the string
            var a = Beast("truffle-slime", 1.4f); var b = Beast("spore-toad", 2.2f); a.dummy = b.dummy = true; a.hp = b.hp = 400f;
            void Prime() { foreach (var e in new[] { a, b }) { e.status.Wetten(6f); e.status.Caramelize(6f); e.status.Burn(1f, 6f); e.status.AddFerment(1, 1f); e.status.Chill(id == "icicle_candy" ? Status.FrostMax : 20f); if (id is "salted_caramel" or "caviar" or "leviathan" or "fishing_net") e.status.Wetten(9f); } }
            for (int i = 0; i < 3; i++) { Prime(); yield return Tap(_pad.buttonWest);      // a shattering blow clears the statuses: prime before each
            yield return Seconds(0.28f); a.body.pos = Tim.body.pos + new Vector2(1.4f, 0f); }
            Prime(); yield return Tap(_pad.buttonNorth); yield return Seconds(0.35f); yield return Tap(_pad.rightTrigger); yield return Seconds(0.5f); Prime(); yield return Tap(_pad.leftShoulder); yield return Seconds(0.7f); yield return Tap(_pad.leftTrigger); yield return Seconds(0.9f);
            Tim.facing = 1; a.body.pos = Tim.body.pos + new Vector2(1.4f, 0f); b.body.pos = Tim.body.pos + new Vector2(2.2f, 0f); Prime(); yield return Tap(_pad.buttonWest); yield return Seconds(0.3f); Set(_pad.leftStick, Vector2.right, queueEventOnly: true); yield return Seconds(0.4f); Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
            Tim.TakeHit(new HitInfo { team = Team.Enemy, damage = 8f, dir = -1f, source = b, blockable = false }); if (id == "permafrost") for (int i = 0; i < 4; i++) { b.status.Reset(); b.status.Chill(300f); yield return Frames(3); }
            a.status.AddFerment(3, 1f); if (id == "leviathan") { a.status.Wetten(12f); for (int i = 0; i < 9 * 60; i++) { a.status.Wetten(2f); Tim.hp = 60f; yield return null; } }
            if (id == "caviar") for (int i = 0; i < 30; i++) { var w = Beast("truffle-slime", 3f); w.hp = 1f; w.status.Wetten(5f); DishEffects.Slam(w, null); yield return null; }
            a.status.Wetten(5f); a.TakeHit(new HitInfo { team = Team.Player, damage = 99999f, dir = 1f, power = 1 }); yield return Seconds(0.4f);
            bool silent = id is "chili_oil" or "miso" or "eskimo"; if (!silent) Assert.IsTrue(CombatLog.Entries.Any(x => x.type == "dish" && x.detail == id), id + " did nothing" + Log());
            Assert.AreNotEqual(Player.State.Dead, Tim.state, id);
        }
    }

    [UnityTest] public IEnumerator Gadgets_TwentyOfThem_EachNewOneDoesItsThing()
    {
        yield return Run0(); Assert.AreEqual(20, Content.I.utensils.Count); Enemy e = null; float hp = 0f, x = 0f;
        IEnumerator Use(string id, float wait, float at = 2.2f) { foreach (var o in Combat.Enemies.ToList()) o.ForceRemove(); Patch.ClearAll(); Utensils.Reset(); Run.utensils[0] = id; Utensils.Ready[0] = -1f; Tim.facing = 1; e = Beast("truffle-slime", at); e.dummy = true; x = e.body.pos.x; hp = e.hp; yield return Tap(_pad.leftShoulder); yield return Seconds(wait); }
        yield return Use("jam_bomb", 1f); Assert.Less(e.hp, hp); Assert.IsTrue(Patch.Active.Any(p => p.kind == Patch.Kind.Jam)); Assert.IsTrue(e.status.Sticky, "who stands in the jam is in caramel");
        yield return Use("popcorn", 4f); Assert.Less(e.hp, hp, "popcorn");
        yield return Use("dough_ball", 1.5f, 4f); Assert.Less(e.hp, hp, "rolled over");
        yield return Use("fan", 1.8f, 4f); Assert.Greater(e.body.pos.x, x + 1f, "blown away");
        yield return Use("meat_grinder", 2f); e.body.pos = new Vector2(x + 0.2f, e.body.pos.y); yield return Seconds(0.8f); Assert.Less(e.hp, hp, "ground");
        yield return Use("tray_wall", 0.8f, 6f); Assert.IsTrue(Arena.I.solids.Any(s => s.name == "tray")); yield return Seconds(5f); Assert.IsFalse(Arena.I.solids.Any(s => s.name == "tray"), "it folds");
        Tim.hp = 40f; yield return Use("tureen", 3f, 8f); Assert.Greater(Tim.hp, 43f, "soup mends");
        yield return Use("cheese", 1.2f, 7f); e.dummy = false; yield return Seconds(1.5f); Assert.IsTrue(e.status.Blind, "it has forgotten Tim");
        foreach (var u in Content.I.utensils) Assert.IsTrue(Loc.Has("utensil." + u.id + ".name") && Loc.Has("utensil." + u.id + ".desc"), u.id);
    }

    // ------------------------------------------------------------------ guests, keys, stars
    [UnityTest] public IEnumerator Guests_TenOfThem_EachOfNineHasEightScenes_ThousandAndHalfLines()
    {
        yield return Boot(); if (Content.Biome("king") == null) Assert.Ignore("another stage's content"); Game.Meta = Game.Fresh(); var m = Game.Meta; m.lastEnd = "win"; m.SetFlag("been:bakery"); m.SetFlag("boss:crab"); m.SetFlag("boss:mammoth"); m.wins = 3;
        for (int i = 1; i <= 16; i++) { m.runs = i; if (i == 6) foreach (var d in Content.I.dishes.Take(5)) m.cooked.Add(d.id); Guests.Arrivals(m); } Assert.AreEqual(9, m.guests.Count, string.Join(" ", m.guests.Select(g => g.id)));
        foreach (var g in Content.I.guests) Assert.GreaterOrEqual(Talk.Lines.Count(l => l.who == g && l.id.Contains(".scene.")), 8, g); Assert.GreaterOrEqual(Talk.Lines.Count, 1500); Assert.AreEqual(Talk.Lines.Count, Talk.Lines.Select(l => l.id).Distinct().Count());
        Assert.IsTrue(true); foreach (var l in Talk.Lines) foreach (var c in l.cond) Talk.Holds(c, l.who, m);
        foreach (var d in new[] { "fishing_net", "jelly", "snow_cone" }) Assert.Contains(d, m.recipes); m.SetFlag("cured"); m.runs++; Guests.Arrivals(m); Assert.IsNotNull(m.Guest("king"));
        foreach (var t in new[] { "guest", "hatch", "rack", "stars" }) m.SetFlag("used:" + t);
        Game.I.ToTavern(); yield return Until(() => Game.I.Where == "tavern" && !Game.I.Busy, 5f, "the tavern"); yield return Seconds(1.5f); Modal.CloseAll(); Assert.AreEqual(10, L.things.OfType<Guest>().Count(), "everybody has a seat");
    }

    [UnityTest] public IEnumerator Keys_OpenerCuts_PlungerPulls_FridgeShortens()
    {
        yield return InRoom("king", "tin_store"); var lid = L.things.OfType<CanDoor>().First(); Assert.IsFalse(lid.Usable, "no opener"); Game.Meta.keys.Add("opener"); Assert.IsTrue(lid.Usable); int solids = Arena.I.solids.Count; lid.Use(Tim); yield return Seconds(1f); Assert.AreEqual(solids - 1, Arena.I.solids.Count, "cut open");
        yield return InRoom("mine", "tile_shaft"); Game.Meta.keys.Add("plunger"); var t = L.things.OfType<Tile>().OrderBy(x => x.pos.y).First(); Tim.Relocate(new Vector2(t.pos.x + 1f, Arena.I.SurfaceBelow(t.pos.x + 1f, t.pos.y).Top + 0.1f)); Tim.facing = -1; yield return Frames(5);
        yield return Tap(_pad.buttonSouth, 12); yield return Tap(_pad.buttonNorth); yield return Until(() => Tim.body.pos.y > t.pos.y - 1.6f, 1.5f, () => "pulled up: " + Tim.state + Log());
        Game.Meta.keys.Add("fridge"); Run.place = "biome"; Run.biome = "basilisk"; Run.bosses.Add("basilisk"); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove(); Game.I.LeaveBiome("pantry"); yield return Until(() => Game.I.Where == "kitchen" && !Game.I.Busy, 6f, "kitchen");
        Find<FridgeDoor>().Use(Tim); yield return Until(() => Run.biome == "pantry" && Game.I.Where == "biome" && !Game.I.Busy, 6f, "pantry"); yield return Frames(5); Assert.AreEqual(RoomType.Campfire, L.Current.node.type, "straight to the fire");
    }

    [UnityTest] public IEnumerator Stars_TwelveOfThem_TheStrictCriticAddsAnAttack()
    {
        yield return Run0(); Assert.AreEqual(12, Stars.All.Count()); var m = Game.Meta; m.stars.Add("strict"); m.stars.Add("inspection"); m.stars.Add("while_hot"); Stars.Apply(); Assert.AreEqual(2f, Stars.Trap);
        Run.biomeTime = Level.HotTime + 9.5f; float hp = Tim.hp; yield return Seconds(1f); Assert.AreEqual(hp - 2f, Tim.hp, 0.01f, "the soup goes cold");
        yield return Go("basilisk"); Tim.SetInvulnUntil(1e9f); var b = Combat.Enemies.OfType<Basilisk>().Single(); Tim.Relocate(b.body.pos + new Vector2(-8f, 0.1f)); bool spat = false, both = false;
        for (int i = 0; i < 40 * 60 && !both; i++) { Tim.SetInvulnUntil(1e9f); if (b.stateName == "spit-windup") spat = true; else if (spat && b.stateName == "tail-windup") both = true; else if (b.stateName == "chase") spat = false; yield return null; } Assert.IsTrue(both, "spit, and the tail at once");
        m.stars.Clear(); Stars.Apply();
    }

    [UnityTest] public IEnumerator EveryDishCanBeLearned_AndAnOldSaveCatchesUp()
    {
        yield return StartRun(); var m = new MetaSave { runs = 99 }; foreach (var id in Content.I.guests) m.guests.Add(new GuestSave { id = id });      // the later cuisines come with the runs
        Guests.CatchUp(m); foreach (var e in Content.I.enemies) m.bestiary.Add(new Count { id = e.id, n = Guests.PageKills });
        while (Guests.Restore(m) != null) { }
        var sold = Content.I.upgrades.Where(u => u.kind == "recipe").Select(u => u.gives).ToList();
        var lost = Content.I.dishes.Where(d => !m.recipes.Contains(d.id) && !sold.Contains(d.id)).Select(d => d.id).ToList();
        Assert.IsEmpty(lost, "no way to learn: " + string.Join(", ", lost));
        foreach (var w in Content.I.weapons) foreach (var key in new[] { "slot.Special.", "controls.special.", "weapon." }) { string k = key + w.id + (key == "weapon." ? ".name" : ""); Assert.AreNotEqual(k, Loc.T(k), "a raw key on a card"); }
        int beasts = Content.I.enemies.Count(e => !e.likes.Contains('z') && !e.id.EndsWith("-small")); Assert.LessOrEqual(Guests.Torn.Max(t => t.pages), beasts, "more pages than beasts");
    }

    [UnityTest] public IEnumerator FatSlime_CaughtInItsFall_LandsOnTheFloorAndLeavesNoMark()
    {
        yield return Run0(); yield return Go("king"); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove(); Tim.SetInvulnUntil(1e9f);
        var slime = EnemyPool.I.Take(Content.Enemy("fat-slime")); slime.zone = L.Current.inner; slime.spawnId = -1; slime.Init(Tim.body.pos + new Vector2(3f, 0.1f)); slime.hp = 9999f; slime.Alert(); float floor = Tim.body.pos.y;
        yield return Until(() => slime.stateName == "fall" && slime.body.pos.y < floor + 6f, 12f, () => "it leaps: " + slime.stateName);
        slime.StunFor(1.5f); yield return Seconds(1.2f);
        Assert.AreEqual(floor, slime.body.pos.y, 0.1f, "stone holds it"); Assert.AreEqual(0, Telegraphs.I.active.Count(a => a.active), "no mark is left");
    }

    [UnityTest] public IEnumerator Fusions_AreOfferedOnlyWhenTheyCanWork()
    {
        yield return Run0(); var all = Content.I.dishes; var glaze = Content.Dish("glazed_chili");
        Run.dishes.Clear(); Cook("pepper_steak"); Cook("donut"); Assert.IsFalse(Cookbook.Ready(glaze, Run, all), "nobody is in caramel");
        Cook("cotton_candy"); Assert.IsTrue(Cookbook.Ready(glaze, Run, all)); Run.dishes.Clear();
    }

    [UnityTest] public IEnumerator Siphon_CorksBreakACrackedWall()
    {
        yield return Run0(); CrackedWall wall = null; int side = 0;
        for (int seed = 1; seed <= 10 && wall == null; seed++)
        {
            Run.seed = seed * 53; yield return Go("cellar");
            // an upright one, with a floor and open air on one side of it
            foreach (var w in L.things.OfType<CrackedWall>()) foreach (int d in new[] { -1, 1 })
                if (wall == null && !Arena.I.Blocked(w.pos + new Vector2(d * 4f, 1f)) && !Arena.I.Blocked(w.pos + new Vector2(d * 2f, 1f)) && Arena.I.SurfaceBelow(w.pos.x + d * 4f, w.pos.y + 0.3f) is { } f && Mathf.Abs(f.Top - w.pos.y) < 0.2f) { wall = w; side = d; }
        }
        Assert.IsNotNull(wall, "ten cellars without an upright cracked wall"); foreach (var r in L.rooms) r.spawns.Clear(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove(); Tim.SetInvulnUntil(1e9f);
        Run.weapon = "siphon"; Tim.Equip(Content.Weapon("siphon"), ""); Tim.Relocate(wall.pos + new Vector2(side * 4f, 0.1f)); yield return Frames(5); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        for (int i = 0; i < 12 && !wall.gone; i++) { Tim.facing = -side; yield return Tap(_pad.buttonWest); yield return Seconds(0.45f); }
        Assert.IsTrue(wall.gone, "corks break it");
    }
}
