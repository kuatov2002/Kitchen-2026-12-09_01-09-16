using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.LowLevel;

namespace Kitchen
{
    /// <summary>A bot's hands in a fight, anywhere (sandbox, a biome, a boss): reads what a person reads — the magenta shapes,
    /// the outlined wind-ups, the flying things — no sooner than its reaction time, sometimes misses one, and presses the
    /// virtual pad. It counts nothing and judges nothing: the numbers are the game's.</summary>
    public class Pilot
    {
        public enum Kind { Masher, Reader, Master, Cautious }

        public class Profile
        {
            public Kind kind;
            public float reaction = 0.25f, jitter = 0.05f;   // seconds from the first sight of a threat to the hands
            public float miss = 0.15f;                       // share of threats it does not answer at all
            public bool defends = true, snacks = true, gadgets = true, specials = true;
            public float snackBelow = 0.45f;                 // share of max health
            public float keep;                               // cautious: the distance it keeps until the foe is open

            public static Profile Of(string name) => name switch
            {
                "masher" => new Profile { kind = Kind.Masher, defends = false, snacks = false, gadgets = false, specials = false, miss = 1f },
                "master" => new Profile { kind = Kind.Master, reaction = 0.14f, jitter = 0.02f, miss = 0.02f, snackBelow = 0.4f },      // knows the patterns: close to the frame of the tell
                "cautious" => new Profile { kind = Kind.Cautious, reaction = 0.25f, miss = 0.12f, keep = 3.2f, snackBelow = 0.55f },
                _ => new Profile { kind = Kind.Reader, reaction = 0.3f, jitter = 0.08f, miss = 0.2f },      // reads the tells, but a human beat late and one in five missed
            };
        }

        public readonly Profile p;
        readonly VirtualPad _pad;
        readonly System.Random _rng;
        Player Tim => Combat.Player;

        public Enemy target;               // the bot's own choice, or a goal set from outside (the run bot)
        public int rolls, misses, presses;
        readonly Dictionary<object, (float seen, bool answer)> _threats = new();
        readonly Dictionary<object, float> _rolledFor = new();      // one roll answers one threat: a stripe lying the whole charge is not a new one every half second
        object _threatKey;
        readonly Dictionary<GamepadButton, int> _release = new();
        float _nextSwing, _nextGadget, _nextSpecial, _rolledAt = -9f, _waitFrom;
        int _gadgetSlot, _frame;
        Vector2 _stick;

        public Pilot(VirtualPad pad, Profile profile, int seed) { _pad = pad; p = profile; _rng = new System.Random(seed); }

        float Rand => (float)_rng.NextDouble();
        float Now => GameTime.Now;

        void Press(GamepadButton b, int frames = 2) { _pad.Set(b, true); _release[b] = _frame + frames; presses++; }
        void Stick(float x, float y = 0f) => _stick = new Vector2(x, y);

        /// <summary>One frame of hands. Returns false when there is no one to fight.</summary>
        public bool Tick()
        {
            _frame++;
            var done = new List<GamepadButton>();
            foreach (var kv in _release) if (kv.Value <= _frame) done.Add(kv.Key);
            foreach (var b in done) { _pad.Set(b, false); _release.Remove(b); }
            var tim = Tim;
            if (!tim || tim.state == Player.State.Dead || Modal.Any) { _pad.Stick = Vector2.zero; return true; }
            bool any = Pick();
            Decide(tim);
            _pad.Stick = _stick;
            return any;
        }

        public void Release() { foreach (var b in _release.Keys) _pad.Set(b, false); _release.Clear(); _pad.Stick = Vector2.zero; }

        bool Pick()
        {
            if (target && !target.dead && target.Targetable && Combat.Enemies.Contains(target)) return true;
            target = null; float bd = 999f; var tim = Tim;
            foreach (var e in Combat.Enemies)
            {
                if (e.dead || !e.Targetable || e.asleep) continue;
                float d = Mathf.Abs(e.Center.x - tim.body.pos.x) + Mathf.Abs(e.body.pos.y - tim.body.pos.y) * 1.5f - (e.Stunned ? 3f : 0f);
                if (d < bd) { bd = d; target = e; }
            }
            return target;
        }

