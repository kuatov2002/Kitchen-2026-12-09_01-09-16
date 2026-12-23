using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Something that flies out, turns and comes back to Tim's hand: the thrown cleaver, the whisk. It stops at stone,
    /// cuts shots on its way, and on the way back drags light enemies along.</summary>
    public class Boomerang
    {
        static readonly List<Boomerang> Active = new();
        static readonly Stack<Boomerang> Free = new();
        public static Transform root; public static Material material;

        GameObject _go; SpriteRenderer _sr;
        AttackData _atk; float _reach, _half, _t, _again, _x0; int _dir, _left; bool _back, _bats; Vector2 _pos; Action _caught;
        readonly Dictionary<Enemy, float> _touched = new();

        /// <param name="touches">how many blows in all; <paramref name="again"/> seconds between two on the same body</param>
        public static void Throw(Vector2 from, int dir, float reach, float time, AttackData atk, Sprite look, float scale, int touches, float again, bool bats, Action caught = null)
        {
            var b = Free.Count > 0 ? Free.Pop() : new Boomerang();
            if (!b._go)
            {
                b._go = new GameObject("boomerang"); if (root) b._go.transform.SetParent(root, false);
                b._sr = b._go.AddComponent<SpriteRenderer>(); b._sr.sharedMaterial = material; b._sr.sortingOrder = 37;
            }
            b._sr.sprite = look; b._go.transform.localScale = new Vector3(dir * scale, scale, 1f);
            b._atk = atk; b._reach = reach; b._half = time * 0.5f; b._again = again; b._dir = dir; b._left = touches; b._bats = bats; b._caught = caught;
            b._ground = false; b._t = 0f; b._back = false; b._pos = from; b._x0 = from.x; b._touched.Clear();
            b._go.transform.position = from; b._go.SetActive(true);
            Active.Add(b);
        }

        bool _ground;
        /// <summary>The rolling pin: along the floor until a wall, an edge or its reach, then back to the hand.</summary>
        public static void Roll(Vector2 from, int dir, float reach, AttackData atk, Sprite look, Action caught)
        {
            Throw(from + new Vector2(0f, 0.3f), dir, reach, reach / 6.5f, atk, look, 1f, 99, 0.6f, false, caught); Active[^1]._ground = true;
        }

        public static void TickAll(float dt)
        {
            if (dt <= 0f) return;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                if (i >= Active.Count) continue;
                var b = Active[i];
                if (b.Tick(dt)) continue;
                b._go.SetActive(false); Active.RemoveAt(i); Free.Push(b);
                b._caught?.Invoke();
            }
        }

        bool Tick(float dt)
        {
            var tim = Combat.Player;
            _t += dt;
            if (!_back)
            {
                float k = Mathf.Clamp01(_t / _half), x = _x0 + _dir * _reach * (1f - (1f - k) * (1f - k));      // fast out, slow at the turn
                if (Arena.I.Blocked(new Vector2(x + _dir * 0.3f, _pos.y))) { Fx.I?.Spawn("vfx_impact", _pos, 0f, 0.5f, 1, 45); Sfx.I?.Play("armor_clank", 0.4f, 1.4f, x: _pos.x); k = 1f; } else _pos.x = x;
                if (_ground && !_back) { var s = Arena.I.SurfaceBelow(_pos.x, _pos.y + 0.1f); if (s == null || s.Top < _pos.y - 1f) k = 1f; else _pos.y = s.Top + 0.3f; if ((int)(_t * 14f) != (int)((_t - dt) * 14f)) Fx.I?.Spawn("vfx_dust", _pos - new Vector2(0f, 0.3f), 0f, 0.6f, -_dir, 18); }
                if (k >= 1f) { _back = true; _t = 0f; _touched.Clear(); }
            }
            else
            {
                // homes on the hand wherever Tim has gone; through walls too, so it is never lost
                var hand = tim.Center; float left = Mathf.Max(dt, _half - _t);
                _pos = Vector2.MoveTowards(_pos, hand, Mathf.Max(Vector2.Distance(_pos, hand) / left, 14f) * dt);
                if ((hand - _pos).sqrMagnitude < 0.3f) return false;
            }
            _go.transform.position = _pos;
            _go.transform.Rotate(0f, 0f, -_dir * 1500f * dt);
            var box = new Rect(_pos.x - 0.55f, _pos.y - 0.45f, 1.1f, 0.9f);
            if (_bats) Projectile.HitByPlayer(box, _dir);
            Bubble.Struck(box);
            Stage.I?.Struck(box, _atk, _back ? -_dir : _dir);
            for (int i = Combat.Enemies.Count - 1; i >= 0; i--)
            {
                if (i >= Combat.Enemies.Count) continue;
                var e = Combat.Enemies[i];
                if (_left <= 0 || e.dead || !e.Targetable || !box.Overlaps(e.Hurtbox) || _touched.TryGetValue(e, out float at) && GameTime.Now - at < _again) continue;
                _touched[e] = GameTime.Now; _left--;
                int d = _back ? (tim.body.pos.x >= e.body.pos.x ? 1 : -1) : _dir;
                var r = e.TakeHit(new HitInfo { team = Team.Player, damage = _atk.damage, point = Combat.ContactPoint(box, e.Hurtbox), dir = d, knockDistance = _back ? _atk.knockDistance * 2f : _atk.knockDistance, knockTime = _atk.knockTime, stun = _atk.stun, stunsHeavy = _atk.stunsHeavy, power = _atk.power, hitstopFrames = _atk.hitstopFrames, source = this, attack = _atk });
                if (r != HitResult.Ignored) DishEffects.Whisked(_atk, e, _back);      // the whisk's sharpenings
                if (r != HitResult.Ignored) Combat.PlayerHitFeedback(_atk, e, r, e.Center, d);
            }
            return true;
        }

        public static void ClearAll() { foreach (var b in Active) { b._go.SetActive(false); Free.Push(b); } Active.Clear(); }
        public static void ResetStatics() { Active.Clear(); Free.Clear(); }
    }
}
