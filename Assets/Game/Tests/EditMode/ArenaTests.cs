using Kitchen;
using NUnit.Framework;
using UnityEngine;

public class ArenaTests
{
    Arena _arena;

    [SetUp] public void Make() { _arena = new GameObject("arena").AddComponent<Arena>(); RoomLayout.Build(_arena); }
    [TearDown] public void Kill() { Object.DestroyImmediate(_arena.gameObject); }

    static bool InsideSolid(Arena a, Body b)
    {
        foreach (var s in a.solids)
        {
            if (s.oneWay) continue;
            var r = b.Rect;
            if (r.xMax > s.rect.xMin + 0.01f && r.xMin < s.rect.xMax - 0.01f && r.yMax > s.rect.yMin + 0.01f && r.yMin < s.rect.yMax - 0.01f) return true;
        }
        return false;
    }

    [Test]
    public void BodyNeverEndsInsideTheLedge([Values(-6f, 6f, 0f)] float vx, [Values(0.5f, 1.0f, 1.85f)] float y)
    {
        // knocked into the ledge from any side and height: it leaves by the nearest face or steps onto the top
        for (float x = RoomLayout.Ledge.xMin - 0.2f; x <= RoomLayout.Ledge.xMax; x += 0.37f)
        {
            var b = new Body { pos = new Vector2(x, y), size = new Vector2(0.6f, 1.6f), vel = new Vector2(vx, 0f) };
            for (int i = 0; i < 30; i++) { b.vel.y -= 30f / 60f; _arena.Move(b, b.vel / 60f); }
            Assert.IsFalse(InsideSolid(_arena, b), $"start x={x:0.00} y={y} vx={vx}: ended at {b.pos}");
        }
    }

    /// <summary>Playtest round 2: rolling into the left wall from the top shelf entered two abutting walls in one frame
    /// and threw Tim on top of the 16-unit wall, off the screen.</summary>
    [Test]
    public void RollIntoTheDoubleWallFromTheTopShelfStaysInTheRoom([Values(6f, 11f, 16f)] float speed)
    {
        var b = new Body { pos = new Vector2(-11f, RoomLayout.ShelfHigh.yMax), size = new Vector2(0.6f, 1.6f) };
        for (int i = 0; i < 40; i++) { b.vel = new Vector2(-speed, b.vel.y - 30f / 60f); _arena.Move(b, b.vel / 60f); }
        Assert.AreEqual(RoomLayout.ShelfHigh.yMax, b.pos.y, 0.05f);
        Assert.AreEqual(RoomLayout.RoomMinX + 0.3f, b.pos.x, 0.05f);
    }

    /// <summary>Playtest round 3: bodies stood in the air past the edge, held by the corner of their box.</summary>
    [Test]
    public void FeetPastTheEdgeFall_FeetOnTheEdgeStand([Values(0.1f, 0.25f)] float past)
    {
        var b = new Body { pos = new Vector2(RoomLayout.Ledge.xMin - past, RoomLayout.Ledge.yMax), size = new Vector2(0.6f, 1.6f) };
        for (int i = 0; i < 60; i++) { b.vel.y -= 30f / 60f; _arena.Move(b, b.vel / 60f); }
        Assert.AreEqual(past < 0.15f ? RoomLayout.Ledge.yMax : 0f, b.pos.y, 0.05f);
        Assert.IsFalse(InsideSolid(_arena, b));
    }

    [Test]
    public void ShelvesAreOneWayAndDropThroughWorks()
    {
        var b = new Body { pos = new Vector2(-9f, 1.0f), size = new Vector2(0.6f, 1.6f), vel = new Vector2(0f, 12f) };
        for (int i = 0; i < 40; i++) { b.vel.y -= 40f / 60f; _arena.Move(b, b.vel / 60f); }
        Assert.IsTrue(b.grounded); Assert.AreEqual(RoomLayout.ShelfLow.yMax, b.pos.y, 0.01f, "jumped up through the low shelf and landed on it");
        b.ignore = b.ground; b.ignoreTimer = 0.25f; b.pos.y -= 0.05f;
        for (int i = 0; i < 60; i++) { b.vel.y -= 30f / 60f; _arena.Move(b, b.vel / 60f); }
        Assert.AreEqual(0f, b.pos.y, 0.01f, "dropped through to the floor");
    }
}
