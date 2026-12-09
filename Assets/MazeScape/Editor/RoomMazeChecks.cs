using System;
using System.Collections.Generic;
using MazeScape.AR;
using MazeScape.Gameplay;
using MazeScape.Maze;
using UnityEditor;
using UnityEngine;

namespace MazeScape.Editor
{
    public static class RoomMazeChecks
    {
        [MenuItem("MazeScape/Run Room Maze Checks")]
        public static void Run()
        {
            var floor = new[]
            {
                new Vector2(0, 0), new Vector2(5, 0), new Vector2(5, 2.45f),
                new Vector2(2.45f, 2.45f), new Vector2(2.45f, 5), new Vector2(0, 5)
            };
            var reference = new Pose(Vector3.zero, Quaternion.identity);
            var entry = new Vector2(1.2f, -0.4f);
            const float clearance = 0.1f;
            const int seed = 42;
            bool Chair(Pose cell) =>
                Mathf.Abs(cell.position.x - 1.2f) < 0.6f && Mathf.Abs(cell.position.z - 1.2f) < 0.6f;

            RoomMazePlan clear = RoomMazePlanner.Create(reference, floor, entry, clearance, _ => false, seed);
            RoomMazePlan furnished = RoomMazePlanner.Create(reference, floor, entry, clearance, Chair, seed);
            Require(clear != null && furnished != null, "The L-shaped room should have a usable maze with a chair.");
            Require(furnished.Layout.CellCount < clear.Layout.CellCount, "The same floor with a chair must remove cells.");
            Require(!clear.Matches(furnished), "A chair must invalidate a previously confirmed footprint.");
            Require(furnished.Matches(RoomMazePlanner.Create(reference, floor, entry, clearance, Chair, seed)),
                "The same room, furniture and seed should reproduce the plan.");
            Require(RoomMazePlanner.Create(reference, floor, entry, clearance, _ => true, seed) == null,
                "A completely obstructed floor must not place a maze.");
            RoomMazePlan split = RoomMazePlanner.Create(reference, floor, entry, clearance,
                cell => Mathf.Abs(cell.position.z - 2.1f) < 0.42f, seed);
            Require(split != null && MazeValidator.Validate(split.Layout).IsPerfect &&
                split.Layout.CellCount < clear.Layout.CellCount, "Keep one connected component when obstacles divide the floor.");

            using var builder = new MazeBuilder();
            builder.BuildLayout(furnished.Pose.position, furnished.Pose.rotation, furnished.Layout, seed);
            MazeLayout layout = builder.Layout;
            Require(MazeValidator.Validate(layout).IsPerfect, "All retained cells should be connected without loops.");
            Require(layout.StartOpening.HasValue && layout.Start != layout.Goal, "Maze needs an entrance and a distinct goal.");
            int blockedCells = 0;
            for (int z = 0; z < layout.Size; z++)
            for (int x = 0; x < layout.Size; x++)
            {
                var cell = new Vector2Int(x, z);
                if (!layout.Inside(cell))
                {
                    blockedCells++;
                    Require(!MazeMovementValidator.IsInside(layout, (Vector2)cell + Vector2.one * 0.5f),
                        "A position inside the bounding square but outside the room mask must be rejected.");
                    continue;
                }

                Vector3 world = builder.CellToWorld(cell);
                Require(!Chair(new Pose(world, furnished.Pose.rotation)), "A cell overlaps the chair exclusion.");
                Require(world.x < 2.45f || world.z < 2.45f, "A cell escaped into the L-shaped cutout.");
                Require(builder.WorldToCell(world) == cell, "Room maze coordinates do not round-trip.");
            }

            Require(blockedCells > 0, "Expected irregular room cells.");
            List<Vector2Int> path = builder.FindPath(layout.Start, layout.Goal);
            Require(path.Count >= 2, "An adapted maze must have a solution.");
            for (int i = 1; i < path.Count; i++)
            {
                Vector2 from = (Vector2)path[i - 1] + Vector2.one * 0.5f;
                Vector2 to = (Vector2)path[i] + Vector2.one * 0.5f;
                Require(MazeMovementValidator.ValidateSegment(layout, from, to), "A legal walk crossed a blocked cell.");
            }

            Debug.Log($"Room maze checks passed. Scanned floor {clear.Layout.CellCount} cells, with chair {layout.CellCount} cells.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
