using UnityEngine;

public enum Direction
{
    Up,
    Right,
    Down,
    Left
}

public static class DirectionUtility
{
    public static Vector3Int ToVector3Int(Direction direction)
    {
        switch (direction)
        {
            case Direction.Up:
                return Vector3Int.up;

            case Direction.Right:
                return Vector3Int.right;

            case Direction.Down:
                return Vector3Int.down;

            case Direction.Left:
                return Vector3Int.left;

            default:
                return Vector3Int.zero;
        }
    }

    public static Direction Opposite(Direction direction)
    {
        switch (direction)
        {
            case Direction.Up:
                return Direction.Down;

            case Direction.Right:
                return Direction.Left;

            case Direction.Down:
                return Direction.Up;

            case Direction.Left:
                return Direction.Right;

            default:
                return Direction.Down;
        }
    }
}