using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Runs the locked Cellar room: intro corridor, gate lock, waves in a loop, fast restart after death.</summary>
    public class RoomDirector : MonoBehaviour, IStage
    {
        public static RoomDirector I { get; private set; }

        public RoomData room;
        public Player tim;
        public Slime slimeTemplate;
        public Toad toadTemplate;
        public Mole moleTemplate;
        public Transform gateVisual;
        public CameraRig cameraRig;
        public ScreenFader fader;
        public bool autoWaves = true;
        public bool startInRoom;

        readonly List<Slime> _slimes = new();
        readonly List<Toad> _toads = new();
        readonly List<Mole> _moles = new();

        public enum Phase { Intro, Fight, Break, Restarting, Manual }
        public Phase phase;
        public int waveIndex;
        public int cycle;
        public bool Locked { get; private set; }
        float _phaseT, _pickupClearT = -1f;
        Solid _gateSolid;
        bool _restartQueued;
        float _restartT;
        public int Restarts { get; private set; }
        public event System.Action<int> WaveStarted;
        public event System.Action<int> WaveCleared;

        void Awake()
        {
            I = this; Stage.I = this;
            Pool(slimeTemplate, _slimes, 5);
            Pool(toadTemplate, _toads, 3);
            Pool(moleTemplate, _moles, 4);
        }

        void OnDestroy() { if (I == this) I = null; if (ReferenceEquals(Stage.I, this)) Stage.I = null; }

        static void Pool<T>(T template, List<T> list, int n) where T : Enemy
        {
            list.Add(template);
            template.gameObject.SetActive(false);
            for (int i = 1; i < n; i++)
            {
                var c = Instantiate(template, template.transform.parent);
                c.name = template.name + i;
                c.gameObject.SetActive(false);
                list.Add(c);
            }
        }

        public void Begin()
        {
            if (startInRoom) EnterRoomDirect(); else StartIntro();
        }

        void StartIntro()
        {
            phase = Phase.Intro;
            Unlock();
            tim.Init(RoomLayout.IntroSpawn);
            cameraRig?.Follow(true, true);   // cut, no blend: the first frame already shows Tim
        }

        void EnterRoomDirect()
        {
            tim.Init(RoomLayout.RoomSpawn);
            Lock(true);
            waveIndex = 0;
            if (autoWaves) StartWave(0); else phase = Phase.Manual;
        }

        public void OnTimDied() => Restart();
        public float SniffX(Enemy e, int i) => TruffleX(i);
        public void MarkLimits(float x0, float x1, out float lo, out float hi) { lo = RoomLayout.RoomMinX; hi = RoomLayout.RoomMaxX; }
        public float TruffleX(int i) => RoomLayout.Truffles[i % RoomLayout.Truffles.Length];

        // ------------------------------------------------------------------ gate
        void Lock(bool instant)
        {
            if (Locked) return;
            Locked = true;
            _gateSolid = Arena.I.Add(RoomLayout.Gate, false, false, "gate");
            if (gateVisual) gateVisual.gameObject.SetActive(true);
            cameraRig?.Follow(false, instant);
            if (!instant)
            {
                Sfx.I?.Play("gate_close", 0.9f);
                Fx.I?.Shake(0.2f, Vector2.down);
                Fx.I?.Spawn("vfx_dust", new Vector2(RoomLayout.Gate.center.x, 0f), 0, 1.3f, 1, 18);
            }
            if (CombatLog.Enabled) CombatLog.Add("room", "locked");
        }

        void Unlock()
        {
            Locked = false;
            if (_gateSolid != null) { Arena.I.Remove(_gateSolid); _gateSolid = null; }
            if (gateVisual) gateVisual.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ waves
        public void StartWave(int i)
        {
            if (room == null || room.waves.Count == 0) return;
            waveIndex = i % room.waves.Count;
            phase = Phase.Fight; _phaseT = 0f;
            var w = room.waves[waveIndex];
            // a wave without a scratch earns a harder one: the next wave brings an elite, a longer streak brings two and no waiting
            CleanStreak = tim.HurtCount == _hurtMark && _wavesThisLife > 0 ? CleanStreak + 1 : 0;
            _hurtMark = tim.HurtCount; _wavesThisLife++;
            _elites = earnElites ? Mathf.Min(CleanStreak, 2 + Mathf.Min(cycle, 1)) : 0;
            _arriving.Clear(); _late.Clear(); _lateT = 0f;
            foreach (var s in w.spawns) if (s.late && (cycle == 0 || CleanStreak < 3)) _late.Add(s);   // all at once only for someone on the second lap
            Announce(w.spawns.FindAll(s => !_late.Contains(s)));
            Sfx.I?.Play("wave_start", 0.6f);
            WaveStarted?.Invoke(waveIndex);
            if (CombatLog.Enabled) CombatLog.Add("room", "wave " + waveIndex + " " + w.name);
        }

        /// <summary>Waves in a row without damage. It only ever makes the room harder for someone who is already winning; one hit resets it.</summary>
        public int CleanStreak { get; private set; }
        public bool earnElites = true;
        int _hurtMark, _wavesThisLife, _elites;
        readonly List<SpawnEntry> _late = new();
        float _lateT;
        const float LateAfter = 8f;

        void Announce(List<SpawnEntry> group)
        {
            _arriveT = 0f; _puffT = 0f;
            foreach (var s in group)
            {
                bool elite = _elites > 0 && s.position.y < 0.5f;
                if (elite) { _elites--; Sfx.I?.Play("elite_in", 0.9f, 1f, 0f, x: s.position.x); }
                _arriving.Add((s.enemy, FreeSpot(s.position), s.facing, elite));
            }
        }

        void TickLate(float dt)
        {
            if (_late.Count == 0 || phase != Phase.Fight || _arriving.Count > 0) return;
            _lateT += dt;
            if (Combat.Enemies.Count == 0) _lateT = Mathf.Max(_lateT, LateAfter - 0.8f);   // a breath after the first group
            if (_lateT < LateAfter) return;
            var g = new List<SpawnEntry>(_late);
            _late.Clear();
            Announce(g);
        }

        // a wave announces itself: dust boils and rustles where each enemy is about to appear
        const float ArriveTime = 0.6f;
        readonly List<(EnemyData data, Vector2 pos, int facing, bool elite)> _arriving = new();
        float _arriveT, _puffT, _alertT;
        public bool WaveArriving => _arriving.Count > 0 || _late.Count > 0;

        void TickArrival(float dt)
        {
            // a locked room: whoever has not noticed Tim does so right after arriving, nobody waits for him to walk up
            if (_alertT > 0f && (_alertT -= dt) <= 0f) foreach (var e in Combat.Enemies) e.Alert();
            if (_arriving.Count == 0) return;
            _arriveT += dt; _puffT -= dt;
            if (_arriveT >= ArriveTime)
            {
                foreach (var a in _arriving) Spawn(a.data, a.pos, a.facing, a.elite);
                _arriving.Clear();
                _alertT = 0.6f;
                return;
            }
            if (_puffT > 0f) return;
            _puffT = 0.15f;
            foreach (var a in _arriving)
            {
                int side = _arriveT % 0.3f < 0.15f ? 1 : -1;
                Fx.I?.Spawn("vfx_dust", a.pos + new Vector2(side * 0.3f, 0f), 0, a.elite ? 1.7f : 1.1f, side, 18);
                if (_arriveT == 0f || _arriveT <= dt) Sfx.I?.Play("mole_dig", 0.45f, 0.8f, x: a.pos.x);
            }
        }

        /// <summary>Enemies (moles underground too) edge apart instead of merging into one sprite: each body keeps at least
        /// 70% of itself visible. Attacks, windups and hits are left alone.</summary>
        public static void SpreadEnemies(float dt)
        {
            var all = Combat.Enemies;
            // Tim does not stand inside a toad: nobody can tell which side of it he is on. Rolling through still works
            var tim = Combat.Player;
            if (tim && tim.Grounded && tim.state is Player.State.Move or Player.State.Attack or Player.State.Bong)
                foreach (var e in all)
                {
                    float d = tim.body.pos.x - e.body.pos.x, min = e.body.size.x * 0.5f + 0.15f;
                    if (e.data.weight != Weight.Heavy || e.dead || !e.body.grounded || Mathf.Abs(d) >= min || Mathf.Abs(tim.body.pos.y - e.body.pos.y) > 0.5f) continue;
                    Arena.I.Move(tim.body, new Vector2((d >= 0f ? 1f : -1f) * Mathf.Min(3f * dt, min - Mathf.Abs(d)), 0f));
                }
            for (int i = 0; i < all.Count; i++)
            for (int j = i + 1; j < all.Count; j++)
            {
                Enemy a = all[i], b = all[j];
                if (!a.CanBeNudged || !b.CanBeNudged || Mathf.Abs(a.body.pos.y - b.body.pos.y) > 0.5f) continue;
                float dx = b.body.pos.x - a.body.pos.x;
                if (Mathf.Abs(dx) >= (a.body.size.x + b.body.size.x) * 0.35f) continue;
                float push = (dx >= 0f ? 1f : -1f) * 1.5f * dt;
                Arena.I.Move(a.body, new Vector2(-push, 0f));
                Arena.I.Move(b.body, new Vector2(push, 0f));
            }
        }

        /// <summary>A wave never appears on top of Tim (3 units) and two enemies never share a spot (1.4 units):
        /// the nearest free place on the floor, on either side.</summary>
        Vector2 FreeSpot(Vector2 pos)
        {
            if (pos.y > 0.5f) return pos;
            for (float d = 0f; d <= 12f; d += 0.5f)
                for (int side = 1; side >= -1; side -= 2)
                {
                    float x = pos.x + side * d;
                    if (d > 0f && (x < -10f || x > 6.5f) || Mathf.Abs(x - tim.body.pos.x) < 3f) continue;   // the stone ledge starts at 7.4
                    bool taken = false;
                    foreach (var o in _arriving) if (o.pos.y < 0.5f && Mathf.Abs(o.pos.x - x) < 1.4f) taken = true;
                    if (!taken) return new Vector2(x, pos.y);
                }
            return pos;
        }

        public Enemy Spawn(EnemyData data, Vector2 pos, int facing = -1, bool elite = false)
        {
            Enemy e = data.id switch
            {
                "truffle-slime" => Take(_slimes),
                "spore-toad" => Take(_toads),
                "moss-mole" => Take(_moles),
                _ => null
            };
            if (!e) { Debug.LogError("[Room] no pooled enemy for " + data.id); return null; }
            e.data = data;
            e.zone = new Rect(RoomLayout.RoomMinX, -1f, RoomLayout.RoomMaxX - RoomLayout.RoomMinX, 16f);
            e.gameObject.SetActive(true);
            e.facing = facing; e.elite = elite;
            e.Init(pos);
            if (elite && CombatLog.Enabled) CombatLog.Add(data.id, "elite");
            e.facing = facing;
            e.fx.Squash(1.4f, 0.6f);
            Fx.I?.Spawn("vfx_dust", pos + new Vector2(-0.4f, 0), 0, 1f, -1, 18);
            Fx.I?.Spawn("vfx_dust", pos + new Vector2(0.4f, 0), 0, 1f, 1, 18);
            Sfx.I?.Play("spawn", 0.5f, x: pos.x);
            return e;
        }

        static T Take<T>(List<T> list) where T : Enemy
        {
            foreach (var e in list) if (!e.gameObject.activeSelf) return e;
            return null;
        }

        public void OnEnemyKilled(Enemy e)
        {
            foreach (var o in Combat.Enemies) o.Alert();   // the pop wakes the rest of the room
            if (phase != Phase.Fight) return;
            if (Combat.Enemies.Count == 0 && !WaveArriving)
            {
                // last enemy of the wave: a short slow-mo on top of the hit-stop
                TimeManager.I?.SlowMo(FeelSettings.I.lastEnemySlowScale, FeelSettings.I.lastEnemySlowTime);
                Sfx.I?.Play("wave_clear", 0.8f);
                phase = Phase.Break; _phaseT = 0f; _pickupClearT = -1f;
                WaveCleared?.Invoke(waveIndex);
                if (CombatLog.Enabled) CombatLog.Add("room", "wave_cleared " + waveIndex);
            }
        }

        public void Tick(float dt)
        {
            _phaseT += dt;
            TickArrival(dt);
            TickLate(dt);
            SpreadEnemies(dt);
            switch (phase)
            {
                case Phase.Intro:
                    if (tim.body.pos.x > RoomLayout.LockX || tim.body.pos.x > RoomLayout.RoomMinX + 0.2f && tim.body.pos.y > 1f) { Lock(false); if (autoWaves) StartWave(0); else phase = Phase.Manual; }
                    break;
                case Phase.Break:
                    if (Provision.ActiveCount == 0 && _pickupClearT < 0f) _pickupClearT = _phaseT;
                    bool ready = _phaseT >= FeelSettings.I.waveBreak || (_pickupClearT >= 0f && _phaseT - _pickupClearT >= FeelSettings.I.waveBreakAfterPickup && _phaseT >= 0.8f);
                    if (ready && autoWaves)
                    {
                        int next = waveIndex + 1;
                        if (next >= room.waves.Count) { cycle++; next = 0; }
                        StartWave(next);
                    }
                    break;
            }
            if (_restartQueued)
            {
                _restartT += GameTime.Unscaled;
                if (_restartT >= 0.25f) DoRestart();
            }
        }

        // ------------------------------------------------------------------ restart
        /// <summary>Quick room restart after Tim's death: no stats screen, a short fade, the room again.</summary>
        public void Restart()
        {
            if (_restartQueued) return;
            _restartQueued = true; _restartT = 0f;
            phase = Phase.Restarting;
            fader?.FadeOut(0.25f);
        }

        void DoRestart()
        {
            _restartQueued = false;
            Restarts++;
            ClearRoom();
            tim.Init(RoomLayout.RoomSpawn);
            Lock(true);
            fader?.FadeIn(0.3f);
            Sfx.I?.Play("restart", 0.7f);
            if (autoWaves) StartWave(0); else phase = Phase.Manual;
            if (CombatLog.Enabled) CombatLog.Add("room", "restart");
        }

        public void ClearRoom()
        {
            for (int i = Combat.Ticking.Count - 1; i >= 0; i--) Combat.Ticking[i].ForceRemove();
            Combat.Enemies.Clear(); Combat.Ticking.Clear(); _arriving.Clear(); _late.Clear(); _alertT = 0f;
            CleanStreak = 0; _wavesThisLife = 0;
            Fx.I?.ClearAll();
            Telegraphs.I?.ClearAll();
            Provision.ClearAll();
            Projectile.ClearAll();
            TimeManager.I?.ClearAll();
        }

        /// <summary>Bots and tests: stop the automatic waves and set up enemies by hand.</summary>
        public void ManualMode(Vector2 timPos)
        {
            autoWaves = false;
            ClearRoom();
            tim.Init(timPos);
            Lock(true);
            phase = Phase.Manual;
        }

        public void SetAutoWaves(int fromWave)
        {
            autoWaves = true;
            StartWave(fromWave);
        }
    }
}
