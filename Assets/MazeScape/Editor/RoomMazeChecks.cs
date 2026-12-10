using System;
using System.Collections.Generic;
using MazeScape.AR;
using MazeScape.Gameplay;
using MazeScape.Maze;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.ARSubsystems;

namespace MazeScape.Editor
{
    public static class RoomMazeChecks
    {
        [MenuItem("MazeScape/Run Room Maze Checks")]
        public static void Run()
        {
            CheckFloorOrientation();
            CheckWallContact();
            CheckTightFootprint();
            var aisle = new[] { Vector2.zero, new Vector2(1.05f, 0f), new Vector2(1.05f, 1.8f), new Vector2(0f, 1.8f) };
            var aislePose = new Pose(Vector3.zero, Quaternion.identity);
            RoomMazePlan aislePlan = RoomMazePlanner.Create(aislePose, aisle, Vector2.zero, 0.15f,
                _ => false, 42, 0.65f, maximumSide: 2, minimumCells: 2);
            Require(aislePlan != null && aislePlan.Layout.CellCount == 2 && MazeValidator.Validate(aislePlan.Layout).IsPerfect,
                "A narrow floor should fit a connected two-cell maze.");
            var square = new[] { Vector2.zero, new Vector2(3f, 0f), new Vector2(3f, 3f), new Vector2(0f, 3f) };
            RoomMazePlan turns = RoomMazePlanner.Create(aislePose, square, Vector2.zero, 0.15f,
                _ => false, 42, 0.8f, maximumSide: 3);
            Require(turns != null && turns.Layout.CellCount == 9 && MazeComplexity.Evaluate(turns.Layout).SolutionTurns >= 3,
                "A room with space for nine cells should have a route with several turns.");
            CheckDifficultyOptions(turns);
            CheckDifficultyOptions(aislePlan);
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
            RoomMazePlan wide = RoomMazePlanner.Create(reference, floor, entry, clearance, Chair, seed, 1.1f);
            Require(wide != null && !wide.Matches(furnished) && Mathf.Approximately(wide.Layout.CellSize, 1.1f),
                "A wider passage setting must replan the room at the new scale.");
            builder.BuildLayout(wide.Pose.position, wide.Pose.rotation, wide.Layout, seed);
            Transform guides = builder.Root.Find("Open passage floor guides");
            Require(guides != null && builder.Root.Find("Start beacon") != null && builder.Root.Find("Exit beacon") != null,
                "The AR scene must render floor guidance and distinctive start and exit beacons.");
            Mesh guideMesh = guides.GetComponent<MeshFilter>().sharedMesh;
            Require(guideMesh.vertexCount == (2 * wide.Layout.CellCount - 1) * 4 &&
                guideMesh.bounds.min.y > 0f && guideMesh.bounds.max.y < 0.01f,
                "Guides should mark each active cell and each open passage a few millimetres over the floor.");
            Require(Vector3.Distance(builder.CellToWorld(Vector2Int.zero), builder.CellToWorld(Vector2Int.right)) > 1f,
                "Larger passages must be expressed in world metres.");
            Require(builder.WorldToCell(builder.CellToWorld(wide.Layout.Start)) == wide.Layout.Start,
                "Camera coordinates must use the selected passage width.");
            foreach (Renderer renderer in builder.Root.GetComponentsInChildren<Renderer>())
                Require(renderer.sharedMaterial.shader.name == "MazeScape/Solid Surface",
                    "Room walls and markers must use the dedicated device shader.");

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

        private static void CheckDifficultyOptions(RoomMazePlan scan)
        {
            int previousSteps = 0;
            int previousCells = 0;
            foreach (RoomMazePlan option in RoomMazePlanner.CreateDifficultyOptions(scan))
            {
                Require(option != null && MazeValidator.Validate(option.Layout).IsPerfect, "Each fit must offer all three solvable difficulties.");
                MazeComplexity complexity = MazeComplexity.Evaluate(option.Layout);
                Require(complexity.ShortestSolutionLength > previousSteps && option.Layout.CellCount > previousCells,
                    "Difficulty must add walkable cells and require more steps.");
                previousSteps = complexity.ShortestSolutionLength;
                previousCells = option.Layout.CellCount;
                Quaternion toScan = Quaternion.Inverse(scan.Pose.rotation);
                for (int z = 0; z < option.Layout.Size; z++)
                for (int x = 0; x < option.Layout.Size; x++)
                {
                    if (!option.Layout.Inside(new Vector2Int(x, z)))
                        continue;
                    Vector3 localCenter = new Vector3(x, 0f, z) * option.Layout.CellSize;
                    Vector3 world = option.Pose.position + option.Pose.rotation * localCenter;
                    foreach (float dz in new[] { -0.49f, 0.49f })
                    foreach (float dx in new[] { -0.49f, 0.49f })
                    {
                        Vector3 corner = world + option.Pose.rotation * new Vector3(dx, 0f, dz) * option.Layout.CellSize;
                        Vector3 scanned = toScan * (corner - scan.Pose.position);
                        Require(scan.Layout.Inside(Vector2Int.FloorToInt(
                            new Vector2(scanned.x, scanned.z) / scan.Layout.CellSize + Vector2.one * 0.5f)),
                            "All three layouts must stay within the scanned footprint.");
                    }
                }
            }
        }

        private static void CheckFloorOrientation()
        {
            Require(ARSurfaceDetector.IsLevelFloor(PlaneAlignment.HorizontalUp, Vector3.up, PlaneClassifications.Floor),
                "A level classified floor must be accepted.");
            Require(!ARSurfaceDetector.IsLevelFloor(PlaneAlignment.Vertical, Vector3.forward, PlaneClassifications.WallFace) &&
                !ARSurfaceDetector.IsLevelFloor(PlaneAlignment.HorizontalUp, Vector3.forward, PlaneClassifications.None),
                "Reject both classified walls and vertical normals reported as horizontal.");
            Require(!ARSurfaceDetector.IsLevelFloor(PlaneAlignment.HorizontalUp, Vector3.up, PlaneClassifications.Seat),
                "A horizontal seat must not be treated as a floor.");
            Quaternion yaw = ARPlacementController.LevelRotation(Vector3.down, Vector3.right, 30f);
            Require(Vector3.Dot(yaw * Vector3.up, Vector3.up) > 0.999f &&
                Quaternion.Angle(yaw, Quaternion.Euler(0f, 30f, 0f)) < 0.1f,
                "Looking straight down and rotating the preview must keep the maze level.");
        }

        private static void CheckTightFootprint()
        {
            var pose = new Pose(Vector3.zero, Quaternion.identity);
            var narrow = new[]
            {
                Vector2.zero, new Vector2(2.38f, 0f), new Vector2(2.38f, 3.4f),
                new Vector2(0.38f, 3.4f), new Vector2(0.38f, 0.3f), new Vector2(0f, 0.3f)
            };
            RoomMazePlan plan = RoomMazePlanner.Create(pose, narrow, Vector2.zero, 0.15f, _ => false, 42, 0.8f);
            Require(plan != null && plan.Layout.CellCount >= 6,
                "A shifted grid must fit both columns in the narrow part of a recessed floor.");

            var roomAxis = Quaternion.Euler(0f, 33f, 0f);
            for (int i = 0; i < narrow.Length; i++)
            {
                Vector3 rotated = roomAxis * new Vector3(narrow[i].x, 0f, narrow[i].y);
                narrow[i] = new Vector2(rotated.x, rotated.z);
            }
            Require(Mathf.Abs(RoomMazePlanner.FloorHeading(narrow) - 33f) < 0.01f,
                "The longest room edge should align the grid independently of the camera heading.");
        }

        private static void CheckWallContact()
        {
            using var builder = new MazeBuilder();
            var outline = new[] { Vector2.zero, new Vector2(5f, 0f), new Vector2(5f, 5f), new Vector2(0f, 5f) };
            var proposed = new Pose(new Vector3(0f, 0.06f, 0f), Quaternion.Euler(0f, 35f, 0f));
            var normal = Quaternion.Euler(3f, 0f, -4f) * Vector3.up;
            Vector3 floorPoint = new Vector3(0f, -0.05f, 0f);
            Pose reference = ARSurfaceDetector.AlignToFloor(proposed, floorPoint, normal);
            Require(Mathf.Approximately(reference.position.x, proposed.position.x) &&
                Mathf.Approximately(reference.position.z, proposed.position.z),
                "Correcting floor height must not drag the planned placement sideways.");
            RoomMazePlan plan = RoomMazePlanner.Create(reference, outline, Vector2.zero, 0.1f, _ => false, 42);
            Require(plan != null, "The tilted floor fixture must fit a maze.");
            builder.BuildLayout(plan.Pose.position, plan.Pose.rotation, plan.Layout, 42);

            var refinedFloor = new Plane(normal, floorPoint + Vector3.up * 0.035f);
            Pose grounded = ARSurfaceDetector.AlignToFloor(
                new Pose(builder.Root.position, builder.Root.rotation), refinedFloor.ClosestPointOnPlane(floorPoint), normal);
            builder.Root.SetPositionAndRotation(grounded.position, grounded.rotation);
            Require(Vector3.Dot(builder.Root.up, normal) > 0.9999f, "The maze must follow the scanned floor normal.");

            foreach (BoxCollider wall in builder.Root.GetComponentsInChildren<BoxCollider>())
            {
                Vector3 foot = wall.transform.localPosition - Vector3.up * (wall.transform.localScale.y * 0.5f);
                Require(Mathf.Abs(refinedFloor.GetDistanceToPoint(builder.Root.TransformPoint(foot))) < 0.001f,
                    "Wall bases must touch the updated floor across the maze.");
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
