using System.Collections;
using System.Linq;
using Kitchen;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>One test per bug the agent players found (Recordings/game/…/triage.md).</summary>
public class RoundTests : GameFixture
{
    [UnityTest] public IEnumerator R1_ArenaDoesNotLockAroundWhoStandsOnTheBoardsOfTheShaft()
    {
        yield return StartRun(3, RoomType.Arena);
        var r = RoomOf(RoomType.Arena); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        foreach (var (d, _) in r.node.doors)
        {
            var h = Level.DoorWorld(r.node, d);
            Tim.Relocate(d.side is Side.Top or Side.Bottom ? new Vector2(h.center.x, h.yMin - 0.9f) : new Vector2(h.center.x, h.yMin + 0.1f));
            for (int i = 0; i < 30; i++) { Assert.IsFalse(r.locked && Level.DoorWorld(r.node, d).Overlaps(Tim.body.Rect), $"locked with Tim in the {d.side} door"); yield return null; }
        }
    }

    [UnityTest] public IEnumerator R1_DeathIsNotUndoneByThePauseOrByQuitting()
    {
        yield return StartRun();
        Run.provision = 10; Tim.hp = 1f;
        Tim.TakeHit(new HitInfo { team = Team.Enemy, damage = 50f, dir = 1f, source = Beast("spore-toad", 6f) });
        yield return Seconds(0.2f);
        yield return Tap(_pad.startButton);
        Assert.IsFalse(Modal.Any, "no pause over a death");
        Assert.AreEqual(0f, SaveSystem.LoadRun().hp, "written down at once");
        // the game is closed right now and opened again
        Game.I.StopAllCoroutines(); Game.I.Continue();
        yield return Until(() => Game.I.Where == "tavern" && !Game.I.Busy, 6f, "the night ends in the tavern");
        Assert.AreEqual(5, Game.Meta.provision); Assert.IsFalse(SaveSystem.HasRun);
    }

    [UnityTest] public IEnumerator R1_AnEmptySlotDoesNotEat_NorDoesAScratch()
    {
        yield return StartRun();
        Tim.hp = 60f; int had = Tim.snacks;
        yield return Tap(_pad.rightShoulder); yield return Seconds(0.8f);
        Assert.AreEqual(had, Tim.snacks, "RB with no gadget");
        Tim.hp = Tim.MaxHp - 4f;
        yield return Tap(_pad.dpad.up); yield return Seconds(0.8f);
        Assert.AreEqual(had, Tim.snacks, "a scratch");
        Tim.hp = 60f;
        yield return Tap(_pad.dpad.up); yield return Seconds(0.8f);
        Assert.AreEqual(had - 1, Tim.snacks);
    }

    [UnityTest] public IEnumerator R1_BAStepShortUsesInsteadOfRollingPast()
    {
        yield return StartRun();
        var chest = L.things.OfType<Chest>().First(c => c.Usable); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        yield return GoTo(chest, -chest.reach - 0.5f); Tim.facing = 1; foreach (var e in Combat.Enemies.ToList()) e.ForceRemove(); yield return Frames(3);
        int rolls = Tim.RollCount;
        yield return Tap(_pad.buttonEast); yield return Seconds(0.3f);
        Assert.IsFalse(chest.Usable, "opened"); Assert.AreEqual(rolls, Tim.RollCount, "and no roll");
    }

    [UnityTest] public IEnumerator R1_WhatOpensByItselfIsNotClosedByThePressThatWantedToOpenIt()
    {
        yield return StartRun();
        Game.Meta.flags.Remove("used:campfire"); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        yield return GoTo(Find<Campfire>(), -0.8f);
        yield return Until(() => Modal.Top is CampfireScreen, 3f, "opens by itself");
        yield return Tap(_pad.buttonEast); yield return Frames(5);
        Assert.IsInstanceOf<CampfireScreen>(Modal.Top, "still open");
        yield return Seconds(0.6f); yield return Tap(_pad.buttonEast); yield return Frames(3);
        Assert.IsFalse(Modal.Any, "now B means back");
    }

