using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Debug = UnityEngine.Debug;

namespace Kitchen
{
    /// <summary>Turn-based playtest mode for agent players. The game stands still between turns (the main thread
    /// waits on a local TCP port), then plays the requested frames at a fixed 1/60 step as fast as it can.
    /// Input comes only from a <see cref="VirtualPad"/>; frames go only to the recording (MP4 through ffmpeg;
    /// the sound track is rebuilt from the sound log), never to the screen or speakers of the person at the computer.
    /// The same seed and input log give the same event log (replay mode).
    /// Build: KitchenCombat.exe -batchmode -playtest -playtestPort 9101 -playtestOut dir -playtestSeed 7
    /// Replay: ... -playtest -playtestReplay dir/input.tsv -playtestOut dir2 -playtestSeed 7 [-playtestNoVideo] [-playtestSize 1920x1080]
    /// Editor: the same settings as JSON in Temp/kitchen_playtest.json (the Editor freezes between turns).</summary>
    [DefaultExecutionOrder(-2000)]
    public class PlaytestHost : MonoBehaviour
    {
        [Serializable]
        public class Config
        {
            public int port = 9101;
            public string outDir = "Recordings/playtest/editor";
            public int seed = 1;
            public string replay = "";
            public bool noVideo;
            public string save = "";      // a folder with an ordinary save to start from (a slice)
            public string bot = "";       // a run bot's config (Tools/polish/bots.py): no port, the bot plays until it is done
            public int width = 1280, height = 720;
        }

        [Serializable] public class Ev { public int f; public string kind; public string btn; public float x, y; }
        [Serializable] public class Cmd { public string cmd, arg; public int frames; public int effective; public Ev[] events; public int[] shots; }

        public const string EditorConfigPath = "Temp/kitchen_playtest.json";
        public static Config Cfg;
        public static bool Active => Cfg != null;

        VirtualPad _pad;
        public static VirtualPad Pad => _host ? _host._pad : null;
        public static System.Action<int, Texture2D> Grabbed;    // a bot keeps every GrabEvery-th frame (the moments before a death)
        public static int GrabEvery;
        public static bool BotMode => Cfg != null && Cfg.bot != "";
        public static System.Action<VirtualPad> Driver;      // a bot's hands (sandbox, run bots): pressed every frame instead of the plan
        static PlaytestHost _host;
        TcpListener _listener;
        TcpClient _waiting;               // the client whose step is being played; answered at the next stop
        RenderTexture _rt;
        Texture2D _tex;
        Process _ffmpeg;
        Stream _ffIn;
        StreamWriter _inputLog, _eventLog, _soundLog;
        bool _finished;

        int _frame;                       // next session frame to simulate (0 = first frame)
        int _cur;                         // the frame being simulated now (stamps logs)
        bool _devicesSet;
        int _stopAt;                      // stop before simulating this frame
        int _turn;
        readonly List<Ev> _pending = new();
        readonly HashSet<int> _shotFrames = new();
        readonly List<(int f, string path, Vector2 at)> _shots = new();
        readonly List<string> _sounds = new(), _rumbles = new();
        string _lastObs = "";
        Player.State _timState = (Player.State)(-1);
        int _deaths, _wavesCleared, _cycleWaves;
        string _padText = "";

        // replay
        readonly List<(int f, Vector2 stick, ulong buttons)> _replay = new();
        int _replayIdx, _replayEnd;

