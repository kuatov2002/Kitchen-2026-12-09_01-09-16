using UnityEngine;

namespace Kitchen
{
    public enum Weight { Light, Heavy }

    [CreateAssetMenu(menuName = "Kitchen/Enemy")]
    public class EnemyData : ScriptableObject
    {
        public string id;
        public float hp = 30f;
        public Weight weight = Weight.Light;
        public float moveSpeed = 2f;
        public float noticeRange = 7f;
        public float attackRange = 3f;
        public Vector2 bodySize = new(1.0f, 0.9f);
        public AttackData attack;
        public AttackData attack2;       // a variant's or a garnished enemy's own attack
        public string likes = "e";       // the room marker this species prefers (RoomTemplate)
        public bool flies;
        public int pack = 1;             // how many come at one mark
        [Tooltip("How far into its biome it first appears, 0..1")] public float minDepth;
        public float frequency = 1f;
        [Tooltip("No more than this many places of one room")] public int most = 9;
        [Tooltip("Comes only to a save with a flag that begins like this (\"boss:\" - after the first boss beaten)")] public string needs = "";
        public int provision = 1;
        public float scale = 1f;
    }

}
