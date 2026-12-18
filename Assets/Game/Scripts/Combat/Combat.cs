using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    public enum HitResult { Ignored, Hit, Blocked, Killed }

    public interface IHittable
    {
        Team Team { get; }
        Rect Hurtbox { get; }
        bool Targetable { get; }
        Vector2 Center { get; }
        HitResult TakeHit(in HitInfo hit);
    }

    /// <summary>Whoever runs the place Tim is in: the prototype's locked room, a biome, the tavern.</summary>
    public interface IStage
    {
        void Tick(float dt);
        void OnEnemyKilled(Enemy e);
        /// <summary>Called every frame once the death pose has been held.</summary>
        void OnTimDied();
        /// <summary>Where a wandering slime goes to sniff next.</summary>
        float SniffX(Enemy e, int i);
        /// <summary>How far a danger mark that starts between x0 and x1 may reach (the walls of the room).</summary>
        void MarkLimits(float x0, float x1, out float lo, out float hi);
        /// <summary>A swing or plop through the furniture: jars, cracked walls. True when something was struck.</summary>
        bool Struck(Rect hitbox, AttackData a, int dir) => false;
        /// <summary>The ladder of boards these feet are on or beside, or an empty rect.</summary>
        Rect Ladder(Vector2 feet, bool up = true) => default;
        /// <summary>To which side of the top of this ladder there is a floor: the wanted one if it will do.</summary>
        int FloorBeside(Rect ladder, int want) => want;
        /// <summary>The top of this ladder is an open hole in a floor: he hops out of it.</summary>
        bool OpenTop(Rect ladder) => false;
        /// <summary>Is the ground under these feet ice?</summary>
        bool Slippery(Vector2 feet) => false;
        /// <summary>B beside a campfire, a chest, a guest. True when the press was used, so it does not roll.</summary>
        bool Interact(Player p) => false;
        /// <summary>The way (-1, 1) to something to use a few steps from Tim while no beast is about, or 0: B pressed now is meant for it.</summary>
        int UseAhead(Player p) => 0;
        /// <summary>He has come up to the thing: it is in focus.</summary>
        bool Near(Player p) => false;
    }

    public static class Stage { public static IStage I; }

    /// <summary>Registry of combatants and the shared impact feedback (hit-stop, sparks, shake, rumble, sound).</summary>
    public static class Combat
    {
        public static readonly List<Enemy> Enemies = new();   // alive and hittable
        public static readonly List<Enemy> Ticking = new();   // active objects (alive + dying)
        public static Player Player;

        /// <summary>Enemies of the fight Tim is in: awake and on his screen.</summary>
        public static int Near
        {
            get
            {
                int n = 0;
                foreach (var e in Enemies) if (!e.dead && !e.asleep && (!Player || Mathf.Abs(e.body.pos.x - Player.body.pos.x) < 15f && Mathf.Abs(e.body.pos.y - Player.body.pos.y) < 9f)) n++;
                return n;
            }
        }

        /// <summary>Is anyone here who minds Tim: his own room and its doorways, not the neighbours behind a wall.</summary>
        public static bool Threat { get { foreach (var e in Enemies) if (!e.dead && !e.asleep && e.InReach && Mathf.Abs(e.body.pos.x - Player.body.pos.x) < 15f) return true; return false; } }

        /// <summary>Attack token: an enemy may start a windup only if its strike would not land within
        /// <paramref name="spacing"/> seconds of another enemy's pending strike, so mixed waves stay readable.</summary>
        /// <summary>A room Tim has just climbed into gives him a breath to look round.</summary>
        public static float QuietUntil = -99f;

        public static bool CanStartWindup(Enemy self, float windup, float spacing = 0.35f)
        {
            if (!self.IsBoss && GameTime.Now < QuietUntil && QuietUntil - GameTime.Now < 5f) return false;
            if (!self.IsBoss && self.TimAway) return false;       // he is in another room: nobody fights through a doorway
            if (!self.IsBoss && !OnScreen(self.Center)) return false;       // a blow from beyond the edge of the screen is nobody's fault but the game's
            // mercy (an assist): a hurt player gets the strikes one at a time
            if (GameSettings.Mercy && Player && FeelSettings.I && Player.hp < FeelSettings.I.mercyHp) spacing = Mathf.Max(spacing, FeelSettings.I.mercySpacing);
            float myStrike = GameTime.Now + windup;
            foreach (var e in Enemies)
            {
                if (e == self || e.dead) continue;
                float strike = e.InWindup ? e.WindupEndsAt : (e.stateName == "attack" ? GameTime.Now : -99f);
                if (strike > 0f && Mathf.Abs(strike - myStrike) < spacing) return false;
            }
            return true;
        }

        static bool OnScreen(Vector2 p)
        {
            var cam = Camera.main;
            if (!LevelCamera.I || !cam) return true;
            Vector2 c = cam.transform.position; float h = cam.orthographicSize, w = h * cam.aspect;
            return Mathf.Abs(p.x - c.x) < w - 0.4f && Mathf.Abs(p.y - c.y) < h - 0.2f;
        }

        /// <summary>Contact point: middle of the overlap, pushed toward the target centre.</summary>
        public static Vector2 ContactPoint(Rect hitbox, Rect hurt)
        {
            float x0 = Mathf.Max(hitbox.xMin, hurt.xMin), x1 = Mathf.Min(hitbox.xMax, hurt.xMax);
            float y0 = Mathf.Max(hitbox.yMin, hurt.yMin), y1 = Mathf.Min(hitbox.yMax, hurt.yMax);
            var mid = new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
            return Vector2.Lerp(mid, hurt.center, 0.15f);
        }

        /// <summary>Feedback for Tim hitting an enemy. Hit-stop by attack weight, kill adds a short extra pause.</summary>
        static int _frozenSwing = -1;
        public static void PlayerHitFeedback(AttackData atk, Enemy target, HitResult r, Vector2 point, int dir)
        {
            var feel = FeelSettings.I;
            int frames = atk.hitstopFrames;
            if (r == HitResult.Killed) frames += Near == 0 ? feel.killExtraHitstopFrames : feel.killExtraHitstopFramesBusy;
            if (r == HitResult.Killed && target && target.data.weight == Weight.Heavy) frames = Mathf.Max(frames, feel.heavyKillMinHitstopFrames);
            // one swing stops the world once: a second beast it reaches a few frames later gets its sparks and sound, not a second stop and buzz (feel round 5)
            int swing = Player && Player.state == Player.State.Attack ? Player.LastAttackStartFrame : -1;
            bool again = swing >= 0 && swing == _frozenSwing;
            if (!again) { TimeManager.I?.HitStop(frames); _frozenSwing = swing; }
            if (Fx.I)
            {
                float rot = (dir > 0 ? 0f : 180f) + Random.Range(-feel.sparkRotJitter, feel.sparkRotJitter);
                float sc = feel.sparkScale * (atk.stunsHeavy ? 1.3f : 1f) * (r == HitResult.Killed ? 1.15f : 1f)
                           * (1f + Random.Range(-feel.sparkScaleJitter, feel.sparkScaleJitter));
                // a hit that changes nothing must not look like one that does: a grey puff flung back at Tim instead of the golden burst
                bool bounced = r == HitResult.Hit && target && target.Bounced;
                if (bounced) Fx.I.Spawn("vfx_dust", point + new Vector2(-dir * 0.15f, 0f), 0f, 1f, -dir, 45);
                var spark = bounced ? null : Fx.I.Spawn("vfx_impact", point, rot, sc, Random.value < 0.5f ? 1 : -1, 45);
                if (spark != null) spark.unscaled = true;   // the burst plays through the hit-stop freeze
                bool heavyTarget = target && target.data.weight == Weight.Heavy;
                Fx.I.Shake(atk.shake * (r == HitResult.Killed ? 1.3f : 1f) * (heavyTarget ? 1.15f : 1f), new Vector2(dir * 0.8f, -0.2f) * (bounced ? 0.3f : 1f));
                if (!bounced && !again) Fx.I.Rumble(atk.rumbleLow, atk.rumbleHigh, atk.rumbleTime);
                else Fx.I.Rumble(0.08f, 0.3f, 0.05f);      // armour: a short dry buzz, so the blow reads as landed on something (feel round 3)
            }
            if (Sfx.I)
            {
                Sfx.I.Play(atk.hitSfx, (target && target.Bounced && r == HitResult.Hit ? 0.4f : 0.95f) * Sfx.I.DuckMult, 1f, -1f, 1.35f);
                if (atk.stunsHeavy && !(target && target.Bounced) || r == HitResult.Killed) Sfx.I.Play("sub_thud", 0.9f);
                Sfx.I.Play(target && target.data.weight == Weight.Heavy ? "body_thud_heavy" : atk.bodySfx, 0.85f);
            }
            if (CombatLog.Enabled) CombatLog.Add("hit", $"{atk.name}->{(target ? target.data.id : "?")} hitstop={frames} result={r}");
        }
    }

    /// <summary>Lightweight event log for time maps, measurements and tests. Disabled unless a bot or test enables it.</summary>
    public static class CombatLog
    {
        public struct Entry { public float game, real; public int frame; public string type, detail; }
        public static bool Enabled;
        public static readonly List<Entry> Entries = new(4096);
        public static float RealStart;
        public static event System.Action<Entry> Added;

        public static void Add(string type, string detail = null)
        {
            if (!Enabled) return;
            var e = new Entry { game = GameTime.Now, real = GameTime.RealNow - RealStart, frame = Time.frameCount, type = type, detail = detail };
            Entries.Add(e);
            Added?.Invoke(e);
        }

        public static void Begin() { Entries.Clear(); RealStart = GameTime.RealNow; Enabled = true; }
    }
}
