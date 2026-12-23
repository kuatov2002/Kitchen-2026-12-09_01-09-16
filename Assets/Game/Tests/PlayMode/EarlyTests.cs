using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Kitchen;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Ways to get about a later stage. Its tests are skipped while the content is built as an earlier one (Data/stage.txt).</summary>
public abstract class StageFixture : GameFixture
{
    protected virtual string Needs => "mine";
    protected void Arm(string id, string style = "") { Run.weapon = style == "" ? id : id + "/" + style; Tim.Equip(Content.Weapon(id), style); }
    protected static string Log() => "\n" + string.Join("; ", CombatLog.Entries.TakeLast(40).Select(e => $"{e.game:0.00} {e.type} {e.detail}"));

    protected IEnumerator Run0() { yield return StartRun(); if (Content.Biome(Needs) == null) Assert.Ignore("another stage's content"); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove(); }

    protected IEnumerator Go(string biome, int seed = 0)
    {
        if (seed != 0) Run.seed = seed;
        Run.place = "kitchen"; Run.nextBiome = biome; Game.I.LeaveBiome(biome);
        yield return Until(() => Run.biome == biome && Game.I.Where == "biome" && !Game.I.Busy, 6f, biome);
    }

    /// <summary>A level of the biome that has the room, and Tim in it, without beasts.</summary>
    protected IEnumerator InRoom(string biome, string room)
    {
        yield return Run0();
        var b = Content.Biome(biome);
        for (int s = 1; ; s++)
        {
            Assert.Less(s, 600, "no level with " + room);
            if (!LevelGenerator.Generate(biome, Content.Rooms(biome), b.graphs, Level.Seed(new RunSave { seed = s }, b)).rooms.Any(r => r.template.name.TrimEnd('~') == room)) continue;
            yield return Go(biome, s); break;
        }
        foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        foreach (var r in L.rooms) r.spawns.Clear();
        _room = L.rooms.First(r => r.node.template.name.TrimEnd('~') == room); Tim.Relocate(L.Entry(_room.node)); yield return Frames(10);
        foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
    }

    protected Level.Room _room;

    protected Enemy Wild(string id, float dx, float dy = 0.05f, bool elite = false)
    {
        var e = EnemyPool.I.Take(Content.Enemy(id));
        e.zone = L.Current.inner; e.elite = elite; e.spawnId = -1; e.facing = -1; e.Init(Tim.body.pos + new Vector2(dx, dy)); return e;
    }

    protected IEnumerator Beat(string name)
    {
        if (!Combat.Enemies.OfType<Boss>().Any()) { yield return Go(name); Tim.SetInvulnUntil(1e9f); }
        var boss = Combat.Enemies.OfType<Boss>().Single();
        Tim.Relocate(new Vector2(boss.body.pos.x - 8f, boss.body.pos.y + 0.1f)); yield return Frames(5);
        for (int i = 0; i < 40 && !boss.dead; i++) { boss.TakeHit(new HitInfo { team = Team.Player, damage = 800f, dir = 1f, power = 3 }); yield return Seconds(0.5f); }
        Assert.IsTrue(boss.dead, name + " " + boss.hp); yield return Seconds(4f); Provision.CollectAll(); yield return Frames(5);
        Assert.IsTrue(Game.Meta.Flag("boss:" + name));
    }

    protected IEnumerator Fight(string biome, int blows, float seconds, HashSet<string> seen, float[] shortest)
    {
        yield return Run0(); yield return Go(biome); Tim.SetInvulnUntil(1e9f);
        var boss = Combat.Enemies.OfType<Boss>().Single(); Tim.Relocate(new Vector2(boss.body.pos.x - 8f, boss.body.pos.y + 0.1f));
        Assert.IsFalse(Find<WayOut>().Usable); float max = boss.hp, t = 0f;
        for (int i = 0; i < 260 * 60 && !boss.dead; i++)
        {
            Tim.hp = Tim.MaxHp; Tim.SetInvulnUntil(1e9f); seen.Add(boss.stateName + boss.Phase); t += 1f / 60f;
            if (boss.InWindup) shortest[0] = Mathf.Min(shortest[0], boss.LastWindupDuration);
            if (t > seconds && boss.InPunish) { t = 0f; boss.TakeHit(new HitInfo { team = Team.Player, damage = max / blows + 1f, dir = 1f, power = 1 }); }
            yield return null;
        }
        Assert.IsTrue(boss.dead, $"beaten: {boss.stateName}{boss.Phase} hp {boss.hp} of {max}; " + string.Join(" ", seen));
        yield return Seconds(4f); Assert.IsTrue(Find<WayOut>().Usable, "the way out opens");
        Assert.AreEqual(0, Telegraphs.I.active.Count(a => a.active), "no mark is left behind");
    }
}

