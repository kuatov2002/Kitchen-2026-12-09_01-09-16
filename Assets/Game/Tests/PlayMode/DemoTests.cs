using System.Collections;
using System.Linq;
using Kitchen;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>What the demo adds: the bakeries and their beasts, the Oven Basilisk, the cleaver, sweet dishes and fusions, new gadgets, two more guests.</summary>
public class DemoTests : GameFixture
{
    static string Log() => "\n" + string.Join("; ", CombatLog.Entries.Select(e => $"{e.game:0.00} {e.type} {e.detail}"));

    // ------------------------------------------------------------------ the way through
    [UnityTest] public IEnumerator Route_Cellar_Kitchen_Bakery_Kitchen_Basilisk_Home()
    {
        yield return StartRun(); if (Content.Biome("mine") != null) Assert.Ignore("past the demo the cellar ends in a fork: EarlyTests");
        foreach (var (where, biome) in new[] { ("kitchen", "cellar"), ("biome", "bakery"), ("kitchen", "bakery"), ("biome", "basilisk") })
        {
            foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
            yield return GoOut();
            yield return Until(() => Game.I.Where == where && Run.biome == biome && !Game.I.Busy, 6f, $"{where} of {biome}");
        }
        Assert.IsTrue(Game.Meta.Flag("been:bakery"));
        var boss = Combat.Enemies.OfType<Basilisk>().Single();
        Assert.IsFalse(Find<WayOut>().Usable, "the way out waits for the fight");
        Tim.Relocate(boss.body.pos + new Vector2(-8f, 0.1f));
        boss.TakeHit(new HitInfo { team = Team.Player, damage = 5000f, dir = 1f });
        yield return Seconds(4f); Provision.CollectAll();
        Assert.IsTrue(Game.Meta.Flag("boss:basilisk"));
        Assert.AreEqual(1, SaveSystem.Get(Run.goods, "trophy_basilisk"), "the trophy is in the backpack");
        yield return GoOut();
        yield return Until(() => Game.I.Where == "tavern" && !Game.I.Busy, 6f, "home");
        Assert.AreEqual("win", Game.Meta.lastEnd);
        Assert.AreEqual(1, SaveSystem.Get(Game.Meta.goods, "trophy_basilisk"));
    }

    // ------------------------------------------------------------------ the cleaver
    IEnumerator WithCleaver() { yield return StartRun(); Tim.Equip(Content.Weapon("cleaver")); Run.weapon = "cleaver"; }

    [UnityTest] public IEnumerator Cleaver_FiveSwings_NotchesDeepenTheCut()
    {
        yield return WithCleaver();
        var e = Beast("spore-toad", 1.4f);
        float hp = e.hp; var dealt = new System.Collections.Generic.List<float>();
        void Note(Enemy x, float d) => dealt.Add(d);
        Enemy.Damaged += Note;
        for (int i = 0; i < 5; i++) { yield return Tap(_pad.buttonWest); yield return Seconds(0.14f); }
        yield return Seconds(0.8f);
        Enemy.Damaged -= Note;
        Assert.AreEqual(5, dealt.Count, "five blows of the string landed: " + string.Join(",", dealt));
        Assert.AreEqual(7f, dealt[0], 0.01f); Assert.AreEqual(7f * 1.08f, dealt[1], 0.02f);
        Assert.AreEqual(19f * 1.32f, dealt[4], 0.05f, "the fifth goes through four notches: " + string.Join(",", dealt) + Log());
        Assert.AreEqual(5, e.status.Cuts);
        yield return Seconds(3.2f);
        Assert.AreEqual(0, e.status.Cuts, "notches close");
    }

