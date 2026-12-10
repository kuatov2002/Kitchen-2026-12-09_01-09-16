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
}