    [UnityTest] public IEnumerator R1_TheArchWaitsForB()
    {
        yield return StartRun();
        Game.Meta.SetFlag("used:exit"); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        yield return GoTo(Find<WayOut>(), 0f); yield return Seconds(1.2f);
        Assert.AreEqual("biome", Game.I.Where); Assert.IsFalse(Game.I.Busy);
        yield return Tap(_pad.buttonEast);
        yield return Until(() => Game.I.Where == "kitchen", 4f, "out");
    }

    [UnityTest] public IEnumerator R1_NobodyStrikesFromBeyondTheScreen()
    {
        yield return StartRun();
        var was = LevelCamera.I.frame; LevelCamera.I.still = true; LevelCamera.I.frame = new Rect(Tim.body.pos.x + 80f, 0f, 20f, 14f);
        yield return Seconds(2.5f);                     // the camera has gone far away
        var e = Beast("spore-toad", 2.5f, false, 100f);
        for (int i = 0; i < 180; i++) { yield return null; Assert.IsFalse(e.InWindup, "off the screen"); }
        LevelCamera.I.still = false; LevelCamera.I.frame = was;
        yield return Until(() => e.InWindup, 5f, "back on the screen it goes on");
    }

    [UnityTest] public IEnumerator R1_AThrownClodStopsAtStone()
    {
        yield return StartRun();
        var p = Projectile.Lob(Tim.body.pos + new Vector2(3f, 1.5f), new Vector2(0f, 24f), 18f, Content.Enemy("moss-mole").attack, null);
        float roof = L.Current.rect.yMax;
        for (int i = 0; i < 60; i++) { if (Projectile.Active.Contains(p)) Assert.Less(p.pos.y, roof + 0.7f, "through the stone of the ceiling"); yield return null; }
        Assert.IsFalse(Projectile.Active.Contains(p));
    }

    // ------------------------------------------------------------------ the demo's first round
    [UnityTest] public IEnumerator D1_BOnTheRunToAChestIsKeptAndNeverRolls()
    {
        yield return StartRun();
        var chest = L.things.OfType<Chest>().First(c => c.Usable); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        yield return GoTo(chest, -chest.reach - 0.2f); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        int side = Arena.I.SurfaceBelow(chest.pos.x - 3f, chest.pos.y + 0.2f)?.Top > chest.pos.y - 0.1f ? -1 : 1;
        yield return GoTo(chest, side * (chest.reach + 2.2f));
        int rolls = Tim.RollCount; Set(_pad.leftStick, new Vector2(-side, 0f), queueEventOnly: true); yield return Frames(6);
        yield return Tap(_pad.buttonEast); yield return Seconds(0.6f); Set(_pad.leftStick, Vector2.zero, queueEventOnly: true); yield return Frames(3);
        Assert.IsFalse(chest.Usable, "opened on arrival"); Assert.AreEqual(rolls, Tim.RollCount, "and no roll");
    }

