namespace MazeScape.Maze
{
    public interface IMazeGenerator
    {
        MazeLayout GenerateMaze(int size, int seed);
    }
}
