using UnityEngine;

namespace Kitchen
{
    /// <summary>Geometry of the locked Cellar room, shared by the runtime arena and the scene builder's visuals.
    /// Units: 1 = 200 px of art; Tim is 1.8 tall.</summary>
    public static class RoomLayout
    {
        public static readonly Rect Floor = new(-30f, -2.4f, 60f, 2.4f);              // stone floor, top y = 0
        public static readonly Rect CorridorCeiling = new(-26f, 4.4f, 14.4f, 12f);
        public static readonly Rect CorridorEnd = new(-27f, 0f, 1.2f, 16f);
        public static readonly Rect LeftWallTop = new(-12.6f, 4.4f, 1.1f, 12f);
        public static readonly Rect Gate = new(-12.3f, 0f, 0.6f, 4.4f);                // locked entrance
        public static readonly Rect RightWall = new(11.5f, 0f, 2.5f, 16f);
        public static readonly Rect ShelfLow = new(-11.5f, 2.15f, 4.6f, 0.2f);         // one-way, top 2.35
        public static readonly Rect ShelfHigh = new(-11.5f, 4.5f, 4.6f, 0.2f);         // one-way, top 4.7
        public static readonly Rect Ledge = new(7.4f, 0f, 4.1f, 1.9f);                 // solid stone, top 1.9
        public static readonly Rect Bounds = new(-26f, -2f, 37.5f, 18f);

        public const float RoomMinX = -11.5f, RoomMaxX = 11.5f;
        public static readonly Vector2 IntroSpawn = new(-21f, 0f);
        public static readonly Vector2 RoomSpawn = new(-8f, 0f);
        public const float LockX = -9.8f;

        // fixed room camera: whole arena in frame; Tim ~1/8.1 of screen height
        public static readonly Vector2 RoomCamCenter = new(0f, 5.9f);
        public const float RoomCamSize = 7.3f;

        public static readonly float[] Truffles = { -4.5f, -1.5f, 1.5f, 4.5f, -3f, 0f, 3f, 5.5f };

        public static void Build(Arena a)
        {
            a.solids.Clear();
            a.bounds = Bounds;
            a.Add(Floor, false, true, "floor");
            a.Add(CorridorCeiling, false, false, "corridor_ceiling");
            a.Add(CorridorEnd, false, false, "corridor_end");
            a.Add(LeftWallTop, false, false, "left_wall");
            a.Add(RightWall, false, false, "right_wall");
            a.Add(ShelfLow, true, false, "shelf_low");
            a.Add(ShelfHigh, true, false, "shelf_high");
            a.Add(Ledge, false, false, "ledge");
        }
    }
}