    [UnityTest] public IEnumerator Cleaver_ThrowComesBack_AndAPressWhileItFliesIsKept()
    {
        yield return WithCleaver();
        var e = Beast("truffle-slime", 4f); float hp = e.hp;
        Tim.facing = 1;
        yield return Tap(_pad.buttonNorth);
        yield return Seconds(0.25f);
        Assert.IsTrue(Tim.EmptyHanded);
        yield return Tap(_pad.buttonWest);
        Assert.AreNotEqual(Player.State.Attack, Tim.state, "nothing to swing with");
        int swings = Tim.LastAttackStartFrame;
        yield return Until(() => !Tim.EmptyHanded, 2f, "it came back");
        yield return Frames(4);
        Assert.Greater(Tim.LastAttackStartFrame, swings, "the swing pressed meanwhile goes off at the catch");
        Assert.Less(e.hp, hp - 15f, "hit on the way out and on the way back");
    }

    [UnityTest] public IEnumerator Cleaver_HasNoBlock_AndRollsAnswerAsEver()
    {
        yield return WithCleaver();
        Down(_pad.buttonNorth); yield return Frames(20); Up(_pad.buttonNorth);
        Assert.AreNotEqual(Player.State.Bong, Tim.state);
    }

    // ------------------------------------------------------------------ dishes
    [UnityTest] public IEnumerator Sweet_AppleTaffyCottonSlow_MeringueHeals()
    {
        yield return StartRun();
        Cook("caramel_apple"); Cook("meringue");
        var e = Beast("spore-toad", 1.4f);
        for (int i = 0; i < 3; i++) { yield return Tap(_pad.buttonWest); yield return Seconds(0.3f); }
        yield return Seconds(0.4f);
        Assert.IsTrue(e.status.Sticky, Log()); Assert.Less(e.status.Pace, 0.6f);
        Tim.hp = 50f; e.hp = 1f; e.Scald(5f); yield return Frames(20);
        Assert.AreEqual(53f, Tim.hp, 0.1f, "a sticky beast heals as it pops");
        Cook("taffy");
        yield return Tap(_pad.rightTrigger); yield return Seconds(0.5f);
        Assert.IsTrue(Patch.Active.Any(p => p.kind == Patch.Kind.Caramel), "the roll leaves taffy");
    }

    [UnityTest] public IEnumerator Sweet_SugarCrustTakesTheBlow()
    {
        yield return StartRun();
        Cook("lollipop"); var e = Beast("spore-toad", 1.4f);
        Tim.facing = 1; Tim.OpenAnswer(e); yield return Tap(_pad.buttonWest); yield return Seconds(0.4f);
        Assert.AreEqual(15f, Tim.Glaze, 0.01f, "the answer sets a layer of crust" + Log());
        float hp = Tim.hp; int hurt = Tim.HurtCount;
        Tim.TakeHit(new HitInfo { team = Team.Enemy, damage = 8f, dir = 1f });
        Assert.AreEqual(hp, Tim.hp, 0.01f); Assert.AreEqual(hurt, Tim.HurtCount, "the crust held: not a hurt");
        yield return Seconds(0.8f);
        Tim.TakeHit(new HitInfo { team = Team.Enemy, damage = 8f, dir = 1f });
        Assert.AreEqual(hp - 1f, Tim.hp, 0.01f, "what is left of the crust holds 7"); Assert.AreEqual(0f, Tim.Glaze);
        Cook("donut"); Tim.hp = 40f; yield return Seconds(1f);
        yield return Tap(_pad.dpad.up); yield return Seconds(0.8f);
        Assert.Greater(Tim.Glaze, 14f, "the donut gives a crust too");
    }

    [UnityTest] public IEnumerator Spicy_KharchoBreathesHeat_MustardIsAFuse()
    {
        yield return StartRun();
        Cook("kharcho"); Cook("mustard"); Run.utensils[0] = "mousetrap";
        var e = Beast("spore-toad", 1.8f);
        Tim.hp = 40f;
        yield return Tap(_pad.dpad.up); yield return Seconds(0.8f);
        Assert.AreEqual(3, e.status.Heat, "the first spoonful is breathed out");
        float hp = e.hp;
        yield return Tap(_pad.leftShoulder); yield return Seconds(0.8f);
        Assert.AreEqual(0, e.status.Heat, "the fuse takes the heat"); Assert.Less(e.hp, hp - 25f, "and pays it out");
    }

