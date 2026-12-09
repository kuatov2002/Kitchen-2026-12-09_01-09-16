using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    [Serializable]
    public class SpawnEntry
    {
        public EnemyData enemy;
        public Vector2 position;
        public int facing = -1;
    }

    [Serializable]
    public class Wave
    {
        public string name;
        public List<SpawnEntry> spawns = new();
    }

    /// <summary>Waves of the locked room: slimes, then the toad, then moles, then a mixed wave; then a new cycle.</summary>
    [CreateAssetMenu(menuName = "Kitchen/Room")]
    public class RoomData : ScriptableObject
    {
        public List<Wave> waves = new();
    }
}
