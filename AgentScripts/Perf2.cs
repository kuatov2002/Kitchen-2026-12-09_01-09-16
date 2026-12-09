using System.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;
public static class Perf2
{
    public static async Task<string> Run()
    {
        var dir = Kitchen.RoomDirector.I;
        dir.ManualMode(new Vector2(-8f, 0f));
        foreach (var w in dir.room.waves) foreach (var s in w.spawns) dir.Spawn(s.enemy, s.position, s.facing);
        using var loop = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "PlayerLoop", 300);
        using var render = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Camera.Render", 300);
        int f0 = Time.frameCount;
        while (Time.frameCount - f0 < 300) { Kitchen.Combat.Player.SetInvulnUntil(9999f); await Task.Yield(); }
        double l = 0, lmax = 0, r = 0;
        for (int i = 0; i < loop.Count; i++) { double v = loop.GetSample(i).Value / 1e6; l += v; if (v > lmax) lmax = v; }
        for (int i = 0; i < render.Count; i++) r += render.GetSample(i).Value / 1e6;
        // allocations of the gameplay tick itself (300 simulated frames, logging off)
        Kitchen.CombatLog.Enabled = false;
        var tim = Kitchen.Combat.Player;
        long a0 = System.GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 300; i++)
        {
            Kitchen.GameTime.Delta = 1f / 60f; Kitchen.GameTime.Now += 1f / 60f;
            tim.Tick(1f / 60f);
            for (int k = Kitchen.Combat.Ticking.Count - 1; k >= 0; k--) Kitchen.Combat.Ticking[k].Tick(1f / 60f);
            Kitchen.Provision.TickAll(1f / 60f);
        }
        long a1 = System.GC.GetAllocatedBytesForCurrentThread();
        return $"enemies={Kitchen.Combat.Enemies.Count}; PlayerLoop avg={l / loop.Count:0.00} ms max={lmax:0.00} ms; Camera.Render avg={r / Mathf.Max(1, render.Count):0.00} ms; gameplay tick alloc={(a1 - a0) / 300.0:0} B/frame";
    }
}