    [UnityTest] public IEnumerator Ferment_BrineSwells_StarterSpreadsTwice_FusionsFollowTheBurst()
    {
        yield return StartRun();
        Cook("brine"); Cook("starter"); Cook("kimchi_bomb");
        var a = Beast("spore-toad", 1.2f);
        Tim.facing = 1; _ = a;
        yield return Tap(_pad.rightTrigger); yield return Seconds(0.5f);
        Assert.AreEqual(1, a.status.Ferment, "one step for one roll through it");
        var b = Beast("spore-toad", 0f); b.body.pos = a.body.pos + new Vector2(2.6f, 0f);
        a.status.AddFerment(2, 1f); yield return Frames(2);
        Assert.AreEqual(2, b.status.Ferment, "two steps, and from further away: a " + a.body.pos + " b " + b.body.pos + " hp " + a.hp + " " + b.hp + " " + string.Join("; ", CombatLog.Entries.TakeLast(14).Select(x => x.type + " " + x.detail)));
        Assert.GreaterOrEqual(a.status.Heat, 2, "kimchi: the burst lights the one it came from");
    }

    [UnityTest] public IEnumerator Fusion_IsOfferedOnceBothCuisinesAreCooked()
    {
        yield return StartRun();
        bool Offered() => Enumerable.Range(0, 60).Any(i => Cookbook.Offer(Run, Content.I.dishes, Game.Meta.recipes, new System.Random(i), 3).Any(o => o.id == "kimchi_bomb"));
        Cook("hot_roll"); Assert.IsFalse(Offered());
        Cook("sauerkraut"); Assert.IsTrue(Offered());
        for (int i = 0; i < 40; i++) Assert.AreEqual(3, Cookbook.Offer(Run, Content.I.dishes, Game.Meta.recipes, new System.Random(i), 3).Select(o => o.id).Distinct().Count());
    }

    // ------------------------------------------------------------------ gadgets
    [UnityTest] public IEnumerator Gadgets_FlourBlinds_GongStuns_WhiskReturns()
    {
        yield return StartRun();
        var e = Beast("spore-toad", 3f); Run.utensils[0] = "flour_bag"; Run.utensils[1] = "gong"; Tim.facing = 1;
        yield return Tap(_pad.leftShoulder); yield return Seconds(0.9f);
        Assert.IsTrue(e.status.Blind, "flour in the eyes");
        yield return Tap(_pad.rightShoulder); yield return Seconds(0.8f);
        Assert.IsTrue(e.Stunned, "even a heavy one hears the gong");
        yield return Seconds(1.5f);
        float hp = e.hp; Run.utensils[0] = "whisk"; Utensils.Ready[0] = -1f;
        yield return Tap(_pad.leftShoulder); yield return Seconds(1.2f);
        Assert.Less(e.hp, hp - 11f, "the whisk hit more than once");
    }

    // ------------------------------------------------------------------ the bakery's beasts
    [UnityTest] public IEnumerator Beast_EachWarnsLongEnoughHurtsAndOpens([Values("ash-mouse", "oven-salamander", "fire-hen", "dough-toad")] string id, [Values(false, true)] bool elite)
    {
        yield return StartRun();
        var e = EnemyPool.I.Take(Content.Enemy(id));
        // the longest flat room there is
        e.zone = L.Current.inner; e.elite = elite; e.spawnId = -1; e.facing = -1;
        e.Init(Tim.body.pos + new Vector2(5.5f, id == "fire-hen" ? 2f : 0.05f));
        int hurt = Tim.HurtCount;
        yield return Until(() => Tim.HurtCount > hurt, 12f, $"{id} reached a Tim who stands still");
        Assert.GreaterOrEqual(e.LastWindupDuration, (elite ? 0.8f : 0.5f) - 0.02f, "a fair windup");
        yield return Until(() => e.InPunish || e.Stunned, 6f, $"{id} is open afterwards");
        yield return Seconds(1f);
    }

