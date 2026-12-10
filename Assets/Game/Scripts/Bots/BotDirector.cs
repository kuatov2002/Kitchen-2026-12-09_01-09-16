using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

namespace Kitchen
{
    [Serializable]
    public class BotConfig
    {
        public string scenario = "full_clear";
        public int seed = 1234;
        public bool record;
        public string outDir = "Recordings/combat/clips";
        public float maxSeconds = 30f;
    }

    /// <summary>Scripted bot scenarios for self-review clips. Input goes through a virtual gamepad (the player's
    /// own input path). Fixed seed and a fixed 60 fps step make clips repeat between rounds. Writes a time map
    /// (what happens at which second) and measurements next to the clip.</summary>
    public partial class BotDirector : MonoBehaviour
    {
        public const string ConfigPath = "Temp/kitchen_bot.json";
        public const string DonePath = "Temp/kitchen_bot_done.txt";
        public const string RecStartPath = "Temp/kitchen_rec_start.txt";
        public static BotConfig Config;
        public static bool Finished;

        VirtualPad _pad;
        Player _tim => Combat.Player;
        RoomDirector _dir;
        int _startFrame;
        readonly List<string> _notes = new();
        float T => (Time.frameCount - _startFrame) / 60f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            Finished = false;
#if UNITY_EDITOR
            if (File.Exists(ConfigPath))
            {
                Config = JsonUtility.FromJson<BotConfig>(File.ReadAllText(ConfigPath));
                BotHooks.Active = true; BotHooks.SuppressAutoStart = true;
            }
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Spawn()
        {
            if (Config != null && FindFirstObjectByType<CombatWorld>()) new GameObject("BotDirector").AddComponent<BotDirector>();
        }

        IEnumerator Start()
        {
            GameSettings.ResetDefaults();
            UnityEngine.Random.InitState(Config.seed);
            Time.captureDeltaTime = 1f / 60f;
            _pad = new VirtualPad();
            _dir = RoomDirector.I;
            CombatLog.Begin();
            yield return null;
            _startFrame = Time.frameCount;
            Note("start " + Config.scenario);
            IEnumerator run = Config.scenario switch
            {
                "combo_slimes" => ComboSlimes(),
                "roll_toad" => RollToad(),
                "mole_ambush" => MoleAmbush(),
                "plop_group" => PlopGroup(),
                "bong_block" => BongBlock(),
                "mixed_hit_snack" => MixedHitSnack(),
                "full_clear" => FullClear(),
                "balance_masher" => Balance(new Brain { dodge = false, snack = false, masher = true }),
                "balance_master" => Balance(new Brain { plop = true, snackBelow = 55f }),
                "smoke" => Smoke(),
                _ => Smoke()
            };
            yield return run;
            Note("end");
            Write();
            _pad.Remove();
            _pad = null;
            Finished = true;
#if UNITY_EDITOR
            File.WriteAllText(DonePath, Config.scenario);
#endif
        }

        void LateUpdate() { _pad?.Push(); }

        void OnDestroy() { _pad?.Remove(); }

        void Note(string s) { _notes.Add($"{T:0.00}\t{s}"); if (CombatLog.Enabled) CombatLog.Add("bot", s); }

        // ------------------------------------------------------------------ input helpers
        IEnumerator Press(GamepadButton b, int frames = 3)
        {
            _pad.Set(b, true);
            for (int i = 0; i < frames; i++) yield return null;
            _pad.Set(b, false);
            yield return null;
        }

        void Tap(GamepadButton b) => StartCoroutine(Press(b));

        IEnumerator Wait(float s) { float end = T + s; while (T < end) yield return null; }

        IEnumerator WaitUntil(Func<bool> c, float timeout) { float end = T + timeout; while (!c() && T < end) yield return null; }

        void Stick(float x, float y = 0f) => _pad.Stick = new Vector2(x, y);

        // ------------------------------------------------------------------ the general fighter
        public class Brain
        {
            public bool dodge = true;
            public bool skipFirstDodgeOf;     // take one hit on purpose
            public string skipDodgeId;
            public bool snack = true;
            public float snackBelow = 60f;
            public bool plop;
            public int dodgesSkipped;
            public bool masher;               // ignores every warning and only presses X
        }