        // ------------------------------------------------------------------ reading danger
        /// <summary>The soonest threat to Tim that the bot has seen long enough to act on: seconds left and where to roll.</summary>
        bool Threat(Player tim, out float lead, out int rollDir)
        {
            lead = 99f; rollDir = tim.facing;
            var hurt = tim.Hurtbox; var near = new Rect(hurt.x - 0.35f, hurt.y - 0.3f, hurt.width + 0.7f, hurt.height + 0.5f);
            bool found = false; float t = 99f; object key = null; float srcX = tim.body.pos.x;
            float soonest = 99f; Enemy soonestE = null;
            foreach (var e in Combat.Enemies)
            {
                if (e.dead || !e.InWindup) continue;
                float end = e.WindupEndsAt - Now;
                float dx = tim.body.pos.x - e.body.pos.x, dy = tim.body.pos.y - e.body.pos.y;
                if (end < soonest && Mathf.Abs(dx) < 8f && Mathf.Abs(dy) < 4f) { soonest = end; soonestE = e; }
                // a body wind-up close by: the outlined part will reach Tim
                if (Mathf.Abs(dx) < (e.IsBoss ? 4.5f : 3.2f) && Mathf.Abs(dy) < 2f && end < t) { t = end; key = (e, e.LastWindupStart); srcX = e.body.pos.x; found = true; }
            }
            var tg = Telegraphs.I;
            if (tg != null)
                foreach (var d in tg.active)
                {
                    if (!d.active || !d.rect.Overlaps(near)) continue;
                    float end = soonestE ? soonest : (1f - d.progress) * 0.8f;
                    if (end < t) { t = end; key = soonestE ? (soonestE, soonestE.LastWindupStart) : d; srcX = soonestE ? soonestE.body.pos.x : d.rect.center.x; found = true; }
                }
            // a bubble drifting at Tim: one swing pops it, a roll goes through it
            if (Bubble.Nearest(tim.Center, out var bp, out var bv) && (bp - tim.Center).magnitude < 1.3f)
            { float end = Mathf.Max(0.05f, ((bp - tim.Center).magnitude - 0.5f) / Mathf.Max(0.5f, bv.magnitude)); if (end < t) { t = end; key = "bubble" + Mathf.RoundToInt(bp.x * 3f); srcX = bp.x; found = true; } }
            foreach (var pr in Projectile.Active)
            {
                if (pr.team != Team.Enemy) continue;
                var rel = pr.pos - tim.Center;
                float closing = -Vector2.Dot(rel, pr.vel.normalized);
                if (rel.magnitude < 3f && closing > 0f) { float end = rel.magnitude / Mathf.Max(1f, pr.vel.magnitude); if (end < t) { t = end; key = pr; srcX = pr.pos.x; found = true; } }
            }
            if (!found) return false;
            if (!_threats.TryGetValue(key, out var th)) { th = (Now + p.reaction + (Rand * 2f - 1f) * p.jitter, Rand >= p.miss); _threats[key] = th; if (!th.answer) misses++; }
            if (_threats.Count > 64) _threats.Clear();
            if (!th.answer || Now < th.seen) return false;
            if (_rolledFor.TryGetValue(key, out float rolled) && Now - rolled < 1.2f) return false;
            _threatKey = key;
            lead = t;
            // away from the source, unless a wall is that way: then through it (the roll passes through bodies)
            rollDir = tim.body.pos.x >= srcX ? 1 : -1;
            if (Stage.I is Level lv && lv.Current != null)
            {
                var inner = lv.Current.inner;
                if (rollDir > 0 && tim.body.pos.x > inner.xMax - 2f || rollDir < 0 && tim.body.pos.x < inner.xMin + 2f) rollDir = -rollDir;
            }
            return true;
        }