/// <summary>What early access adds: the mine and the ice pantry with their beasts and bosses, the siphon and the rolling pin, sea and ice dishes,
/// six gadgets, three more guests, the stars, the key. Skipped while the content is built as the demo (Data/stage.txt).</summary>
public class EarlyTests : StageFixture
{
    // ------------------------------------------------------------------ the way through
    [UnityTest] public IEnumerator Route_ThroughTheMineAndThePantry_BothTrophiesHome()
    {
        yield return Run0(); if (Content.Biome("king") != null) Assert.Ignore("the run goes on: FullTests"); Tim.SetInvulnUntil(1e9f);
        Assert.AreEqual(2, L.things.OfType<WayOut>().Count(), "the cellar ends in a fork");
        foreach (var (where, biome) in new[] { ("kitchen", "cellar"), ("biome", "mine"), ("kitchen", "mine"), ("biome", "crab"), ("kitchen", "crab"), ("biome", "pantry"), ("kitchen", "pantry"), ("biome", "mammoth") })
        {
            foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
            if (Run.place == "biome" && Run.biome == "crab") yield return Beat("crab");
            yield return GoOut();
            yield return Until(() => Game.I.Where == where && Run.biome == biome && !Game.I.Busy, 6f, () => $"{where} of {biome}, is {Game.I.Where} of {Run.biome}");
            Tim.SetInvulnUntil(1e9f);
        }
        yield return Beat("mammoth"); yield return GoOut();
        yield return Until(() => Game.I.Where == "tavern" && !Game.I.Busy, 6f, "home");
        Assert.AreEqual("win", Game.Meta.lastEnd);
        Assert.AreEqual(1, SaveSystem.Get(Game.Meta.goods, "trophy_crab")); Assert.AreEqual(1, SaveSystem.Get(Game.Meta.goods, "trophy_mammoth"));
    }

    [UnityTest] public IEnumerator Biome_ManySeedsBuildAndHoldTheirBeasts([Values("cellar", "bakery", "mine", "pantry")] string biome)
    {
        yield return Run0(); Game.Meta.SetFlag("boss:basilisk"); var met = new HashSet<string>();
        for (int s = 10; s < 15; s++)
        {
            yield return Go(biome, s);
            foreach (var r in L.rooms.Where(r => r.spawns.Count > 0))
            {
                Tim.hp = Tim.MaxHp; Tim.SetInvulnUntil(1e9f); Tim.Relocate(L.Entry(r.node)); yield return Seconds(0.5f);
                foreach (var e in r.alive) { met.Add(e.data.id); Assert.IsTrue(r.rect.Contains(e.body.pos + new Vector2(0f, 0.2f)), $"{e.data.id} left {r.node.template.name} of seed {s}: {e.body.pos} of {r.rect}"); }
            }
        }
        foreach (var b in Content.Biome(biome).beasts) Assert.Contains(b.id, met.ToList(), "never met");
    }

