using System.Linq;
using UnityEditor;
// How often each graph of a biome is laid out, and how fast: run with script run --file AgentScripts/Graphs.cs (biome from Temp/graphs_biome.txt)
public static class Graphs
{
    public static string Run()
    {
        string biome = System.IO.File.ReadAllText("Temp/graphs_biome.txt").Trim();
        Kitchen.Content.I = AssetDatabase.LoadAssetAtPath<Kitchen.Content>("Assets/Game/Data/Content.asset");
        var text = System.IO.File.ReadAllText($"Assets/Game/Data/Rooms/{biome}.txt");
        Kitchen.Content.Override(biome, text);
        var (_, graphs) = Kitchen.LevelGenerator.Graphs(text);
        if (System.IO.File.Exists("Temp/graphs_plan.txt")) graphs = System.IO.File.ReadAllLines("Temp/graphs_plan.txt");
        var sb = new System.Text.StringBuilder();
        foreach (var g in graphs)
        {
            int ok = 0; var sw = System.Diagnostics.Stopwatch.StartNew(); int tries = 0;
            for (int s = 1; s <= 5; s++)
            {
                Kitchen.LevelGenerator.Attempts = 0;
                try { var l = Kitchen.LevelGenerator.Generate(biome, Kitchen.Content.Rooms(biome), new[] { g }, s); if (Kitchen.LevelGenerator.Attempts <= 6) ok++; } catch { }
                tries += Kitchen.LevelGenerator.Attempts;
            }
            sb.AppendLine($"{ok}/5 first-6, {tries} attempts, {sw.Elapsed.TotalSeconds:0.0}s: {g}");
        }
        return sb.ToString();
    }
}