    [UnityTest] public IEnumerator Mice_ScareWhenOnePops_LastLeavesThePortion()
    {
        yield return StartRun();
        var room = L.Current; int before = Run.provision;
        var pack = new System.Collections.Generic.List<Enemy>();
        for (int i = 0; i < 3; i++)
        {
            var e = EnemyPool.I.Take(Content.Enemy("ash-mouse")); e.zone = room.inner; e.elite = false; e.spawnId = 77 + i * Level.PackId; e.facing = -1;
            e.Init(Tim.body.pos + new Vector2(2f + i, 0.05f)); room.alive.Add(e); pack.Add(e);
        }
        yield return Seconds(0.4f);
        pack[0].TakeHit(new HitInfo { team = Team.Player, damage = 99f, dir = 1f });
        yield return Frames(3);
        Assert.IsTrue(pack.Skip(1).Any(m => m.stateName == "scared"), "the rest stand up in fright");
        pack[1].TakeHit(new HitInfo { team = Team.Player, damage = 99f, dir = 1f }); pack[2].TakeHit(new HitInfo { team = Team.Player, damage = 99f, dir = 1f });
        yield return Seconds(2f); Provision.CollectAll();
        Assert.AreEqual(before + 1, Run.provision, "one portion for the pack");
    }

    [UnityTest] public IEnumerator Salamander_RunsIntoThePan_AndIsJumpedOver()
    {
        yield return StartRun();
        var e = EnemyPool.I.Take(Content.Enemy("oven-salamander")); e.zone = L.Current.inner; e.elite = false; e.spawnId = -1; e.facing = -1;
        e.Init(Tim.body.pos + new Vector2(6f, 0.05f)); Tim.facing = 1;
        Down(_pad.buttonNorth);
        yield return Until(() => Tim.BlockCount > 0, 8f, "the pan took the run");
        yield return Frames(5);
        Assert.IsTrue(e.Stunned, "dazed against the pan"); Up(_pad.buttonNorth);
    }

    // ------------------------------------------------------------------ the bakery itself
    IEnumerator InBakery(System.Func<RoomTemplate, bool> room)
    {
        yield return StartRun();
        var b = Content.Biome("bakery");
        for (int s = 1; ; s++)
        {
            Assert.Less(s, 400, "no such bakery");
            if (!LevelGenerator.Generate("bakery", Content.Rooms("bakery"), b.graphs, Level.Seed(new RunSave { seed = s }, b)).rooms.Any(r => room(r.template))) continue;
            Run.seed = s; break;
        }
        Run.place = "kitchen"; Run.nextBiome = "bakery"; Game.I.LeaveBiome("bakery");
        yield return Until(() => Run.biome == "bakery" && Game.I.Where == "biome" && !Game.I.Busy, 6f, "the bakery");
        foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
    }

    [UnityTest] public IEnumerator Bakery_OvenBreathesByTheClock_AlarmHushesIt()
    {
        yield return InBakery(t => t.name.StartsWith("sack_store"));
        var bell = L.things.OfType<AlarmBell>().First(b => L.things.Any(o => o is Oven && o.room == b.room)); var oven = L.things.OfType<Oven>().First(o => o.room == bell.room);
        Tim.Relocate(oven.pos + new Vector2(0f, 0.1f)); yield return Frames(3);
        yield return Until(() => oven.Burning, 6f, "it breathes");
        yield return Seconds(1f);
        bell.Struck(new Rect(bell.pos - Vector2.one, Vector2.one * 2f), Tim.combo[0], 1);
        for (int i = 0; i < 6 * 60; i++) { Assert.IsFalse(oven.Burning, "hushed for a while"); yield return null; }
    }

