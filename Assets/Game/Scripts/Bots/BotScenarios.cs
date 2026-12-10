using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

namespace Kitchen
{
    public partial class BotDirector
    {
        EnemyData Data(string id)
        {
            foreach (var w in _dir.room.waves)
                foreach (var s in w.spawns) if (s.enemy && s.enemy.id == id) return s.enemy;
            return null;
        }

        /// <summary>Walk under the shelf unit and jump up both shelves.</summary>
        IEnumerator ClimbShelves()
        {
            for (int k = 0; k < 2 && _tim.body.pos.y < RoomLayout.ShelfHigh.yMax - 0.1f; k++)
            {
                yield return WaitUntil(() => { Stick(Mathf.Sign(-9.2f - _tim.body.pos.x)); return Mathf.Abs(_tim.body.pos.x + 9.2f) < 0.3f; }, 3f);
                Stick(0);
                yield return Press(GamepadButton.A, 14);
                yield return WaitUntil(() => _tim.Grounded, 1.5f);
            }
            Note("on the high shelf");
        }

        bool AllDead() => Combat.Enemies.Count == 0 && !_dir.WaveArriving && Provision.ActiveCount == 0;

        IEnumerator Smoke()
        {
            _dir.ManualMode(RoomLayout.RoomSpawn);
            Stick(1); yield return Wait(0.5f); Stick(0);
            yield return Press(GamepadButton.X); yield return Wait(0.2f); yield return Press(GamepadButton.X); yield return Wait(0.2f); yield return Press(GamepadButton.X);
            yield return Wait(0.8f);
            yield return Press(GamepadButton.RightTrigger); yield return Wait(0.6f);
            yield return Press(GamepadButton.A, 12); yield return Wait(1f);
        }

        // 1. Three-hit combo through three slimes
        IEnumerator ComboSlimes()
        {
            _dir.ManualMode(new Vector2(-6.5f, 0f));
            var d = Data("truffle-slime");
            _dir.Spawn(d, new Vector2(-1.5f, 0f), -1);
            _dir.Spawn(d, new Vector2(1.0f, 0f), -1);
            _dir.Spawn(d, new Vector2(3.5f, 0f), -1);
            Note("3 slimes spawned");
            yield return Wait(0.6f);
            yield return Fight(AllDead, 14f, new Brain());
            Note("round 2: three more slimes");
            _dir.Spawn(d, new Vector2(3.0f, 0f), -1);
            _dir.Spawn(d, new Vector2(4.6f, 0f), -1);
            _dir.Spawn(d, new Vector2(6.2f, 0f), -1);
            yield return Fight(AllDead, 14f, new Brain());
            Note(Combat.Enemies.Count == 0 ? "all slimes popped" : "time limit");
            yield return Wait(1.5f);
        }

        // 2. Roll through the toad's spore exhale, then punish while it is open
        IEnumerator RollToad()
        {
            _dir.ManualMode(new Vector2(-5f, 0f));
            _dir.Spawn(Data("spore-toad"), new Vector2(2.5f, 0f), -1);
            Note("toad spawned");
            yield return Wait(0.4f);
            yield return Fight(AllDead, 14f, new Brain());
            Note("second toad");
            _dir.Spawn(Data("spore-toad"), new Vector2(-6f, 0f), 1);
            yield return Fight(AllDead, 14f, new Brain());
            Note(Combat.Enemies.Count == 0 ? "toads popped" : "time limit");
            yield return Wait(1.5f);
        }

        // 3. Mole ambush: the mound crawls under Tim, the stripe burns, roll out, punish the stunned mole
        IEnumerator MoleAmbush()
        {
            _dir.ManualMode(new Vector2(-6f, 0f));
            _dir.Spawn(Data("moss-mole"), new Vector2(4f, 0f), -1);
            Note("mole digging");
            Stick(0);
            yield return Wait(1.2f);
            Stick(1); yield return Wait(0.6f); Stick(0);
            yield return Fight(AllDead, 14f, new Brain());
            Note("second mole");
            _dir.Spawn(Data("moss-mole"), new Vector2(-5f, 0f), 1);
            yield return Fight(AllDead, 14f, new Brain());
            Note(Combat.Enemies.Count == 0 ? "moles popped" : "time limit");
            yield return Wait(2.5f);
        }

