using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>A pooled projectile: the mole's clod of earth (a lob, reflected back at its thrower by the Bong or a swing)
    /// and the test launcher's straight shot.</summary>
    public class Projectile
    {
        static readonly Stack<Projectile> Free = new();
        public static readonly List<Projectile> Active = new();
        public static Sprite sprite;
        public static Material material;
        public static Transform root;
        public static int Reflected;

        GameObject _go;
        SpriteRenderer _sr;
        public Vector2 pos, vel;
        public Team team;
        float _life;
        public AttackData attack;
        public float gravity;
        public Enemy thrower;
        public static Sprite clodSprite;

        bool _honey;
        /// <summary>A gob of honey: an arc like the clod's, but where it lands the floor is sticky.</summary>
        public static Projectile Honey(Vector2 at, Vector2 velocity, float gravity, AttackData atk, Enemy thrower)
        {
            var p = Lob(at, velocity, gravity, atk, thrower);
            p._honey = true;
            var s = Content.Spr("honey_gob"); if (s) p._sr.sprite = s;
            return p;
        }

        /// <summary>A lobbed clod: earth with the danger outline, not a magenta blob.</summary>
        public static Projectile Lob(Vector2 at, Vector2 velocity, float gravity, AttackData atk, Enemy thrower)
        {
            var p = Fire(at, velocity, atk);
            p.gravity = gravity; p.thrower = thrower;
            p._sr.sprite = clodSprite ? clodSprite : sprite;
            p._sr.color = Color.white;
            p._go.transform.localScale = Vector3.one * 1.5f;
            p.Outline(1f, 18f);      // feel round 1: the thin outline of a spit falling from above was lost against the dark wall
            return p;
        }

        DangerShape _mark;
        /// <summary>A stripe on the ground where the lob will land, for as long as it flies.</summary>
        public void Mark(Vector2 to)
        {
            var s = Arena.I.SurfaceBelow(to.x, to.y + 0.1f); float top = s != null ? s.Top : to.y;
            _mark = Telegraphs.I?.Stripe(to.x - 0.7f, to.x + 0.7f, top, s);
            // the stripe fills as the thing flies, so it says when it lands, not only where
            _markT = 0f; _markTotal = gravity > 0f ? (vel.y + Mathf.Sqrt(Mathf.Max(0f, vel.y * vel.y + 2f * gravity * (pos.y - top)))) / gravity : 1f;
            if (_mark != null) Telegraphs.I.Pulse(_mark, 0f);
        }
        float _markT, _markTotal = 1f;
        void Unmark() { if (_mark != null) Telegraphs.I?.Release(_mark); _mark = null; }

        System.Action<Vector2> _landed;
        /// <summary>Another look and another end for a lobbed thing: an egg cracks, a gob of fire flares up.</summary>
        public void Dress(Sprite look, float scale, System.Action<Vector2> landed) { if (look) { _sr.sprite = Content.Rim(look.name); Outline(1f, 0.075f * _sr.sprite.pixelsPerUnit); } _go.transform.localScale = Vector3.one * scale; _landed = landed; }

        static readonly int OutlineId = Shader.PropertyToID("_Outline"), WidthId = Shader.PropertyToID("_OutlineWidth");
        static MaterialPropertyBlock _mpb;
        void Outline(float v, float width = 10f)
        {
            _mpb ??= new MaterialPropertyBlock();
            _sr.GetPropertyBlock(_mpb);
            _mpb.SetFloat(OutlineId, v); _mpb.SetFloat(WidthId, width);
            _sr.SetPropertyBlock(_mpb);
        }

        public System.Action<Enemy> onHit;          // what else it does to the one it meets
        AttackData _blow; bool _pierces; readonly List<Enemy> _through = new();      // a bottle cap has a blow of its own
        float _damage = 15f;
        bool _mine;
        /// <summary>A shot of Tim's own (toast from the toaster, a bottle cap): the first enemy stops it.</summary>
        public static Projectile Shoot(Vector2 at, Vector2 velocity, float damage, Sprite look, float scale, AttackData blow = null, bool pierces = false)
        {
            var p = Fire(at, velocity, null); p._blow = blow; p._pierces = pierces; p._through.Clear();
            p.team = Team.Player; p._damage = damage; p._mine = true; p._life = 1.5f;
            if (look) p._sr.sprite = look;
            p._sr.color = Color.white;
            p._go.transform.localScale = Vector3.one * scale;
            p._go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
            return p;
        }

        public static Projectile Fire(Vector2 at, Vector2 velocity, AttackData atk)
        {
            var p = Free.Count > 0 ? Free.Pop() : Create();
            p.pos = at; p.vel = velocity; p.team = Team.Enemy; p._life = 4f; p.attack = atk; p.gravity = 0f; p.thrower = null; p._damage = 15f; p._mine = false; p._honey = false; p._landed = null; p._blow = null; p.onHit = null; p._pierces = false;
            p._sr.sprite = sprite; p._go.transform.localScale = Vector3.one * 0.34f; p.Outline(0f);
            p._go.SetActive(true);
            p._go.transform.position = at;
            p._sr.color = new Color(0.973f, 0.106f, 0.729f);   // test projectile = danger: magenta
            Active.Add(p);
            return p;
        }

        static Projectile Create()
        {
            var p = new Projectile();
            p._go = new GameObject("projectile");
            if (root) p._go.transform.SetParent(root, false);
            p._sr = p._go.AddComponent<SpriteRenderer>();
            p._sr.sprite = sprite; p._sr.sharedMaterial = material; p._sr.sortingOrder = 36;
            p._go.transform.localScale = Vector3.one * 0.34f;
            p._go.transform.rotation = Quaternion.Euler(0, 0, 45f);
            p._go.SetActive(false);
            return p;
        }

        Rect Box => new(pos.x - 0.2f, pos.y - 0.2f, 0.4f, 0.4f);

        public static void TickAll(float dt)
        {
            var tim = Combat.Player;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var p = Active[i];
                p.vel.y -= p.gravity * dt;
                p.pos += p.vel * dt;
                if (p.gravity > 0f) p._go.transform.Rotate(0f, 0f, 400f * dt);
                p._life -= dt;
                p._go.transform.position = p.pos;
                if (p._mark != null) { p._markT += dt; Telegraphs.I?.Pulse(p._mark, Mathf.Clamp01(p._markT / Mathf.Max(0.05f, p._markTotal))); }

                bool kill = p._life <= 0f || !Arena.I.bounds.Contains(p.pos) || (p._mine || p.gravity > 0f && p._life < 3.7f) && Arena.I.Blocked(p.pos);      // stone stops a thrown thing; only the mole's first hand's breadth is inside the floor
                // what Tim shoots knocks on cracked walls and jars like a blow of his hand
                if (kill && p._mine && p._blow && p._life > 0f && Arena.I.Blocked(p.pos)) Stage.I?.Struck(new Rect(p.pos.x - 0.6f, p.pos.y - 0.5f, 1.2f, 1f), p._blow, p.vel.x >= 0f ? 1 : -1);
                if (p.gravity > 0f && p.vel.y < 0f)
                {
                    var under = Arena.I.SurfaceBelow(p.pos.x, p.pos.y + 0.3f);
                    if (under != null && p.pos.y <= under.Top + 0.1f) { kill = true; if (p._honey) { Patch.Put(Patch.Kind.Honey, new Vector2(p.pos.x, under.Top), 2.4f, 5f); Sfx.I?.Play("slime_land", 0.7f, 0.8f, x: p.pos.x); } else if (p._landed != null) p._landed(new Vector2(p.pos.x, under.Top)); else Fx.I?.Spawn("vfx_dirt", new Vector2(p.pos.x, under.Top), 0, 0.7f, 1, 17); }
                }
                // sent back at a mole under the floor: it is knocked out of the ground
                if (!kill && p.team == Team.Player && p.thrower is Mole m && m.Underground && (m.body.pos + new Vector2(0f, 0.3f) - p.pos).sqrMagnitude < 0.6f)
                {
                    m.Unearth();
                    m.TakeHit(new HitInfo { team = Team.Player, damage = 15f, point = p.pos, dir = Mathf.Sign(p.vel.x), knockDistance = 0.3f, knockTime = 0.15f, stun = 1.2f, stunsHeavy = true, power = 2, hitstopFrames = 5, source = p });
                    TimeManager.I?.HitStop(5);
                    Sfx.I?.Play("body_thud", 0.9f, x: p.pos.x);
                    kill = true;
                }
                if (!kill && p.team == Team.Enemy && tim && p.Box.Overlaps(tim.Hurtbox))
                {
                    var info = new HitInfo
                    {
                        team = Team.Enemy, damage = p.attack ? p.attack.damage : 10f, point = p.pos, dir = Mathf.Sign(p.vel.x),
                        knockDistance = 0.5f, knockTime = 0.15f, blockable = true, source = p, attack = p.attack
                    };
                    var r = tim.TakeHit(info);
                    if (r == HitResult.Blocked) { p.Reflect(tim.facing); }
                    else if (r != HitResult.Ignored) kill = true;
                }
                if (!kill && p.team == Team.Player)
                {
                    foreach (var e in Combat.Enemies)
                    {
                        if (!e.Targetable || p._through.Contains(e) || !p.Box.Overlaps(e.Hurtbox)) continue;
                        if (p._blow)
                        {
                            var b = p._blow; int d = p.vel.x >= 0f ? 1 : -1;
                            var hit = e.TakeHit(new HitInfo { team = Team.Player, damage = p._damage, point = p.pos, dir = d, knockDistance = b.knockDistance, knockTime = b.knockTime, stun = b.stun, stunsHeavy = b.stunsHeavy, power = b.power, hitstopFrames = b.hitstopFrames, bowls = b.bowls, source = p, attack = b });
                            if (hit != HitResult.Ignored) { Combat.PlayerHitFeedback(b, e, hit, p.pos, d); DishEffects.SwingHit(tim, b, e, hit); if (!e.dead) p.onHit?.Invoke(e); }
                            if (p._pierces) p._through.Add(e); else kill = true;
                            break;
                        }
                        var info = new HitInfo { team = Team.Player, damage = p._damage, point = p.pos, dir = Mathf.Sign(p.vel.x), knockDistance = p._mine ? 0.35f : 0.6f, knockTime = 0.15f, stun = 0.3f, hitstopFrames = p._mine ? 2 : 4, source = p };
                        e.TakeHit(info); if (!e.dead) p.onHit?.Invoke(e);
                        if (p._mine) { Fx.I?.Spawn("vfx_impact", p.pos, 0f, 0.45f, 1, 45); Sfx.I?.Play("body_thud", 0.5f, 1.2f, x: p.pos.x); }
                        kill = true;
                        break;
                    }
                }
                if (kill) { Active.RemoveAt(i); p.Unmark(); p._go.SetActive(false); Free.Push(p); }
            }
        }

        void Reflect(int dir)
        {
            team = Team.Player;
            if (thrower && !thrower.dead) { gravity = 0f; vel = (thrower.body.pos + new Vector2(0f, 0.3f) - pos).normalized * 15f; Outline(0f); }
            else vel = new Vector2(Mathf.Abs(vel.x) * 1.4f * dir, Mathf.Abs(vel.x) * 0.15f);
            _sr.color = new Color(1f, 0.96f, 0.88f);
            if (DishEffects.Has("jubilee_cake")) onHit += o => o.status.Caramelize(4f);      // the jubilee cake: what the Bong sends back comes glazed
            Reflected++;
            Sfx.I?.Play("reflect", 0.9f);
            if (CombatLog.Enabled) CombatLog.Add("projectile", "reflected");
        }

        /// <summary>A pan swing can bat an incoming projectile back too.</summary>
        public static void HitByPlayer(Rect hb, int dir)
        {
            for (int i = 0; i < Active.Count; i++)
                if (Active[i].team == Team.Enemy && hb.Overlaps(Active[i].Box)) Active[i].Reflect(dir);
        }

        public static void ClearAll()
        {
            for (int i = Active.Count - 1; i >= 0; i--) { Active[i].Unmark(); Active[i]._go.SetActive(false); Free.Push(Active[i]); }
            Active.Clear();
        }

        /// <summary>Caught by something on the way (a bun under rusks): gone at the next step.</summary>
        public void Absorb() => _life = 0f;
        public static void ResetStatics() { Free.Clear(); Active.Clear(); Reflected = 0; }
    }
}