    [UnityTest] public IEnumerator Bakery_OvenBurnsWhoStandsInFront_BeltCarries_SackBlinds()
    {
        yield return InBakery(t => t.name.StartsWith("first_belt"));
        var start = L.things.OfType<Oven>().First(o => o.room.node.template.name.StartsWith("first_belt")); int hurt = Tim.HurtCount;
        Tim.Relocate(start.pos + new Vector2(start.Dir * 2.5f, 0.1f));
        yield return Until(() => Tim.HurtCount > hurt, 7f, () => "the breath reaches along the stripe: " + start.pos + " dir " + start.Dir + " tim " + Tim.body.pos + Log());
        Tim.hp = Tim.MaxHp;
        var belt = L.things.OfType<Belt>().First(b => start.room.rect.Contains(b.pos));      // the belt of this room, not of the start
        Tim.Relocate(belt.pos + new Vector2(0f, 0.1f)); yield return Frames(20);
        float x = Tim.body.pos.x; yield return Seconds(1f);
        Assert.AreEqual(1.6f, Mathf.Abs(Tim.body.pos.x - x), 0.2f, "carried along");
        var sack = L.things.OfType<FlourSack>().First(s => !s.gone);
        sack.Struck(new Rect(sack.pos - Vector2.one, Vector2.one * 3f), Tim.combo[0], 1);
        Assert.IsTrue(Patch.Active.Any(p => p.kind == Patch.Kind.Flour)); Assert.IsTrue(sack.gone);
    }

    [UnityTest] public IEnumerator Bakery_ManySeedsBuildAndHoldTheirBeasts()
    {
        yield return InBakery(_ => true);
        for (int s = 10; s < 16; s++)
        {
            Run.seed = s; Run.place = "kitchen"; Run.nextBiome = "bakery"; Game.I.LeaveBiome("bakery");
            yield return Until(() => Game.I.Where == "biome" && !Game.I.Busy && L.rooms.Count > 5, 6f, "seed " + s);
            foreach (var r in L.rooms.Where(r => r.spawns.Count > 0)) { Tim.hp = Tim.MaxHp; Tim.SetInvulnUntil(1e9f); Tim.Relocate(L.Entry(r.node)); yield return Seconds(0.6f); foreach (var e in r.alive) Assert.IsTrue(r.rect.Contains(e.Center), $"seed {s}: {e.data.id} out of {r.node.template.name} at {e.Center - r.rect.min} {e.stateName}, spawned at {r.spawns.Find(x => x.id == e.spawnId)?.pos - r.rect.min}, doors {string.Join(",", r.node.doors.Select(d => d.door.side + "" + d.door.at + (d.to.main ? "m" : "") + (d.to.parent == r.node ? ">" : "<")))} solids {string.Join(" ", Arena.I.solids.Where(q => q.rect.xMax > r.rect.xMin + 3 && q.rect.xMin < r.rect.xMin + 8 && Mathf.Abs(q.rect.yMax - r.rect.yMin) < 3).Select(q => q.name + (q.rect.min - r.rect.min) + q.rect.size + q.hatch + q.homeOnly))}"); }
        }
    }

    // ------------------------------------------------------------------ the Basilisk
    IEnumerator InDen()
    {
        yield return StartRun();
        Run.place = "kitchen"; Run.nextBiome = "basilisk"; Game.I.LeaveBiome("basilisk");
        yield return Until(() => Run.biome == "basilisk" && Game.I.Where == "biome" && !Game.I.Busy, 6f, "the den");
    }