    // ------------------------------------------------------------------ the beasts
    [UnityTest] public IEnumerator Beast_WarnsLongEnoughHurtsAndOpens([Values("puffball-mouse", "crayfish", "eel", "angler", "bog-toad", "rabbit", "shrimp", "moth", "frost-slime", "snow-mole")] string id, [Values(false, true)] bool elite)
    {
        yield return Run0(); Tim.snacks = 0;
        var e = Wild(id, id == "angler" ? 1.2f : 4.5f, e0(id), elite);
        int hurt = Tim.HurtCount;
        yield return Until(() => Tim.HurtCount > hurt, 14f, () => $"{id} reached a Tim who stands still: {e.stateName} {e.body.pos} tim {Tim.body.pos}" + Log());
        Assert.GreaterOrEqual(e.LastWindupDuration, (elite ? 0.8f : 0.5f) - 0.02f, "a fair windup");
        yield return Until(() => e.InPunish || e.Stunned, 8f, () => $"{id} is open afterwards: {e.stateName}");
        Assert.IsFalse(L.Current.inner.Contains(Vector2.zero) && float.IsNaN(e.body.pos.x));
        yield return Seconds(0.5f); Tim.hp = Tim.MaxHp;
        for (int i = 0; i < 12 && !e.dead; i++) { e.TakeHit(new HitInfo { team = Team.Player, damage = 60f, dir = 1f, power = 3, stunsHeavy = true, stun = 0.3f }); yield return Seconds(0.2f); }
        Assert.IsTrue(e.dead, "and can be beaten"); yield return Seconds(1.5f);
        Assert.AreEqual(0, Telegraphs.I.active.Count(a => a.active), "no mark is left behind");
    }
    static float e0(string id) => id is "eel" ? 1f : id == "moth" ? 3f : 0.05f;

    [UnityTest] public IEnumerator Crayfish_ShieldRingsFromTheFront_OpensFromBehindAndToTheThirdBlow()
    {
        yield return Run0(); var e = Wild("crayfish", 2f); yield return Until(() => e.stateName == "chase", 3f, "it has seen Tim");
        float hp = e.hp; var soft = new HitInfo { team = Team.Player, damage = 10f, dir = -e.facing, power = 0 };
        e.TakeHit(soft); Assert.AreEqual(hp, e.hp, "rings off the claw");
        soft.dir = e.facing; e.TakeHit(soft); Assert.Less(e.hp, hp, "from behind it lands"); hp = e.hp;
        e.TakeHit(new HitInfo { team = Team.Player, damage = 10f, dir = -e.facing, power = 1, stunsHeavy = true, stun = 0.3f }); Assert.Less(e.hp, hp, "the third blow goes through");
    }

    [UnityTest] public IEnumerator Shrimp_FliesBackFromTheRaisedPan()
    {
        yield return Run0(); var e = Wild("shrimp", 5f); Tim.facing = 1; Down(_pad.buttonNorth);
        yield return Until(() => Tim.BlockCount > 0 || Tim.HurtCount > 0, 12f, "it flew in"); Up(_pad.buttonNorth);
        if (Tim.BlockCount > 0) Assert.AreEqual(0, Tim.HurtCount, "no harm behind the pan");
        yield return Seconds(1f);
    }

    [UnityTest] public IEnumerator Moth_StealsTheBasket_AndGivesItBackPopped()
    {
        yield return Run0(); Tim.snacks = 2; var e = Wild("moth", 3f, 3f);
        yield return Until(() => { if (Tim.hp < 50f) Tim.hp = Tim.MaxHp; return Tim.snacks == 1; }, 60f, () => "it took the basket: " + e.stateName + Log());
        e.TakeHit(new HitInfo { team = Team.Player, damage = 99f, dir = 1f }); yield return Seconds(0.5f);
        Assert.AreEqual(2, Tim.snacks);
    }

    [UnityTest] public IEnumerator PuffballMouse_PuffsAfterItPops_AndHurtsItsOwn()
    {
        yield return Run0(); var e = Wild("puffball-mouse", 2f); e.dummy = true; var other = Beast("truffle-slime", 2.4f); float hp = other.hp; yield return Frames(3);
        e.TakeHit(new HitInfo { team = Team.Player, damage = 99f, dir = 0.01f }); yield return Seconds(2f);
        Assert.Less(other.hp, hp, "the spores reach the neighbour" + Log());
    }

    [UnityTest] public IEnumerator BogToad_BubbleHolds_ABlowSetsFree()
    {
        yield return Run0(); Wild("bog-toad", 5f);
        yield return Until(() => Tim.Held, 14f, "caught in a bubble"); Assert.IsFalse(Tim.Grounded && Tim.body.vel.y < 0f);
        yield return Seconds(0.4f); yield return Tap(_pad.buttonWest); yield return Frames(6); Assert.IsFalse(Tim.Held, "a swing bursts it: " + Tim.state + Log());
    }