    [UnityTest] public IEnumerator D1_ThePraisedDodgeIsNotPunishedByTheTrail()
    {
        yield return StartRun(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        var beast = Beast("spore-toad", 3f); yield return Frames(2);
        int hurt = Tim.HurtCount;
        yield return Tap(_pad.rightTrigger, 1);
        Assert.AreEqual(Player.State.Roll, Tim.state);
        Assert.AreEqual(HitResult.Ignored, Tim.TakeHit(new HitInfo { team = Team.Enemy, damage = 10f, dir = -1f, source = beast }));
        var fire = Blaze.Put(Tim.body.pos.x - 6f, Tim.body.pos.x + 6f, Tim.body.pos.y, 0.35f, 6f, Tim.body.ground);
        yield return Seconds(0.35f);
        Assert.AreEqual(hurt, Tim.HurtCount, "the trail of the beast he went through");
    }

    [UnityTest] public IEnumerator D1_AShelfIsCaughtByItsEdge()
    {
        yield return StartRun(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        var at = Tim.body.pos; var shelf = Arena.I.Add(new Rect(at.x + 1f, at.y + 1.6f, 3f, 0.3f), true); yield return Frames(2);
        Tim.Relocate(new Vector2(at.x + 0.55f, shelf.Top - 0.35f)); Set(_pad.leftStick, Vector2.right, queueEventOnly: true);
        yield return Until(() => Tim.Grounded && Tim.body.ground == shelf, 0.2f, "caught a shelf missed by a third of a unit");
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        Tim.Relocate(new Vector2(at.x + 0.55f, shelf.Top - 0.35f)); yield return Seconds(0.5f);
        Assert.AreNotSame(shelf, Tim.body.ground, "but only by who reaches for it");
    }

    [UnityTest] public IEnumerator D1_TheHeadSlipsRoundACorner()
    {
        yield return StartRun(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        var at = Tim.body.pos; float half = Tim.body.size.x * 0.5f;
        Arena.I.Add(new Rect(at.x + half - 0.2f, at.y + Tim.body.size.y + 0.4f, 2f, 0.6f), false); yield return Frames(2);
        float top = at.y; Down(_pad.buttonSouth);
        for (int i = 0; i < 40; i++) { yield return null; top = Mathf.Max(top, Tim.body.pos.y); }
        Up(_pad.buttonSouth);
        Assert.Greater(top - at.y, 1.2f, "went up past the corner");
    }

    [UnityTest] public IEnumerator D1_AnArenaGrowsFromWaveToWave()
    {
        yield return StartRun(3, RoomType.Arena);
        var n = RoomOf(RoomType.Arena).spawns.GroupBy(s => s.wave).OrderBy(g => g.Key).Select(g => g.Count()).ToArray();
        Assert.AreEqual(3, n.Length, string.Join(" ", n)); Assert.GreaterOrEqual(n[1], n[0]); Assert.GreaterOrEqual(n[2], 2, "the last one is not a lone toad: " + string.Join(" ", n));
        Assert.AreEqual(RoomOf(RoomType.Arena).spawns.Count, RoomOf(RoomType.Arena).spawns.Select(s => s.id).Distinct().Count(), "every beast has its own number");
    }

    [UnityTest] public IEnumerator D1_AToadStruckOnItsHopFalls()
    {
        yield return StartRun(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        var toad = Beast("spore-toad", 2f); yield return Frames(5); float floor = toad.body.pos.y;
        toad.body.pos.y += 1.2f; toad.body.vel = Vector2.zero; toad.body.grounded = false;
        toad.TakeHit(new HitInfo { team = Team.Player, damage = 5f, dir = 1f, stun = 1f, stunsHeavy = true, power = 1 });
        yield return Seconds(0.55f);
        Assert.Less(toad.body.pos.y, floor + 0.3f, "back on the floor");
    }

    // ------------------------------------------------------------------ the demo's second round
    [UnityTest] public IEnumerator D2_BTwoStepsFromAChestWalksUpAndOpens([Values(1f, -1f)] float facing)
    {
        yield return StartRun();
        var chest = L.things.OfType<Chest>().First(c => c.Usable); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        yield return GoTo(chest, 0f); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        int side = Arena.I.SurfaceBelow(chest.pos.x - 2.8f, chest.pos.y + 0.2f)?.Top > chest.pos.y - 0.1f ? -1 : 1;
        yield return GoTo(chest, side * (chest.reach + 1.6f)); Tim.facing = (int)facing; int rolls = Tim.RollCount;
        yield return Tap(_pad.buttonEast); yield return Seconds(0.7f);
        Assert.IsFalse(chest.Usable, "walked up and opened"); Assert.AreEqual(rolls, Tim.RollCount, "and no roll");
        Modal.CloseAll(); yield return Seconds(0.5f);
        yield return GoTo(chest, side * (chest.reach + 1.6f)); rolls = Tim.RollCount; yield return Tap(_pad.buttonEast); yield return Seconds(0.2f);
        Assert.AreEqual(rolls + 1, Tim.RollCount, $"with nothing to use it rolls as ever: {Tim.state} focus {Place.I?.Focus?.GetType().Name} modal {Modal.Any} {string.Join("; ", CombatLog.Entries.TakeLast(14).Select(e => $"{e.game:0.00} {e.type} {e.detail}"))} pos {Tim.body.pos} things {string.Join(",", L.things.Where(t => t.Usable && (t.pos - Tim.body.pos).magnitude < 6f).Select(t => t.GetType().Name))}");
    }

    [UnityTest] public IEnumerator D2_AGiftAtTheFeetIsTakenAtOnce_WhenAPocketIsEmpty()
    {
        yield return StartRun(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        Run.utensils[0] = "mousetrap"; Run.utensils[1] = "";
        GadgetStand.PutDown(L, Tim.body.pos, "gong"); yield return Frames(10);
        Assert.AreEqual("gong", Run.utensils[1]);
    }

    [UnityTest] public IEnumerator D2_RestingAlsoFillsABasket()
    {
        yield return StartRun(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        Tim.snacks = 0; Tim.hp = 50f; yield return GoTo(Find<Campfire>(), -0.6f); yield return Tap(_pad.buttonEast); yield return Frames(5);
        var fire = (CampfireScreen)Modal.Top; Assert.IsFalse(fire.full); fire.rest(); Modal.CloseAll(); yield return Frames(3);
        Assert.AreEqual(1, Tim.snacks); Assert.AreEqual(Mathf.Min(Tim.MaxHp, 50f + Tim.MaxHp * 0.35f), Tim.hp, 0.1f);
    }

    [UnityTest] public IEnumerator D2_TheToadFlopsAfterTwoBreaths_AndIsSteppedAwayFrom()
    {
        yield return StartRun(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        var toad = Beast("spore-toad", 2.4f, false, 9999f); var seen = new System.Collections.Generic.HashSet<string>(); float shortest = 99f;
        for (int i = 0; i < 25 * 60 && !seen.Contains("flop"); i++) { Tim.hp = Tim.MaxHp; Tim.SetInvulnUntil(1e9f); seen.Add(toad.stateName); if (toad.stateName == "crouch") shortest = Mathf.Min(shortest, toad.LastWindupDuration); yield return null; }
        Assert.Contains("flop", seen.ToList(), string.Join(" ", seen)); Assert.GreaterOrEqual(shortest, 0.5f);
        yield return Until(() => toad.InPunish, 2f, "it lies open after the flop"); yield return Seconds(1.5f);
        Assert.AreEqual(0, Telegraphs.I.active.Count(a => a.active && a.column) * (toad.InWindup ? 0 : 1), "no column is left behind");
    }

    [UnityTest] public IEnumerator D2_TheCameraGlidesBetweenRooms()
    {
        yield return StartRun(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        var next = L.rooms.First(r => r.node.parent == L.Current.node && r.node.main); foreach (var r in L.rooms) r.spawns.Clear();
        yield return Seconds(0.6f); Vector2 was = Camera.main.transform.position; float most = 0f;
        Tim.Relocate(L.Entry(next.node));
        for (int i = 0; i < 60; i++) { yield return null; Vector2 now = Camera.main.transform.position; most = Mathf.Max(most, (now - was).magnitude); was = now; }
        Assert.AreSame(next, L.Current); Assert.Less(most, 2.2f, "no frame jumps by more than a couple of units");
    }

    [UnityTest] public IEnumerator D2_ARollGoesThroughAJar_ASnackDishFillsABasket()
    {
        yield return StartRun(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        var jar = L.things.OfType<Jar>().First(); yield return GoTo(jar, -1.2f); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        Tim.facing = 1; yield return Tap(_pad.rightTrigger); yield return Seconds(0.5f); Assert.IsTrue(jar.gone, "smashed on the way");
        Tim.snacks = 0; yield return GoTo(Find<Campfire>(), -0.6f); yield return Tap(_pad.buttonEast); yield return Frames(5);
        var fire = (CampfireScreen)Modal.Top; fire.take(new RunDish { id = "donut" }); Modal.CloseAll(); yield return Frames(3);
        Assert.AreEqual(1, Tim.snacks, "cooked for the basket");
    }

    // ------------------------------------------------------------------ the demo's third round
    [UnityTest] public IEnumerator D3_TheStickUpClimbsALadderOfBoards_AndDownGoesBack()
    {
        yield return StartRun(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        Rect ladder = default;
        foreach (var r in L.rooms) { for (float x = r.rect.xMin; x < r.rect.xMax && ladder.width <= 0f; x += 0.5f) for (float y = r.rect.yMin; y < r.rect.yMax && ladder.width <= 0f; y += 0.5f) ladder = L.Ladder(new Vector2(x, y)); r.spawns.Clear(); }
        Assert.Greater(ladder.width, 0f, "a cellar without a ladder"); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        Tim.Relocate(new Vector2(ladder.center.x, ladder.yMin + 0.05f)); yield return Frames(10); float y0 = Tim.body.pos.y; Tim.SetInvulnUntil(1e9f);
        Set(_pad.leftStick, Vector2.up, queueEventOnly: true);
        yield return Until(() => Tim.body.pos.y > ladder.yMax - 0.1f, 6f, () => $"up to {ladder.yMax}: {Tim.body.pos} from {y0}, {Tim.state}");
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true); yield return Seconds(1f); Assert.IsTrue(Tim.Grounded, "stands on a board or on the floor above");
        Set(_pad.leftStick, Vector2.down, queueEventOnly: true); yield return Until(() => Tim.body.pos.y < ladder.yMin + 0.6f, 6f, () => $"down again: {Tim.body.pos} of {ladder}, on {Tim.body.ground?.name} {Tim.body.ground?.rect}");
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
    }

    [UnityTest] public IEnumerator D3_AToadStruckInItsFlopLeavesNoMark()
    {
        yield return StartRun(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        var toad = Beast("spore-toad", 3.5f, false, 9999f);
        for (int i = 0; i < 30 * 60 && toad.stateName != "flop"; i++) { Tim.hp = Tim.MaxHp; Tim.SetInvulnUntil(1e9f); yield return null; }
        Assert.AreEqual("flop", toad.stateName); yield return Frames(6);
        toad.TakeHit(new HitInfo { team = Team.Player, damage = 5f, dir = 1f, stun = 1.5f, stunsHeavy = true, power = 2 }); yield return Seconds(0.5f);
        Assert.AreEqual(0, Telegraphs.I.active.Count(a => a.active));
        toad.TakeHit(new HitInfo { team = Team.Player, damage = 99999f, dir = 1f, power = 3 }); yield return Seconds(2f);
        Assert.AreEqual(0, Telegraphs.I.active.Count(a => a.active));
    }

    [UnityTest] public IEnumerator D3_ThePieByTheHotDoorIsEaten()
    {
        yield return StartRun(3, RoomType.Timed); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove(); foreach (var r in L.rooms) r.spawns.Clear();
        Tim.hp = 40f; var pie = Find<TimedGate>(); Tim.Relocate(pie.pos + new Vector2(0f, -0.4f)); yield return Frames(4);
        Assert.AreEqual(52f, Tim.hp, 0.1f); yield return Seconds(0.3f); Assert.AreEqual(52f, Tim.hp, 0.1f, "once");
    }

    [UnityTest] public IEnumerator D3_ADodgedAttackDoesNotCatchHimAtTheEndOfTheRoll()
    {
        yield return StartRun(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        var beast = Beast("spore-toad", 3f); yield return Frames(2); int hurt = Tim.HurtCount;
        var h = new HitInfo { team = Team.Enemy, damage = 10f, dir = -1f, source = beast, attack = beast.data.attack };
        yield return Tap(_pad.rightTrigger, 1); Tim.TakeHit(h);
        for (int i = 0; i < 28; i++) { Tim.TakeHit(h); yield return null; }      // a long tail sweeps over him all this time
        Assert.AreEqual(hurt, Tim.HurtCount); yield return Seconds(0.6f);
        Tim.TakeHit(h); Assert.AreEqual(hurt + 1, Tim.HurtCount, "the next one hurts as ever");
    }

    [UnityTest] public IEnumerator D3_XGoesUpToWhoHangsOverhead_AndTheRunGathersSpeedInPeace()
    {
        yield return StartRun(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove(); foreach (var r in L.rooms) r.spawns.Clear();
        Set(_pad.leftStick, Vector2.right, queueEventOnly: true); yield return Seconds(0.2f); float slow = Tim.body.vel.x; float most = slow;
        for (int i = 0; i < 70; i++) { yield return null; most = Mathf.Max(most, Tim.body.vel.x); }
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true); Assert.Greater(most, slow * 1.2f); yield return Seconds(0.3f);
        var hen = Beast("truffle-slime", 0.3f); float hp = hen.hp; yield return Frames(2);
        for (int i = 0; i < 2; i++) { hen.body.pos = Tim.body.pos + new Vector2(0.3f, 2f); hen.body.vel = Vector2.zero; hen.body.grounded = false; if (i == 0) yield return null; }
        Down(_pad.buttonWest); for (int i = 0; i < 20; i++) { hen.body.pos = Tim.body.pos + new Vector2(0.3f, 2f); hen.body.vel = Vector2.zero; hen.body.grounded = false; yield return null; } Up(_pad.buttonWest);
        Assert.Less(hen.hp, hp, "the swing went up");
    }

    [UnityTest] public IEnumerator D4_EveryHoleInACeilingIsClimbedToTheEnd()
    {
        yield return StartRun(); int holes = 0;
        foreach (var r in L.rooms.ToList()) foreach (var (d, to) in r.node.doors)
        {
            if (d.side != Side.Top || to.hidden || r.node.hidden || holes >= 4) continue;
            foreach (var e in Combat.Enemies.ToList()) e.ForceRemove(); foreach (var x in L.rooms) x.spawns.Clear();
            holes++; float at = r.node.pos.x + d.at + 1.5f, floor = to.pos.y + 2f; var rows = r.node.template.Ladder(d.at);
            var foot = Arena.I.SurfaceBelow(at, r.node.pos.y + rows[^1] + 0.8f); Tim.body.pos = new Vector2(at, foot.Top + 0.01f); Tim.body.vel = Vector2.zero; yield return Frames(3);
            Set(_pad.leftStick, Vector2.up, queueEventOnly: true); float best = 0f;
            for (int i = 0; i < 240 && best < floor; i++) { yield return null; best = Mathf.Max(best, Tim.body.pos.y); }
            Set(_pad.leftStick, Vector2.zero, queueEventOnly: true); Assert.GreaterOrEqual(best, r.node.pos.y + r.node.template.h, $"{r.node.template.name} -> {to.template.name}"); yield return Frames(2);
        }
        Assert.Greater(holes, 1);
    }

    [UnityTest] public IEnumerator D4_TheLastPressWins_AndTheTailMeetsThePan()
    {
        yield return StartRun(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove();
        yield return Tap(_pad.buttonWest, 1); yield return Tap(_pad.buttonWest, 1); yield return Tap(_pad.buttonNorth, 1); yield return Seconds(0.5f);
        Assert.AreNotEqual(Player.State.Attack, Tim.state, "the queued X went away with the Y"); yield return Seconds(0.4f);
        Assert.IsTrue(UnityEditor.AssetDatabase.LoadAssetAtPath<AttackData>("Assets/Game/Data/Attacks/basilisk-tail.asset").blockable);
    }

    [UnityTest] public IEnumerator E2_EveryWayBetweenFloorsIsReallyOpen([Values("cellar", "bakery", "mine", "pantry", "garden", "king")] string biome)
    {
        yield return StartRun(); if (Content.Biome(biome) == null) Assert.Ignore("another stage's content"); var bad = new System.Collections.Generic.List<string>(); int holes = 0;
        for (int s = 1; s <= 12; s++)
        {
            Run.seed = s * 37; Run.place = "kitchen"; Run.nextBiome = biome; Game.I.LeaveBiome(biome); yield return Until(() => Run.biome == biome && Game.I.Where == "biome" && !Game.I.Busy, 6f, biome);
            foreach (var r in L.rooms) foreach (var (d, to) in r.node.doors)
            {
                if (d.side != Side.Bottom || to.hidden || r.node.hidden) continue; holes++;
                int x = r.node.pos.x + d.at + 1, low = to.pos.y + to.template.h - 4; var t = r.node.template; int top = r.node.pos.y + 1; while (RoomTemplate.IsSolid(t[d.at + 1, top - r.node.pos.y])) top++;
                for (int y = low; y <= top; y++) if (L.Solid(x, y)) { bad.Add($"{t.name} -> {to.template.name} seed {Run.seed}: stone at {y - r.node.pos.y}"); break; }
            }
        }
        Assert.IsEmpty(bad, string.Join("; ", bad.Distinct().Take(8))); if (biome != "king") Assert.Greater(holes, 4);
    }

    [UnityTest] public IEnumerator F1_AFullJumpUnderABoardFourUpEndsOnIt_AShortOneDoesNot()
    {
        yield return StartRun(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove(); foreach (var r in L.rooms) r.spawns.Clear();
        float x = Tim.body.pos.x, y = Tim.body.pos.y; var board = Arena.I.Add(new Rect(x - 1.5f, y + 3.8f, 3f, 0.2f), true, false, "shelf"); yield return Frames(2);
        Down(_pad.buttonSouth); yield return Seconds(0.08f); Up(_pad.buttonSouth); yield return Seconds(1f);
        Assert.AreEqual(y, Tim.body.pos.y, 0.05f, "a hop stays below");
        Down(_pad.buttonSouth); yield return Seconds(0.9f); Up(_pad.buttonSouth); yield return Seconds(0.3f);
        Assert.AreEqual(board.Top, Tim.body.pos.y, 0.05f, "pulled up onto the board"); Assert.IsTrue(Tim.Grounded);
    }

    [UnityTest] public IEnumerator F3_TheStickUpAloneTakesHimThroughEveryHatch([Values("cellar", "bakery", "mine", "pantry", "garden", "king")] string biome)
    {
        yield return StartRun(); int tried = 0; if (Content.Biome(biome) == null) Assert.Ignore("another stage's content");
        for (int s = 1; s <= 3; s++)
        {
            Run.seed = s * 41; Run.place = "kitchen"; Run.nextBiome = biome; Game.I.LeaveBiome(biome); yield return Until(() => Run.biome == biome && Game.I.Where == "biome" && !Game.I.Busy, 6f, biome);
            foreach (var r in L.rooms)
            {
                var up = r.node.doors.Find(d => d.door.side == Side.Top); if (up.to == null || up.to.hidden || r.node.hidden || r.node.type == RoomType.Key || up.to.type == RoomType.Key) continue;      // a lid or a wall of fire lies over a key room
                foreach (var q in L.rooms) q.spawns.Clear(); foreach (var e in Combat.Enemies.ToList()) e.ForceRemove(); Tim.SetInvulnUntil(1e9f);
                var top = L.rooms.First(q => q.node == up.to); float x = r.node.pos.x + up.door.at + 1.5f; Rect l = default;
                for (float y = r.rect.yMax - 1f; y > r.rect.yMin && l.width <= 0f; y -= 0.5f) l = L.Ladder(new Vector2(x, y)); Assert.Greater(l.width, 0f, "a way up without a ladder: " + r.node.template.name);
                Tim.Relocate(new Vector2(x, l.yMin + 0.05f)); yield return Frames(3); float need = (l.yMax - l.yMin) / 6f + 1.2f; Set(_pad.leftStick, Vector2.up, queueEventOnly: true); string way = l + ": "; for (float i = 0; i < need; i += 0.2f) { yield return Seconds(0.2f); way += Tim.body.pos.ToString("F1") + (Tim.Climbing ? "c " : Tim.Grounded ? "g " : " "); } Set(_pad.leftStick, Vector2.zero, queueEventOnly: true); yield return Seconds(0.5f);
                Assert.IsTrue(Tim.body.pos.y > l.yMax - 0.1f && Tim.Grounded, $"{r.node.template.name} -> {up.to.template.name}: at {Tim.body.pos}, the floor is {l.yMax}; {way}"); tried++;
            }
        }
        Assert.Greater(tried, 1);
    }
}
