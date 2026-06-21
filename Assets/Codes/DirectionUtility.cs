using UnityEngine;

public static class DirectionUtility
{
    public static readonly Direction[] AllDirections =
    {
        Direction.Up,
        Direction.Right,
        Direction.Down,
        Direction.Left
    };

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

    public static Direction TurnLeft(Direction direction)
    {
        switch (direction)
        {
            case Direction.Up:
                return Direction.Left;

            case Direction.Right:
                return Direction.Up;

            case Direction.Down:
                return Direction.Right;

            case Direction.Left:
                return Direction.Down;

            default:
                return Direction.Left;
        }
    }

    public static Direction TurnRight(Direction direction)
    {
        switch (direction)
        {
            case Direction.Up:
                return Direction.Right;

            case Direction.Right:
                return Direction.Down;

            case Direction.Down:
                return Direction.Left;

            case Direction.Left:
                return Direction.Up;

            default:
                return Direction.Right;
        }
    }

    public static bool IsPerpendicular(Direction from, Direction to)
    {
        return TurnLeft(from) == to || TurnRight(from) == to;
    }

    public static ConveyorTurnDirection GetTurnDirection(Direction from, Direction to)
    {
        if (TurnLeft(from) == to)
        {
            return ConveyorTurnDirection.Left;
        }

        if (TurnRight(from) == to)
        {
            return ConveyorTurnDirection.Right;
        }

        return ConveyorTurnDirection.None;
    }

    public static float ToZRotationFromRight(Direction direction)
    {
        switch (direction)
        {
            case Direction.Right:
                return 0f;

            case Direction.Up:
                return 90f;

            case Direction.Left:
                return 180f;

            case Direction.Down:
                return 270f;

            default:
                return 0f;
        }
    }
}

public static class DirectionExtensions
{
    public static Vector3Int ToCellOffset(this Direction direction)
    {
        return DirectionUtility.ToVector3Int(direction);
    }

    public static Direction Opposite(this Direction direction)
    {
        return DirectionUtility.Opposite(direction);
    }
}
