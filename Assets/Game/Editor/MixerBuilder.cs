using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace Kitchen.EditorTools
{
    /// <summary>Creates the audio mixer Master -> Music, SFX, Ambient. Unity has no public API for authoring mixers,
    /// so this calls the editor's internal AudioMixerController once; the asset is then ordinary.</summary>
    public static class MixerBuilder
    {
        public const string Path = "Assets/Game/Audio/Kitchen.mixer";

        public static AudioMixer Ensure()
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(Path);
            if (mixer && mixer.FindMatchingGroups("Master/SFX").Length > 0 && mixer.FindMatchingGroups("Master/Music").Length > 0 && mixer.FindMatchingGroups("Master/Ambient").Length > 0)
                return mixer;
            var asm = typeof(Editor).Assembly;
            var ctrlType = asm.GetType("UnityEditor.Audio.AudioMixerController");
            var groupType = asm.GetType("UnityEditor.Audio.AudioMixerGroupController");
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            object ctrl = mixer;
            if (!mixer)
            {
                var create = ctrlType.GetMethod("CreateMixerControllerAtPath", all);
                ctrl = create.Invoke(null, new object[] { Path });
            }
            var master = ctrlType.GetProperty("masterGroup", all).GetValue(ctrl);
            var createGroup = ctrlType.GetMethods(all).First(m => m.Name == "CreateNewGroup" && m.GetParameters().Length == 2);
            var addChild = ctrlType.GetMethods(all).First(m => m.Name == "AddChildToParent" && m.GetParameters().Length == 2);
            foreach (var n in new[] { "Music", "SFX", "Ambient" })
            {
                if (((AudioMixer)ctrl).FindMatchingGroups("Master/" + n).Length > 0) continue;
                var g = createGroup.Invoke(ctrl, new object[] { n, false });
                addChild.Invoke(ctrl, new[] { g, master });
            }
            EditorUtility.SetDirty((UnityEngine.Object)ctrl);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(Path);
            return AssetDatabase.LoadAssetAtPath<AudioMixer>(Path);
        }

        public static AudioMixerGroup Group(AudioMixer m, string name) => m.FindMatchingGroups("Master/" + name).FirstOrDefault();
    }
}
