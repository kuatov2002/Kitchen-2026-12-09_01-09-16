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
        public int provision = 1;
        public float scale = 1f;
    }

}