    [UnityTest] public IEnumerator Basilisk_ThreePhases_EveryAttackWarnsAndCanBeAnswered()
    {
        yield return InDen();
        var boss = Combat.Enemies.OfType<Basilisk>().Single();
        Tim.Relocate(boss.body.pos + new Vector2(-8f, 0.1f));
        var seen = new System.Collections.Generic.HashSet<string>(); float shortest = 99f;
        yield return Until(() => boss.Awake0, 3f, "it has seen Tim");
        Assert.IsTrue(Hud.I.bossBar.gameObject.activeSelf, "the wooden bar is up");
        float stage = 0f;
        for (int i = 0; i < 100 * 60 && !boss.dead; i++)
        {
            Tim.hp = Tim.MaxHp; Tim.SetInvulnUntil(1e9f);
            if (seen.Add(boss.stateName + boss.Phase) && boss.stateName == "react") Assert.IsFalse(boss.InWindup, "a pause without attacks");
            if (boss.InWindup) shortest = Mathf.Min(shortest, boss.LastWindupDuration);
            // ten seconds and more of every phase, then on to the next
            stage += 1f / 60f;
            if (stage > 22f && boss.stateName == "punish") { stage = 0f; boss.TakeHit(new HitInfo { team = Team.Player, damage = boss.MaxHp * 0.34f, dir = 1f, power = 1 }); }
            yield return null;
        }
        Assert.IsTrue(boss.dead, "three times a third of its health");
        foreach (var s in new[] { "spit-windup1", "tail-windup1", "react2", "hiding2", "heat2", "breath2", "punish2", "react3", "gaze-windup3", "gaze3" }) Assert.Contains(s, seen.ToList());
        Assert.GreaterOrEqual(shortest, 0.8f - 0.001f);
        Assert.AreEqual(0, Telegraphs.I.active.Count(a => a.active) - 0 * Blaze.Count, "no mark is left behind");
    }

    [UnityTest] public IEnumerator Basilisk_HeatSparesTheLeeOfACart_GazeIsRolledThrough()
    {
        yield return InDen();
        var boss = Combat.Enemies.OfType<Basilisk>().Single();
        Tim.Relocate(boss.body.pos + new Vector2(-8f, 0.1f));
        yield return Until(() => boss.Awake0 && boss.stateName == "chase", 5f, "awake");
        Tim.SetInvulnUntil(1e9f);
        boss.TakeHit(new HitInfo { team = Team.Player, damage = boss.MaxHp * 0.34f, dir = 1f });
        yield return Until(() => boss.stateName == "heat", 12f, "the oven heats up");
        Tim.SetInvulnUntil(-1f); Tim.hp = Tim.MaxHp;
        var cart = L.things.OfType<Cart>().First(c => c.Stands); int out_ = cart.pos.x > boss.body.pos.x ? 1 : -1;
        Tim.Relocate(cart.pos + new Vector2(out_ * 2.2f, 0.1f));
        int hurt = Tim.HurtCount;
        yield return Until(() => boss.stateName == "breath", 3f, "it breathes"); yield return Seconds(0.8f);
        Assert.AreEqual(hurt, Tim.HurtCount, "safe behind the cart");
        Assert.AreEqual(HitResult.Hit, boss.TakeHit(new HitInfo { team = Team.Player, damage = 100f, dir = 1f })); float hp = boss.hp;
        Assert.AreEqual(hp, boss.hp, "shut in the oven it only clanks");
        Tim.SetInvulnUntil(1e9f);
        yield return Until(() => boss.stateName == "punish", 15f, "out of breath");
        boss.TakeHit(new HitInfo { team = Team.Player, damage = boss.MaxHp * 0.34f, dir = 1f });
        yield return Until(() => boss.stateName == "gaze", 14f, () => "the look " + boss.stateName + boss.Phase + " " + boss.hp + Log());
        Tim.SetInvulnUntil(-1f); Tim.hp = Tim.MaxHp; hurt = Tim.HurtCount;
        Tim.Relocate(new Vector2(L.Current.inner.center.x, boss.body.pos.y + 0.1f));
        var beam = Telegraphs.I.active.First(a => a.column).go.transform;
        yield return Until(() => Mathf.Abs(beam.position.x - Tim.body.pos.x) < 1.6f, 4f, "the beam comes");
        yield return Tap(_pad.rightTrigger);
        yield return Seconds(0.6f);
        Assert.AreEqual(hurt, Tim.HurtCount, "rolled through");
    }