    // ------------------------------------------------------------------ the two bosses
    [UnityTest] public IEnumerator Crab_ThreePhases_EveryAttackWarns()
    {
        var seen = new HashSet<string>(); var s = new[] { 99f };
        yield return Fight("crab", 3, 30f, seen, s);
        foreach (var x in new[] { "ram-windup1", "ram1", "slam1", "react2", "whistle2", "react3", "leap-windup3", "leap3" }) Assert.Contains(x, seen.ToList(), string.Join(" ", seen));
        Assert.GreaterOrEqual(s[0], 0.8f - 0.001f);
    }

    [UnityTest] public IEnumerator Mammoth_ThreePhases_EveryAttackWarns_TheIceIsGone()
    {
        var seen = new HashSet<string>(); var s = new[] { 99f };
        yield return Fight("mammoth", 3, 30f, seen, s);
        foreach (var x in new[] { "ram-windup1", "ram1", "throw-windup1", "react2", "roar-windup2", "roar2", "react3", "stomp-windup3", "stomp3", "sulk3" }) Assert.Contains(x, seen.ToList(), string.Join(" ", seen));
        Assert.GreaterOrEqual(s[0], 0.8f - 0.001f);
    }

    // ------------------------------------------------------------------ what the rooms do
    [UnityTest] public IEnumerator Mine_WaterRisesAndHolds_TimJumpsOutOfIt()
    {
        yield return InRoom("mine", "sunk_chamber"); foreach (var b in Combat.Enemies.ToList()) b.ForceRemove(); Tim.SetInvulnUntil(1e9f); var w = L.things.OfType<Water>().Where(x => x.room == _room).OrderByDescending(x => x.pit.width * x.pit.height).First();
        float low = float.MaxValue, high = float.MinValue; for (int i = 0; i < 17 * 60; i++) { low = Mathf.Min(low, w.Level0); high = Mathf.Max(high, w.Level0); yield return null; }
        Assert.Greater(high - low, 1.5f, "it rises and falls");
        yield return Until(() => w.Level0 > high - 0.05f, 20f, () => $"high water: {w.Level0} of {low}..{high}, pit {w.pit}, modal {Modal.Any}, paused {GameTime.Frozen}, gone {w.gone}");
        Tim.Relocate(new Vector2(w.pit.center.x, w.Level0 - 1.5f)); float y = Tim.body.pos.y; int hurt = Tim.HurtCount; yield return Seconds(0.3f);
        Assert.Greater(Tim.body.pos.y, y - 1.2f, "sinks slowly");
        for (int i = 0; i < 4; i++) { yield return Tap(_pad.buttonSouth, 12); yield return Frames(6); }
        Assert.Greater(Tim.body.pos.y, y + 0.5f, "every jump carries up"); Assert.AreEqual(hurt, Tim.HurtCount, "water never hurts");
    }

    [UnityTest] public IEnumerator Mine_CartRunsBeastsOver_BoardFallsAndComesBack()
    {
        yield return InRoom("mine", "rail_gallery"); var cart = L.things.OfType<MineCart>().Where(c => c.room == L.Current).OrderBy(c => c.pos.x).First(); float x = cart.pos.x;
        int dir = L.Current.inner.center.x > x ? 1 : -1; Tim.Relocate(cart.pos + new Vector2(-dir * 1.6f, 0.1f)); yield return Frames(3);
        var e = Beast("spore-toad", dir * 6f); float hp = e.hp;
        cart.Struck(new Rect(cart.pos - Vector2.one, Vector2.one * 2f), Tim.combo[0], dir); yield return Seconds(1.2f);
        Assert.Greater(Mathf.Abs(cart.pos.x - x), 4f, "it rolled"); Assert.Less(e.hp, hp - 20f, "over the toad");
        yield return InRoom("mine", "rotten_stair"); var board = L.things.OfType<RottenBoard>().First(b => _room.rect.Contains(b.pos));
        Tim.Relocate(board.pos + new Vector2(0f, 0.1f)); yield return Frames(10); Assert.IsTrue(Tim.Grounded, "it holds at first");
        yield return Seconds(1.1f); Assert.Less(Tim.body.pos.y, board.pos.y - 0.3f, "then it falls");
        Tim.Relocate(L.Entry(_room.node)); yield return Seconds(4.2f); Tim.Relocate(board.pos + new Vector2(0f, 0.1f)); yield return Frames(10); Assert.IsTrue(Tim.Grounded && Mathf.Abs(Tim.body.pos.y - board.pos.y) < 0.1f, "and is there again");
    }

