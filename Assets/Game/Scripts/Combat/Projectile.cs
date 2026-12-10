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

        /// <summary>A lobbed clod: earth with the danger outline, not a magenta blob.</summary>
        public static Projectile Lob(Vector2 at, Vector2 velocity, float gravity, AttackData atk, Enemy thrower)
        {
            var p = Fire(at, velocity, atk);
            p.gravity = gravity; p.thrower = thrower;
            p._sr.sprite = clodSprite ? clodSprite : sprite;
            p._sr.color = Color.white;
            p._go.transform.localScale = Vector3.one * 1.5f;
            p.Outline(1f);
            return p;
        }

        static readonly int OutlineId = Shader.PropertyToID("_Outline"), WidthId = Shader.PropertyToID("_OutlineWidth");
        static MaterialPropertyBlock _mpb;
        void Outline(float v)
        {
            _mpb ??= new MaterialPropertyBlock();
            _sr.GetPropertyBlock(_mpb);
            _mpb.SetFloat(OutlineId, v); _mpb.SetFloat(WidthId, 10f);
            _sr.SetPropertyBlock(_mpb);
        }

        public static Projectile Fire(Vector2 at, Vector2 velocity, AttackData atk)
        {
            var p = Free.Count > 0 ? Free.Pop() : Create();
            p.pos = at; p.vel = velocity; p.team = Team.Enemy; p._life = 4f; p.attack = atk; p.gravity = 0f; p.thrower = null;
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

                bool kill = p._life <= 0f || !Arena.I.bounds.Contains(p.pos);
                if (p.gravity > 0f && p.vel.y < 0f)
                {
                    var under = Arena.I.SurfaceBelow(p.pos.x, p.pos.y + 0.3f);
                    if (under != null && p.pos.y <= under.Top + 0.1f) { kill = true; Fx.I?.Spawn("vfx_dirt", new Vector2(p.pos.x, under.Top), 0, 0.7f, 1, 17); }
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
                        if (!e.Targetable || !p.Box.Overlaps(e.Hurtbox)) continue;
                        var info = new HitInfo { team = Team.Player, damage = 15f, point = p.pos, dir = Mathf.Sign(p.vel.x), knockDistance = 0.6f, knockTime = 0.15f, stun = 0.3f, hitstopFrames = 4, source = p };
                        e.TakeHit(info);
                        kill = true;
                        break;
                    }
                }
                if (kill) { Active.RemoveAt(i); p._go.SetActive(false); Free.Push(p); }
            }
        }

        void Reflect(int dir)
        {
            team = Team.Player;
            if (thrower && !thrower.dead) { gravity = 0f; vel = (thrower.body.pos + new Vector2(0f, 0.3f) - pos).normalized * 15f; Outline(0f); }
            else vel = new Vector2(Mathf.Abs(vel.x) * 1.4f * dir, Mathf.Abs(vel.x) * 0.15f);
            _sr.color = new Color(1f, 0.96f, 0.88f);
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
            for (int i = Active.Count - 1; i >= 0; i--) { Active[i]._go.SetActive(false); Free.Push(Active[i]); }
            Active.Clear();
        }

        public static void ResetStatics() { Free.Clear(); Active.Clear(); Reflected = 0; }
    }
}