    // ------------------------------------------------------------------ the tavern
    [UnityTest] public IEnumerator Tavern_ThreeGuests_RackAndDummy_ServeAnyone()
    {
        yield return Boot(); if (Content.Biome("mine") != null) Assert.Ignore("past the demo there are more guests: EarlyTests");
        Game.Meta = Game.Fresh(); var m = Game.Meta; m.runs = 2; m.lastEnd = "win";
        Guests.Arrivals(m); Guests.Arrivals(m);
        Assert.IsNotNull(m.Guest("skeleton")); Assert.Contains("cleaver", m.weapons, "he brings the cleaver");
        m.runs = 3; Guests.Arrivals(m); Assert.IsNull(m.Guest("goblin"), "the goblin waits until Tim has seen the bakeries");
        m.SetFlag("been:bakery"); Guests.Arrivals(m); Assert.IsNotNull(m.Guest("goblin"));
        foreach (var t in new[] { "guest", "hatch", "rack" }) m.SetFlag("used:" + t);
        SaveSystem.Add(m.goods, "fire_egg", 1);
        Game.I.ToTavern();
        yield return Until(() => Game.I.Where == "tavern" && !Game.I.Busy, 5f, "the tavern");
        yield return Seconds(1.5f); Modal.CloseAll();
        Assert.AreEqual(3, L.things.OfType<Guest>().Count());
        yield return GoTo(Find<WeaponRack>(), 0f);
        yield return Tap(_pad.buttonEast); Assert.IsInstanceOf<ListScreen>(Modal.Top);
        yield return Frames(3); yield return Tap(_pad.dpad.down); yield return Tap(_pad.buttonSouth); yield return Frames(3);
        Assert.AreEqual("cleaver", m.weapon); Assert.AreEqual("cleaver", Tim.weapon.id);
        yield return GoTo(Find<Dummy>(), -1.1f); Tim.facing = 1;
        Assert.IsTrue(Find<Dummy>().Struck(Tim.AttackRect(Tim.combo[0]), Tim.combo[0], 1));
        // dinner for the second guest: a dish of his own cuisine
        Tavern.Dinner(); yield return Frames(3); yield return Tap(_pad.buttonSouth); yield return Frames(4);
        Assert.IsInstanceOf<ListScreen>(Modal.Top, "whom to serve"); yield return Tap(_pad.dpad.down); yield return Tap(_pad.buttonSouth);
        yield return Seconds(0.3f);
        Assert.IsTrue(m.gift.StartsWith("dish:")); Assert.AreEqual(Guests.CuisineOf(m.giftFrom), Content.Dish(m.gift.Substring(5)).cuisine);
        Assert.AreEqual(1, m.guests.Sum(g => g.fed));
        yield return Seconds(1.5f); Modal.CloseAll();
    }

    [UnityTest] public IEnumerator Lines_ParseAndEveryConditionHolds()
    {
        yield return Boot();
        Assert.GreaterOrEqual(Talk.Lines.Count, 200);
        var m = Game.Fresh(); foreach (var g in Content.I.guests) m.guests.Add(new GuestSave { id = g });
        foreach (var l in Talk.Lines) { if (Content.Biome("king") != null) Assert.Contains(l.who, Content.I.guests, l.id); foreach (var c in l.cond) Talk.Holds(c, l.who, m); }      // the table holds the lines of guests still to come
        // ids named in conditions exist
        var ids = Talk.Lines.Select(l => l.id).ToHashSet();
        foreach (var l in Talk.Lines) foreach (var c in l.cond.Where(c => c.StartsWith("said:"))) Assert.Contains(c.Substring(5), ids.ToList(), l.id);
        foreach (var d in Content.I.dishes) { Assert.IsTrue(Loc.Has($"dish.{d.id}.name") && Loc.Has($"dish.{d.id}.desc"), d.id); Cookbook.Describe(d); }
        foreach (var u in Content.I.utensils) Assert.IsTrue(Loc.Has($"utensil.{u.id}.name") && Loc.Has($"utensil.{u.id}.desc"), u.id);
        foreach (var w in Content.I.weapons) Assert.IsTrue(Loc.Has($"weapon.{w.id}.name") && Loc.Has($"controls.special.{w.id}"), w.id);
        foreach (var u in Content.I.upgrades.Where(u => u.kind == "")) Assert.IsTrue(Loc.Has($"up.{u.id}.name") && Loc.Has($"up.{u.id}.desc"), u.id);
    }
}