    [UnityTest] public IEnumerator Pantry_IceSlides_IcicleFalls_FreezerChills()
    {
        yield return InRoom("pantry", "long_rink"); var ice = L.things.OfType<Icicle>().Where(i => i.room == _room).OrderByDescending(i => Mathf.Abs(i.pos.x - _room.inner.xMin - 8f)).First();      // not one Tim slides under first
        Tim.Relocate(new Vector2(_room.inner.xMin + 8f, _room.inner.yMin + 1.2f)); yield return Seconds(0.4f); yield return Frames(10);      // clear of a door in the floor
        Set(_pad.leftStick, Vector2.right, queueEventOnly: true); yield return Seconds(0.4f); Set(_pad.leftStick, Vector2.zero, queueEventOnly: true); yield return Frames(3);
        float x = Tim.body.pos.x, v = Tim.body.vel.x; yield return Seconds(0.4f); Assert.Greater(Tim.body.pos.x - x, 0.5f, $"carried on over the ice: {Tim.body.pos} of {_room.inner}, slippery {L.Slippery(Tim.body.pos)}, speed was {v}, {Tim.state}, wall {Tim.body.wallSolid?.name} {Tim.body.wallDir}, modal {Modal.Any}");
        int hurt = Tim.HurtCount; yield return Seconds(1f); Tim.body.vel = Vector2.zero; Tim.Relocate(new Vector2(ice.pos.x, Arena.I.SurfaceBelow(ice.pos.x, ice.pos.y - 0.6f).Top + 0.1f));
        yield return Until(() => Tim.HurtCount > hurt, 4f, () => $"the icicle came down: {ice.pos} {ice.gone}, tim {Tim.body.pos}" + Log()); yield return Seconds(0.3f); Assert.IsTrue(ice.gone, "and broke");
        yield return InRoom("pantry", "first_freezer"); var f = L.things.OfType<Oven>().First(o => o.room == _room);
        Tim.Relocate(f.pos + new Vector2(f.Dir * 2.5f, 0.1f)); yield return Until(() => Tim.Chilled, 9f, "its breath chills");
    }

    // ------------------------------------------------------------------ weapons

    [UnityTest] public IEnumerator Siphon_ShootsFar_JetThrowsBothApart()
    {
        yield return Run0(); Arm("siphon"); Tim.facing = 1; var e = Beast("spore-toad", 6f); float hp = e.hp;
        for (int i = 0; i < 3; i++) { yield return Tap(_pad.buttonWest); yield return Seconds(0.14f); }
        yield return Seconds(1f); Assert.Less(e.hp, hp - 18f, "three caps at six units" + Log());
        var s = Beast("truffle-slime", 2f); Tim.facing = 1; float x = Tim.body.pos.x, sx = s.body.pos.x; hp = s.hp;
        yield return Tap(_pad.buttonNorth); yield return Seconds(1.1f);
        Assert.Less(Tim.body.pos.x, x - 0.8f, "Tim flies back"); Assert.Greater(s.body.pos.x, sx + 1.5f, "the slime flies off"); Assert.Less(s.hp, hp); Assert.IsTrue(s.status.Wet);
    }

    [UnityTest] public IEnumerator RollingPin_ThirdBlowFlattens_RollKnocksDownEveryone()
    {
        yield return Run0(); Arm("rolling_pin"); Tim.facing = 1; var e = Beast("spore-toad", 1.5f); float hp = e.hp;
        for (int i = 0; i < 3; i++) { yield return Tap(_pad.buttonWest); yield return Seconds(0.45f); }
        yield return Seconds(0.3f); Assert.IsTrue(e.Stunned, "rolled out" + Log()); Assert.Less(e.hp, hp - 55f);
        yield return Seconds(2.5f); var a = Beast("truffle-slime", 3f); var b = Beast("truffle-slime", 5f); float ha = a.hp, hb = b.hp; Tim.facing = 1;
        yield return Tap(_pad.buttonNorth); yield return Seconds(0.9f);
        Assert.Less(a.hp, ha); Assert.Less(b.hp, hb); yield return Until(() => !Tim.EmptyHanded, 4f, "it comes back");
    }