        float _nextAttack;
        int _comboPresses;
        float _comboStart;

        /// <summary>Approach, read telegraphs, roll on time, punish with the full combo.</summary>
        IEnumerator Fight(Func<bool> stop, float maxSeconds, Brain b)
        {
            float end = T + maxSeconds;
            Enemy rolledFor = null;
            float rolledAt = -9f;
            while (!stop() && T < end)
            {
                if (_tim.state == Player.State.Dead) { Stick(0); yield return null; continue; }
                // a player doesn't mash during a roll: wait it out (the roll's end can cancel into a swing, but not into a live cloud)
                if (_tim.state == Player.State.Roll) { yield return null; continue; }
                if (!b.masher && ToadCloudLive()) { Stick(0); yield return null; continue; }
                var target = PickTarget();
                // 1) danger: an enemy about to hit Tim
                var danger = Danger(out float lead, out int rollDir);
                if (danger != null && b.dodge && (danger != rolledFor || T - rolledAt > 1.2f) && lead <= 0.16f)
                {
                    bool skip = b.skipFirstDodgeOf && b.dodgesSkipped == 0 && (string.IsNullOrEmpty(b.skipDodgeId) || danger.data.id == b.skipDodgeId);
                    if (skip)
                    {
                        b.dodgesSkipped++; rolledFor = danger; rolledAt = T;
                        Note($"bot stays in the {danger.data.id} attack on purpose");
                    }
                    else if (_tim.state != Player.State.Roll)
                    {
                        Stick(rollDir);
                        yield return null;
                        yield return Press(GamepadButton.RightTrigger, 2);
                        rolledFor = danger; rolledAt = T;
                        Note($"roll vs {danger.data.id} ({(rollDir > 0 ? "right" : "left")})");
                        continue;
                    }
                }
                // 2) snack when safe and hurt
                if (b.snack && _tim.hp < b.snackBelow && _tim.snacks > 0 && danger == null && NearestDist() > 3.2f && _tim.Grounded && _tim.state == Player.State.Move)
                {
                    Stick(0);
                    Note("snack");
                    yield return Press(GamepadButton.LeftTrigger, 2);
                    yield return Wait(0.65f);
                    continue;
                }
                if (target == null) { Stick(0); yield return null; continue; }
                // 3) approach / attack
                float dx = target.Center.x - _tim.body.pos.x;
                float dy = target.body.pos.y - _tim.body.pos.y;
                float reach = 1.55f;
                bool targetBusyDanger = !b.masher && target.InWindup && target.data.weight == Weight.Heavy && Mathf.Abs(dx) < 3.6f;
                if (targetBusyDanger)
                {
                    // stay just outside the cloud and wait for the roll moment
                    Stick(Mathf.Abs(dx) < 2.2f ? -Mathf.Sign(dx) : 0f);
                    yield return null; continue;
                }
                if (dy > 1.2f && _tim.Grounded && Mathf.Abs(dx) < 2.5f) { Stick(Mathf.Sign(dx)); yield return Press(GamepadButton.A, 12); continue; }
                if (b.plop && !_tim.Grounded && _tim.body.vel.y < 0f && Mathf.Abs(dx) < 0.9f && dy < -0.8f)
                {
                    Stick(0, -1);
                    yield return null;
                    yield return Press(GamepadButton.X, 2);
                    Note("plop");
                    yield return Wait(0.35f);
                    Stick(0);
                    continue;
                }
                if (Mathf.Abs(dx) > reach || Mathf.Abs(dy) > 1.3f)
                {
                    Stick(Mathf.Sign(dx));
                    yield return null; continue;
                }
                Stick(Mathf.Sign(dx) * 0.4f); // face it
                if (T >= _nextAttack)
                {
                    yield return Press(GamepadButton.X, 2);
                    Stick(0);
                    _comboPresses++;
                    _nextAttack = T + (_comboPresses % 3 == 0 && !b.masher ? 0.42f : 0.17f);
                }
                yield return null;
            }
            Stick(0);
        }

        bool ToadCloudLive()
        {
            foreach (var e in Combat.Enemies) if (e is Toad t && t.CloudHurts) return true;
            return false;
        }

