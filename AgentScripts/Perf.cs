using System.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;
public static class Perf
{
    // Spawns a crowded room (all three species, 9 enemies) and measures main-thread frame time and GC per frame.
    public static async Task<string> Run()
    {
        var dir = Kitchen.RoomDirector.I;
        dir.ManualMode(new Vector2(-8f, 0f));
        Kitchen.Combat.Player.SetInvulnUntil(9999f);
        foreach (var w in dir.room.waves) foreach (var s in w.spawns) dir.Spawn(s.enemy, s.position, s.facing);
        using var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 600);
        using var gc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 600);
        using var cpu = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "BehaviourUpdate", 600);
        int f0 = Time.frameCount;
        while (Time.frameCount - f0 < 600) { Kitchen.Combat.Player.SetInvulnUntil(9999f); await Task.Yield(); }
        double sum = 0, max = 0, gsum = 0, bsum = 0; int n = main.Count;
        for (int i = 0; i < n; i++) { double v = main.GetSample(i).Value / 1e6; sum += v; if (v > max) max = v; }
        for (int i = 0; i < gc.Count; i++) gsum += gc.GetSample(i).Value;
        for (int i = 0; i < cpu.Count; i++) bsum += cpu.GetSample(i).Value / 1e6;
        return $"enemies={Kitchen.Combat.Enemies.Count} frames={n} mainThread avg={sum / n:0.00} ms max={max:0.00} ms; scripts(BehaviourUpdate) avg={bsum / Mathf.Max(1, cpu.Count):0.000} ms; GC per frame avg={gsum / Mathf.Max(1, gc.Count):0} B";
    }
}