        static readonly Dictionary<string, GamepadButton> Buttons = new()
        {
            ["A"] = GamepadButton.A, ["B"] = GamepadButton.B, ["X"] = GamepadButton.X, ["Y"] = GamepadButton.Y,
            ["LB"] = GamepadButton.LeftShoulder, ["RB"] = GamepadButton.RightShoulder,
            ["LT"] = GamepadButton.LeftTrigger, ["RT"] = GamepadButton.RightTrigger,
            ["VIEW"] = GamepadButton.Select, ["MENU"] = GamepadButton.Start,
            ["LS"] = GamepadButton.LeftStick, ["RS"] = GamepadButton.RightStick,
            ["UP"] = GamepadButton.DpadUp, ["DOWN"] = GamepadButton.DpadDown, ["LEFT"] = GamepadButton.DpadLeft, ["RIGHT"] = GamepadButton.DpadRight,
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            Cfg = null;
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-playtest") >= 0)
            {
                Cfg = new Config();
                for (int i = 0; i < args.Length - 1; i++)
                {
                    string v = args[i + 1];
                    switch (args[i])
                    {
                        case "-playtestPort": Cfg.port = int.Parse(v); break;
                        case "-playtestOut": Cfg.outDir = v; break;
                        case "-playtestSeed": Cfg.seed = int.Parse(v); break;
                        case "-playtestReplay": Cfg.replay = v; break;
                        case "-playtestSave": Cfg.save = v; break;
                        case "-playtestBot": Cfg.bot = v; break;
                        case "-playtestSize": { var wh = v.Split('x'); Cfg.width = int.Parse(wh[0]); Cfg.height = int.Parse(wh[1]); break; }
                    }
                }
                Cfg.noVideo = Array.IndexOf(args, "-playtestNoVideo") >= 0;
            }
#if UNITY_EDITOR
            else if (File.Exists(EditorConfigPath)) Cfg = JsonUtility.FromJson<Config>(File.ReadAllText(EditorConfigPath));
#endif
            if (Cfg == null) return;
            // the copy has its own saves: they start empty or from a slice, and never touch the player's
            SaveSystem.Dir = Path.Combine(Cfg.outDir, Cfg.replay != "" ? "save_replay" : "save");
            if (Directory.Exists(SaveSystem.Dir)) Directory.Delete(SaveSystem.Dir, true);
            Directory.CreateDirectory(SaveSystem.Dir);
            if (Cfg.save != "") foreach (var f in Directory.GetFiles(Cfg.save)) File.Copy(f, Path.Combine(SaveSystem.Dir, Path.GetFileName(f)));
            Game.SeedOverride = Cfg.seed * 1000;
            BotHooks.Active = true;               // default settings, never saved to the player's own prefs
            Fx.NoRealPads = true;
            Application.runInBackground = true;
            var s = UnityEngine.Object.Instantiate(InputSystem.settings);
            s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            s.updateMode = InputSettings.UpdateMode.ProcessEventsManually;   // input is applied at a known point of each frame
            InputSystem.settings = s;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Spawn()
        {
            if (Cfg != null && FindFirstObjectByType<CombatWorld>()) new GameObject("PlaytestHost").AddComponent<PlaytestHost>();
        }

        void Awake()
        {
            GameSettings.ResetDefaults();
            UnityEngine.Random.InitState(Cfg.seed);
            Time.captureDeltaTime = 1f / 60f;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;      // a turn plays as fast as the machine can
            Directory.CreateDirectory(Cfg.outDir);
            _pad = new VirtualPad(); _host = this;
            if (!BotMode) CombatLog.Begin();      // a bot's run is long: no per-frame logs, the bot keeps its own counts
            CombatLog.Added += OnLog;
            Sfx.Played += OnSound;
            Fx.Rumbled += OnRumble;
            _inputLog = BotMode ? StreamWriter.Null : new StreamWriter(Path.Combine(Cfg.outDir, Cfg.replay != "" ? "input_replay.tsv" : "input.tsv"));
            _inputLog.WriteLine("frame\tstick_x\tstick_y\tbuttons");
            _eventLog = BotMode ? StreamWriter.Null : new StreamWriter(Path.Combine(Cfg.outDir, "events.tsv"));
            _eventLog.WriteLine("frame\tgame_time\ttype\tdetail");
            _soundLog = BotMode ? StreamWriter.Null : new StreamWriter(Path.Combine(Cfg.outDir, "sounds.tsv"));
            _soundLog.WriteLine("frame\tid\tvolume\tpitch\tpan");
            if (Cfg.replay != "") LoadReplay(Cfg.replay);
            else if (BotMode) { _stopAt = int.MaxValue; gameObject.AddComponent<RunBot>(); }
            else
            {
                _listener = new TcpListener(IPAddress.Loopback, Cfg.port);
                _listener.Start();
            }
            SetupCapture();
            if (BotMode) return;
            _shotFrames.Add(0);
            _stopAt = 1;   // the first observation is the very first frame
        }


        // ------------------------------------------------------------------ capture
        void SetupCapture()
        {
            var cam = Camera.main;
            _rt = new RenderTexture(Cfg.width, Cfg.height, 24, RenderTextureFormat.ARGB32) { name = "PlaytestRT" };
            _rt.Create();
            cam.targetTexture = _rt;
            // overlay canvases do not draw into a camera's target: move them onto the camera, above the world
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = 1f;
                c.sortingOrder += 30000;
            }
            _tex = new Texture2D(Cfg.width, Cfg.height, TextureFormat.RGBA32, false);
            new GameObject("PlaytestRender").AddComponent<PlaytestRender>().host = this;
            // sound: -batchmode has no audio output, so the track is rebuilt from sounds.tsv with the same clips,
            // volume, pitch and pan (Tools/playtest/audio_track.py) and muxed at the end of the session
            if (Cfg.noVideo) return;
            var psi = new ProcessStartInfo("ffmpeg",
                $"-y -loglevel error -f rawvideo -pix_fmt rgba -s {Cfg.width}x{Cfg.height} -r 60 -i - -vf vflip " +
                $"-c:v libx264 -preset veryfast -crf 20 -pix_fmt yuv420p \"{Path.Combine(Cfg.outDir, "video_only.mp4")}\"")
            { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardError = true, CreateNoWindow = true };
            _ffmpeg = Process.Start(psi);
            _ffmpeg.ErrorDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) Debug.LogWarning("[ffmpeg] " + e.Data); };
            _ffmpeg.BeginErrorReadLine();
            _ffIn = _ffmpeg.StandardInput.BaseStream;

        }

        /// <summary>Called at the start of frame N+1: the render target still holds frame N.</summary>
        void CaptureFrame(int f)
        {
            if (_tex == null) return;
            bool shot = _shotFrames.Contains(f), grab = Grabbed != null && GrabEvery > 0 && f % GrabEvery == 0;
            if (_ffIn == null && !shot && !grab) return;
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, Cfg.width, Cfg.height), 0, 0, false);
            RenderTexture.active = prev;
            if (_ffIn != null)
            {
                var raw = _tex.GetRawTextureData<byte>();
                // ffmpeg can die under the stand (out of memory after a long wait): the video stops, the game and its logs go on
                try { _ffIn.Write(raw.AsReadOnlySpan()); }
                catch (IOException ex) { Debug.LogWarning("[Playtest] video stopped: " + ex.Message); _ffIn = null; }
            }
            if (grab) Grabbed(f, _tex);
            if (shot)
            {
                string p = Path.Combine(Cfg.outDir, "frames", $"f{f:000000}.png");
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                File.WriteAllBytes(p, _tex.EncodeToPNG());
                // where Tim is on the screen: the server crops the feel tester's strip around him (what the eye would follow), the number itself never reaches the player
                var at = Combat.Player && Camera.main ? (Vector2)Camera.main.WorldToViewportPoint(Combat.Player.body.pos + Vector2.up * 0.8f) : new Vector2(0.5f, 0.5f);
                _shots.Add((f, Path.GetFullPath(p), at));
            }
        }

        // ------------------------------------------------------------------ the frame
        void Update()
        {
            if (_finished) return;
            if (_frame > 0) CaptureFrame(_frame - 1);
            if (Cfg.replay != "")
            {
                if (_frame >= _replayEnd) { Finish(); return; }
            }
            else if (_frame >= _stopAt)
            {
                Stop();
                if (_finished) return;
            }
            var gi = Game.I ? Game.I.tim.input : Combat.Player ? Combat.Player.input : null;
            if (!_devicesSet && gi != null)
            {
                // the player's input map listens to the virtual pad only: a real pad or keyboard here does nothing
                gi.map.devices = new InputDevice[] { _pad.pad };
                _devicesSet = true;
            }
            _cur = _frame;
            ApplyInput();
            InputSystem.Update();
            _frame++;
        }

        void LateUpdate() { if (!_finished) TrackState(); }

        /// <summary>In -batchmode nothing renders by itself: the camera (with the UI on it) is rendered into the
        /// capture target by hand, after everything else this frame (Cinemachine included) has moved.</summary>
        internal void RenderNow()
        {
            if (_finished || !Application.isBatchMode || _rt == null) return;
            // nothing wants this frame: a bot plays on without drawing (as fast as the simulation goes)
            if (_ffIn == null && !_shotFrames.Contains(_cur) && !(Grabbed != null && GrabEvery > 0 && _cur % GrabEvery == 0) && !(_stopAt - 1 == _cur)) return;
            var cam = Camera.main;
            if (!cam) return;
            Canvas.ForceUpdateCanvases();
            var req = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = _rt };
            if (UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(cam, req)) UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, req);
            else cam.Render();
        }

        void ApplyInput()
        {
            bool changed = false;
            if (Cfg.replay != "")
            {
                while (_replayIdx < _replay.Count && _replay[_replayIdx].f <= _frame)
                {
                    var r = _replay[_replayIdx++];
                    _pad.Clear(); _pad.Stick = r.stick;
                    foreach (var kv in Buttons) if ((r.buttons & (1UL << (int)kv.Value)) != 0) _pad.Set(kv.Value, true);
                    changed = true;
                }
            }
            else
            {
                for (int i = 0; i < _pending.Count; i++)
                {
                    var e = _pending[i];
                    if (e.f > _frame) continue;
                    if (e.kind == "stick") _pad.Stick = new Vector2(Mathf.Clamp(e.x, -1f, 1f), Mathf.Clamp(e.y, -1f, 1f));
                    else if (Buttons.TryGetValue(e.btn ?? "", out var b)) _pad.Set(b, e.kind == "down");
                    _pending.RemoveAt(i--);
                    changed = true;
                }
            }
            if (Driver != null) { Driver(_pad); changed = true; }
            if (!changed && _frame > 0) return;
            _pad.Push();
            ulong mask = 0;   // 64 bits: the triggers are GamepadButton 32 and 33
            foreach (var kv in Buttons) if (_pad.Get(kv.Value)) mask |= 1UL << (int)kv.Value;
            string text = string.Format(CultureInfo.InvariantCulture, "{0:0.###}\t{1:0.###}\t{2}", _pad.Stick.x, _pad.Stick.y, mask);
            if (text == _padText) return;
            _padText = text;
            _inputLog.WriteLine(_frame + "\t" + text);
        }

        /// <summary>Hidden state for the organiser's log (never shown to the player): Tim's state changes, deaths, waves.</summary>
        void TrackState()
        {
            var tim = Combat.Player;
            if (tim && tim.state != _timState)
            {
                _timState = tim.state;
                CombatLog.Add("tim_state", _timState.ToString());
            }
        }

        void OnLog(CombatLog.Entry e)
        {
            _eventLog.WriteLine($"{_cur}\t{e.game.ToString("0.000", CultureInfo.InvariantCulture)}\t{e.type}\t{e.detail}");
            if (e.type == "tim" && e.detail == "death") _deaths++;
            if (e.type == "room" && e.detail != null && e.detail.StartsWith("wave_cleared")) _wavesCleared++;
            if (e.type == "room" && e.detail == "restart") _cycleWaves = 0;
            if (e.type == "room" && e.detail != null && e.detail.StartsWith("wave_cleared")) _cycleWaves++;
            // where everyone stood at each swing, miss and hit on Tim: complaints about reach and fairness are checked against this
            if ((e.type == "tim" && e.detail != null && (e.detail.StartsWith("attack") || e.detail == "miss" || e.detail == "hurt")) && Combat.Player)
            {
                var t = Combat.Player;
                var sb = new StringBuilder();
                sb.AppendFormat(CultureInfo.InvariantCulture, "tim x={0:0.00} y={1:0.00} face={2}", t.body.pos.x, t.body.pos.y, t.facing);
                foreach (var en in Combat.Enemies)
                {
                    var r = en.Hurtbox;
                    sb.AppendFormat(CultureInfo.InvariantCulture, " | {0} x={1:0.00} y={2:0.00} hurt=[{3:0.00},{4:0.00} {5:0.00}x{6:0.00}] {7}",
                        en.data.id, en.body.pos.x, en.body.pos.y, r.x, r.y, r.width, r.height, en.stateName);
                }
                _eventLog.WriteLine($"{_cur}\t{e.game.ToString("0.000", CultureInfo.InvariantCulture)}\tpos\t{sb}");
            }
        }

        void OnSound(string id, float vol, float pitch, float pan)
        {
            string s = string.Format(CultureInfo.InvariantCulture, "{0}\t{1}\t{2:0.###}\t{3:0.###}\t{4:0.###}", _cur, id, vol, pitch, pan);
            _soundLog.WriteLine(s);
            _sounds.Add(s);
        }

        void OnRumble(float low, float high, float time)
        {
            _rumbles.Add(string.Format(CultureInfo.InvariantCulture, "{0}\t{1:0.##}\t{2:0.##}\t{3:0.###}", _cur, low, high, time));
        }

        // ------------------------------------------------------------------ the turn protocol
        /// <summary>The game stands still here until a step (or finish) arrives.</summary>
        void Stop()
        {
            _lastObs = Observation();
            if (_waiting != null) { Reply(_waiting, _lastObs); _waiting = null; }
            _sounds.Clear(); _rumbles.Clear(); _shots.Clear(); _shotFrames.Clear();
            FlushLogs();
            while (true)
            {
                TcpClient c;
                try { c = _listener.AcceptTcpClient(); }
                catch (Exception ex) { Debug.LogError("[Playtest] " + ex.Message); Finish(); return; }
                Cmd cmd;
                try
                {
                    c.ReceiveTimeout = 10000;
                    var line = new StreamReader(c.GetStream(), Encoding.UTF8).ReadLine();
                    cmd = JsonUtility.FromJson<Cmd>(line);
                }
                catch (Exception ex) { Reply(c, "{\"error\":\"" + Esc(ex.Message) + "\"}"); continue; }
                switch (cmd.cmd)
                {
                    case "look": Reply(c, _lastObs); continue;
                    case "dev": { string got; try { got = "{\"ok\":\"" + Esc(Dev(cmd.arg)) + "\"}"; } catch (Exception ex) { got = "{\"error\":\"" + Esc(ex.GetType().Name + ": " + ex.Message) + "\"}"; } Reply(c, got); continue; }
                    case "finish": Finish(); Reply(c, "{\"ok\":true}"); Application.Quit(); return;
                    case "step":
                        if (cmd.frames < 1) { Reply(c, "{\"error\":\"frames < 1\"}"); continue; }
                        // the new plan replaces what is left of the old one from the moment it takes effect;
                        // releases of presses already under way stay, so no button sticks
                        int eff = _frame + Mathf.Max(0, cmd.effective);
                        _pending.RemoveAll(e => e.f >= eff && !(e.kind == "up" && (Held(e.btn) || _pending.Exists(d => d.kind == "down" && d.btn == e.btn && d.f < eff))));
                        if (cmd.events != null) foreach (var e in cmd.events) { e.f += _frame; _pending.Add(e); }
                        _pending.Sort((a, b) => a.f.CompareTo(b.f));
                        _stopAt = _frame + cmd.frames;
                        if (cmd.shots != null) foreach (int s in cmd.shots) _shotFrames.Add(_frame + s);
                        _shotFrames.Add(_stopAt - 1);
                        _turn++;
                        _waiting = c;
                        return;
                    default: Reply(c, "{\"error\":\"unknown cmd\"}"); continue;
                }
            }
        }

        /// <summary>The organiser's shortcuts during development (Tools/playtest/drive.py). The players' server sends only the feel tester's
        /// bench commands (weapon, spawn, clear, tp, reset: Tools/playtest/mcp_server.py), and only in a session started on the testing ground.</summary>
        static string Dev(string arg)
        {
            var p = (arg ?? "").Split(' '); var tim = Combat.Player; var run = Game.Run;
            if (Polygon.Dev(p, tim) is { } done) return done;
            switch (p[0])
            {
                case "rooms": return Level.I ? string.Join(" ", Level.I.rooms.ConvertAll(r => r.node.id + ":" + r.node.template.name + (r.node.main ? "" : "*") + (r.cleared ? "+" : ""))) : "no level";
                case "room": { var n = Level.I.Layout.rooms[int.Parse(p[1])]; tim.Relocate(Level.I.Entry(n)); return n.template.name; }
                case "to": { char k = p[1][0]; foreach (var t in Level.I.things) if (t.GetType().Name.StartsWith(p[1]) && !t.gone && (p.Length < 3 || Level.I.Current == t.room)) { tim.Relocate(t.pos + new Vector2(p.Length > 3 ? float.Parse(p[3], CultureInfo.InvariantCulture) : -1f, 0.1f)); return t.GetType().Name + " " + t.pos; } return "none"; }
                // a level for review: "level cellar 5 [first]" builds it and writes map.json, "tour file" flies through it
                case "level":
                {
                    Modal.CloseAll(); Tour.Active = true; Game.Meta = Game.Fresh(); bool first = p.Length > 3; Game.Meta.runs = first ? 1 : 6; if (!first) Game.Meta.SetFlag("boss:crab");
                    Game.Run = new RunSave { seed = int.Parse(p[2]), biome = p[1], weapon = "pan", place = "biome", hp = 100f, maxHp = 100f }; Game.Run.route.Add(p[1]);
                    Game.I.EnterPlace(false); Game.I.hud.Show(false); Game.I.fader.FadeIn(0.01f);
                    File.WriteAllText(Path.Combine(Cfg.outDir, "map.json"), Tour.Map(Level.I)); return "ok";
                }
                case "exp": return Sandbox.Arena(JsonUtility.FromJson<Sandbox.Exp>(arg.Substring(4)));
                case "exp-done": return Sandbox.I && Sandbox.I.Done ? "yes" : "no";
                case "exp-result": return Sandbox.I ? Sandbox.I.Result() : "{}";
                case "catalog": return Sandbox.Catalog();
                case "human": Sandbox.StartHuman(p.Length > 1 ? p[1] : ""); return "ok";      // what a person gets from Kitchen.exe -sandbox <cuisine>
                case "rooms-from": Content.Override(p[1], File.ReadAllText(p[2])); return "ok";
                case "tour": return Tour.Begin(p[1]).ToString(CultureInfo.InvariantCulture);
                case "run": Modal.CloseAll(); Game.I.StartRun(); return "down";
                case "go": run.place = "kitchen"; run.nextBiome = p[1]; Game.I.LeaveBiome(p[1]); return "on the way";
                case "wound": foreach (var b in Combat.Enemies.ToArray()) if (b.IsBoss) b.TakeHit(new HitInfo { team = Team.Player, damage = float.Parse(p[1], CultureInfo.InvariantCulture), dir = 1f }); return "ok";
                case "weapon": run.weapon = p[1]; run.aspect = p.Length > 2 ? p[2] : ""; tim.Equip(Content.Weapon(p[1]), run.aspect); return "ok";
                case "guests": foreach (var g in Content.I.guests) if (Game.Meta.Guest(g) == null) Game.Meta.guests.Add(new GuestSave { id = g }); if (!Game.Meta.weapons.Contains("cleaver")) Game.Meta.weapons.Add("cleaver"); Game.I.ToTavern(); return "ok";
                case "give": run.provision += int.Parse(p[1]); run.coins += 50; run.spice += 2; return "ok";
                case "goods": foreach (var b in Content.I.biomes) foreach (var g in b.goods) { if (run != null) SaveSystem.Add(run.goods, g, 2); else SaveSystem.Add(Game.Meta.goods, g, 3); } if (run == null) Game.Meta.provision += 200; return "ok";
                case "dish": Cookbook.Take(run, new RunDish { id = p[1], rarity = p.Length > 2 ? int.Parse(p[2]) : 0 }, Content.I.dishes); return "ok";
                case "gadget": run.utensils[int.Parse(p[2])] = p[1]; return "ok";
                case "hp": tim.hp = float.Parse(p[1], CultureInfo.InvariantCulture); return "ok";
                case "kill": for (int i = Combat.Enemies.Count - 1; i >= 0; i--) if (!Combat.Enemies[i].asleep) Combat.Enemies[i].Scald(9999f); return "ok";
                case "spawn": { var e = EnemyPool.I.Take(Content.Enemy(p[1])); e.zone = Level.I.Current.inner; e.elite = p.Length > 3 && p[3] == "elite"; e.spawnId = -1; e.Init(tim.body.pos + new Vector2(float.Parse(p[2], CultureInfo.InvariantCulture), 0.2f)); if (p.Length > 3 && p[3] == "dummy") { e.dummy = true; e.hp = 1e6f; } return e.name; }
                case "state": return $"hp {tim.hp} prov {run?.provision} coins {run?.coins} spice {run?.spice} room {run?.room} near {Combat.Near} state {tim.state} pos {tim.body.pos} focus {Place.I?.Focus?.GetType().Name} missing [{string.Join(",", Loc.Missing)}]";
                case "die": tim.hp = 1f; tim.SetInvulnUntil(-99f); tim.TakeHit(new HitInfo { team = Team.Enemy, damage = 99f, dir = 1, source = "spikes" }); return "ok";
            }
            return "?";
        }

        bool Held(string btn) => Buttons.TryGetValue(btn ?? "", out var b) && _pad.Get(b);

        string Observation()
        {
            var tim = Combat.Player;
            var sb = new StringBuilder(1024);
            var inv = CultureInfo.InvariantCulture;
            sb.Append("{\"turn\":").Append(_turn).Append(",\"frame\":").Append(_frame - 1).Append(",\"time\":")
              .Append(((_frame - 1) / 60f).ToString("0.000", inv));
            sb.Append(",\"shots\":[");
            for (int i = 0; i < _shots.Count; i++) sb.Append(i > 0 ? "," : "").Append("{\"f\":").Append(_shots[i].f).Append(",\"path\":\"").Append(Esc(_shots[i].path))
                .Append("\",\"x\":").Append(_shots[i].at.x.ToString("0.###", inv)).Append(",\"y\":").Append(_shots[i].at.y.ToString("0.###", inv)).Append('}');
            sb.Append("],\"sounds\":[");
            for (int i = 0; i < _sounds.Count; i++) sb.Append(i > 0 ? "," : "").Append('"').Append(Esc(_sounds[i])).Append('"');
            sb.Append("],\"rumble\":[");
            for (int i = 0; i < _rumbles.Count; i++) sb.Append(i > 0 ? "," : "").Append('"').Append(Esc(_rumbles[i])).Append('"');
            // for the server only (stop conditions); never passed to the player
            sb.Append("],\"place\":\"").Append(Game.I ? Game.I.Where : "room").Append("\",\"runs\":").Append(Game.Meta != null ? Game.Meta.runs : 0).Append(",\"x\":[0");
            sb.Append("],\"deaths\":").Append(_deaths).Append(",\"waves_cleared\":").Append(_wavesCleared)
              .Append(",\"cycle_waves\":").Append(_cycleWaves)
              .Append(",\"paused\":").Append(TimeManager.I && TimeManager.I.Paused ? "true" : "false")
              .Append(",\"tim_dead\":").Append(tim && tim.state == Player.State.Dead ? "true" : "false").Append('}');
            return sb.ToString();
        }

        static void Reply(TcpClient c, string json)
        {
            try
            {
                var b = Encoding.UTF8.GetBytes(json + "\n");
                var s = c.GetStream();
                s.Write(b, 0, b.Length);
                s.Flush();
            }
            catch (Exception ex) { Debug.LogWarning("[Playtest] reply failed: " + ex.Message); }
            finally { c.Close(); }
        }

        static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\t", "\\t").Replace("\n", " ");

        void FlushLogs() { _inputLog?.Flush(); _eventLog?.Flush(); _soundLog?.Flush(); }

        // ------------------------------------------------------------------ replay
        void LoadReplay(string path)
        {
            var lines = File.ReadAllLines(path);
            for (int i = 1; i < lines.Length; i++)
            {
                var p = lines[i].Split('\t');
                if (p.Length < 4) continue;
                _replay.Add((int.Parse(p[0]), new Vector2(float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture)), ulong.Parse(p[3])));
            }
            int last = _replay.Count > 0 ? _replay[^1].f : 0;
            // play to the frame the original session stopped at (written by the server), else a second past the last input
            string endFile = Path.Combine(Path.GetDirectoryName(path) ?? ".", "end_frame.txt");
            _replayEnd = File.Exists(endFile) ? int.Parse(File.ReadAllText(endFile).Trim()) : last + 60;
        }

        // ------------------------------------------------------------------ finish
        public static void Quit() { if (_host) _host.Finish(); Application.Quit(); }

        void Finish()
        {
            if (_finished) return;
            _finished = true;
            File.WriteAllText(Path.Combine(Cfg.outDir, Cfg.replay != "" ? "end_frame_replay.txt" : "end_frame.txt"), _frame.ToString());
            FlushLogs();
            _inputLog?.Close(); _eventLog?.Close(); _soundLog?.Close();
            _inputLog = _eventLog = _soundLog = null;
            if (_ffIn != null)
            {
                _ffIn.Close(); _ffIn = null;
                _ffmpeg.WaitForExit(120000);
            }
            _listener?.Stop();
            if (Cfg.replay != "") Application.Quit();
        }

        void OnApplicationQuit() { Finish(); }

        void OnDestroy()
        {
            CombatLog.Added -= OnLog; Sfx.Played -= OnSound; Fx.Rumbled -= OnRumble;
            _pad?.Remove();
            if (_rt) { if (Camera.main) Camera.main.targetTexture = null; _rt.Release(); }
        }
    }

    [DefaultExecutionOrder(32000)]
    public class PlaytestRender : MonoBehaviour
    {
        internal PlaytestHost host;
        void LateUpdate() { if (host) host.RenderNow(); }
    }
}
