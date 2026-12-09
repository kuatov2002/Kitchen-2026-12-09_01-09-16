using UnityEngine;

namespace Kitchen
{
    public enum Team { Player, Enemy }

    public struct HitInfo
    {
        public Team team;
        public float damage;
        public Vector2 point;
        public float dir;               // +1 / -1 horizontal
        public float knockDistance, knockTime;
        public float stun;
        public bool stunsHeavy;
        public int hitstopFrames;
        public bool blockable;
        public object source;
        public AttackData attack;
    }
}
