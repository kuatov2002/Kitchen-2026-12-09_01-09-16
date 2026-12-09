using UnityEditor;
public static class BuildPlaytest
{
    // Development Windows build for the agent playtest stand (Tools/playtest): run with -batchmode -playtest ...
    public static string Run()
    {
        var o = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/CombatPrototype.unity" },
            locationPathName = "Builds/Playtest/KitchenCombat.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.Development
        };
        var s = BuildPipeline.BuildPlayer(o).summary;
        return $"{s.result} errors={s.totalErrors} warnings={s.totalWarnings} time={s.totalTime.TotalSeconds:0}s";
    }
}