        // ------------------------------------------------------------------ deciding
        void Decide(Player tim)
        {
            if (tim.state == Player.State.Roll || tim.state == Player.State.Snack || tim.state == Player.State.Hurt) { Stick(_stick.x * 0.5f); return; }
            // a wide mark under Tim (a shocked pool, a line along the whole floor): a roll is too short for it, he gets off it to the nearer end, jumping
            if (p.defends && p.kind != Kind.Masher && Threat(tim, out float far, out _) && far > 0.2f && Wide(tim, out float edge))
            { Stick(Mathf.Sign(edge - tim.body.pos.x)); if (tim.Grounded && Mathf.Abs(edge - tim.body.pos.x) < 2.5f) Press(GamepadButton.A, 12); return; }
            if (p.defends && Threat(tim, out float lead, out int dir) && lead <= 0.2f && Now - _rolledAt > 0.45f)
            {
                Stick(dir); Press(GamepadButton.RightTrigger); _rolledAt = Now; rolls++; if (_threatKey != null) _rolledFor[_threatKey] = Now; if (_rolledFor.Count > 64) _rolledFor.Clear(); return;
            }
            if (tim.Held) { Press(GamepadButton.X); return; }       // caught in a bubble: a swing gets him out
            // standing in fire on the floor: walk out of it to the nearer edge
            if (p.kind != Kind.Masher)
                foreach (var b in Blaze.All)
                    if (tim.body.pos.x > b.x0 - 0.3f && tim.body.pos.x < b.x1 + 0.3f && tim.body.pos.y >= b.top - 0.3f && tim.body.pos.y < b.top + b.height + 0.5f)
                    { Stick(tim.body.pos.x - b.x0 < b.x1 - tim.body.pos.x ? -1f : 1f); return; }
            if (p.kind != Kind.Masher && Bubble.Nearest(tim.Center, out var bub, out _) && Mathf.Abs(bub.x - tim.body.pos.x) < 1.7f && Mathf.Abs(bub.y - tim.Center.y) < 1.1f && Now >= _nextSwing)
            { Stick(Mathf.Sign(bub.x - tim.body.pos.x) * 0.4f); Press(GamepadButton.X); _nextSwing = Now + 0.2f; return; }
            float max = tim.MaxHp;
            if (p.snacks && tim.hp < max * p.snackBelow && tim.snacks > 0 && tim.Grounded && tim.state == Player.State.Move && Nearest(tim) > 3.5f && !Threat(tim, out _, out _))
            { Stick(0); Press(GamepadButton.LeftTrigger); return; }
            if (!target) { Stick(0); return; }
            // a wide body (a boss) is reached by its nearest edge, not its middle
            var hb = target.Hurtbox; float near = Mathf.Clamp(tim.body.pos.x, hb.xMin, hb.xMax);
            float dx = Mathf.Abs(near - tim.body.pos.x) < 0.01f ? target.Center.x - tim.body.pos.x : near - tim.body.pos.x + Mathf.Sign(near - tim.body.pos.x) * 0.3f;
            float dy = target.IsBoss ? Mathf.Clamp(tim.body.pos.y, hb.yMin, hb.yMax - 1f) - tim.body.pos.y : target.body.pos.y - tim.body.pos.y;
            // a weapon that shoots (the siphon) is fought from a few steps off, the way a person would
            bool shooter = tim.weapon != null && tim.weapon.id == "siphon";
            float reach = shooter ? 5f : 1.55f;
            if (p.gadgets && Now >= _nextGadget && Mathf.Abs(dx) < 6f && Mathf.Abs(dy) < 2.5f)
            { Stick(Mathf.Sign(dx) * 0.3f); Press(_gadgetSlot++ % 2 == 0 ? GamepadButton.LeftShoulder : GamepadButton.RightShoulder); _nextGadget = Now + 2.2f + Rand; return; }
            // cautious: wait outside the reach until the foe has spent its attack
            if (p.keep > 0f && !target.Stunned && !target.InPunish && Mathf.Abs(dx) < p.keep && Now - _waitFrom < 3f)
            { Stick(-Mathf.Sign(dx)); return; }
            if (target.Stunned || target.InPunish || Mathf.Abs(dx) >= p.keep) _waitFrom = Now;      // waited 3 s for an opening: goes in anyway
            if (p.kind != Kind.Masher && target.InWindup && target.FedUp && Mathf.Abs(dx) < 2.5f) { Stick(-Mathf.Sign(dx)); return; }
            if (dy > 1.2f && tim.Grounded && Mathf.Abs(dx) < 3f) { Stick(Mathf.Sign(dx)); Press(GamepadButton.A, 14); return; }
            if (dy < -1.4f && tim.Grounded && Mathf.Abs(dx) < 1.5f) { Stick(0, -1); Press(GamepadButton.A, 3); return; }
            if (Mathf.Abs(dx) > reach || Mathf.Abs(dy) > 1.3f) { Stick(Mathf.Sign(dx)); return; }
            Stick(Mathf.Sign(dx) * 0.4f);
            if (p.specials && Now >= _nextSpecial && tim.weapon != null && tim.weapon.id != "pan") { Press(GamepadButton.Y); _nextSpecial = Now + 3f + Rand * 2f; return; }
            if (Now >= _nextSwing)
            {
                Press(GamepadButton.X);
                _nextSwing = Now + (p.kind == Kind.Masher ? 0.1f : 0.17f + Rand * 0.08f);
            }
        }

        /// <summary>A mark under Tim wider than a roll carries him (4 units and more): where its nearer end is.</summary>
        static bool Wide(Player tim, out float edge)
        {
            edge = 0f; var tg = Telegraphs.I; if (tg == null) return false;
            var feet = new Rect(tim.body.pos.x - 0.3f, tim.body.pos.y - 0.5f, 0.6f, 1.2f);
            foreach (var d in tg.active)
            {
                if (!d.active || d.column || d.rect.width < 4f || !d.rect.Overlaps(feet)) continue;
                edge = tim.body.pos.x - d.rect.xMin < d.rect.xMax - tim.body.pos.x ? d.rect.xMin - 0.8f : d.rect.xMax + 0.8f;
                return true;
            }
            return false;
        }

        float Nearest(Player tim)
        {
            float bd = 999f;
            foreach (var e in Combat.Enemies) if (!e.dead && !e.asleep) bd = Mathf.Min(bd, Mathf.Abs(e.Center.x - tim.body.pos.x));
            return bd;
        }
    }
}
