using UnityEditor;
public static class Tune3
{
    public static string Round3() { Kitchen.EditorTools.SfxSynth.WriteAll(); return Kitchen.EditorTools.SceneBuilder.Build(false); }
}
