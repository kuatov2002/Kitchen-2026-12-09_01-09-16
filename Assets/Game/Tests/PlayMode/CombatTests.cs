using System.Collections;
using System.Linq;
using Kitchen;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>PlayMode tests on the real combat scene. Input goes through a virtual gamepad (InputTestFixture);
/// time is a fixed 60 fps step (Time.captureDeltaTime) so one frame = 1/60 s.</summary>
public class CombatTests : InputTestFixture
{
    const float F = 1f / 60f;
    Gamepad _pad;
    Player Tim => Combat.Player;
    RoomDirector Dir => RoomDirector.I;

    /// <summary>Called at the start of each test: after InputTestFixture.Setup, so the pad and the game's input actions live in the test input system.</summary>
    IEnumerator Boot()
    {
        BotHooks.Active = true; BotHooks.SuppressAutoStart = true;
        GameSettings.ResetDefaults();
        Time.captureDeltaTime = F;
        _pad = InputSystem.AddDevice<Gamepad>();
        yield return SceneManager.LoadSceneAsync("CombatPrototype", LoadSceneMode.Single);
        yield return null;
        Dir.ManualMode(new Vector2(-3f, 0f));
        CombatLog.Begin();
        yield return Frames(3);
    }

    [UnityTearDown]
    public IEnumerator Unload()
    {
        Time.captureDeltaTime = 0f;
        BotHooks.Active = false; BotHooks.SuppressAutoStart = false;
        GameSettings.ResetDefaults();
        CombatLog.Enabled = false;
        yield return null;
    }

    static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

    void Down(UnityEngine.InputSystem.Controls.ButtonControl b) => Press(b, queueEventOnly: true);
    void Up(UnityEngine.InputSystem.Controls.ButtonControl b) => Release(b, queueEventOnly: true);

    IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl b, int hold = 2)
    {
        Down(b); yield return Frames(hold); Up(b); yield return null;
    }

    Enemy Dummy(string id, float x, float hp = 9999f)
    {
        EnemyData d = null;
        foreach (var w in Dir.room.waves) foreach (var s in w.spawns) if (s.enemy.id == id) d = s.enemy;
        var e = Dir.Spawn(d, new Vector2(x, 0f), -1);
        e.dummy = true; e.hp = hp;
        return e;
    }

    // ---------------------------------------------------------------- attack timing
    [UnityTest]
    public IEnumerator Attack_FirstFrameNextFrame_ContactAt83ms()
    {
        yield return Boot();
        var e = Dummy("truffle-slime", -1.6f);
        yield return Frames(5);
        Down(_pad.buttonWest);
        yield return null;                                   // the press is processed in this frame
        Assert.AreEqual(Player.State.Attack, Tim.state, "attack starts in the frame after the press");
        Assert.AreEqual(Tim.anim.Anim.frames[0], Tim.spriteRenderer.sprite, "first attack frame is on screen");
        int start = Time.frameCount;
        Up(_pad.buttonWest);
        int hitFrame = -1;
        for (int i = 0; i < 30 && hitFrame < 0; i++) { yield return null; if (Tim.HitsLanded > 0) hitFrame = Time.frameCount; }
        float ms = (hitFrame - start) * F * 1000f;
        Assert.AreEqual(83f, ms, 1000f * F, $"contact at {ms:0.0} ms");
        Assert.AreEqual(0.418f, Tim.anim.Anim.Duration, 0.001f);
    }

    [UnityTest]
    public IEnumerator Attack_PressDuringSwingIsBufferedIntoTheNextSwing()
    {
        yield return Boot();
        Dummy("truffle-slime", -1.6f);
        yield return Frames(5);
        yield return Tap(_pad.buttonWest);
        yield return Frames(4);                              // ~67 ms into swing 1, before the chain window
        yield return Tap(_pad.buttonWest);
        Assert.AreEqual(0, Tim.comboIndex);
        for (int i = 0; i < 40 && Tim.comboIndex == 0; i++) yield return null;
        Assert.AreEqual(1, Tim.comboIndex, "buffered press chained into swing 2");
    }

    /// <summary>Playtest round 1: X pressed early in the heavy third swing was lost, because the heavy only chains
    /// after 0.4-0.47 s and the buffer held the press for 0.25 s.</summary>
    [UnityTest]
    public IEnumerator Attack_PressLateInTheHeavySwingChains()
    {
        yield return Boot();
        Dummy("truffle-slime", -3f + 1.7f);                 // a beast in reach: the chain goes on however late it comes
        yield return Frames(5);
        for (int k = 0; k < 3; k++)
        {
            yield return Tap(_pad.buttonWest);
            for (int i = 0; i < 60 && Tim.comboIndex != k; i++) yield return null;
        }
        Assert.AreEqual(2, Tim.comboIndex, "in the heavy swing");
        int heavyStart = Tim.LastAttackStartFrame;
        yield return Frames(18);
        yield return Tap(_pad.buttonWest);                  // ~0.33 s into the heavy swing: fresh when the string can go on
        for (int i = 0; i < 60 && Tim.LastAttackStartFrame == heavyStart; i++) yield return null;
        Assert.AreNotEqual(heavyStart, Tim.LastAttackStartFrame, "the early press started the next swing");
        Assert.AreEqual(0, Tim.comboIndex, "the string looped to swing 1");
    }

    /// <summary>Feel rounds 1-3: a press during the heavy goes on to the next swing (its recovery is short now).</summary>
    [UnityTest]
    public IEnumerator Attack_PressEarlyInTheHeavySwingChains()
    {
        yield return Boot();
        Dummy("truffle-slime", -3f + 1.7f);
        yield return Frames(5);
        for (int k = 0; k < 3; k++)
        {
            yield return Tap(_pad.buttonWest);
            for (int i = 0; i < 60 && Tim.comboIndex != k; i++) yield return null;
        }
        Assert.AreEqual(2, Tim.comboIndex, "in the heavy swing");
        int heavyStart = Tim.LastAttackStartFrame;
        yield return Frames(2);
        yield return Tap(_pad.buttonWest);                  // ~67 ms into the heavy swing (feel round 3: a press here must not vanish)
        for (int i = 0; i < 60 && Tim.LastAttackStartFrame == heavyStart; i++) yield return null;
        Assert.AreNotEqual(heavyStart, Tim.LastAttackStartFrame, "the early press started the next swing");
    }

    /// <summary>Feel round 3: the heavy finisher swung at nobody held Tim 0.4 s; with no beast about the string starts over.</summary>
    [UnityTest]
    public IEnumerator Attack_TheHeavyAtNobodyIsTheFirstBlowAgain()
    {
        yield return Boot();
        yield return Frames(5);
        for (int k = 0; k < 2; k++)
        {
            yield return Tap(_pad.buttonWest);
            for (int i = 0; i < 60 && Tim.comboIndex != k; i++) yield return null;
        }
        int second = Tim.LastAttackStartFrame;
        yield return Tap(_pad.buttonWest);
        for (int i = 0; i < 60 && Tim.LastAttackStartFrame == second; i++) yield return null;
        Assert.AreEqual(0, Tim.comboIndex, "no beast about: the third press is the quick first blow");
    }

    /// <summary>Playtest round 1: a short tilt toward an enemy, released just before X, was forgotten when the queued
    /// swing started, so the swing went the other way.</summary>
    [UnityTest]
    public IEnumerator Attack_ShortTiltBeforeThePressSetsTheSwingDirection()
    {
        yield return Boot();
        yield return Frames(5);
        Assert.AreEqual(1, Tim.facing);
        yield return Tap(_pad.buttonWest);                  // swing 1 to the right
        yield return Frames(6);                              // into the active window: turning is locked here
        Set(_pad.leftStick, Vector2.left, queueEventOnly: true);
        yield return Frames(3);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        yield return Frames(2);
        int start = Tim.LastAttackStartFrame;
        yield return Tap(_pad.buttonWest);                  // stick already back in neutral
        for (int i = 0; i < 60 && Tim.LastAttackStartFrame == start; i++) yield return null;
        Assert.AreNotEqual(start, Tim.LastAttackStartFrame, "the next swing started");
        Assert.AreEqual(-1, Tim.facing, "it went where the stick pointed when X was pressed");
    }

    /// <summary>Playtest round 1: RT + stick left in the active window; the stick was back in neutral when the buffered
    /// roll fired, so Tim rolled the way he faced, into the danger.</summary>
    [UnityTest]
    public IEnumerator Roll_BufferedGoesWhereTheStickPointedAtThePress()
    {
        yield return Boot();
        yield return Frames(5);
        yield return Tap(_pad.buttonWest);
        yield return Frames(6);                              // the active window: the roll is buffered here
        Set(_pad.leftStick, Vector2.left, queueEventOnly: true);
        yield return Tap(_pad.rightTrigger);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        for (int i = 0; i < 20 && Tim.state != Player.State.Roll; i++) yield return null;
        Assert.AreEqual(Player.State.Roll, Tim.state);
        Assert.AreEqual(-1, Tim.facing);
    }

    /// <summary>Playtest round 1: after mashing X the player pulled the stick to leave a mole's mark, and the queued swing held Tim there.</summary>
    [UnityTest]
    public IEnumerator Attack_StickBackAfterTheLastPressBeatsTheQueuedSwing()
    {
        yield return Boot();
        yield return Frames(5);
        yield return Tap(_pad.buttonWest);
        yield return Tap(_pad.buttonWest);                  // a second swing is queued early in swing 1
        int start = Tim.LastAttackStartFrame;
        yield return Frames(8);                              // > 0.1 s after the last press
        Set(_pad.leftStick, Vector2.left, queueEventOnly: true);
        for (int i = 0; i < 20 && Tim.state == Player.State.Attack; i++) yield return null;
        Assert.AreEqual(start, Tim.LastAttackStartFrame, "no second swing");
        Assert.AreEqual(Player.State.Move, Tim.state);
        Assert.AreEqual(-1, Tim.facing);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
    }

    /// <summary>Playtest round 2: X one frame before the stick went down gave a plain air swing instead of the plop.</summary>
    [UnityTest]
    public IEnumerator Plop_XJustBeforeStickDownStillPlops()
    {
        yield return Boot();
        yield return Frames(5);
        Down(_pad.buttonSouth);
        yield return Frames(16);
        Up(_pad.buttonSouth);
        Down(_pad.buttonWest);
        yield return null;
        Set(_pad.leftStick, Vector2.down, queueEventOnly: true);
        yield return Frames(3);
        Up(_pad.buttonWest);
        Assert.AreEqual(Player.State.PlopDive, Tim.state);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
    }

    [UnityTest]
    public IEnumerator Snack_AtFullHealthKeepsTheBasket()
    {
        yield return Boot();
        yield return Frames(5);
        int before = Tim.snacks;
        yield return Tap(_pad.leftTrigger);
        yield return Frames(50);
        Assert.AreEqual(before, Tim.snacks);
    }

    /// <summary>Playtest round 2: the heavy's knockback threw the stunned slime just past the pan, and the next swing hit air.</summary>
    [UnityTest]
    public IEnumerator Attack_ReachesTheEnemyTheHeavyHasJustStunned()
    {
        yield return Boot();
        var e = Dummy("truffle-slime", -1.6f);
        e.hp = 500f;
        yield return Frames(5);
        for (int i = 0; i < 160 && !(Tim.comboIndex == 2 && Tim.HitsLanded >= 3); i++) { if (i % 10 == 0) yield return Tap(_pad.buttonWest); else yield return null; }
        int hits = Tim.HitsLanded;
        Assert.GreaterOrEqual(hits, 3);
        for (int i = 0; i < 80 && Tim.HitsLanded == hits; i++) { if (i % 10 == 0) yield return Tap(_pad.buttonWest); else yield return null; }
        Assert.Greater(Tim.HitsLanded, hits, "the first swing after the heavy landed");
        Assert.AreEqual(0, Tim.comboIndex);
    }

    /// <summary>Playtest round 2: A pressed early in a roll outlived the 0.15 s jump buffer and was lost.</summary>
    [UnityTest]
    public IEnumerator Jump_PressedEarlyInARollIsNotLost()
    {
        yield return Boot();
        yield return Frames(5);
        yield return Tap(_pad.rightTrigger, 1);
        for (int i = 0; i < 10 && Tim.state != Player.State.Roll; i++) yield return null;
        Down(_pad.buttonSouth);                              // > 0.2 s before the roll's cancel point
        for (int i = 0; i < 30 && Tim.Grounded; i++) yield return null;
        Up(_pad.buttonSouth);
        Assert.IsFalse(Tim.Grounded, "the jump fired at the cancel point");
        Assert.Greater(Tim.body.vel.y, 0f);
    }

    /// <summary>Playtest round 2: a tapped Bong dropped at once and the hit came 90 ms later.</summary>
    [UnityTest]
    public IEnumerator Bong_TapHoldsForAQuarterSecond()
    {
        yield return Boot();
        yield return Frames(5);
        yield return Tap(_pad.buttonNorth, 2);
        yield return Frames(6);
        Assert.AreEqual(Player.State.Bong, Tim.state);
        yield return Frames(12);
        Assert.AreEqual(Player.State.Move, Tim.state);
    }

    /// <summary>Playtest round 2: waves popped in on one frame, sometimes inside Tim.</summary>
    [UnityTest]
    public IEnumerator Wave_AnnouncesItselfAndNeverAppearsOnTim([Values(0, 3)] int wave, [Values(-9f, 2f, 5.5f)] float timX)
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(timX, 0f));
        yield return Frames(2);
        Dir.SetAutoWaves(wave);
        Assert.AreEqual(0, Combat.Enemies.Count);
        yield return Frames(30);
        Assert.AreEqual(0, Combat.Enemies.Count, "0.5 s of warning at least");
        for (int i = 0; i < 20 && Combat.Enemies.Count == 0; i++) yield return null;
        Assert.AreEqual(Dir.room.waves[wave].spawns.FindAll(x => !x.late).Count, Combat.Enemies.Count);
        foreach (var e in Combat.Enemies)
            foreach (var o in Combat.Enemies)
                if (o != e && Mathf.Abs(o.body.pos.y - e.body.pos.y) < 1f) Assert.GreaterOrEqual(Mathf.Abs(o.body.pos.x - e.body.pos.x), 1.3f, "two enemies in one spot");
        foreach (var e in Combat.Enemies)
            if (e.body.pos.y < 0.5f) Assert.GreaterOrEqual(Mathf.Abs(e.body.pos.x - Tim.body.pos.x), 2.8f, e.data.id);
    }

    /// <summary>Playtest round 2: with the toggled Bong up, the stick seemed dead.</summary>
    [UnityTest]
    public IEnumerator Bong_ToggledIsLoweredByHoldingTheStick()
    {
        yield return Boot();
        GameSettings.BongToggle = true;
        yield return Frames(5);
        yield return Tap(_pad.buttonNorth);
        yield return Frames(30);
        Assert.AreEqual(Player.State.Bong, Tim.state);
        Set(_pad.leftStick, Vector2.left, queueEventOnly: true);
        yield return Frames(6);
        Assert.AreEqual(Player.State.Bong, Tim.state, "a short tilt only turns the pan");
        Assert.AreEqual(-1, Tim.facing);
        yield return Frames(20);
        Assert.AreEqual(Player.State.Move, Tim.state);
        Assert.Less(Tim.body.vel.x, 0f);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        GameSettings.ResetDefaults();
    }

    /// <summary>Playtest round 2: a slime on the shelf marked the floor under it and then landed back on the shelf.</summary>
    [UnityTest]
    public IEnumerator Slime_LeapingOffAShelfLandsOnTheMarkedFloor()
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(-8.2f, 0f));
        var slime = Dir.room.waves[0].spawns[0].enemy;
        var e = Dir.Spawn(slime, new Vector2(-9f, RoomLayout.ShelfLow.yMax), 1);
        Tim.SetInvulnUntil(999f);
        for (int i = 0; i < 400 && e.stateName != "attack"; i++) yield return null;
        Assert.AreEqual("attack", e.stateName);
        for (int i = 0; i < 90 && e.stateName == "attack"; i++) yield return null;
        Assert.AreEqual(0f, e.body.pos.y, 0.05f);
    }

    /// <summary>Playtest round 2: with the stick held right the pause menu ignored the d-pad.</summary>
    [UnityTest]
    public IEnumerator Pause_DpadWorksWhileTheStickIsHeld()
    {
        yield return Boot();
        var menu = Object.FindFirstObjectByType<PauseMenu>();
        Set(_pad.leftStick, Vector2.right, queueEventOnly: true);
        yield return Frames(3);
        yield return Tap(_pad.startButton);
        yield return Frames(3);
        Assert.IsTrue(menu.IsOpen);
        yield return Tap(_pad.dpad.down);
        yield return Frames(3);
        yield return Tap(_pad.buttonSouth);
        yield return Frames(2);
        Assert.IsTrue(menu.ControlsOpen, "one press down from the top row is the controls screen");
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        menu.Close();
    }

    /// <summary>Playtest round 3: the stick pushed forward after mashing X, to leave a mole's mark, still paid for the queued swing.</summary>
    [UnityTest]
    public IEnumerator Attack_StickForwardAfterTheLastPressDropsTheQueuedSwing()
    {
        yield return Boot();
        yield return Frames(5);
        yield return Tap(_pad.buttonWest);
        yield return Tap(_pad.buttonWest);
        int start = Tim.LastAttackStartFrame;
        yield return Frames(8);
        Set(_pad.leftStick, Vector2.right, queueEventOnly: true);
        for (int i = 0; i < 40 && Tim.state == Player.State.Attack; i++) yield return null;
        Assert.AreEqual(start, Tim.LastAttackStartFrame, "no second swing");
        yield return Frames(2);
        Assert.Greater(Tim.body.vel.x, 0f);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
    }

    /// <summary>Playtest round 3: the mole lay dazed a step away and the swing stopped short of it.</summary>
    [UnityTest]
    public IEnumerator Attack_ReachesADazedMoleAStepAway()
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(-3f, 0f));
        var e = Dir.Spawn(Dir.room.waves[2].spawns[0].enemy, new Vector2(0f, 0f), 1);
        Tim.SetInvulnUntil(999f);
        for (int i = 0; i < 600 && !e.InPunish; i++) yield return null;
        Assert.IsTrue(e.InPunish);
        Tim.body.pos = new Vector2(e.body.pos.x - 3f, 0f);
        Tim.facing = 1;
        int hits = Tim.HitsLanded;
        yield return Tap(_pad.buttonWest);
        yield return Frames(14);
        Assert.Greater(Tim.HitsLanded, hits);
    }

    /// <summary>Playtest round 3: a second roll pressed 0.35 s after the first vanished without a roll or a cue.</summary>
    [UnityTest]
    public IEnumerator Roll_SecondPressLateInTheFirstRollIsNotLost()
    {
        yield return Boot();
        yield return Frames(5);
        yield return Tap(_pad.rightTrigger, 1);
        for (int i = 0; i < 10 && Tim.state != Player.State.Roll; i++) yield return null;
        yield return Frames(19);                             // ~0.35 s after the start
        yield return Tap(_pad.rightTrigger, 1);
        for (int i = 0; i < 40 && Tim.RollCount < 2; i++) yield return null;
        Assert.AreEqual(2, Tim.RollCount);
    }

    /// <summary>Playtest round 3: LT pressed while the last enemy's slow-motion stretched the heavy's recovery did nothing.</summary>
    [UnityTest]
    public IEnumerator Snack_StartsFromTheSwingsRecovery()
    {
        yield return Boot();
        yield return Frames(5);
        Tim.hp = 40f;
        yield return Tap(_pad.buttonWest);
        yield return Frames(14);                             // contact 134 ms + 100 ms active window are over, ~0.2 s of recovery left
        TimeManager.I.SlowMo(0.1f, 2f);
        yield return Tap(_pad.leftTrigger);
        yield return Frames(4);
        Assert.AreEqual(Player.State.Snack, Tim.state);
        TimeManager.I.ClearAll();
    }

    /// <summary>Feel round 0: a snack pressed after the next blow of the string was queued was lost; the last press is the one he means.</summary>
    [UnityTest]
    public IEnumerator Snack_PressedAfterAQueuedSwingWins()
    {
        yield return Boot();
        yield return Frames(5);
        Tim.hp = 40f;
        yield return Tap(_pad.buttonWest);
        yield return Tap(_pad.buttonWest);                     // the second blow is queued
        yield return Tap(_pad.leftTrigger);                    // then the snack
        for (int i = 0; i < 30 && Tim.state != Player.State.Snack; i++) yield return null;
        Assert.AreEqual(Player.State.Snack, Tim.state, "the snack comes instead of the queued blow; blow " + Tim.comboIndex);
    }

    /// <summary>Feel round 0: the blows of a string swung at the edge of a board stepped Tim off it.</summary>
    [UnityTest]
    public IEnumerator Attack_StepStopsAtTheEdgeOfTheBoard()
    {
        yield return Boot();
        var shelf = RoomLayout.ShelfLow;
        Tim.Relocate(new Vector2(shelf.xMax - 0.35f, shelf.yMax + 0.05f));
        for (int i = 0; i < 60 && !Tim.Grounded; i++) yield return null;
        Tim.facing = 1;
        bool fell = false;
        for (int i = 0; i < 3; i++)
        {
            Down(_pad.buttonWest);
            for (int f = 0; f < 16; f++) { yield return null; if (f == 1) Up(_pad.buttonWest); fell |= Tim.state == Player.State.Attack && !Tim.Grounded; }
        }
        yield return Frames(30);
        Assert.IsFalse(fell, "a blow left the board");
        Assert.IsTrue(Tim.Grounded && Mathf.Abs(Tim.body.pos.y - shelf.yMax) < 0.01f, $"Tim is still on the board: x {Tim.body.pos.x:0.00} y {Tim.body.pos.y:0.00}, edge {shelf.xMax}");
    }

    /// <summary>Feel round 0: a short hop at a step within reach slid down its face. He reached the wall a frame after its top had been in reach.</summary>
    [UnityTest]
    public IEnumerator Ledge_ShortHopAtAStepGetsOnIt()
    {
        yield return Boot();
        var ledge = RoomLayout.Ledge;
        Tim.Relocate(new Vector2(ledge.xMin - 1.4f, 0.05f));
        for (int i = 0; i < 30 && !Tim.Grounded; i++) yield return null;
        Set(_pad.leftStick, Vector2.right, queueEventOnly: true);
        Down(_pad.buttonSouth); yield return Frames(3); Up(_pad.buttonSouth);
        yield return Frames(50);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        yield return Frames(2);
        Assert.IsTrue(Tim.Grounded && Mathf.Abs(Tim.body.pos.y - ledge.yMax) < 0.01f, $"Tim stands on the step: x {Tim.body.pos.x:0.00} y {Tim.body.pos.y:0.00}");
    }

    /// <summary>Feel round 0: a full jump at a wall whose top was a hand's reach above the jump's top slid down it.</summary>
    [UnityTest]
    public IEnumerator Ledge_FullJumpPullsUpOverAHigherWall()
    {
        yield return Boot();
        yield return Frames(5);
        float x = Tim.body.pos.x, y = Tim.body.pos.y, top = y + 4.5f;
        Arena.I.Add(new Rect(x + 1.4f, y, 9f, 4.5f), false);
        Set(_pad.leftStick, Vector2.right, queueEventOnly: true);
        Down(_pad.buttonSouth); yield return Frames(20); Up(_pad.buttonSouth);
        yield return Frames(60);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        yield return Frames(2);
        Assert.IsTrue(Tim.Grounded && Mathf.Abs(Tim.body.pos.y - top) < 0.01f, $"Tim is on top of the wall: x {Tim.body.pos.x:0.00} y {Tim.body.pos.y:0.00}, top {top:0.00}");
    }

    /// <summary>Feel round 0: pushing into a step under a low ceiling, Tim was snapped onto it and pushed off again every other frame.</summary>
    [UnityTest]
    public IEnumerator Ledge_NoGrabWithoutRoomOnTop()
    {
        yield return Boot();
        yield return Frames(5);
        float x = Tim.body.pos.x, y = Tim.body.pos.y;
        Arena.I.Add(new Rect(x + 1.2f, y, 2f, 0.8f), false);                                   // a step within the grab's reach
        Arena.I.Add(new Rect(x + 0.9f, y + 0.8f + Tim.body.size.y - 0.4f, 4f, 1f), false);     // over it a ceiling lower than Tim
        int from = CombatLog.Entries.Count;
        Set(_pad.leftStick, Vector2.right, queueEventOnly: true);
        yield return Frames(60);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        yield return Frames(2);
        int grabs = CombatLog.Entries.Skip(from).Count(e => e.type == "tim" && e.detail == "ledge_grab");
        Assert.AreEqual(0, grabs, "no room to stand on the step, no grab");
        Assert.IsTrue(Tim.Grounded && Mathf.Abs(Tim.body.pos.y - y) < 0.01f, $"Tim stands at the step: y {Tim.body.pos.y:0.00}");
    }

    /// <summary>Playtest rounds 1-3: X on the run toward an enemy a step away stopped Tim and hit air.</summary>
    [UnityTest]
    public IEnumerator Attack_OnTheRunReachesAnEnemyAStepAway()
    {
        yield return Boot();
        var e = Dummy("truffle-slime", -3f + 2.6f);
        Set(_pad.leftStick, Vector2.right, queueEventOnly: true);
        yield return Tap(_pad.buttonWest);
        yield return Frames(14);
        Assert.AreEqual(1, Tim.HitsLanded);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
    }

    /// <summary>Playtest rounds 1-3: on the stone ledge and the shelves nobody ever attacked Tim.</summary>
    [UnityTest]
    public IEnumerator NoSafeSpots_SlimeAndToadReachTimUpThere([Values(0, 1)] int wave, [Values(0, 1, 2)] int spot)
    {
        yield return Boot();
        var at = spot == 0 ? new Vector2(10.9f, RoomLayout.Ledge.yMax) : new Vector2(-10f, spot == 1 ? RoomLayout.ShelfLow.yMax : RoomLayout.ShelfHigh.yMax);
        Dir.ManualMode(at);
        yield return Frames(5);
        var e = Dir.Spawn(Dir.room.waves[wave].spawns[0].enemy, new Vector2(spot == 0 ? 4f : -5f, 0f), 1);
        float hp = Tim.hp;
        for (int i = 0; i < 1200 && Tim.hp >= hp; i++) yield return null;
        Assert.Less(Tim.hp, hp, e.data.id + " never hit Tim standing at " + at);
    }

    /// <summary>Playtest round 4: the leap to the top shelf peaked just below it, so the slime dropped onto the shelf under the mark.</summary>
    [UnityTest]
    public IEnumerator Slime_LandsOnTheMarkedTopShelf()
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(-10f, RoomLayout.ShelfHigh.yMax));
        yield return Frames(5);
        Tim.SetInvulnUntil(999f);
        var e = Dir.Spawn(DataBy(0), new Vector2(-6f, 0f), -1);
        for (int i = 0; i < 900 && e.stateName != "punish"; i++) yield return null;
        Assert.AreEqual(RoomLayout.ShelfHigh.yMax, e.body.pos.y, 0.05f);
    }

    [UnityTest]
    public IEnumerator Drop_PressedInASwingsRecoveryIsNotLost()
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(-9f, RoomLayout.ShelfLow.yMax));
        yield return Frames(5);
        yield return Tap(_pad.buttonWest);
        yield return Frames(15);
        Set(_pad.leftStick, Vector2.down, queueEventOnly: true);
        yield return Frames(1);
        yield return Tap(_pad.buttonSouth);
        yield return Frames(40);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        Assert.AreEqual(0f, Tim.body.pos.y, 0.05f);
    }

    [UnityTest]
    public IEnumerator Mole_HitOnTheMoundIsAnsweredButDoesNoDamage()
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(-3f, 0f));
        var e = Dir.Spawn(Dir.room.waves[2].spawns[0].enemy, new Vector2(3f, 0f), -1);
        Tim.SetInvulnUntil(999f);
        for (int i = 0; i < 600 && !(e is Mole { Underground: true } && Mathf.Abs(e.body.pos.x - Tim.body.pos.x) < 1f); i++) yield return null;
        float hp = e.hp;
        int thuds = Sfx.I.Count("body_thud_heavy");
        yield return Tap(_pad.buttonWest);
        yield return Frames(10);
        Assert.AreEqual(hp, e.hp);
        Assert.Greater(Sfx.I.Count("body_thud_heavy"), thuds);
    }

    /// <summary>Playtest rounds 2-3: slimes and moles merged into one sprite and nobody could tell how many there were.</summary>
    [UnityTest]
    public IEnumerator Enemies_DoNotMergeIntoOneBody()
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(-10f, 0f));
        Tim.SetInvulnUntil(999f);
        var slime = Dir.room.waves[0].spawns[0].enemy;
        var a = Dir.Spawn(slime, new Vector2(4f, 0f), -1);
        var b = Dir.Spawn(slime, new Vector2(4f, 0f), -1);
        yield return Frames(60);
        Assert.GreaterOrEqual(Mathf.Abs(a.body.pos.x - b.body.pos.x), 0.8f);
    }

    [UnityTest]
    public IEnumerator Snack_PressedDuringARollIsNotLost()
    {
        yield return Boot();
        yield return Frames(5);
        Tim.hp = 40f;
        yield return Tap(_pad.rightTrigger);
        for (int i = 0; i < 10 && Tim.state != Player.State.Roll; i++) yield return null;
        Assert.AreEqual(Player.State.Roll, Tim.state);
        yield return Frames(8);
        yield return Tap(_pad.leftTrigger);                 // pressed with ~0.2 s of the roll left
        for (int i = 0; i < 40 && Tim.state != Player.State.Snack; i++) yield return null;
        Assert.AreEqual(Player.State.Snack, Tim.state, "the snack waited for the roll to end");
    }

    [UnityTest]
    public IEnumerator Attack_PressDuringHitStopIsNotLost()
    {
        yield return Boot();
        Dummy("truffle-slime", -1.6f);
        yield return Frames(5);
        yield return Tap(_pad.buttonWest);
        for (int i = 0; i < 30 && !GameTime.Frozen; i++) yield return null;
        Assert.IsTrue(GameTime.Frozen, "hit-stop is running");
        yield return Tap(_pad.buttonWest, 1);               // pressed while the game is frozen
        for (int i = 0; i < 60 && Tim.comboIndex == 0; i++) yield return null;
        Assert.AreEqual(1, Tim.comboIndex);
    }

    // ---------------------------------------------------------------- hit-stop
    [UnityTest]
    public IEnumerator HitStop_EachSwingWithinItsLimits()
    {
        yield return Boot();
        Dummy("truffle-slime", -1.6f);
        yield return Frames(5);
        int[] got = new int[3];
        for (int k = 0; k < 3; k++)
        {
            int before = GameTime.FrozenFrames;
            int hits = Tim.HitsLanded;
            yield return Tap(_pad.buttonWest);
            for (int i = 0; i < 40 && Tim.HitsLanded == hits; i++) yield return null;
            for (int i = 0; i < 20 && (GameTime.Frozen || TimeManager.I.HitstopLeft > 0f); i++) yield return null;
            got[k] = GameTime.FrozenFrames - before;
            yield return Frames(k < 2 ? 2 : 40);
        }
        Assert.That(got[0], Is.InRange(3, 6), "swing 1");
        Assert.That(got[1], Is.InRange(3, 6), "swing 2");
        Assert.That(got[2], Is.GreaterThan(got[0]), "the third swing is heavier");
        Assert.That(got[2], Is.InRange(6, 10), "swing 3");
    }

    [UnityTest]
    public IEnumerator HitStop_KillAddsAShortExtraPause()
    {
        yield return Boot();
        var e = Dummy("truffle-slime", -1.6f, 5f);
        yield return Frames(5);
        int before = GameTime.FrozenFrames;
        yield return Tap(_pad.buttonWest);
        for (int i = 0; i < 40 && !e.dead; i++) yield return null;
        yield return null;
        for (int i = 0; i < 30 && (GameTime.Frozen || TimeManager.I.HitstopLeft > 0f); i++) yield return null;
        int frames = GameTime.FrozenFrames - before;
        Assert.IsTrue(e.dead, $"killed (hits={Tim.HitsLanded}, last hitstop={TimeManager.I.LastHitstopFrames})");
        Assert.That(frames, Is.GreaterThan(6), $"last hitstop={TimeManager.I.LastHitstopFrames}");
        Assert.That(frames, Is.LessThanOrEqualTo(12));
    }

    [UnityTest]
    public IEnumerator HitReaction_LightFliesBack_HeavySags()
    {
        yield return Boot();
        var slime = Dummy("truffle-slime", -1.6f);
        yield return Frames(5);
        float x0 = slime.body.pos.x;
        yield return Tap(_pad.buttonWest);
        yield return Frames(30);
        Assert.Greater(slime.body.pos.x - x0, 0.4f, "a light enemy is knocked back along the swing");
        Dir.ManualMode(new Vector2(-3f, 0f));
        var toad = Dummy("spore-toad", -1.5f);
        yield return Frames(5);
        float t0 = toad.body.pos.x;
        yield return Tap(_pad.buttonWest);
        yield return Frames(30);
        Assert.Less(Mathf.Abs(toad.body.pos.x - t0), 0.1f, "a heavy enemy sags in place");
    }

    // ---------------------------------------------------------------- cancel matrix (Dead Cells-style responsiveness)
    [UnityTest]
    public IEnumerator Cancel_JumpCancelsTheSwingBeforeContact()
    {
        yield return Boot();
        yield return Tap(_pad.buttonWest);
        Assert.AreEqual(Player.State.Attack, Tim.state);
        yield return Tap(_pad.buttonSouth, 1);
        Assert.AreEqual(Player.State.Move, Tim.state, "jump interrupts the windup");
        Assert.Greater(Tim.body.vel.y, 5f);
    }

    /// <summary>Frames until Tim's state becomes <paramref name="target"/>.</summary>
    IEnumerator FramesUntil(Player.State target, int max, System.Action<int> result)
    {
        int n = 0;
        while (n < max && Tim.state != target) { yield return null; n++; }
        result(Tim.state == target ? n : -1);
    }

    [UnityTest]
    public IEnumerator Cancel_RollPressedAtContactWaitsOnlyTheWindow()
    {
        yield return Boot();
        Dummy("truffle-slime", -1.6f);
        yield return Frames(5);
        yield return Tap(_pad.buttonWest);
        for (int i = 0; i < 30 && Tim.HitsLanded == 0; i++) yield return null;
        Assert.Greater(Tim.HitsLanded, 0);
        Down(_pad.rightTrigger);
        int frames = 0;
        yield return FramesUntil(Player.State.Roll, 30, n => frames = n);
        Up(_pad.rightTrigger);
        // 100 ms window counted in real time from contact, through the 4-frame freeze (was 100 ms + freeze)
        Assert.That(frames, Is.InRange(3, 5), $"roll {frames} frames after contact (the swing commits 50 ms)");
    }

    [UnityTest]
    public IEnumerator Cancel_DefensivePressCutsALongFreezeAfter3Frames()
    {
        yield return Boot();
        var e = Dummy("truffle-slime", -1.6f, 5f);   // the kill: 4 + 5 = 9 frames of freeze
        yield return Frames(5);
        yield return Tap(_pad.buttonWest);
        for (int i = 0; i < 30 && !e.dead; i++) yield return null;
        Assert.IsTrue(e.dead);
        int frozen0 = GameTime.FrozenFrames, cuts0 = TimeManager.I.Cuts;
        Down(_pad.rightTrigger);
        int frames = 0;
        yield return FramesUntil(Player.State.Roll, 30, n => frames = n);
        Up(_pad.rightTrigger);
        Assert.AreEqual(cuts0 + 1, TimeManager.I.Cuts, "the freeze was cut");
        Assert.AreEqual(3, GameTime.FrozenFrames - frozen0, "the cut freeze still lasts 3 frames");
        Assert.That(frames, Is.InRange(3, 5), $"roll {frames} frames after the killing contact (the full freeze alone is 9)");
    }

    [UnityTest]
    public IEnumerator Cancel_StickBackAfterTheWindowTurnsAndRuns()
    {
        yield return Boot();
        yield return Tap(_pad.buttonWest);
        for (int i = 0; i < 20 && Tim.stateT < 0.25f; i++) yield return null;   // past the active window (whiff)
        Assert.AreEqual(Player.State.Attack, Tim.state);
        Set(_pad.leftStick, Vector2.left, queueEventOnly: true);
        yield return Frames(2);
        Assert.AreEqual(Player.State.Move, Tim.state, "backward stick leaves the swing at once");
        Assert.AreEqual(-1, Tim.facing);
        Assert.Less(Tim.body.vel.x, -1f, "and runs");
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
    }

    [UnityTest]
    public IEnumerator Cancel_ForwardStickKeepsTheFollowThrough()
    {
        yield return Boot();
        yield return Tap(_pad.buttonWest);
        for (int i = 0; i < 20 && Tim.stateT < 0.25f; i++) yield return null;
        Set(_pad.leftStick, Vector2.right, queueEventOnly: true);
        yield return Frames(3);
        Assert.AreEqual(Player.State.Attack, Tim.state, "forward keeps the swing to its last frame");
        for (int i = 0; i < 20 && Tim.state == Player.State.Attack; i++) yield return null;
        Assert.AreEqual(Player.State.Move, Tim.state);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
    }

    [UnityTest]
    public IEnumerator Cancel_RollInRecoveryFiresAtOnce()
    {
        yield return Boot();
        yield return Tap(_pad.buttonWest);
        for (int i = 0; i < 20 && Tim.stateT < 0.26f; i++) yield return null;
        yield return Tap(_pad.rightTrigger, 1);
        Assert.AreEqual(Player.State.Roll, Tim.state);
    }

    [UnityTest]
    public IEnumerator Roll_PressDuringARollRollsAgainAsSoonAsItCan()
    {
        yield return Boot();
        yield return Tap(_pad.rightTrigger);
        yield return Tap(_pad.rightTrigger, 1);                 // ~0.1 s into the roll: held by the buffer, never lost (feel round 2)
        for (int i = 0; i < 60 && Tim.RollCount < 2; i++) yield return null;
        Assert.AreEqual(2, Tim.RollCount, "the press during the roll rolls again");
    }

    [UnityTest]
    public IEnumerator RollReady_NoCueWhenARollIsQueued()
    {
        yield return Boot();
        bool cue = false;
        Tim.OnEvent += ev => { if (ev == "roll_ready") cue = true; };
        yield return Tap(_pad.rightTrigger);
        yield return Tap(_pad.rightTrigger, 1);                 // early in the roll: too early, denied
        for (int i = 0; i < 40 && Tim.state == Player.State.Roll; i++) yield return null;
        yield return Tap(_pad.rightTrigger, 1);                 // in the cooldown, inside the buffer: queued
        for (int i = 0; i < 30 && Tim.state != Player.State.Roll; i++) yield return null;
        Assert.AreEqual(2, Tim.RollCount, "the queued press rolls");
        Assert.IsFalse(cue, "no ready click on top of the roll itself");
    }

    [UnityTest]
    public IEnumerator Plop_LandingFreezeIsNotCut()
    {
        yield return Boot();
        Dummy("truffle-slime", Tim.body.pos.x + 0.6f * Tim.facing);
        yield return Frames(5);
        Down(_pad.buttonSouth);
        for (int i = 0; i < 40 && !(Tim.body.vel.y <= 0f && !Tim.body.grounded); i++) yield return null;   // full jump to the apex
        Up(_pad.buttonSouth);
        Set(_pad.leftStick, Vector2.down, queueEventOnly: true);
        yield return Tap(_pad.buttonWest);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        for (int i = 0; i < 60 && !(Tim.state == Player.State.PlopLand && GameTime.Frozen); i++) yield return null;
        Assert.AreEqual(Player.State.PlopLand, Tim.state);
        Assert.IsTrue(GameTime.Frozen, "the landing freezes");
        int cuts0 = TimeManager.I.Cuts;
        yield return Tap(_pad.rightTrigger, 1);
        for (int i = 0; i < 20 && GameTime.Frozen; i++) yield return null;
        Assert.AreEqual(cuts0, TimeManager.I.Cuts, "the plop commits through its landing freeze");
    }

    [UnityTest]
    public IEnumerator Hurt_ControlReturnsWithTheKnockback()
    {
        yield return Boot();
        Tim.TakeHit(Hit(5f));
        float t0 = GameTime.Now;
        for (int i = 0; i < 60 && Tim.state == Player.State.Hurt; i++) yield return null;
        Assert.AreEqual(0.15f, GameTime.Now - t0, F + 0.0005f);
    }

    [UnityTest]
    public IEnumerator Latency_GamepadPolledAt250Hz()
    {
        yield return Boot();
        Assert.GreaterOrEqual(InputSystem.pollingFrequency, 250f, "gamepads polled at 250 Hz");
    }

    [UnityTest]
    public IEnumerator Cancel_RollOutOfSnackKeepsTheCharge()
    {
        yield return Boot();
        Tim.hp = 40f;
        int snacks = Tim.snacks;
        yield return Tap(_pad.leftTrigger);
        yield return Frames(10);
        yield return Tap(_pad.rightTrigger, 1);
        Assert.AreEqual(Player.State.Roll, Tim.state);
        yield return Frames(40);
        Assert.AreEqual(snacks, Tim.snacks);
        Assert.AreEqual(40f, Tim.hp, 0.01f);
    }

    [UnityTest]
    public IEnumerator Cancel_RollOutOfHitStunRightAfterHitStop()
    {
        yield return Boot();
        Tim.TakeHit(Hit(5f));
        Assert.AreEqual(Player.State.Hurt, Tim.state);
        Down(_pad.rightTrigger); yield return null; Up(_pad.rightTrigger);
        int frames = 0;
        for (; frames < 30 && Tim.state != Player.State.Roll; frames++) yield return null;
        Assert.AreEqual(Player.State.Roll, Tim.state);
        Assert.LessOrEqual(frames, 9, "rolls on the first frame after the 8-frame hit-stop");
    }

    // ---------------------------------------------------------------- roll
    HitInfo Hit(float dmg = 10f) => new HitInfo { team = Team.Enemy, damage = dmg, dir = 1f, point = Tim.Center, knockDistance = 0.1f, knockTime = 0.1f, blockable = false };

    [UnityTest]
    public IEnumerator Roll_NoDamageForExactly035s()
    {
        yield return Boot();
        yield return Tap(_pad.rightTrigger);
        Assert.AreEqual(Player.State.Roll, Tim.state);
        float start = Tim.RollStartGameTime;
        float firstDamage = -1f;
        for (int i = 0; i < 40 && firstDamage < 0f; i++)
        {
            float hp = Tim.hp;
            var r = Tim.TakeHit(Hit());
            if (r != HitResult.Ignored) firstDamage = GameTime.Now - start;
            else Assert.AreEqual(hp, Tim.hp);
            yield return null;
        }
        Assert.AreEqual(0.35f, firstDamage, F + 0.0005f, $"first damage at {firstDamage:0.000} s");
    }

    [UnityTest]
    public IEnumerator Roll_CooldownIsShort()
    {
        yield return Boot();
        Down(_pad.rightTrigger); yield return Frames(2); Up(_pad.rightTrigger);
        for (int i = 0; i < 40 && Tim.state == Player.State.Roll; i++) yield return null;
        float rollEnd = GameTime.Now;
        int rolls = Tim.RollCount;
        float second = -1f;
        for (int i = 0; i < 60 && second < 0f; i++)
        {
            Down(_pad.rightTrigger); yield return null; Up(_pad.rightTrigger); yield return null;
            if (Tim.RollCount > rolls) second = Tim.RollStartGameTime - rollEnd;
        }
        Assert.AreEqual(0.06f, second, 2 * F, $"next roll after {second:0.000} s");
    }

    [UnityTest]
    public IEnumerator Roll_OnlyOneInTheAir()
    {
        yield return Boot();
        Down(_pad.buttonSouth); yield return Frames(6);
        Assert.IsFalse(Tim.Grounded);
        yield return Tap(_pad.rightTrigger);
        Assert.AreEqual(1, Tim.RollCount);
        for (int i = 0; i < 60 && Tim.state == Player.State.Roll; i++) yield return null;
        Up(_pad.buttonSouth);
        int airPresses = 0;
        for (int i = 0; i < 60 && !Tim.Grounded; i++)
        {
            Down(_pad.rightTrigger); yield return null;
            if (!Tim.Grounded) { airPresses++; Assert.AreEqual(1, Tim.RollCount, "no second roll before landing"); }
            Up(_pad.rightTrigger); yield return null;
        }
        Assert.Greater(airPresses, 3, "several roll presses happened in the air");
        for (int i = 0; i < 60 && !Tim.Grounded; i++) yield return null;
        for (int i = 0; i < 60 && Tim.state == Player.State.Roll; i++) yield return null;   // a press just before landing rolls on landing (the buffer)
        yield return Frames(30);
        int before = Tim.RollCount;
        yield return Tap(_pad.rightTrigger);
        Assert.AreEqual(before + 1, Tim.RollCount, "rolling again after landing");
    }

    // ---------------------------------------------------------------- jump buffers
    IEnumerator WalkOffShelf(System.Action<int> onLeave)
    {
        Dir.ManualMode(new Vector2(-7.6f, RoomLayout.ShelfLow.yMax));
        yield return Frames(3);
        Assert.IsTrue(Tim.Grounded);
        Set(_pad.leftStick, Vector2.right, queueEventOnly: true);
        for (int i = 0; i < 60 && Tim.Grounded; i++) yield return null;
        onLeave(Time.frameCount);
    }

    [UnityTest]
    public IEnumerator Jump_CoyoteTime012s([Values(6, 8)] int framesAfterLeaving)
    {
        yield return Boot();
        int left = 0;
        yield return WalkOffShelf(f => left = f);
        while (Time.frameCount - left < framesAfterLeaving - 1) yield return null;
        Down(_pad.buttonSouth);
        yield return null;
        bool jumped = Tim.body.vel.y > 5f;
        Up(_pad.buttonSouth);
        float t = framesAfterLeaving * F;
        if (t <= 0.12f) Assert.IsTrue(jumped, $"jump {t:0.000} s after leaving the edge must work");
        else Assert.IsFalse(jumped, $"jump {t:0.000} s after leaving the edge must not work");
    }

    [UnityTest]
    public IEnumerator Jump_Buffer015s([Values(8, 10)] int framesBeforeLanding)
    {
        yield return Boot();
        // measure the landing frame of a drop first (deterministic fixed step)
        Dir.ManualMode(new Vector2(0f, 3.5f));
        int startFrame = Time.frameCount, landed = -1;
        for (int i = 0; i < 120 && landed < 0; i++) { yield return null; if (Tim.Grounded) landed = Time.frameCount - startFrame; }
        Assert.Greater(landed, framesBeforeLanding + 2);
        Dir.ManualMode(new Vector2(0f, 3.5f));
        startFrame = Time.frameCount;
        while (Time.frameCount - startFrame < landed - framesBeforeLanding - 1) yield return null;
        Down(_pad.buttonSouth);
        yield return Frames(2);
        Up(_pad.buttonSouth);
        bool jumped = false;
        for (int i = 0; i < framesBeforeLanding + 6; i++) { yield return null; if (Tim.body.vel.y > 5f) jumped = true; }
        float t = framesBeforeLanding * F;
        if (t <= 0.15f) Assert.IsTrue(jumped, $"press {t:0.000} s before landing must jump on landing");
        else Assert.IsFalse(jumped, $"press {t:0.000} s before landing must be dropped");
    }

    // ---------------------------------------------------------------- getting hit
    [UnityTest]
    public IEnumerator Invulnerability_1sAfterAHit()
    {
        yield return Boot();
        Assert.AreEqual(HitResult.Hit, Tim.TakeHit(Hit()));
        float t0 = GameTime.Now;
        float next = -1f;
        for (int i = 0; i < 120 && next < 0f; i++)
        {
            yield return null;
            if (Tim.TakeHit(Hit()) != HitResult.Ignored) next = GameTime.Now - t0;
        }
        Assert.AreEqual(1.0f, next, F + 0.0005f, $"next damage after {next:0.000} s");
    }

    // ---------------------------------------------------------------- enemies
    [UnityTest]
    public IEnumerator Toad_HurtsOnlyInsideThe03sWindow([Values(14, 20)] int enterAfterFrames)
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(-1f, 0f));
        var toad = (Toad)Dir.Spawn(DataOf("spore-toad"), new Vector2(1.2f, 0f), -1);
        for (int i = 0; i < 400 && toad.stateName != "attack"; i++) { Tim.SetInvulnUntil(GameTime.Now + 5f); yield return null; }
        Assert.AreEqual("attack", toad.stateName, "the toad exhaled");
        // Tim waits outside the cloud, then steps into it N frames after the exhale began
        float exhaleStart = toad.LastDamageWindowStart;
        while (GameTime.Now - exhaleStart < enterAfterFrames * F - 0.0005f)
        {
            Tim.SetInvulnUntil(GameTime.Now + 5f); Tim.body.pos = new Vector2(-6f, 0f);
            yield return null;
        }
        Tim.SetInvulnUntil(-1f); Tim.body.pos = new Vector2(-1f, 0f); Tim.ForceState(Player.State.Move);
        float hp = Tim.hp;
        yield return Frames(3);
        float t = enterAfterFrames * F;
        if (t < 0.3f) Assert.Less(Tim.hp, hp, $"entering at {t:0.000} s hurts");
        else Assert.AreEqual(hp, Tim.hp, $"entering at {t:0.000} s is safe: the cloud only melts");
        for (int i = 0; i < 40 && toad.LastDamageWindowEnd < 0f; i++) yield return null;
        Assert.AreEqual(0.3f, toad.LastDamageWindowEnd - toad.LastDamageWindowStart, F + 0.0005f);
    }

    EnemyData DataOf(string id)
    {
        foreach (var w in Dir.room.waves) foreach (var s in w.spawns) if (s.enemy.id == id) return s.enemy;
        return null;
    }

    IEnumerator PunishOf(string id, float timX, float enemyX, float expected)
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(timX, 0f));
        var e = Dir.Spawn(DataOf(id), new Vector2(enemyX, 0f), timX < enemyX ? -1 : 1);
        for (int i = 0; i < 900 && e.LastPunishDuration < 0f; i++)
        {
            Tim.SetInvulnUntil(GameTime.Now + 5f); Tim.hp = 100f;
            if (Tim.state == Player.State.Hurt) Tim.ForceState(Player.State.Move);
            yield return null;
        }
        Assert.AreEqual(expected, e.LastPunishDuration, F + 0.0005f, $"{id} punish window {e.LastPunishDuration:0.000} s");
        Assert.GreaterOrEqual(e.LastWindupDuration, 0.5f - 0.0005f, $"{id} windup {e.LastWindupDuration:0.000} s");
    }

    [UnityTest] public IEnumerator Punish_Slime06s() => PunishOf("truffle-slime", -1f, 1.5f, 0.6f);
    [UnityTest] public IEnumerator Punish_Toad1s() => PunishOf("spore-toad", -1f, 1.6f, 1.0f);
    [UnityTest] public IEnumerator Punish_Mole11s() => PunishOf("moss-mole", -1f, 3f, 1.1f);

    [UnityTest]
    public IEnumerator Windup_AssistMultipliesTheRealWindup()
    {
        yield return Boot();
        GameSettings.TelegraphMult = 1.5f;
        Dir.ManualMode(new Vector2(-1f, 0f));
        var e = Dir.Spawn(DataOf("truffle-slime"), new Vector2(1.5f, 0f), -1);
        for (int i = 0; i < 600 && !(e.LastWindupDuration > 0f && !e.InWindup && e.stateName != "windup"); i++)
        {
            Tim.SetInvulnUntil(GameTime.Now + 5f);
            yield return null;
        }
        Assert.AreEqual(0.75f, e.LastWindupDuration, F + 0.0005f);
    }

    // ---------------------------------------------------------------- snack
    [UnityTest]
    public IEnumerator Snack_Takes06s()
    {
        yield return Boot();
        Tim.hp = 40f;
        int snacks = Tim.snacks;
        yield return Tap(_pad.leftTrigger);
        Assert.AreEqual(Player.State.Snack, Tim.state);
        float t0 = GameTime.Now - 3 * F;
        for (int i = 0; i < 60 && Tim.state == Player.State.Snack; i++) yield return null;
        Assert.AreEqual(0.6f, GameTime.Now - t0, 2 * F, "eaten in 0.6 s");
        Assert.Greater(Tim.hp, 40f);
        Assert.AreEqual(snacks - 1, Tim.snacks);
    }

    [UnityTest]
    public IEnumerator Snack_InterruptedByAHit()
    {
        yield return Boot();
        Tim.hp = 40f;
        int snacks = Tim.snacks;
        yield return Tap(_pad.leftTrigger);
        yield return Frames(15);
        Assert.AreEqual(Player.State.Snack, Tim.state);
        Tim.TakeHit(Hit(5f));
        Assert.AreEqual(Player.State.Hurt, Tim.state);
        yield return Frames(40);
        Assert.AreEqual(snacks, Tim.snacks, "no charge spent");
        Assert.AreEqual(35f, Tim.hp, 0.01f, "no heal");
    }

    // ---------------------------------------------------------------- bong
    [UnityTest]
    public IEnumerator Bong_BlocksFromTheFrontAndReflectsProjectiles()
    {
        yield return Boot();
        Down(_pad.buttonNorth);
        yield return Frames(3);
        Assert.AreEqual(Player.State.Bong, Tim.state);
        var atk = DataOf("truffle-slime").attack;
        var p = Projectile.Fire(new Vector2(2f, 0.9f), new Vector2(-8f, 0f), atk);
        float hp = Tim.hp;
        for (int i = 0; i < 40 && p.team == Team.Enemy; i++) yield return null;
        Assert.AreEqual(Team.Player, p.team, "reflected");
        Assert.Greater(p.vel.x, 0f);
        Assert.AreEqual(hp, Tim.hp);
        Assert.GreaterOrEqual(Tim.BlockCount, 1);
        // from behind: no block
        var back = new HitInfo { team = Team.Enemy, damage = 10f, dir = 1f, point = Tim.Center + Vector2.left, blockable = true };
        Assert.AreEqual(HitResult.Hit, Tim.TakeHit(back));
        Up(_pad.buttonNorth);
    }

    // ---------------------------------------------------------------- depth: the answer, the toss, the point of no return
    HitInfo Blow(Enemy from, bool blockable = true) =>
        new() { team = Team.Enemy, damage = 10f, dir = from.body.pos.x > Tim.body.pos.x ? -1f : 1f, point = Tim.Center, blockable = blockable, source = from };

    EnemyData DataBy(int wave) => Dir.room.waves[wave].spawns[0].enemy;

    [UnityTest]
    public IEnumerator Answer_AfterRollingThroughAnAttackReachesTheAttacker()
    {
        yield return Boot();
        var e = Dummy("truffle-slime", 0.4f);                // 3.4 away: a plain swing never gets there
        yield return Frames(5);
        yield return Tap(_pad.rightTrigger);
        yield return Frames(3);
        Assert.AreEqual(Player.State.Roll, Tim.state);
        Assert.IsFalse(Tim.CounterReady, "a roll alone earns nothing");
        Assert.AreEqual(HitResult.Ignored, Tim.TakeHit(Blow(e)));
        Assert.IsTrue(Tim.CounterReady);
        Tim.body.pos.x = -3f;
        for (int i = 0; i < 40 && Tim.state != Player.State.Move; i++) yield return null;
        Tim.body.pos.x = -3f;
        Set(_pad.leftStick, Vector2.left, queueEventOnly: true);   // still holding the roll's direction, away from the attacker
        yield return Frames(1);
        yield return Tap(_pad.buttonWest);
        yield return Frames(12);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        yield return Frames(20);
        Assert.AreEqual(1, Tim.CounterCount);
        Assert.AreEqual(9999f - Tim.counter.damage * FeelSettings.I.rollCounterMult, e.hp, 0.1f);
        Assert.IsFalse(Tim.CounterReady, "one answer per defence");
    }

    [UnityTest]
    public IEnumerator Answer_AfterABlock()
    {
        yield return Boot();
        var e = Dummy("truffle-slime", -1f);
        yield return Frames(5);
        Down(_pad.buttonNorth);
        yield return Frames(20);
        Assert.AreEqual(HitResult.Blocked, Tim.TakeHit(Blow(e)));
        yield return Frames(20);
        yield return Tap(_pad.buttonWest);                  // Y is still held: the answer must not fall back into the guard
        yield return Frames(30);
        Up(_pad.buttonNorth);
        Assert.AreEqual(1, Tim.CounterCount);
        Assert.AreEqual(9999f - Tim.counter.damage, e.hp, 0.1f, $"tim {Tim.body.pos} {Tim.state} facing {Tim.facing}, slime {e.body.pos}");
    }

    [UnityTest]
    public IEnumerator Toss_LaunchesLightEnemies_AndThePlopFinishesThem()
    {
        yield return Boot();
        var e = Dummy("truffle-slime", -1.6f);
        yield return Frames(5);
        Set(_pad.leftStick, Vector2.up, queueEventOnly: true);
        yield return Tap(_pad.buttonWest);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        float top = 0f;
        for (int i = 0; i < 60; i++) { yield return null; top = Mathf.Max(top, e.body.pos.y); }
        Assert.Greater(top, 1.4f, "the slime flies");
        Dir.ManualMode(new Vector2(-3f, 0f));
        var toad = Dummy("spore-toad", -1.6f);
        yield return Frames(5);
        Set(_pad.leftStick, Vector2.up, queueEventOnly: true);
        yield return Tap(_pad.buttonWest);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        yield return Frames(40);
        Assert.Less(toad.hp, 9999f);
        Assert.Less(toad.body.pos.y, 0.1f, "the toad is too heavy");
    }

    /// <summary>Playtest rounds 1-3: mashing X broke every attack. Now a light hit stops a windup only in its first part.</summary>
    [UnityTest]
    public IEnumerator Windup_PointOfNoReturn([Values(0, 1)] int wave, [Values(false, true)] bool late)
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(-1f, 0f));
        Tim.SetInvulnUntil(999f);
        var e = Dir.Spawn(DataBy(wave), new Vector2(1.5f, 0f), -1);
        for (int i = 0; i < 600 && !e.InWindup; i++) yield return null;
        Assert.IsTrue(e.InWindup);
        if (late) for (int i = 0; i < 60 && !e.Committed; i++) yield return null;
        bool heavy = wave == 1;                               // the toad ignores light hits anyway: it needs the heavy, and late the plop
        HitInfo Hit(int power, bool stuns) => new() { team = Team.Player, damage = 1f, dir = 1f, point = e.Center, stun = 0.3f, knockTime = 0.1f, power = power, stunsHeavy = stuns };
        e.TakeHit(Hit(heavy ? 1 : 0, heavy));
        yield return null;
        Assert.AreEqual(late, e.InWindup, late ? "past the point of no return" : "broken early");
        if (!late) yield break;
        e.TakeHit(Hit(heavy ? 2 : 1, true));
        yield return null;
        Assert.IsFalse(e.InWindup, "something heavier still breaks it");
    }

    /// <summary>Playtest round 3: the stripe followed Tim to the very end, so waiting and leaving both looked pointless.</summary>
    [UnityTest]
    public IEnumerator Slime_StripeStopsAndLeavingItIsSafe()
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(-1f, 0f));
        var e = Dir.Spawn(DataBy(0), new Vector2(1.6f, 0f), -1);
        for (int i = 0; i < 600 && !e.Committed; i++) yield return null;
        float hp = Tim.hp;
        Set(_pad.leftStick, Vector2.left, queueEventOnly: true);
        for (int i = 0; i < 120 && e.stateName != "punish"; i++) yield return null;
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        Assert.AreEqual(hp, Tim.hp, "walked out of the mark and was not hit");
    }

    /// <summary>Playtest round 4: X-X-X kept every toad stunned until it died, it never attacked once.</summary>
    [UnityTest]
    public IEnumerator FedUp_MashingOpensAToadOnceThenItAnswers()
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(-1f, 0f));
        var e = Dir.Spawn(DataBy(1), new Vector2(1.2f, 0f), -1);
        e.Alert();
        float hp = Tim.hp;
        for (int i = 0; i < 400 && Tim.hp >= hp && !e.dead; i++) { if (i % 10 == 0) Down(_pad.buttonWest); if (i % 10 == 5) Up(_pad.buttonWest); yield return null; }
        Up(_pad.buttonWest);
        Assert.Less(Tim.hp, hp, "the toad got its answer in");
        Assert.Greater(e.hp, 18f, "and hammering through the steam did not pay");
    }

    /// <summary>Playtest round 6: the slime hurt Tim on its way over him, far from the mark it was leaping to.</summary>
    [UnityTest]
    public IEnumerator Slime_FlyingPastTimDoesNotHurtHim()
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(-1.5f, 0f));
        var e = Dir.Spawn(DataBy(0), new Vector2(1.2f, 0f), -1);
        for (int i = 0; i < 600 && !e.Committed; i++) yield return null;
        Tim.body.pos.x = -0.2f;                              // stepped toward it, out of the mark
        float hp = Tim.hp;
        for (int i = 0; i < 120 && e.stateName != "punish"; i++) yield return null;
        Assert.AreEqual(hp, Tim.hp);
    }

    /// <summary>Playtest round 7: plop, string, plop, string: the toad never got up. Now only the answer cools an enemy down.</summary>
    [UnityTest]
    public IEnumerator FedUp_ThePlopBreaksTheAttackButOnlyTheAnswerCalms([Values(2, 3)] int power)
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(-1f, 0f));
        Tim.SetInvulnUntil(999f);
        var e = Dir.Spawn(DataBy(1), new Vector2(1.2f, 0f), -1);
        e.hp = 9999f;
        HitInfo Hit(int p) => new() { team = Team.Player, damage = 1f, dir = 1f, point = e.Center, stun = 0.5f, knockTime = 0.1f, power = p, stunsHeavy = true };
        e.TakeHit(Hit(1));
        Assert.IsTrue(e.FedUp);
        for (int i = 0; i < 200 && !e.InWindup; i++) yield return null;
        e.TakeHit(Hit(power));
        yield return null;
        Assert.IsFalse(e.InWindup, "either one breaks the attack");
        Assert.AreEqual(power == 2, e.FedUp);
    }

    [UnityTest]
    public IEnumerator Skittles_ASlimeSentFlyingKnocksOverTheNextOne()
    {
        yield return Boot();
        var a = Dummy("truffle-slime", -1.6f);
        var b = Dummy("truffle-slime", 0.2f);
        yield return Frames(5);
        a.TakeHit(new HitInfo { team = Team.Player, damage = 20f, dir = 1f, point = a.Center, knockDistance = 2.2f, knockTime = 0.3f, stun = 1f, stunsHeavy = true, power = 1, bowls = true });
        yield return Frames(40);
        Assert.AreEqual(9989f, b.hp, 0.1f);
    }

    // ---------------------------------------------------------------- merit: elites, groups, mercy
    [UnityTest]
    public IEnumerator Elite_LongerWindup_Tougher_NewAttack([Values(0, 1, 2)] int wave)
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(-1f, 0f));
        Tim.SetInvulnUntil(999f);
        var d = DataBy(wave);
        var e = Dir.Spawn(d, new Vector2(1.6f, 0f), -1, elite: true);
        Assert.Greater(e.hp, d.hp * 1.5f);
        Assert.AreEqual(5, e.Portions);
        int windups = 0; bool was = false; float began = 0f;
        for (int i = 0; i < 900 && e.stateName != "punish"; i++)
        {
            if (e.InWindup && !was) { windups++; began = GameTime.Now; }
            if (!e.InWindup && was) Assert.GreaterOrEqual(GameTime.Now - began, 0.79f, "elite windup");
            was = e.InWindup;
            if (wave == 1 && e.InWindup) Assert.AreEqual(4, Telegraphs.I.active.Count, "the cloud is marked on both sides, on the floor and to its full height");
            yield return null;
        }
        Assert.AreEqual("punish", e.stateName);
        Assert.AreEqual(wave == 1 ? 1 : 2, windups);
    }

    [UnityTest]
    public IEnumerator Elite_ComesOnlyAfterAWaveWithoutAScratch([Values(false, true)] bool scratched)
    {
        yield return Boot();
        Dir.SetAutoWaves(0);
        yield return Frames(45);
        Assert.AreEqual(3, Combat.Enemies.Count);
        foreach (var e in Combat.Enemies) Assert.IsFalse(e.elite);
        if (scratched) Assert.AreEqual(HitResult.Hit, Tim.TakeHit(Blow(Combat.Enemies[0], false)));
        Tim.SetInvulnUntil(999f);
        Dir.StartWave(1);
        yield return Frames(45);
        Assert.AreEqual(scratched ? 0 : 1, Combat.Enemies.FindAll(e => e.elite).Count);
    }

    [UnityTest]
    public IEnumerator MixedWave_ComesInTwoGroups()
    {
        yield return Boot();
        Tim.SetInvulnUntil(999f);
        Dir.SetAutoWaves(3);
        yield return Frames(45);
        Assert.AreEqual(2, Combat.Enemies.Count);
        var kill = new HitInfo { team = Team.Player, damage = 9999f, dir = 1f };
        foreach (var e in Combat.Enemies.ToArray()) e.TakeHit(kill);
        yield return Frames(120);
        Assert.AreEqual(2, Combat.Enemies.Count, "the second group came, the wave is not over");
        Assert.AreEqual(RoomDirector.Phase.Fight, Dir.phase);
    }

    [UnityTest]
    public IEnumerator Mercy_AHurtPlayerGetsTheStrikesFurtherApart()
    {
        yield return Boot();
        var a = Dummy("truffle-slime", 1f); var b = Dummy("truffle-slime", 4f);
        a.stateName = "attack";                             // striking now; b would strike in 0.5 s
        Assert.IsTrue(Combat.CanStartWindup(b, 0.5f));
        Tim.hp = 20f;
        Assert.IsFalse(Combat.CanStartWindup(b, 0.5f));
    }

    // ---------------------------------------------------------------- the mole: no safe shelf, no shield against the floor
    /// <summary>Playtest round 5: the plop on a crawling mound sounded like a hit and changed nothing.</summary>
    [UnityTest]
    public IEnumerator Plop_OnTheMoundKnocksTheMoleOut()
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(-3f, 0f));
        var e = Dir.Spawn(DataBy(2), new Vector2(3f, 0f), -1);
        Tim.SetInvulnUntil(999f);
        for (int i = 0; i < 600 && !(e is Mole { Underground: true } && Mathf.Abs(e.body.pos.x - Tim.body.pos.x) < 1f); i++) yield return null;
        float hp = e.hp;
        Down(_pad.buttonSouth); yield return Frames(4); Up(_pad.buttonSouth);
        Set(_pad.leftStick, Vector2.down, queueEventOnly: true);
        yield return Frames(1);
        yield return Tap(_pad.buttonWest);
        yield return Frames(40);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        Assert.Less(e.hp, hp);
        Assert.IsTrue(e.Stunned);
    }

    /// <summary>Playtest round 5: the third swing's step carried Tim through a dazed mole and he hit the air with his back to it.</summary>
    [UnityTest]
    public IEnumerator Attack_TheStringNeverStepsThroughTheEnemy()
    {
        yield return Boot();
        var e = Dummy("spore-toad", -2.2f);
        Set(_pad.leftStick, Vector2.right, queueEventOnly: true);
        for (int i = 0; i < 70; i++) { if (i % 10 == 0) Down(_pad.buttonWest); if (i % 10 == 5) Up(_pad.buttonWest); yield return null; Assert.Less(Tim.body.pos.x, e.body.pos.x); }
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        Up(_pad.buttonWest);
    }

    [UnityTest]
    public IEnumerator Tim_DoesNotStandInsideAToad()
    {
        yield return Boot();
        var e = Dummy("spore-toad", -2.9f);
        yield return Frames(30);
        Assert.GreaterOrEqual(Mathf.Abs(Tim.body.pos.x - e.body.pos.x), 0.7f);
    }

    /// <summary>Playtest round 6: flush against a wall nobody undermined Tim, the mound only rustled.</summary>
    [UnityTest]
    public IEnumerator Mole_UnderminesTimAtTheWall([Values(false, true)] bool elite)
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(-11.2f, 0f));
        Dir.Spawn(DataBy(2), new Vector2(-6f, 0f), -1, elite);
        float hp = Tim.hp;
        for (int i = 0; i < 480 && Tim.hp >= hp; i++) yield return null;
        Assert.Less(Tim.hp, hp);
    }

    [UnityTest]
    public IEnumerator Answer_ReachesAMoleOverhead()
    {
        yield return Boot();
        var e = Dummy("moss-mole", -2.6f);
        yield return Frames(3);
        yield return Tap(_pad.rightTrigger);
        yield return Frames(3);
        Tim.TakeHit(Blow(e, false));
        for (int i = 0; i < 40 && Tim.state != Player.State.Move; i++) yield return null;
        Tim.body.pos.x = -3f;
        e.body.pos = new Vector2(-2.6f, 2.2f); e.body.vel = new Vector2(0f, 3f); e.body.grounded = false;
        yield return Tap(_pad.buttonWest);
        yield return Frames(25);
        Assert.AreEqual(1, Tim.CounterCount);
        Assert.Less(e.hp, 9999f);
    }

    [UnityTest]
    public IEnumerator Toss_LiftsAnEliteSlimeToo_AndThePlopBringsItDown()
    {
        yield return Boot();
        var e = Dir.Spawn(DataBy(0), new Vector2(-1.7f, 0f), -1, elite: true);
        e.dummy = true; e.hp = 9999f;
        yield return Frames(5);
        Set(_pad.leftStick, Vector2.up, queueEventOnly: true);
        yield return Tap(_pad.buttonWest);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        yield return Frames(16);
        Assert.Greater(e.body.pos.y, 0.5f);
        Down(_pad.buttonSouth); yield return Frames(6);
        Set(_pad.leftStick, Vector2.down, queueEventOnly: true);
        yield return Frames(1);
        float hp = e.hp;
        yield return Tap(_pad.buttonWest);
        yield return Frames(30);
        Up(_pad.buttonSouth);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        Assert.AreEqual(hp - Tim.plop.damage * 1.5f, e.hp, 0.1f);
    }

    [UnityTest]
    public IEnumerator Mole_LobsAClodAtTimOnTheShelf_TheBongSendsItBack([Values(false, true)] bool block)
    {
        yield return Boot();
        Dir.ManualMode(new Vector2(-9f, RoomLayout.ShelfLow.yMax));
        yield return Frames(5);
        var e = Dir.Spawn(DataBy(2), new Vector2(-3f, 0f), -1);
        e.Alert();
        if (block) { Set(_pad.leftStick, Vector2.right, queueEventOnly: true); yield return Frames(2); Set(_pad.leftStick, Vector2.zero, queueEventOnly: true); Down(_pad.buttonNorth); }
        float hp = Tim.hp, mole = e.hp;
        for (int i = 0; i < 900 && (block ? e.hp >= mole : Tim.hp >= hp); i++) yield return null;
        if (block) { Assert.Less(e.hp, mole, "its own clod knocks it out of the ground"); Assert.AreEqual(hp, Tim.hp); Up(_pad.buttonNorth); }
        else Assert.Less(Tim.hp, hp);
    }

    [UnityTest]
    public IEnumerator Bong_AMoleFromBelowTossesTimButDoesNotHurt()
    {
        yield return Boot();
        var e = Dummy("moss-mole", -3f);
        Down(_pad.buttonNorth);
        yield return Frames(10);
        float hp = Tim.hp;
        Assert.AreEqual(HitResult.Blocked, Tim.TakeHit(Blow(e, false)));
        Assert.AreEqual(Player.State.Hurt, Tim.state);
        float top = 0f;
        for (int i = 0; i < 25; i++) { yield return null; top = Mathf.Max(top, Tim.body.pos.y); }
        Assert.AreEqual(hp, Tim.hp);
        Assert.Greater(top, 0.8f);
        Assert.IsFalse(Tim.CounterReady);
        Up(_pad.buttonNorth);
    }

    // ---------------------------------------------------------------- small complaints
    [UnityTest]
    public IEnumerator Provision_FillsASnackBasket()
    {
        yield return Boot();
        int was = Tim.snacks;
        for (int i = 0; i < FeelSettings.I.portionsPerSnack - 1; i++) Tim.AddPortion();
        Assert.AreEqual(was, Tim.snacks);
        Tim.AddPortion();
        Assert.AreEqual(Mathf.Min(was + 1, FeelSettings.I.snackMax), Tim.snacks);
        for (int i = 0; i < 50; i++) Tim.AddPortion();
        Assert.AreEqual(FeelSettings.I.snackMax, Tim.snacks);
    }

    [UnityTest]
    public IEnumerator Roll_AlsoOnB()
    {
        yield return Boot();
        yield return Frames(5);
        yield return Tap(_pad.buttonEast);
        Assert.AreEqual(Player.State.Roll, Tim.state);
    }

    [UnityTest]
    public IEnumerator Plop_WorksRightAfterLeavingTheGround()
    {
        yield return Boot();
        yield return Frames(5);
        Down(_pad.buttonSouth);
        yield return Frames(4);
        Set(_pad.leftStick, Vector2.down, queueEventOnly: true);
        yield return Frames(1);
        yield return Tap(_pad.buttonWest);
        Assert.AreEqual(Player.State.PlopDive, Tim.state);
        Up(_pad.buttonSouth);
        Set(_pad.leftStick, Vector2.zero, queueEventOnly: true);
        yield return Frames(30);
    }

    // ---------------------------------------------------------------- pools
    [UnityTest]
    public IEnumerator Pools_50HitsCreateNoNewObjects()
    {
        yield return Boot();
        var e = Dummy("spore-toad", -1.6f, 1e9f);
        yield return Frames(5);
        // warm up one full combo, then count objects
        for (int k = 0; k < 3; k++) { yield return Tap(_pad.buttonWest); yield return Frames(10); }
        yield return Frames(40);
        int objects = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        int effects = Fx.I.CreatedEffects;
        int hits = Tim.HitsLanded;
        for (int i = 0; i < 400 && Tim.HitsLanded - hits < 50; i++)
        {
            Tim.body.pos.x = e.body.pos.x - 1.5f;   // keep the target in reach (heavy enemies still slide a little)
            yield return Tap(_pad.buttonWest); yield return Frames(8);
        }
        Assert.GreaterOrEqual(Tim.HitsLanded - hits, 50);
        yield return Frames(30);
        Assert.AreEqual(effects, Fx.I.CreatedEffects, "effects come from the pool");
        Assert.AreEqual(objects, Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, "no new GameObjects");
    }
}
