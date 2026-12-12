using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    public class Solid
    {
        public Rect rect;
        public bool oneWay;   // shelves: stand on top, jump through from below, drop through with down + jump
        public bool isFloor;  // the stone floor (moles travel only here)
        public string name;
        public bool hatch;    // boards over a hole between two rooms: Tim may drop through, beasts stay at home
        public bool homeOnly; // an open hole in the floor is a floor for beasts: they do not follow Tim into the next room
        public float belt;    // a conveyor: carries whoever stands on it, units per second
        internal int stamp;
        public float Top => rect.yMax;
    }

    /// <summary>Kinematic body: <see cref="pos"/> is the feet centre.</summary>
    public class Body
    {
        public Vector2 pos;
        public Vector2 size;
        public Vector2 vel;
        public bool grounded;
        public Solid ground;
        public Solid ignore;
        public float ignoreTimer;
        public int wallDir;          // -1/+1 when blocked horizontally this frame
        public Solid wallSolid;
        public bool collide = true;
        public const float FootHalf = 0.15f;   // standing needs the middle of the body over the edge, not a corner
        public bool homebody;        // a beast: boards between rooms are solid for it
        public float grip = 1f;      // how much of a belt's pull it feels
        public float corner;         // a head that clips a corner by no more than this slips round it
        public bool passOneWay;      // never lands on shelves (moles live in the floor)

        public Rect Rect => new(pos.x - size.x * 0.5f, pos.y, size.x, size.y);
    }

    /// <summary>Axis-aligned room geometry and body movement (deterministic, no Physics2D).</summary>
    [DefaultExecutionOrder(-900)]
    public class Arena : MonoBehaviour
    {
        public static Arena I { get; private set; }
        public readonly List<Solid> solids = new();
        public Rect bounds = new(-13f, 0f, 26f, 14f);
        public float FloorY = 0f;

        void Awake() { I = this; }

        // a biome has hundreds of solids: bodies only look at the columns they stand in
        const float ColW = 8f;
        readonly Dictionary<int, List<Solid>> _cols = new();
        readonly List<Solid> _near = new(64), _far = new(64);
        int _stamp;

        static int Col(float x) => Mathf.FloorToInt(x / ColW);

        List<Solid> Near(float x0, float x1, List<Solid> into = null)
        {
            into ??= _near;
            into.Clear(); _stamp++;
            for (int c = Col(x0); c <= Col(x1); c++)
                if (_cols.TryGetValue(c, out var l))
                    foreach (var s in l) if (s.stamp != _stamp) { s.stamp = _stamp; into.Add(s); }
            return into;
        }

        public void Clear() { solids.Clear(); _cols.Clear(); }

        public void Remove(Solid s)
        {
            if (s == null) return;
            solids.Remove(s);
            foreach (var l in _cols.Values) l.Remove(s);
        }

        /// <summary>Nothing of stone between two points.</summary>
        public bool Clear(Vector2 a, Vector2 b) { float n = Mathf.Ceil((b - a).magnitude / 0.4f); for (float i = 1f; i < n; i++) if (Blocked(Vector2.Lerp(a, b, i / n))) return false; return true; }

        public Solid Add(Rect r, bool oneWay, bool isFloor = false, string name = null)
        {
            var s = new Solid { rect = r, oneWay = oneWay, isFloor = isFloor, name = name };
            solids.Add(s);
            for (int c = Col(r.xMin - 0.01f); c <= Col(r.xMax + 0.01f); c++)
            {
                if (!_cols.TryGetValue(c, out var l)) _cols[c] = l = new List<Solid>();
                l.Add(s);
            }
            return s;
        }

        const float Eps = 0.001f;

        public void Move(Body b, Vector2 delta)
        {
            if (b.ignoreTimer > 0f) { b.ignoreTimer -= GameTime.Delta; if (b.ignoreTimer <= 0f) b.ignore = null; }
            b.wallDir = 0; b.wallSolid = null;
            if (!b.collide) { b.pos += delta; return; }
            if (b.grounded && b.ground != null && b.ground.belt != 0f) delta.x += b.ground.belt * b.grip * GameTime.Delta;
            // X
            b.pos.x += delta.x;
            float reach = b.size.x * 0.5f + 1f;
            var solids = Near(b.pos.x - reach, b.pos.x + reach);
            // two passes: a fast body (a roll) can enter two abutting walls at once; the first one looks wedged until the second
            // has pushed the body out, so only a body still wedged on the second pass goes on top
            for (int pass = 0; pass < 2; pass++)
            foreach (var s in solids)
            {
                if (s.oneWay) continue;
                var r = b.Rect;
                if (r.xMax <= s.rect.xMin + Eps || r.xMin >= s.rect.xMax - Eps || r.yMax <= s.rect.yMin + Eps || r.yMin >= s.rect.yMax - Eps) continue;
                // feet only just below the top: step up instead of being shoved sideways
                float penUp = s.rect.yMax - r.yMin;
                if (penUp <= 0.12f && b.vel.y <= 0.01f && Stands(b, s)) { b.pos.y = s.rect.yMax; continue; }
                // otherwise leave by the nearer free side; if both sides are blocked (wedged against a wall), go on top
                float fromLeft = r.xMax - s.rect.xMin, fromRight = s.rect.xMax - r.xMin;
                float leftX = b.pos.x - fromLeft, rightX = b.pos.x + fromRight;
                bool leftFree = Free(leftX, b, s), rightFree = Free(rightX, b, s);
                if (leftFree && (fromLeft <= fromRight || !rightFree)) { b.pos.x = leftX; b.wallDir = 1; }
                else if (rightFree) { b.pos.x = rightX; b.wallDir = -1; }
                else { if (pass == 1) b.pos.y = s.rect.yMax; continue; }
                b.wallSolid = s;
            }
            b.pos.x = Mathf.Clamp(b.pos.x, bounds.xMin + b.size.x * 0.5f, bounds.xMax - b.size.x * 0.5f);
            // Y
            float prevBottom = b.pos.y, prevTop = b.pos.y + b.size.y;
            b.pos.y += delta.y;
            b.grounded = false; b.ground = null;
            foreach (var s in solids)
            {
                var r = b.Rect;
                if (s.homeOnly && !b.homebody || r.xMax <= s.rect.xMin + Eps || r.xMin >= s.rect.xMax - Eps) continue;
                if (delta.y <= 0f && prevBottom >= s.Top - 0.02f && b.pos.y <= s.Top + Eps)
                {
                    if (!Stands(b, s)) continue;
                    if (s.oneWay && (s == b.ignore || b.passOneWay) && !(s.hatch && b.homebody)) continue;
                    b.pos.y = s.Top; b.grounded = true; b.ground = s;
                    if (b.vel.y < 0f) b.vel.y = 0f;
                }
                else if (!s.oneWay && delta.y > 0f && prevTop <= s.rect.yMin + Eps && r.yMax > s.rect.yMin)
                {
                    float left = r.xMax - s.rect.xMin, right = s.rect.xMax - r.xMin, aside = left < right ? -left : right;
                    if (b.corner > 0f && Mathf.Abs(aside) <= b.corner && Free(b.pos.x + aside, b, s)) { b.pos.x += aside; continue; }
                    b.pos.y = s.rect.yMin - b.size.y;
                    if (b.vel.y > 0f) b.vel.y = 0f;
                }
            }
        }

        /// <summary>The shelf whose near edge is at the body's chest or below, with room to stand on it.</summary>
        public Solid ShelfEdge(Body b, int dir, float height)
        {
            foreach (var s in Near(b.pos.x - 1f, b.pos.x + 1f))
            {
                if (!s.oneWay || s == b.ignore || s.homeOnly) continue;
                float rise = s.Top - b.pos.y, edge = dir > 0 ? s.rect.xMin : s.rect.xMax, gap = (edge - b.pos.x) * dir;      // gap < 0: already over it
                if (rise <= 0.02f || rise > height || gap > b.size.x * 0.5f + 0.08f || gap < -0.6f) continue;
                var r = new Rect(edge + dir * 0.05f - b.size.x * 0.5f, s.Top + 0.02f, b.size.x, b.size.y); bool free = true;
                foreach (var o in Near(r.xMin, r.xMax, _far)) if (!o.oneWay && r.Overlaps(o.rect)) { free = false; break; }
                if (free) return s;
            }
            return null;
        }

        /// <summary>The lowest board over the body's feet and within a pull of them, with room to stand where the body would come up.</summary>
        public Solid BoardAbove(Body b, float height)
        {
            Solid best = null;
            foreach (var s in Near(b.pos.x - 1f, b.pos.x + 1f))
            {
                if (!s.oneWay || s == b.ignore || s.homeOnly || s.Top - b.pos.y <= 0.02f || s.Top - b.pos.y > height || b.pos.x < s.rect.xMin - 0.6f || b.pos.x > s.rect.xMax + 0.6f || best != null && best.Top <= s.Top) continue;
                var r = new Rect(Mathf.Clamp(b.pos.x, s.rect.xMin + 0.05f, s.rect.xMax - 0.05f) - b.size.x * 0.5f, b.pos.y, b.size.x, s.Top - b.pos.y + b.size.y); bool free = true;
                foreach (var o in Near(r.xMin, r.xMax, _far)) if (!o.oneWay && r.Overlaps(o.rect)) { free = false; break; }
                if (free) best = s;
            }
            return best;
        }

        /// <summary>The stone a body would touch within this gap ahead of it (the highest of it, for a wall made of several blocks).</summary>
        public Solid WallAhead(Body b, int dir, float gap)
        {
            var r = new Rect(dir > 0 ? b.pos.x + b.size.x * 0.5f : b.pos.x - b.size.x * 0.5f - gap, b.pos.y + 0.02f, gap, b.size.y - 0.04f);
            Solid best = null;
            foreach (var o in Near(r.xMin, r.xMax, _far)) if (!o.oneWay && !o.homeOnly && r.Overlaps(o.rect) && (best == null || o.Top > best.Top)) best = o;
            return best;
        }

        /// <summary>A board whose top lies between two heights of a fall, within reach of x (for the plop to land on).</summary>
        public Solid BoardUnder(float x, float yFrom, float yTo, float reach)
        {
            foreach (var s in Near(x - reach, x + reach, _far))
                if (s.oneWay && !s.homeOnly && s.Top <= yFrom + 0.02f && s.Top >= yTo && x + reach > s.rect.xMin && x - reach < s.rect.xMax) return s;
            return null;
        }

        /// <summary>Nothing of stone inside this rectangle (boards do not count).</summary>
        public bool Fits(Rect r)
        {
            foreach (var o in Near(r.xMin, r.xMax, _far)) if (!o.oneWay && !o.homeOnly && r.Overlaps(o.rect)) return false;
            return true;
        }

        /// <summary>A body standing at height y would still have something under its feet at x (the same surface or one level with it).</summary>
        public bool GroundAt(float x, float y)
        {
            foreach (var s in Near(x - Body.FootHalf, x + Body.FootHalf, _far))
                if (!s.homeOnly && s.Top - y > -0.05f && s.Top - y < 0.13f && x + Body.FootHalf > s.rect.xMin && x - Body.FootHalf < s.rect.xMax) return true;
            return false;
        }

        static bool Stands(Body b, Solid s) => b.pos.x + Body.FootHalf > s.rect.xMin && b.pos.x - Body.FootHalf < s.rect.xMax;

        bool Free(float x, Body b, Solid except)
        {
            var r = new Rect(x - b.size.x * 0.5f, b.pos.y, b.size.x, b.size.y);
            if (r.xMin < bounds.xMin || r.xMax > bounds.xMax) return false;
            foreach (var o in Near(r.xMin, r.xMax, _far))   // may be far from the body: the other side of a wide wall
            {
                if (o == except || o.oneWay) continue;
                if (r.xMax > o.rect.xMin + Eps && r.xMin < o.rect.xMax - Eps && r.yMax > o.rect.yMin + Eps && r.yMin < o.rect.yMax - Eps) return false;
            }
            return true;
        }

        /// <summary>Highest standable surface under x at or below y (for landing targets and the mole).</summary>
        public Solid SurfaceBelow(float x, float y, bool floorOnly = false)
        {
            Solid best = null;
            foreach (var s in Near(x, x))
            {
                if (floorOnly && !s.isFloor || s.homeOnly) continue;
                if (x < s.rect.xMin || x > s.rect.xMax || s.Top > y + 0.05f) continue;
                if (best == null || s.Top > best.Top) best = s;
            }
            return best;
        }

        /// <summary>Is this point inside stone?</summary>
        public bool Blocked(Vector2 p)
        {
            foreach (var s in Near(p.x, p.x)) if (!s.oneWay && s.rect.Contains(p)) return true;
            return false;
        }

        public Solid Floor
        {
            get { foreach (var s in solids) if (s.isFloor) return s; return null; }
        }
    }
}