        Enemy PickTarget()
        {
            Enemy best = null; float bd = 999f;
            foreach (var e in Combat.Enemies)
            {
                if (!e.Targetable) continue;
                float d = Mathf.Abs(e.Center.x - _tim.body.pos.x) + Mathf.Abs(e.body.pos.y - _tim.body.pos.y) * 1.5f;
                if (e.InPunish) d -= 4f;
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        float NearestDist()
        {
            float bd = 999f;
            foreach (var e in Combat.Enemies) bd = Mathf.Min(bd, Mathf.Abs(e.Center.x - _tim.body.pos.x));
            return bd;
        }

        /// <summary>The attack that threatens Tim soonest, the time left before it hurts and where to roll.</summary>
        Enemy Danger(out float lead, out int rollDir)
        {
            lead = 99f; rollDir = 1;
            Enemy best = null;
            foreach (var e in Combat.Enemies)
            {
                if (e.dead) continue;
                float dx = _tim.body.pos.x - e.body.pos.x;
                float l = 99f; int dir = dx >= 0 ? 1 : -1;
                if (e is Toad t && e.InWindup && Mathf.Abs(dx) < 4.2f && dx * t.facing > -0.5f && Mathf.Abs(e.body.pos.y - _tim.body.pos.y) < 1.5f)
                { l = e.WindupEndsAt - GameTime.Now + 0.05f; dir = dx > 0 ? -1 : 1; }  // roll through the toad
                else if (e is Slime && e.InWindup && Mathf.Abs(dx) < 4f)
                { l = e.WindupEndsAt - GameTime.Now; dir = dx >= 0 ? 1 : -1; }          // roll away from the landing spot
                else if (e is Slime && e.stateName == "attack" && Mathf.Abs(dx) < 3f)
                { l = 0f; dir = dx >= 0 ? 1 : -1; }
                else if (e is Mole && e.InWindup && Mathf.Abs(dx) < 1.5f)
                { l = e.WindupEndsAt - GameTime.Now - 0.12f; dir = _tim.body.pos.x > 0 ? -1 : 1; }
                if (l < lead) { lead = l; best = e; rollDir = dir; }
            }
            return best;
        }

        // ------------------------------------------------------------------ output
        void Write()
        {
#if UNITY_EDITOR
            // when recording, t = 0 is the first video frame (the recorder starts on entering Play Mode)
            if (File.Exists(RecStartPath) && int.TryParse(File.ReadAllText(RecStartPath), out int rec)) _startFrame = rec + 3;   // the recorder's first video frame is 3 frames after StartRecording (measured on the white impact frame)
#endif
            string dir = Path.Combine(Config.outDir, Config.scenario);
            Directory.CreateDirectory(dir);
            var sb = new StringBuilder();
            sb.AppendLine($"# Карта времени: {Config.scenario}");
            sb.AppendLine();
            sb.AppendLine("Время — секунды от первого кадра клипа (60 кадров в секунду, фиксированный шаг, сид " + Config.seed + ").");
            sb.AppendLine();
            sb.AppendLine("| t, с | кадр | событие |");
            sb.AppendLine("|---|---|---|");
            foreach (var e in CombatLog.Entries)
            {
                if (!Interesting(e.type, e.detail)) continue;
                int f = e.frame - _startFrame;
                sb.AppendLine($"| {f / 60f:0.00} | {f} | {e.type}: {e.detail} |");
            }
            File.WriteAllText(Path.Combine(dir, "timemap.md"), sb.ToString());
            var log = new StringBuilder();
            foreach (var e in CombatLog.Entries) log.AppendLine($"{e.frame - _startFrame}\t{e.game:0.000}\t{e.type}\t{e.detail}");
            File.WriteAllText(Path.Combine(dir, "log.tsv"), log.ToString());
            File.WriteAllText(Path.Combine(dir, "metrics.json"), Metrics.Compute(CombatLog.Entries, _startFrame));
        }

        static bool Interesting(string type, string detail)
        {
            if (type == "tim") return detail != "press_attack" && detail != "press_attack_buffered";
            if (type == "provision" || type == "room" || type == "bot" || type == "hit" || type == "projectile" || type == "tim_hp") return true;
            return detail != null;
        }
    }
}
