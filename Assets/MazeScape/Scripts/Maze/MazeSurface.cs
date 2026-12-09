using System;
using UnityEngine;

namespace MazeScape.Maze
{
    public static class MazeSurface
    {
        private static Material shared;
        private static readonly int Tint = Shader.PropertyToID("_Color");

        private static readonly int WallBands = Shader.PropertyToID("_WallBands");

        public static void Apply(Renderer renderer, Color color, bool wallBands = false)
        {
            if (shared == null)
            {
                Shader shader = Resources.Load<Shader>("MazeSurface");
                if (shader == null || !shader.isSupported)
                    throw new InvalidOperationException("The MazeScape surface shader is unavailable on this device.");
                shared = new Material(shader) { name = "MazeScape Solid Surface" };
            }

            renderer.sharedMaterial = shared;
            var tint = new MaterialPropertyBlock();
            tint.SetColor(Tint, color);
            tint.SetFloat(WallBands, wallBands ? 1f : 0f);
            renderer.SetPropertyBlock(tint);
        }
    }
}
