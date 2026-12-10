using System.Collections;
using System.IO;
using System.Linq;
using Kitchen;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>The whole game on its real scene: runs, campfires, dishes, gadgets, furniture, saves, the tavern. Input goes through a
/// virtual gamepad, time is a fixed 60 fps step, saves live in a temporary folder.</summary>
public class GameTests : InputTestFixture
{
    const float F = 1f / 60f;
    Gamepad _pad;
    Player Tim => Combat.Player;
    Level L => Level.I;
    RunSave Run => Game.Run;

    static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
    static IEnumerator Seconds(float s) => Frames(Mathf.CeilToInt(s / F));
    void Down(UnityEngine.InputSystem.Controls.ButtonControl b) => Press(b, queueEventOnly: true);
    void Up(UnityEngine.InputSystem.Controls.ButtonControl b) => Release(b, queueEventOnly: true);
    IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl b, int hold = 2) { Down(b); yield return Frames(hold); Up(b); yield return Frames(2); }
    IEnumerator Until(System.Func<bool> ok, float seconds, string what) { for (int i = 0; i < seconds * 60 && !ok(); i++) yield return null; Assert.IsTrue(ok(), what); }

    IEnumerator Boot()
    {
        LogAssert.ignoreFailingMessages = false;
        BotHooks.Active = true; BotHooks.SuppressAutoStart = true;
        SaveSystem.Dir = Path.Combine(Application.temporaryCachePath, "kitchen-tests");
        if (Directory.Exists(SaveSystem.Dir)) Directory.Delete(SaveSystem.Dir, true);
        GameSettings.ResetDefaults();
        Game.SeedOverride = 5000;
        Time.captureDeltaTime = F;
        _pad = InputSystem.AddDevice<Gamepad>();
        yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
        yield return null;
    }

    /// <summary>A run in its first room. <paramref name="runs"/> runs behind: 0 is the teaching level.</summary>
    IEnumerator StartRun(int runs = 3, RoomType? with = null, System.Func<RoomTemplate, bool> room = null)
    {
        yield return Boot();
        if (with != null || room != null)       // a seed whose level has the room the test is about
        {
            var b = Content.Biome("cellar");
            for (int s = 5000; ; s++)
            {
                Assert.Less(s, 5400, "no level with " + with);
                var l = LevelGenerator.Generate("cellar", Content.Rooms("cellar"), b.graphs, Level.Seed(new RunSave { seed = s + runs + 1 }, b));
                if ((with == null || l.rooms.Any(r => r.type == with)) && (room == null || l.rooms.Any(r => room(r.template)))) { Game.SeedOverride = s; break; }
            }
        }
        Game.Meta = Game.Fresh();
        Game.Meta.runs = runs;
        foreach (var t in new[] { "campfire", "chest", "guest", "merchant", "larder", "lift", "hatch", "vip" }) Game.Meta.SetFlag("used:" + t);
        Game.I.StartRun();
        yield return Until(() => Level.I && !Game.I.Busy, 3f, "the biome is built");
        CombatLog.Begin();
        yield return Frames(5);
    }

    [UnityTearDown]
    public IEnumerator Unload()
    {
        Time.captureDeltaTime = 0f; SaveSystem.Dir = null; Game.SeedOverride = 0;
        BotHooks.Active = false; BotHooks.SuppressAutoStart = false;
        GameSettings.ResetDefaults(); CombatLog.Enabled = false;
        yield return null;
    }

    Level.Room RoomOf(RoomType t) => L.rooms.First(r => r.node.type == t);
    T Find<T>() where T : Thing => L.things.OfType<T>().First(t => !t.gone);

    IEnumerator GoTo(Thing t, float dx = -1f)
    {
        Tim.Relocate(t.pos + new Vector2(dx, 0.1f));
        yield return Frames(30);
    }

    Enemy Beast(string id, float dx, bool dummy = true, float hp = 9999f)
    {
        var e = EnemyPool.I.Take(Content.Enemy(id));
        e.zone = new Rect(Tim.body.pos.x - 60f, Tim.body.pos.y - 20f, 120f, 60f); e.elite = false; e.spawnId = -1; e.facing = -1;
        e.Init(Tim.body.pos + new Vector2(dx, 0.05f)); e.dummy = dummy; e.hp = hp;
        return e;
    }

    void Cook(string id, int rarity = 0) => Cookbook.Take(Run, new RunDish { id = id, rarity = rarity }, Content.I.dishes);

    // ------------------------------------------------------------------ the loop
    [UnityTest] public IEnumerator Loop_NewGame_Run_Kitchen_Tavern_Run()
    {
        yield return Boot();
        Game.I.Title();
        yield return Frames(10);
        Assert.IsInstanceOf<TitleScreen>(Modal.Top);
        yield return Tap(_pad.buttonSouth);                         // "new game" is the only row without a save
        yield return Until(() => Modal.Top is PrologueScreen || Level.I, 3f, "the prologue");
        yield return Until(() => !Game.I.Busy, 3f, "the fade is over"); yield return Frames(3);
        yield return Tap(_pad.startButton);                         // skip the pictures
        yield return Until(() => Level.I && !Game.I.Busy && Game.I.Where == "biome", 5f, "the first biome");
        Assert.AreEqual(1, Game.Meta.runs);
        Assert.AreEqual("toad_corridor", L.rooms[1].node.template.name, "the first run teaches: the toad's corridor comes first");
        Assert.IsTrue(SaveSystem.HasGame);
        var exit = Find<WayOut>();
        Game.I.Level.SaveRun();
        Run.provision = 21;
        yield return GoTo(exit, 0f);
        yield return Until(() => Game.I.Where == "kitchen" && !Game.I.Busy, 5f, "the field kitchen");
        Assert.AreEqual(21, Run.provision);
        yield return GoTo(Find<WayOut>(), 0f);
        yield return Until(() => Game.I.Where == "tavern" && !Game.I.Busy, 5f, "home");
        Assert.IsNull(Run);
        Assert.AreEqual(21, Game.Meta.provision, "after a win everything comes home");
        Assert.AreEqual(1, Game.Meta.wins);
        Assert.IsNotNull(Game.Meta.Guest("mimic"), "the first guest is here after the first run");
        Assert.IsFalse(SaveSystem.HasRun);
        yield return Seconds(1.5f);
        foreach (var t in new[] { "hatch" }) Game.Meta.SetFlag("used:" + t);
        Modal.CloseAll();
        yield return GoTo(Find<Hatch>());
        yield return Tap(_pad.buttonEast); Assert.IsInstanceOf<AskScreen>(Modal.Top, "the first descent asks"); yield return Frames(2); yield return Tap(_pad.buttonSouth);
        yield return Until(() => Game.I.Where == "biome" && !Game.I.Busy, 5f, "down again");
        Assert.AreEqual(2, Game.Meta.runs);
    }

    [UnityTest] public IEnumerator Loop_DeathKeepsHalfAndTheLift()
    {
        yield return StartRun();
        Run.provision = 20; Run.sentHome = 7; SaveSystem.Add(Run.goods, "truffle", 1);
        Tim.hp = 1f;
        Tim.TakeHit(new HitInfo { team = Team.Enemy, damage = 50f, dir = 1f, source = Beast("spore-toad", 5f) });
        yield return Until(() => Game.I.Where == "tavern" && !Game.I.Busy, 6f, "death brings Tim home");
        Assert.AreEqual(17, Game.Meta.provision, "half of the backpack and the whole lift");
        Assert.AreEqual(1, SaveSystem.Get(Game.Meta.goods, "truffle"));
        Assert.AreEqual("death:spore-toad", Game.Meta.lastEnd);
        Assert.AreEqual(Tim.MaxHp, Tim.hp, 0.1f);
        Assert.IsNull(SaveSystem.LoadRun(), "a finished run never comes back, not even from its copy");
    }

    [UnityTest] public IEnumerator Save_LeavingMidRunRestoresTheLevel()
    {
        yield return StartRun();
        var chest = L.things.OfType<Chest>().First(x => x.room.node.type == RoomType.Treasure);
        chest.Open(); int id = chest.id;
        Cook("hot_roll", 1); Run.utensils[0] = "mousetrap"; Run.provision = 13; Tim.hp = 63f;
        var camp = RoomOf(RoomType.Campfire);
        Tim.Relocate(L.Entry(camp.node)); yield return Frames(20);
        string names = string.Join(",", L.rooms.Select(r => r.node.template.name + r.node.pos));
        Game.I.SaveAndQuit();
        yield return Until(() => Modal.Top is TitleScreen && !Game.I.Busy, 4f, "back at the title");
        Game.I.Continue();
        yield return Until(() => Level.I && Game.I.Where == "biome" && !Game.I.Busy, 5f, "the run goes on");
        Assert.AreEqual(names, string.Join(",", L.rooms.Select(r => r.node.template.name + r.node.pos)), "the same level");
        Assert.AreEqual(camp.node.id, L.Current.node.id, "the same room");
        Assert.AreEqual(63f, Tim.hp, 0.1f);
        Assert.AreEqual(1, Run.Dish("hot_roll").rarity); Assert.AreEqual("mousetrap", Run.utensils[0]);
        Assert.IsTrue(Run.done.Contains(id), "the opened chest stays open");
    }

    [UnityTest] public IEnumerator Save_BrokenFileFallsBackToTheCopy()
    {
        yield return Boot();
        var m = Game.Fresh(); m.provision = 5; SaveSystem.Save(m); m.provision = 9; SaveSystem.Save(m);
        File.WriteAllText(Path.Combine(SaveSystem.Dir, "tavern.json"), "{ broken");
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("broken"));
        Assert.AreEqual(5, SaveSystem.LoadMeta().provision);
    }

    // ------------------------------------------------------------------ campfires and dishes
    [UnityTest] public IEnumerator Campfire_FirstIsFree_SecondCostsTen_RestHeals()
    {
        yield return StartRun();
        var fires = L.things.OfType<Campfire>().ToList();
        Assert.GreaterOrEqual(fires.Count, 2);
        yield return GoTo(fires[0]);
        yield return Tap(_pad.buttonEast);
        Assert.IsInstanceOf<CampfireScreen>(Modal.Top); Assert.AreEqual(0f, GameTime.Delta, "the world waits");
        yield return Frames(3); yield return Tap(_pad.buttonSouth);
        Assert.IsFalse(Modal.Any); Assert.AreEqual(1, Run.dishes.Count); Assert.AreEqual(0, Run.provision);
        Assert.IsFalse(fires[0].Usable, "one meal per fire");
        yield return GoTo(fires[1]);
        yield return Tap(_pad.buttonEast);
        yield return Frames(3); yield return Tap(_pad.buttonSouth);
        Assert.IsTrue(Modal.Any, "no provision, no dish");
        Run.provision = 12;
        yield return Tap(_pad.buttonSouth);
        Assert.IsFalse(Modal.Any); Assert.AreEqual(2, Run.dishes.Count); Assert.AreEqual(2, Run.provision);
    }

    [Test] public void Offer_RulesOfTheMenu()
    {
        var c = Content.I = UnityEditor.AssetDatabase.LoadAssetAtPath<Content>("Assets/Game/Data/Content.asset");
        var all = c.dishes; var pool = all.Select(d => d.id).ToList();
        for (int seed = 0; seed < 300; seed++)
        {
            var run = new RunSave(); var rng = new System.Random(seed);
            for (int fire = 0; fire < 5; fire++)
            {
                var o = Cookbook.Offer(run, all, pool, rng, 3);
                Assert.AreEqual(o.Count, o.Select(x => x.id).Distinct().Count(), "no dish twice");
                Assert.IsTrue(o.All(x => run.Dish(x.id) == null || x.rarity > run.Dish(x.id).rarity), "what is already cooked only comes back better");
                int kinds = all.Where(d => run.Dish(d.id) == null && d.slot != DishSlot.Utensil).Select(d => d.cuisine).Distinct().Count();
                if (all.Count - run.dishes.Count >= 3 || run.dishes.Any(x => x.rarity < 2)) Assert.AreEqual(3, o.Count, "three cards");
                if (run.utensils.All(u => u == "")) Assert.IsFalse(o.Any(x => Content.Dish(x.id).slot == DishSlot.Utensil) && fire < 3, "no gadget dish without a gadget");
                Assert.GreaterOrEqual(o.Select(x => Content.Dish(x.id).cuisine).Distinct().Count(), Mathf.Min(2, kinds), "different cuisines");
                bool freeMain = new[] { DishSlot.Strike, DishSlot.Special, DishSlot.Roll }.Any(s => Cookbook.InSlot(run, s, all) == null && all.Any(d => d.slot == s && run.Dish(d.id) == null));
                if (freeMain) Assert.IsTrue(o.Any(x => { var d = Content.Dish(x.id); return d.slot is DishSlot.Strike or DishSlot.Special or DishSlot.Roll && Cookbook.InSlot(run, d.slot, all) == null; }), "a card for an empty main slot");
                Cookbook.Take(run, o[rng.Next(o.Count)], all);
                Assert.LessOrEqual(run.menu.Count, 3);
                foreach (DishSlot s in System.Enum.GetValues(typeof(DishSlot))) if (s != DishSlot.Passive) Assert.LessOrEqual(run.dishes.Count(x => Content.Dish(x.id).slot == s), 1, "one dish per slot");
            }
        }
    }

    [UnityTest] public IEnumerator Campfire_SpiceBringsOtherDishes_AndAReloadDoesNotUndoIt()
    {
        yield return StartRun(); Run.spice = 1; var f = L.things.OfType<Campfire>().First();
        yield return GoTo(f); yield return Tap(_pad.buttonEast); yield return Frames(3);
        var s = (CampfireScreen)Modal.Top; var first = s.offer.Select(o => o.id).ToList();
        yield return Tap(_pad.dpad.down); yield return Tap(_pad.dpad.left); yield return Tap(_pad.buttonSouth);
        Assert.AreEqual(0, Run.spice); var second = s.offer.Select(o => o.id).ToList();
        Assert.GreaterOrEqual(second.Count(x => !first.Contains(x)), 2, "other dishes: " + string.Join(",", first) + " -> " + string.Join(",", second));
        yield return Tap(_pad.buttonEast); Assert.IsFalse(Modal.Any);
        yield return Tap(_pad.buttonEast); yield return Frames(3);
        Assert.AreEqual(string.Join(",", second), string.Join(",", ((CampfireScreen)Modal.Top).offer.Select(o => o.id)), "leaving and coming back changes nothing");
    }

    [UnityTest] public IEnumerator Save_AGadgetPutDownAndTheArenaChestStay()
    {
        yield return StartRun(with: RoomType.Arena);
        GadgetStand.PutDown(L, Tim.body.pos + Vector2.right * 2f, "toaster");
        var arena = RoomOf(RoomType.Arena); Run.done.Add(Level.ClearedId + arena.node.id);
        Game.I.SaveAndQuit(); yield return Until(() => Modal.Top is TitleScreen && !Game.I.Busy, 4f, "title");
        Game.I.Continue(); yield return Until(() => Level.I && Game.I.Where == "biome" && !Game.I.Busy, 5f, "back");
        Assert.IsTrue(L.things.OfType<GadgetStand>().Any(g => g.gadget == "toaster"), "the toaster still lies there");
        Assert.IsTrue(L.things.OfType<Chest>().Any(c => c.room.node.type == RoomType.Arena && c.Usable), "the golden chest waits");
    }

    [UnityTest] public IEnumerator Dish_PepperSteak_HeavySwingSetsFire()
    {
        yield return StartRun(); Cook("pepper_steak"); var e = Beast("truffle-slime", 1.4f);
        for (int i = 0; i < 3; i++) { yield return Tap(_pad.buttonWest); yield return Frames(14); }
        yield return Until(() => e.status.Burning, 1f, "the heavy swing burns");
        float hp = e.hp; yield return Seconds(1.6f);
        Assert.Less(e.hp, hp - 8f, "fire eats health");
    }

    [UnityTest] public IEnumerator Dish_HotRoll_LeavesFire()
    {
        yield return StartRun(); Cook("hot_roll"); var e = Beast("truffle-slime", 2.2f);
        Set(_pad.leftStick, Vector2.right, queueEventOnly: true); yield return Frames(2);
        yield return Tap(_pad.rightTrigger); Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        yield return Seconds(0.5f);
        Assert.GreaterOrEqual(Patch.Active.Count(p => p.kind == Patch.Kind.Fire), 2, "a trail of fire"); Assert.IsTrue(e.status.Burning);
    }

    [UnityTest] public IEnumerator Dish_Adjika_And_Kvass_OnTheSpecial()
    {
        yield return StartRun(); Cook("adjika"); var e = Beast("truffle-slime", 2f);
        Down(_pad.buttonNorth); yield return Frames(4); Assert.IsTrue(e.status.Burning, "the Bong breathes fire"); Up(_pad.buttonNorth);
        yield return Seconds(0.6f);
        Cook("kvass"); Assert.IsNull(Run.Dish("adjika"), "one dish per slot");
        Down(_pad.buttonNorth); yield return Frames(30); Up(_pad.buttonNorth);
        Assert.Greater(e.status.Ferment, 0, "the cloud ferments");
    }

    [UnityTest] public IEnumerator Dish_Sauerkraut_ThirdStepBurstsAndInfects()
    {
        yield return StartRun(); Cook("sauerkraut"); var a = Beast("spore-toad", 1.5f); var b = Beast("spore-toad", 3.7f);
        for (int i = 0; i < 3; i++) { yield return Tap(_pad.buttonWest); yield return Frames(14); }
        yield return Seconds(0.3f);
        Assert.IsTrue(CombatLog.Entries.Any(x => x.detail == "ferment_burst"), "it burst"); Assert.Greater(b.status.Ferment, 0, "the neighbour ferments");
        Assert.Less(b.hp, 9999f);
    }

    /// <summary>Release probe: one blow whose burst popped the neighbours too broke the swing with an index out of range.</summary>
    [UnityTest] public IEnumerator Dish_Sauerkraut_ABurstThatPopsTheNeighboursDoesNotBreakTheSwing()
    {
        yield return StartRun(); Cook("sauerkraut", 2);
        var all = new[] { 2.2f, 1.9f, 1.6f, 1.3f }.Select(x => Beast("truffle-slime", x, true, 6f)).ToList();
        all[3].hp = 9999f; foreach (var e in all) e.status.AddFerment(2, 3f);      // the last one is struck first and bursts over the rest
        yield return Tap(_pad.buttonWest); yield return Seconds(0.6f);
        Assert.GreaterOrEqual(all.Count(e => e.dead), 3);
    }

    [UnityTest] public IEnumerator Dish_Kombucha_HealsMoreAndClouds()
    {
        yield return StartRun(); Cook("kombucha"); Tim.hp = 20f;
        yield return Tap(_pad.leftTrigger); yield return Seconds(0.8f);
        Assert.AreEqual(20f + 35f + 12f, Tim.hp, 0.5f); Assert.IsTrue(Patch.Active.Any(p => p.kind == Patch.Kind.Ferment));
    }

    [UnityTest] public IEnumerator Dish_FieryWings_SpreadsOnDeath()
    {
        yield return StartRun(); Cook("fiery_wings"); var a = Beast("truffle-slime", 2f, true, 5f); var b = Beast("truffle-slime", 3.5f);
        Assert.Greater(DishEffects.DamageTo(a, 10f), 9.9f); a.status.Burn(20f, 3f); Assert.AreEqual(12.5f, DishEffects.DamageTo(a, 10f), 0.01f);
        yield return Until(() => a.dead, 2f, "burned down"); yield return Frames(3);
        Assert.IsTrue(b.status.Burning);
    }

    // ------------------------------------------------------------------ gadgets
    [UnityTest] public IEnumerator Gadget_MousetrapHolds_CookerBlasts_ToasterShoots_PickledClouds()
    {
        yield return StartRun();
        Run.utensils[0] = "mousetrap"; Run.utensils[1] = "pressure_cooker"; Cook("pickled_utensil");
        var e = Beast("spore-toad", 2.4f);
        yield return Tap(_pad.leftShoulder); yield return Seconds(1f);
        Assert.IsTrue(e.Stunned, "caught"); Assert.Greater(Utensils.Cooldown(0), 0.5f);
        Assert.IsTrue(Patch.Active.Any(p => p.kind == Patch.Kind.Ferment), "pickled");
        float hp = e.hp;
        yield return Tap(_pad.rightShoulder); yield return Seconds(1.9f);
        Assert.Less(e.hp, hp - 35f, "blast");
        int used = Utensils.Used; yield return Tap(_pad.leftShoulder); Assert.AreEqual(used, Utensils.Used, "still cooling down");
        Run.utensils[0] = "toaster"; Utensils.Ready[0] = -1f; hp = e.hp;
        yield return Tap(_pad.leftShoulder); yield return Seconds(3f);
        Assert.Less(e.hp, hp - 14f, "toast");
    }

    // ------------------------------------------------------------------ furniture and rooms
    [UnityTest] public IEnumerator Room_JarJam_SlowsTim()
    {
        yield return StartRun(); var j = Find<Jar>();
        yield return GoTo(j, -1.3f);
        Tim.facing = 1; yield return Tap(_pad.buttonWest); yield return Frames(12);
        Assert.IsTrue(j.gone, "broken"); Assert.IsTrue(Patch.Active.Any(p => p.kind == Patch.Kind.Jam));
        Tim.Relocate(Patch.Active.First(p => p.kind == Patch.Kind.Jam).pos + Vector2.up * 0.05f); yield return Seconds(0.5f);
        Assert.Less(Tim.Footing, 0.7f);
    }

    [UnityTest] public IEnumerator Room_CrackedWallOpens()
    {
        yield return StartRun(); var w = Find<CrackedWall>(); var secret = RoomOf(RoomType.Secret);
        Assert.IsTrue(w.Struck(new Rect(w.pos.x - 1f, w.pos.y, 2f, 2f), Tim.combo[0], 1)); Assert.IsFalse(w.gone);
        w.Struck(new Rect(w.pos.x - 1f, w.pos.y, 2f, 2f), Tim.plop, 1); Assert.IsTrue(w.gone, "a plop finishes it");
        Assert.IsFalse(Arena.I.Blocked(w.pos + Vector2.up * 0.5f), "the way is open");
        yield return null;
    }

    [UnityTest] public IEnumerator Room_CrackedWallFeelsASwingOnce()
    {
        yield return StartRun(); var w = L.things.OfType<CrackedWall>().First(); var box = new Rect(w.pos.x - 1f, w.pos.y, 2f, 2f);
        Tim.ForceState(Player.State.Attack);
        for (int i = 0; i < 6; i++) w.Struck(box, Tim.combo[0], 1);
        Assert.IsFalse(w.gone, "six frames of one swing are one blow"); Tim.ForceState(Player.State.Move);
    }

    [UnityTest] public IEnumerator Room_LootInTheAirIsNotLost()
    {
        yield return StartRun(); int had = Run.provision;
        for (int i = 0; i < 7; i++) Provision.Spawn(Tim.Center); Provision.Spawn(Tim.Center, Provision.Kind.Goods, "truffle");
        Game.I.SaveAndQuit(); yield return Until(() => Modal.Top is TitleScreen && !Game.I.Busy, 4f, "title");
        var r = SaveSystem.LoadRun(); Assert.AreEqual(had + 7, r.provision); Assert.AreEqual(1, SaveSystem.Get(r.goods, "truffle"));
    }

    [UnityTest] public IEnumerator Vip_ElitesWaitAhead()
    {
        yield return StartRun(); Vip.Accept("elites", "mimic");
        foreach (var room in L.rooms.Where(x => x.node.type == RoomType.Combat).ToList()) { Tim.Relocate(L.Entry(room.node)); Tim.SetInvulnUntil(99999f); yield return Frames(12); }
        int n = L.rooms.Where(x => x.node.type == RoomType.Combat).Sum(x => x.alive.Count(e => e.elite));
        Assert.GreaterOrEqual(n, 3, "enough garnish for the order");
    }

    [UnityTest] public IEnumerator Gadget_AutoAimReachesTheEnemy_AndCanBeSwitchedOff()
    {
        yield return StartRun(); Run.utensils[0] = "mousetrap"; var e = Beast("spore-toad", 5f);
        Tim.facing = 1; yield return Tap(_pad.leftShoulder); yield return Seconds(1.2f); Assert.IsTrue(e.Stunned, "the trap flew to the enemy");
        yield return Seconds(3f); GameSettings.AutoAim = false; Utensils.Reset();
        yield return Tap(_pad.leftShoulder); yield return Seconds(1.2f); Assert.IsFalse(e.Stunned, "without it the trap falls near Tim");
    }

    [UnityTest] public IEnumerator Room_ChestPays_CursedDoublesDamage()
    {
        yield return StartRun(); var c = L.things.OfType<Chest>().First(x => x.room.node.type == RoomType.Treasure);
        yield return GoTo(c); int had = Run.provision; c.Open(); yield return Seconds(3f);
        Assert.GreaterOrEqual(Run.provision, had + 8); Assert.Greater(Run.coins, 0);
        Run.curse = 2; Assert.AreEqual(20f, DishEffects.DamageTaken(10f));
        for (int i = 0; i < 2; i++) { var e = Beast("truffle-slime", 3f, true, 1f); e.Scald(5f); yield return Frames(5); }
        Assert.AreEqual(0, Run.curse); Assert.AreEqual(10f, DishEffects.DamageTaken(10f));
    }

    [UnityTest] public IEnumerator Room_SpikesHurtAndReturn()
    {
        yield return StartRun(room: t => t.cells.Contains('^'));
        var s = Find<Spikes>();
        Tim.Relocate(new Vector2(s.area.xMin - 2f, s.area.yMin + 1.1f)); yield return Seconds(0.6f);
        var safe = Tim.body.pos; float hp = Tim.hp;
        Tim.Relocate(new Vector2(s.area.center.x, s.area.yMin + 1f)); yield return Seconds(0.5f);
        Assert.Less(Tim.hp, hp); Assert.Greater(Tim.hp, hp - 15f, "a small hurt");
        Assert.Less((Tim.body.pos - safe).magnitude, 2.5f, "back on firm ground");
    }

    [UnityTest] public IEnumerator Room_ArenaLocksFightsAndPays()
    {
        yield return StartRun(with: RoomType.Arena); var r = RoomOf(RoomType.Arena);
        Tim.Relocate(new Vector2(r.rect.center.x, r.rect.yMin + 2.1f)); yield return Seconds(0.3f);
        Assert.IsTrue(r.locked); Assert.Greater(r.gates.Count, 0);
        Tim.SetInvulnUntil(9999f);
        for (int i = 0; i < 60 * 20 && !r.cleared; i++) { if (i % 30 == 0) foreach (var e in r.alive.ToArray()) e.Scald(9999f); yield return null; }
        Assert.IsTrue(r.cleared); Assert.IsFalse(r.locked); Assert.AreEqual(0, r.gates.Count);
        Assert.IsTrue(L.things.OfType<Chest>().Any(c => c.room == r), "a golden chest");
    }

    [UnityTest] public IEnumerator Room_TimedDoorShuts()
    {
        yield return StartRun(with: RoomType.Timed); var g = Find<TimedGate>();
        Assert.IsFalse(Arena.I.Blocked(Level.DoorWorld(g.room.node, g.room.node.doors[0].door).center), "open while hot");
        Run.biomeTime = L.Biome.timedDoor + 1f; yield return Frames(3);
        Assert.IsTrue(Arena.I.Blocked(Level.DoorWorld(g.room.node, g.room.node.doors[0].door).center), "cold");
    }

    [UnityTest] public IEnumerator Room_MerchantSells()
    {
        yield return StartRun(); Run.coins = 40;
        Game.I.OpenShop(new Merchant(L, L.Current, 99999, Tim.body.pos)); yield return Frames(3);
        yield return Tap(_pad.buttonSouth);
        Assert.AreEqual(28, Run.coins); Assert.AreEqual(1, Run.spice);
        yield return Tap(_pad.buttonSouth); Assert.AreEqual(28, Run.coins, "sold once");
        yield return Tap(_pad.buttonEast); Assert.IsFalse(Modal.Any);
    }

    [UnityTest] public IEnumerator Vip_CleanRoomsPay()
    {
        yield return StartRun(); Vip.Accept("clean", "mimic");
        for (int i = 0; i < 3; i++) Vip.CleanRoom(L);
        Assert.AreEqual("", Run.vip); Assert.AreEqual(10, Run.coins);
        yield return Frames(5);
        Assert.IsTrue(L.things.OfType<GadgetStand>().Any() || Modal.Any);
    }

    [UnityTest] public IEnumerator Honey_SpitsFromAfarAndPuddles()
    {
        yield return StartRun(); var e = Beast("honey-slime", 6f, false, 40f); Tim.SetInvulnUntil(9999f);
        yield return Until(() => e.stateName == "spit", 6f, "keeps its distance and spits");
        Assert.GreaterOrEqual(e.LastWindupDuration, 0.5f);
        yield return Until(() => Patch.Active.Any(p => p.kind == Patch.Kind.Honey), 4f, "a sticky puddle");
    }

    [UnityTest] public IEnumerator Map_And_Pause_Open()
    {
        yield return StartRun();
        yield return Tap(_pad.selectButton); Assert.IsInstanceOf<MapScreen>(Modal.Top); yield return Tap(_pad.buttonEast); Assert.IsFalse(Modal.Any);
        yield return Tap(_pad.startButton); Assert.IsInstanceOf<ListScreen>(Modal.Top);
        yield return Tap(_pad.dpad.down); yield return Tap(_pad.buttonSouth); Assert.IsInstanceOf<RunScreen>(Modal.Top);
        yield return Tap(_pad.buttonEast); yield return Tap(_pad.buttonEast); Assert.IsFalse(Modal.Any);
        Assert.IsFalse(TimeManager.I.Paused);
        Assert.AreEqual(Player.State.Move, Tim.state, "closing a menu with B does not roll");
    }

    [UnityTest] public IEnumerator Rebind_SwapsTheButtons()
    {
        yield return StartRun();
        var i = Tim.input;
        i.jump.ApplyBindingOverride(GameInput.PadBinding(i.jump), "<Gamepad>/buttonWest"); i.Swap(i.jump);
        Assert.AreEqual("X", PadIcons.KeyOf(i.jump)); Assert.AreEqual("A", PadIcons.KeyOf(i.attack));
        yield return Tap(_pad.buttonWest); Assert.IsFalse(Tim.Grounded, "X jumps now");
        i.ResetBindings(); Assert.AreEqual("A", PadIcons.KeyOf(i.jump));
    }

    // ------------------------------------------------------------------ the tavern
    [UnityTest] public IEnumerator Tavern_Talk_Dinner_Upgrade_Gift()
    {
        yield return Boot();
        var m = Game.Meta = Game.Fresh(); m.runs = 1; m.lastEnd = "win"; m.wins = 1; m.provision = 60; SaveSystem.Add(m.goods, "truffle", 2);
        m.guests.Add(new GuestSave { id = "mimic" }); foreach (var t in new[] { "guest", "hatch" }) m.SetFlag("used:" + t); m.SetFlag("down");
        Game.I.ToTavern();
        yield return Until(() => Level.I && !Game.I.Busy, 4f, "the tavern"); yield return Seconds(2f);
        var g = Find<Guest>(); yield return GoTo(g);
        yield return Tap(_pad.buttonEast); Assert.IsInstanceOf<TalkScreen>(Modal.Top);
        for (int i = 0; i < 30 && Modal.Any; i++) yield return Tap(_pad.buttonSouth);
        Assert.Contains("mimic.first", m.said);
        Assert.AreNotEqual("mimic.first", Talk.Next("mimic", m).id, "no line twice");
        yield return GoTo(Find<Storeroom>()); yield return Tap(_pad.buttonEast); Assert.IsInstanceOf<ListScreen>(Modal.Top);
        yield return Tap(_pad.buttonSouth); Assert.AreEqual(1, m.upgrades.Count); Assert.AreEqual(45, m.provision);
        yield return Tap(_pad.buttonEast);
        yield return GoTo(Find<Stove>()); yield return Tap(_pad.buttonEast); yield return Tap(_pad.buttonSouth);
        yield return Seconds(1.6f);
        for (int i = 0; i < 30 && Modal.Any; i++) yield return Tap(_pad.buttonSouth);
        Assert.AreEqual(1, m.Guest("mimic").fed); Assert.AreEqual(1, SaveSystem.Get(m.goods, "truffle")); Assert.IsTrue(m.gift.StartsWith("dish:"), m.gift);
        string dish = m.gift.Substring(5);
        yield return GoTo(Find<Hatch>()); yield return Tap(_pad.buttonEast);
        yield return Until(() => Run != null && Level.I && !Game.I.Busy, 5f, "down");
        Assert.IsNotNull(Run.Dish(dish), "the gift is in the backpack"); Assert.AreEqual(110f, Run.maxHp); Assert.Contains((int)Cuisine.Ferment, Run.menu);
    }

    // ------------------------------------------------------------------ text
    [Test] public void Text_EveryKeyAndLineIsThere()
    {
        var c = Content.I = UnityEditor.AssetDatabase.LoadAssetAtPath<Content>("Assets/Game/Data/Content.asset");
        Loc.Load(c.strings); Loc.Missing.Clear(); Talk.Load(c.lines);
        foreach (var d in c.dishes) { _ = d.Name; Cookbook.Describe(d); Assert.IsNotNull(d.icon, d.id); Loc.T("slot." + d.slot); }
        foreach (var u in c.utensils) { _ = u.Name; _ = u.Desc; Assert.IsNotNull(u.icon, u.id); Assert.IsNotNull(Content.Spr("gadget_" + u.id)); }
        foreach (var g in c.guests) { Loc.T("guest." + g); Assert.IsNotNull(Content.Spr("portrait_" + g)); Assert.IsNotNull(Content.Spr("guest_" + g)); Assert.IsTrue(Talk.Lines.Any(l => l.who == g)); }
        foreach (var b in c.biomes) foreach (var g in b.goods) { Loc.T("goods." + g); Loc.T("goods." + g + ".dish"); Assert.IsNotNull(Content.Spr("goods_" + g), g); }
        foreach (var u in c.upgrades.Where(u => u.kind == "")) { Loc.T($"up.{u.id}.name"); Loc.T($"up.{u.id}.desc"); Assert.IsNotNull(Content.Spr(u.icon), u.id); }
        var m = Game.Fresh(); m.runs = 5; m.guests.Add(new GuestSave { id = "mimic" });
        foreach (var l in Talk.Lines) foreach (var k in l.cond) Assert.DoesNotThrow(() => Talk.Holds(k, l.who, m), l.id + ": " + k);
        Assert.AreEqual(Talk.Lines.Count, Talk.Lines.Select(l => l.id).Distinct().Count(), "ids are unique");
        Assert.IsEmpty(Loc.Missing, string.Join(", ", Loc.Missing));
    }
}
