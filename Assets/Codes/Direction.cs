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

    public static Vector3 ToVector3(Direction direction)
    {
        switch (direction)
        {
            case Direction.Up:
                return Vector3.up;

            case Direction.Right:
                return Vector3.right;

            case Direction.Down:
                return Vector3.down;

            case Direction.Left:
                return Vector3.left;

            default:
                return Vector3.zero;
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

    public static float ToZRotation(Direction direction)
    {
        switch (direction)
        {
            case Direction.Up:
                return 0f;

            case Direction.Right:
                return -90f;

            case Direction.Down:
                return 180f;

            case Direction.Left:
                return 90f;

            default:
                return 0f;
        }
    }
}