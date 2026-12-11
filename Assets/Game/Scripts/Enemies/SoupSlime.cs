using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    /// <summary>Soup slime (wiki world/glutton-king-kitchen): pops into two little ones.</summary>
    public class SoupSlime : Slime
    {
        public bool small;
        protected override void OnInit() { base.OnInit(); if (!small) return; }
        protected override void Popped()
        {
            base.Popped(); if (small || !Level.I) return;
            for (int s = -1; s <= 1; s += 2)
            {
                var e = EnemyPool.I.Take(Content.Enemy("soup-slime-small")); if (!e) return;
                e.zone = zone; e.beyond = beyond; e.elite = false; e.spawnId = -1; e.facing = s; e.Init(body.pos + new Vector2(s * 0.4f, 0.1f)); e.body.vel = new Vector2(s * 4f, 7f); e.body.grounded = false; e.Alert();
                Level.I.Current?.alive.Add(e);
            }
        }
    }
}
