using System.Collections.Generic;
using UnityEngine;

namespace Kitchen
{
    [CreateAssetMenu(menuName = "Kitchen/Anim Library")]
    public class AnimLibrary : ScriptableObject
    {
        public List<FrameAnim> anims = new();
        Dictionary<string, FrameAnim> _map;

        public FrameAnim Get(string name)
        {
            if (_map == null || _map.Count != anims.Count)
            {
                _map = new Dictionary<string, FrameAnim>(anims.Count);
                foreach (var a in anims) if (a) _map[a.animName] = a;
            }
            if (string.IsNullOrEmpty(name)) return null;
            if (_map.TryGetValue(name, out var r) && r) return r;
            _map = null;
            foreach (var a in anims) if (a && a.animName == name) return a;
            Debug.LogError($"[AnimLibrary] missing animation '{name}'");
            return null;
        }

        public void Invalidate() => _map = null;
    }
}