        // 4. Plop from the shelf into a group of slimes
        IEnumerator PlopGroup()
        {
            _dir.ManualMode(new Vector2(-8.2f, RoomLayout.ShelfHigh.yMax));
            var d = Data("truffle-slime");
            _dir.Spawn(d, new Vector2(-4.4f, 0f), -1);
            _dir.Spawn(d, new Vector2(-3.4f, 0f), -1);
            _dir.Spawn(d, new Vector2(-2.4f, 0f), -1);
            Note("Tim on the high shelf, slimes below");
            yield return Wait(0.5f);
            // run off the shelf edge toward the group, plop when above it
            Stick(1);
            yield return Press(GamepadButton.A, 10);
            yield return WaitUntil(() => _tim.body.pos.x > -5.9f || _tim.Grounded && _tim.body.pos.y < 0.1f, 2f);
            Stick(0, -1);
            yield return Press(GamepadButton.X, 2);
            Note("plop pressed");
            yield return Wait(0.5f);
            Stick(0);
            yield return Fight(AllDead, 10f, new Brain { plop = true });
            Note("Tim climbs back up the shelf");
            yield return ClimbShelves();
            Note("second group below the shelf");
            _dir.Spawn(d, new Vector2(-5.4f, 0f), -1);
            _dir.Spawn(d, new Vector2(-4.4f, 0f), -1);
            _dir.Spawn(d, new Vector2(-3.4f, 0f), -1);
            yield return Wait(0.3f);
            Stick(1);
            yield return Wait(0.1f);
            yield return Press(GamepadButton.A, 10);
            yield return WaitUntil(() => _tim.body.pos.x > -5.9f || _tim.Grounded && _tim.body.pos.y < 0.1f, 2f);
            Stick(0, -1);
            yield return Press(GamepadButton.X, 2);
            Note("plop pressed");
            yield return Wait(0.5f);
            Stick(0);
            yield return Fight(AllDead, 10f, new Brain { plop = true });
            Note(Combat.Enemies.Count == 0 ? "groups popped" : "time limit");
            yield return Wait(1.5f);
        }

        // 5. Bong: block a slime's leap and reflect test projectiles back into it
        IEnumerator BongBlock()
        {
            _dir.ManualMode(new Vector2(-2f, 0f));
            var launcher = new GameObject("TestLauncher").AddComponent<ProjectileLauncher>();
            launcher.at = new Vector2(10.6f, 0.9f);
            launcher.attack = Data("truffle-slime").attack;
            var slime = _dir.Spawn(Data("truffle-slime"), new Vector2(3.5f, 0f), -1);
            Note("slime and a test launcher on the right");
            Stick(1); yield return Wait(0.1f); Stick(0);
            _pad.Set(GamepadButton.Y, true);
            Note("Bong held");
            launcher.Fire(6);
            yield return WaitUntil(() => _tim.BlockCount >= 7, 12f);
            yield return Wait(0.6f);
            _pad.Set(GamepadButton.Y, false);
            Note("Bong released");
            launcher.enabled = false;
            yield return Fight(AllDead, 12f, new Brain());
            Destroy(launcher.gameObject);
            yield return Wait(1.2f);
        }

        // 6. Mixed wave: one hit taken on purpose (toad), then a snack, then the fight goes on
        IEnumerator MixedHitSnack()
        {
            _dir.ManualMode(RoomLayout.RoomSpawn);
            _dir.SetAutoWaves(3);
            _dir.autoWaves = false;
            Note("mixed wave");
            var brain = new Brain { skipFirstDodgeOf = true, skipDodgeId = null, snackBelow = 90f };   // eats the first attack that comes, whoever throws it
            yield return Fight(() => AllDead(), 28f, brain);
            Note(Combat.Enemies.Count == 0 ? "wave cleared" : "time limit");
            yield return Wait(1.2f);
        }

        // Balance probes: what the room costs a player who only mashes X and one who reads the warnings
        IEnumerator Balance(Brain b)
        {
            _dir.ManualMode(RoomLayout.RoomSpawn);
            _dir.SetAutoWaves(0);
            int cleared = 0, hurts = 0; float from = T;
            _dir.WaveCleared += i =>
            {
                cleared++;
                Note($"BALANCE wave {_dir.cycle * 4 + i + 1} t={T - from:0.0} hits={_tim.HurtCount - hurts} hp={_tim.hp:0} streak={_dir.CleanStreak}");
                hurts = _tim.HurtCount; from = T;
            };
            yield return Fight(() => cleared >= 8 || _dir.Restarts >= 3, Config.maxSeconds, b);
            Note($"BALANCE total cleared={cleared} deaths={_dir.Restarts} hits={_tim.HurtCount} answers={_tim.CounterCount}");
        }

        // 7. The full room: all four waves
        IEnumerator FullClear()
        {
            _dir.ManualMode(RoomLayout.RoomSpawn);
            _dir.SetAutoWaves(0);
            Note("auto waves from wave 1");
            int cleared = 0;
            _dir.WaveCleared += i => { cleared++; Note("wave cleared " + (i + 1)); };
            yield return Fight(() => cleared >= 4, Config.maxSeconds > 0 ? Config.maxSeconds : 60f, new Brain { plop = true, snackBelow = 55f });
            yield return Wait(1.0f);
        }
    }
}
