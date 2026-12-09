using UnityEditor;
using Kitchen;
public static class Tune5
{
    public static string Final()
    {
        var f = AssetDatabase.LoadAssetAtPath<FeelSettings>("Assets/Game/Data/FeelSettings.asset");
        f.hurtHitstopFrames = 8; f.rollDuration = 0.36f; EditorUtility.SetDirty(f); AssetDatabase.SaveAssets();
        return f.rollDuration.ToString();
    }
}
