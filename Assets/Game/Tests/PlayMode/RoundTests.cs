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
}