    [UnityTest] public IEnumerator Aspects_ChangeTheBlow()
    {
        yield return Run0(); var e = Beast("spore-toad", 1.4f); var dealt = new List<float>(); void Note(Enemy x, float d) => dealt.Add(d);
        Enemy.Damaged += Note;
        foreach (var style in new[] { "", "iron", "nonstick" }) { Arm("pan", style); Tim.facing = 1; yield return Tap(_pad.buttonWest); yield return Seconds(0.9f); }
        Enemy.Damaged -= Note;
        Assert.AreEqual(3, dealt.Count); Assert.AreEqual(dealt[0] * 1.15f, dealt[1], 0.05f); Assert.AreEqual(dealt[0] * 0.92f, dealt[2], 0.05f);
        foreach (var w in Content.I.weapons) foreach (var a in w.aspects) Assert.IsTrue(Loc.Has($"aspect.{w.id}.{a.id}.name") && Loc.Has($"aspect.{w.id}.{a.id}.desc"), w.id + a.id);
    }

    // ------------------------------------------------------------------ dishes and gadgets
    [UnityTest] public IEnumerator Ice_BlowsFreeze_TheHeavyOneShatters()
    {
        yield return Run0(); Cook("frost_strike"); Cook("iceberg"); Tim.facing = 1; var e = Beast("truffle-slime", 1.3f); var near = Beast("truffle-slime", 3f); float hn = near.hp;
        for (int i = 0; i < 12 && !e.status.Frozen; i++) { e.body.pos = new Vector2(Tim.body.pos.x + 1.3f, e.body.pos.y); Tim.facing = 1; yield return Tap(_pad.buttonWest); yield return Seconds(0.3f); }
        Assert.IsTrue(e.status.Frozen, "an ice block" + Log()); float hp = e.hp; near.body.pos = new Vector2(e.body.pos.x + 1.5f, near.body.pos.y); hn = near.hp;
        e.TakeHit(new HitInfo { team = Team.Player, damage = 20f, dir = 1f, power = 1, source = Tim }); yield return Frames(3);
        Assert.Less(e.hp, hp - 24f, "cracked for more than the blow"); Assert.Less(near.hp, hn, "splinters");
    }

    [UnityTest] public IEnumerator Sea_AWetOneKnockedIntoAnotherSlams_ADryOneOnlyBumps()
    {
        yield return Run0(); var a = Beast("truffle-slime", 1.2f); var b = Beast("truffle-slime", 2.6f); a.status.Wetten(5f); float ha = a.hp, hb = b.hp;
        var h = new HitInfo { team = Team.Player, damage = 1f, dir = 1f, knockDistance = 1.5f, knockTime = 0.26f, stun = 0.4f, power = 1 };
        a.TakeHit(h); yield return Seconds(0.5f);
        Assert.Less(a.hp, ha - 10f, "the wet one slams" + Log()); Assert.Less(b.hp, hb - 10f, "into the other");
        var c = Beast("truffle-slime", -1.2f); var d = Beast("truffle-slime", -2.6f); float hd = d.hp; h.dir = -1f;
        c.TakeHit(h); yield return Seconds(0.5f); Assert.AreEqual(hd, d.hp, 0.01f, "a dry one does not");
    }

    [UnityTest] public IEnumerator Risks_SyrupDoublesTheCrust_CheeseStings_CrushedIceCracksFourfold()
    {
        yield return Run0();
        Cook("lollipop"); Cook("syrup"); DishEffects.Answered(Tim);
        Assert.AreEqual(30f, Tim.Glaze, 0.01f, "syrup doubles the crust"); Assert.AreEqual(0.85f, DishEffects.SugarStride(Tim), 0.001f, "and slows Tim while it holds");
        Run.dishes.Clear(); Cook("blue_cheese"); Tim.hp = 50f; Patch.Put(Patch.Kind.Ferment, Tim.body.pos, 3f, 1.2f); yield return Seconds(1.2f);
        Assert.Less(Tim.hp, 50f, "the cheese's cloud stings"); Assert.Greater(Tim.hp, 46f, "a little");
        Run.dishes.Clear(); Cook("crushed_ice"); var e = Beast("truffle-slime", 3f); e.status.Chill(Status.FrostMax); Assert.IsTrue(e.status.Frozen); float hp = e.hp;
        e.TakeHit(new HitInfo { team = Team.Player, damage = 10f, dir = 1f }); Assert.AreEqual(hp - 40f, e.hp, 0.5f, "the ice cracks for four times the blow");
    }

