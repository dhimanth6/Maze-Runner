using System;
using UnityEditor;
using UnityEngine;
using MazeScape.AR;

namespace MazeScape.Editor
{
    public static class PlacementChecks
    {
        static Vector2[] Box(float left, float bottom, float right, float top) => new[]
        {
            new Vector2(left,bottom), new Vector2(right,bottom),
            new Vector2(right,top), new Vector2(left,top)
        };

        static void Check(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException(description);
        }

        [MenuItem("MazeScape/Run footprint checks")]
        public static void Run() => Debug.Log($"Passed {CheckGeometry()} footprint checks.");

        public static int CheckGeometry()
        {
            var room = Box(-1,-1,2,2);
            var small = Box(0,0,1,1);
            Check(MazeFootprintValidator.ContainsFootprint(small, room), "Interior rectangle");
            Array.Reverse(room);
            Check(MazeFootprintValidator.ContainsFootprint(small, room), "Reverse boundary winding");
            Check(!MazeFootprintValidator.ContainsFootprint(Box(-1,0,1,1),room), "Touching clearance");
            Check(!MazeFootprintValidator.ContainsFootprint(Box(-2,0,1,1),room), "Outside corner");
            var notch = new[] {new Vector2(-1,-1),new Vector2(2,-1),new Vector2(2,2),
                new Vector2(0.6f,2),new Vector2(0.6f,0.5f),new Vector2(0.4f,0.5f),
                new Vector2(0.4f,2),new Vector2(-1,2)};
            Check(!MazeFootprintValidator.ContainsFootprint(small,notch), "Concave edge crosses footprint");
            Check(!MazeFootprintValidator.ContainsFootprint(small,Array.Empty<Vector2>()), "Unobserved boundary");

            var corners = new Vector3[4];
            var footprint = new Vector2[4];
            var floor = Box(-0.7f,-0.7f,2.3f,2.3f);
            for (int size = 3; size <= 5; size++)
            {
                MazeFootprintValidator.GetMazeFootprint(size, 0.2f, corners);
                for (int i = 0; i < 4; i++) footprint[i] = new Vector2(corners[i].x,corners[i].z);
                Check(MazeFootprintValidator.ContainsFootprint(footprint,floor) == (size == 3),
                      $"Difficulty {size} in a three metre room");
            }
            MazeFootprintValidator.GetMazeFootprint(3,0.2f,corners);
            for (int i = 0; i < 4; i++) footprint[i] = new Vector2(corners[i].z,-corners[i].x);
            Check(!MazeFootprintValidator.ContainsFootprint(footprint,floor), "Quarter turn about first cell");
            return 10;
        }
    }
}
