using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Somewhere Tim walks: a biome, the field kitchen, the tavern. Holds the furniture and what B would use right now.</summary>
    public abstract class Place : MonoBehaviour, IStage
    {
        public static Place I { get; private set; }
        public readonly List<Thing> things = new();
        public Thing Focus { get; private set; }
        protected Player Tim => Combat.Player;
        float _still, _usedAt = -9f;

        protected void Enter() { I = this; Stage.I = this; }

        protected virtual void OnDestroy()
        {
            if (I == this) I = null;
            if (ReferenceEquals(Stage.I, this)) Stage.I = null;
        }

        public virtual void Tick(float dt)
        {
            for (int i = things.Count - 1; i >= 0; i--) if (i < things.Count && !things[i].gone) things[i].Tick(dt);
            things.RemoveAll(t => t.gone);
            FindFocus();
        }

        void FindFocus()
        {
            Thing best = null; float bd = 99f;
            if (Tim && Tim.state == Player.State.Move && Tim.Grounded)
                foreach (var t in things)
                {
                    if (!t.Usable) continue;
                    float d = Mathf.Abs(t.pos.x - Tim.body.pos.x);
                    if (d > t.reach || Mathf.Abs(t.pos.y - Tim.body.pos.y) > 1.2f || d >= bd) continue;
                    bd = d; best = t;
                }
            if (best != Focus) { if (Focus != null && !Focus.gone) Focus.SetFocus(false); Focus = best; Focus?.SetFocus(true); _still = 0f; }
            // the first campfire, merchant, guest… of a save opens for whoever just stops beside it: that is how B is learned
            if (Focus == null || Focus.teach == "" || Tour.Active || Game.Meta == null || Game.Meta.Flag("used:" + Focus.teach) || Combat.Threat) { _still = 0f; return; }
            _still = Mathf.Abs(Tim.body.vel.x) < 0.1f ? _still + GameTime.Delta : 0f;
            if (_still > 0.7f) { _still = 0f; Modal.Deafen(0.5f); Interact(Tim); }      // the B pressed at that very moment must not close it again
        }

        public bool Interact(Player p)
        {
            if (GameTime.RealNow - _usedAt < 0.4f || Mathf.Abs(GameTime.RealNow - Modal.ClosedAt) < 0.35f) return true;          // one press, one thing: the second half of it is not a roll
            if (Tavern.Supper) return false;
            var f = Focus;
            if (f == null || f.gone || !f.Usable)
            {
                // a step short of it and no beast about: B still means "use", not "roll past"
                f = null; float bd = 99f;
                if (Combat.Threat) return false;
                foreach (var t in things)
                {
                    if (t.gone || !t.Usable || Mathf.Abs(t.pos.y - p.body.pos.y) > 1.2f) continue;
                    float dx = t.pos.x - p.body.pos.x, d = Mathf.Abs(dx);
                    if (d > t.reach + 0.9f || d > t.reach && dx * p.facing < 0f || d >= bd) continue;
                    bd = d; f = t;
                }
                if (f == null) return false;
            }
            if (f.teach != "") Game.Meta.SetFlag("used:" + f.teach);
            f.Use(p);
            if (!Modal.Any) _usedAt = GameTime.RealNow;
            return true;
        }

        public bool Near(Player p) => Focus != null && !Focus.gone && Focus.Usable;
        public int UseAhead(Player p)
        {
            if (Combat.Threat || Tavern.Supper) return 0;
            float v = p.body.vel.x, best = 99f; int to = 0;
            foreach (var t in things)
            {
                if (t.gone || !t.Usable || Mathf.Abs(t.pos.y - p.body.pos.y) > 1.2f) continue;
                float dx = t.pos.x - p.body.pos.x, d = Mathf.Abs(dx); int dir = dx < 0f ? -1 : 1;
                // running away from it he means the roll
                if (d > t.reach + (v * dir > 0.5f ? 3f : 2f) || v * dir < -0.5f || d >= best) continue;
                var under = Arena.I.SurfaceBelow(p.body.pos.x + dx * 0.5f, p.body.pos.y + 0.1f);
                if (under == null || Mathf.Abs(under.Top - p.body.pos.y) > 0.2f) continue;      // a gap between them
                best = d; to = dir;
            }
            return to;
        }

        public bool Struck(Rect hb, AttackData a, int dir)
        {
            bool any = false;
            for (int i = things.Count - 1; i >= 0; i--) if (i < things.Count && !things[i].gone && things[i].Struck(hb, a, dir)) any = true;
            return any;
        }

        public virtual void OnEnemyKilled(Enemy e) { }
        public virtual void OnTimDied() => Game.I?.OnTimDied();
        public virtual Rect Ladder(Vector2 feet, bool up = true) => default;
        public virtual int FloorBeside(Rect ladder, int want) => want;
        public virtual bool OpenTop(Rect ladder) => false;
        public virtual bool Slippery(Vector2 feet) => false;      // here, or the interface's own answer hides the level's
        public virtual float SniffX(Enemy e, int i) => Mathf.Lerp(e.zone.xMin + 1.5f, e.zone.xMax - 1.5f, i / 7f);
        public virtual void MarkLimits(float x0, float x1, out float lo, out float hi) { lo = -1e5f; hi = 1e5f; }
    }
}