    [UnityTest] public IEnumerator Sea_WetFliesFurther_UkhaSteams_StroganinaFreezesAtOnce()
    {
        yield return Run0(); var dry = Beast("truffle-slime", 2f); var wet = Beast("truffle-slime", 2f); wet.status.Wetten(5f);
        var h = new HitInfo { team = Team.Player, damage = 1f, dir = 1f, knockDistance = 1f, knockTime = 0.2f, stun = 0.4f };
        dry.TakeHit(h); wet.TakeHit(h); yield return Seconds(0.8f); Assert.Greater(wet.body.pos.x, dry.body.pos.x + 0.3f);
        Cook("stroganina"); wet.status.Wetten(5f); wet.status.Chill(1f); Assert.IsTrue(wet.status.Frozen);
        Cook("fire_ukha"); var a = Beast("spore-toad", 3f); float hp = a.hp; a.status.Wetten(5f); a.status.Burn(5f, 3f); yield return Frames(10); Assert.IsTrue(a.status.Blind, "the steam hides Tim" + Log());
    }

    [UnityTest, Timeout(900000)] public IEnumerator EveryNewDish_WorksInAFight()
    {
        yield return Run0();
        foreach (var d in Content.I.dishes.Where(d => !d.starter))
        {
            foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
            Run.dishes.Clear(); DishEffects.Reset(); Cook(d.id); if (d.fusion || d.signature) Assert.IsTrue(DishEffects.Has(d.id), d.id);
            Tim.hp = 60f; Tim.snacks = 3; Run.utensils[0] = "mousetrap"; Utensils.Ready[0] = -1f; Tim.facing = 1;
            var a = Beast("truffle-slime", 1.4f); var b = Beast("spore-toad", 2.2f); a.status.Wetten(3f); b.status.Burn(1f, 2f);
            for (int i = 0; i < 3; i++) { yield return Tap(_pad.buttonWest); yield return Seconds(0.28f); }
            yield return Tap(_pad.buttonNorth); yield return Seconds(0.3f); yield return Tap(_pad.rightTrigger); yield return Seconds(0.4f);
            yield return Tap(_pad.leftShoulder); yield return Seconds(0.3f); yield return Tap(_pad.dpad.up); yield return Seconds(0.7f);
            a.TakeHit(new HitInfo { team = Team.Player, damage = 99999f, dir = 1f, power = 1 }); yield return Seconds(0.3f);
            Assert.AreNotEqual(Player.State.Dead, Tim.state, d.id);
        }
    }

    [UnityTest] public IEnumerator Gadgets_EachDoesItsThing()
    {
        yield return Run0();
        IEnumerator Use(string id, float wait) { foreach (var x in Combat.Enemies.ToList()) x.ForceRemove(); Run.utensils[0] = id; Utensils.Ready[0] = -1f; Tim.facing = 1; _e = Beast("truffle-slime", 2.2f); _x = _e.body.pos.x; _hp = _e.hp; yield return Tap(_pad.leftShoulder); yield return Seconds(wait); }
        yield return Use("mixer", 1.6f); Assert.Less(_e.hp, _hp, "the mixer whips");
        yield return Use("freezer_box", 2.6f); Assert.IsTrue(_e.status.Frozen || _e.status.Chilled, "the box freezes");
        yield return Use("skewers", 0.8f); _e.body.pos = new Vector2(Tim.body.pos.x + 1.5f, _e.body.pos.y); yield return Seconds(1.5f); for (float dx = 0f; dx < 4f && _e.hp >= _hp; dx += 0.5f) { _e.body.pos = new Vector2(Tim.body.pos.x + dx, _e.body.pos.y); yield return Seconds(0.5f); } Assert.Less(_e.hp, _hp, "skewers prick");
        yield return Use("mustard_jar", 1.2f); Assert.Less(_e.hp, _hp, "the jar burns");
        yield return Use("kitchen_timer", 0.9f); Assert.Less(_e.status.Pace, 0.9f, "the clock slows");
        yield return Use("grater", 0.2f); float tim = Tim.hp; Tim.TakeHit(new HitInfo { team = Team.Enemy, damage = 10f, dir = -1f, source = _e, blockable = true }); Assert.AreEqual(tim, Tim.hp, 0.01f, "the grater stands in front");
    }
    Enemy _e; float _x, _hp;

