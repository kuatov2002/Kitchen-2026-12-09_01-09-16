using UnityEditor;
using UnityEditor.Build.Reporting;
public static class BuildWin
{
    // Release (non-development) Windows build of the combat prototype: feel and latency are judged here, not in the Editor.
    public static string Run()
    {
        var o = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/CombatPrototype.unity" },
            locationPathName = "Builds/Windows/KitchenCombat.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var r = BuildPipeline.BuildPlayer(o);
        var s = r.summary;
        return $"{s.result} errors={s.totalErrors} warnings={s.totalWarnings} size={s.totalSize / (1024 * 1024)} MB time={s.totalTime.TotalSeconds:0}s";
    }
}
