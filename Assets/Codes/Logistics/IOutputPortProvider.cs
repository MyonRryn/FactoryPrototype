using System.Collections.Generic;
using UnityEngine;

public readonly struct OutputPort
{
    public readonly Vector3Int Cell;
    public readonly Direction Direction;

    public OutputPort(Vector3Int cell, Direction direction)
    {
        Cell = cell;
        Direction = direction;
    }

    public Vector3Int TargetCell => Cell + DirectionUtility.ToVector3Int(Direction);
}

public interface IOutputPortProvider
{
    IEnumerable<OutputPort> GetOutputPorts();
}
