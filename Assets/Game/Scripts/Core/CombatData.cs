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
        public int power;               // 0 light, 1 heavy, 2 plop, 3 the answer: what it can break (Enemy.TakeHit)
        public float launch;            // upward speed for light enemies (the toss)
        public bool bowls;              // a light enemy thrown by this knocks over whoever it flies into
        public bool blockable;
        public object source;
        public AttackData attack;
    }
}
