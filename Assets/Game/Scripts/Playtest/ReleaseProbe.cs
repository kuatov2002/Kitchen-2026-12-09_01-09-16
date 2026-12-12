using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Kitchen
{
    /// <summary>Measures the release build as a player gets it: real window, vSync, real time. Kitchen.exe -probe result.txt
    /// A virtual pad presses, rolls and jumps in the heaviest fight; the file says how many frames pass from a press to Tim's
    /// answer and how even the frames are. Its saves live in a temporary folder.</summary>
    public class ReleaseProbe : MonoBehaviour
    {
        static string _out;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-probe");
            if (i < 0 || i + 1 >= a.Length) return;
            _out = a[i + 1];
            SaveSystem.Dir = Path.Combine(Application.temporaryCachePath, "probe");
            if (Directory.Exists(SaveSystem.Dir)) Directory.Delete(SaveSystem.Dir, true);
            BotHooks.Active = true; BotHooks.SuppressAutoStart = true; Fx.NoRealPads = true; Game.SeedOverride = 5000;
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Spawn() { if (_out != null) new GameObject("ReleaseProbe").AddComponent<ReleaseProbe>(); }

        readonly StringBuilder _log = new();
        VirtualPad _pad;
        Player Tim => Combat.Player;

        IEnumerator Start()
        {
            yield return null;
            GameSettings.ResetDefaults();
            Game.Meta = Game.Fresh(); Game.Meta.runs = 3;
            foreach (var t in new[] { "campfire", "chest", "guest", "merchant" }) Game.Meta.SetFlag("used:" + t);
            Game.I.StartRun();
            while (!Level.I || Game.I.Busy) yield return null;
            _pad = new VirtualPad();
            var room = Level.I.rooms.Where(r => r.node.type == RoomType.Combat).OrderByDescending(r => r.rect.width * r.rect.height).First();
            Tim.Relocate(Level.I.Entry(room.node));
            yield return new WaitForSecondsRealtime(0.5f);

            // how long a press takes: the state changes in the frame after the one that queued it
            var waits = new Dictionary<string, List<int>>();
            for (int k = 0; k < 12; k++)
                foreach (var (name, b, state) in new[] { ("X -> swing", GamepadButton.X, Player.State.Attack), ("RT -> roll", GamepadButton.RightTrigger, Player.State.Roll), ("Y -> Bong", GamepadButton.Y, Player.State.Bong), ("A -> jump", GamepadButton.A, Player.State.Move) })
                {
                    Tim.hp = Tim.MaxHp; Tim.SetInvulnUntil(1e9f);
                    float t0 = Time.realtimeSinceStartup;
                    while (Time.realtimeSinceStartup - t0 < 1.1f) yield return null;
                    int n = 0; _pad.Set(b, true); _pad.Push();
                    bool Done() => state == Player.State.Move ? !Tim.Grounded : Tim.state == state;
                    while (!Done() && n < 30) { yield return null; n++; }
                    if (!waits.TryGetValue(name, out var l)) waits[name] = l = new List<int>();
                    l.Add(n);
                    _pad.Set(b, false); _pad.Push();
                }
            foreach (var w in waits) _log.AppendLine($"{w.Key}: frames {string.Join(",", w.Value)}");

            // the heaviest fight: ten beasts, every dish that fills the air
            foreach (var d in new[] { "hot_roll", "sauerkraut", "adjika", "pickled_utensil" }) Cookbook.Take(Game.Run, new RunDish { id = d, rarity = 2 }, Content.I.dishes);
            Game.Run.utensils[0] = "pressure_cooker"; Game.Run.utensils[1] = "mousetrap";
            _log.AppendLine($"display {Screen.currentResolution.refreshRateRatio.value:0} Hz, window {Screen.width}x{Screen.height}, development {Debug.isDebugBuild}");
            foreach (var b in Content.I.biomes.Where(b => b.id is "cellar" or "bakery" or "mine" or "pantry" or "garden" or "king"))
            {
                if (b.id != "cellar")
                {
                    Game.Run.place = "kitchen"; Game.Run.nextBiome = b.id; Game.I.LeaveBiome(b.id);
                    var way = new List<float>();
                    while (Game.Run.biome != b.id || Game.I.Where != "biome" || Game.I.Busy) { yield return null; way.Add(Time.unscaledDeltaTime * 1000f); }
                    _log.AppendLine($"to {b.id} (behind the fade): {way.Count} frames, worst {way.Max():0.0} ms, over 33 ms: {way.Count(x => x > 33f)}");
                    Tim.Relocate(Level.I.Entry(Level.I.rooms.Where(r => r.node.type == RoomType.Combat).OrderByDescending(r => r.rect.width * r.rect.height).First().node));
                    yield return new WaitForSecondsRealtime(1f);
                }
                Tim.hp = Tim.MaxHp; Tim.SetInvulnUntil(1e9f);
                yield return Fight(b.id);
                yield return Rooms(b.id);
            }
            File.WriteAllText(_out, _log.ToString());
            Application.Quit();
        }

        /// <summary>Walking into every room of the level: the frames right after Tim appears at its door, when the room wakes up.</summary>
        IEnumerator Rooms(string biome)
        {
            EnemyPool.I.ClearAll();
            var dt = new List<float>(); int rooms = 0;
            foreach (var r in Level.I.rooms.ToArray())
            {
                Tim.Relocate(Level.I.Entry(r.node)); rooms++;
                _pad.Stick = new Vector2(1f, 0f); _pad.Push();
                for (int i = 0; i < 30; i++) { yield return null; dt.Add(Time.unscaledDeltaTime * 1000f); }
            }
            _pad.Stick = Vector2.zero; _pad.Push();
            _log.AppendLine($"{biome}, entering {rooms} rooms: {dt.Count} frames, mean {dt.Average():0.0} ms, worst {dt.Max():0.0}; over 33 ms: {dt.Count(x => x > 33f)}");
        }

        /// <summary>The largest fighting room of a biome with ten more of everything that lives in this game.</summary>
        IEnumerator Fight(string biome)
        {
            for (int i = 0; i < 10; i++)
            {
                var e = EnemyPool.I.Take(Content.I.enemies[i % Content.I.enemies.Count]);
                e.zone = Level.I.Current.inner; e.elite = i % 4 == 0; e.spawnId = -1;
                e.Init(Tim.body.pos + new Vector2(i - 4.5f, 0.2f)); e.hp = 4000f;
            }
            var dt = new List<float>(); float start = Time.realtimeSinceStartup; int step = 0;
            var keys = new[] { GamepadButton.X, GamepadButton.X, GamepadButton.X, GamepadButton.RightTrigger, GamepadButton.Y, GamepadButton.LeftShoulder, GamepadButton.A, GamepadButton.X };
            while (Time.realtimeSinceStartup - start < 10f)
            {
                var b = keys[step++ % keys.Length];
                _pad.Stick = new Vector2(Mathf.Sin(step * 0.7f), 0f); _pad.Set(b, true); _pad.Push();
                for (int i = 0; i < 5; i++) { yield return null; dt.Add(Time.unscaledDeltaTime * 1000f); }
                _pad.Set(b, false); _pad.Push();
                for (int i = 0; i < 12; i++) { yield return null; dt.Add(Time.unscaledDeltaTime * 1000f); }
            }
            dt.Sort();
            _log.AppendLine($"{biome}, heaviest fight: {dt.Count} frames, mean {dt.Average():0.0} ms, median {dt[dt.Count / 2]:0.0}, 99% {dt[(int)(dt.Count * 0.99f)]:0.0}, worst {dt[^1]:0.0}; over 17.5 ms: {100f * dt.Count(x => x > 17.5f) / dt.Count:0.0}%; over 33 ms: {dt.Count(x => x > 33f)}");
        }
    }
}