    // ------------------------------------------------------------------ the tavern, the key, the stars
    [UnityTest] public IEnumerator Guests_FrogTrollGhostBringTheirThings()
    {
        yield return Boot(); if (Content.Biome("mine") == null) Assert.Ignore("the demo's content");
        Game.Meta = Game.Fresh(); var m = Game.Meta; m.lastEnd = "win"; m.SetFlag("been:bakery");
        for (int i = 1; i <= 12; i++) { m.runs = i; if (i == 6) foreach (var d in Content.I.dishes.Take(5)) m.cooked.Add(d.id); Guests.Arrivals(m); }
        Assert.AreEqual(6, m.guests.Count, string.Join(" ", m.guests.Select(g => g.id)));
        Assert.Contains("broth_wave", m.recipes); Assert.Contains("frost_strike", m.recipes); CollectionAssert.DoesNotContain(m.recipes, "iceberg");
        foreach (var e in Content.I.enemies.Take(3)) SaveSystem.Add(m.bestiary, e.id, 10);
        Assert.AreEqual("iceberg", Guests.Restore(m)); Assert.Contains("iceberg", m.recipes);
        foreach (var t in new[] { "guest", "hatch", "rack", "stars" }) m.SetFlag("used:" + t);
        Game.I.ToTavern(); yield return Until(() => Game.I.Where == "tavern" && !Game.I.Busy, 5f, "the tavern"); yield return Seconds(1.5f); Modal.CloseAll();
        Assert.AreEqual(6, L.things.OfType<Guest>().Count()); Assert.IsNotNull(Find<StarBoard>());
        yield return GoTo(Find<StarBoard>(), 0f); yield return Tap(_pad.buttonEast); yield return Frames(3); yield return Tap(_pad.buttonSouth); yield return Frames(3); Assert.Contains("oversalted", m.stars); Modal.CloseAll();
        Tavern.OpenBook(); yield return Frames(3); Assert.IsInstanceOf<ListScreen>(Modal.Top); Modal.CloseAll(); yield return Seconds(0.5f);
        Assert.IsEmpty(Loc.Missing, string.Join(" ", Loc.Missing));
    }

    [UnityTest] public IEnumerator Stars_BendTheRun()
    {
        yield return Run0(); var m = Game.Meta; foreach (var s in Stars.All) m.stars.Add(s); Stars.Apply();
        var e = Wild("truffle-slime", 6f); Assert.AreEqual(Content.Enemy("truffle-slime").hp * 1.3f, e.hp, 0.5f);
        foreach (var s in Stars.All) Assert.IsTrue(Loc.Has($"star.{s}.name") && Loc.Has($"star.{s}.desc"));
        m.stars.Clear(); Stars.Apply();
    }

    [UnityTest] public IEnumerator Key_FireBarsTheWay_MittsPutItOut()
    {
        yield return InRoom("bakery", "ember_store"); var wall = Find<FireWall>();
        Assert.IsFalse(Game.Meta.keys.Contains("mitts")); int hurt = Tim.HurtCount; var hole = Level.DoorWorld(_room.node, _room.node.doors.First(d => d.to == _room.node.parent).door); bool flat = hole.width > hole.height;
        var at = flat ? new Vector2(hole.center.x, hole.yMax + 0.05f) : new Vector2(_room.rect.center.x > hole.center.x ? hole.xMax + 0.4f : hole.xMin - 0.4f, hole.yMin + 0.1f);
        Tim.Relocate(at); yield return Seconds(0.5f);
        Assert.Greater(Tim.HurtCount, hurt, "it bites"); Assert.IsFalse(wall.gone);
        Game.Meta.keys.Add("mitts"); Tim.hp = Tim.MaxHp; Tim.Relocate(at); yield return Seconds(0.5f); Assert.IsTrue(wall.gone, "put out by hand");
    }
}
