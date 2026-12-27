using System;
using System.Collections.Generic;
using UnityEngine;

public enum PipeShape
{
    Linear,
    Bend,
    Tline,
    Cross
}

[RequireComponent(typeof(SpriteRenderer))]
public class PipeBuilding : MonoBehaviour
{
    [SerializeField] private Sprite linear;
    [SerializeField] private Sprite bend;
    [SerializeField] private Sprite tee;
    [SerializeField] private Sprite cross;

    // PortMask describes the player-selected openings; ConnectionMask only
    // describes real links to compatible neighbors.
    public PipeShape Shape { get; private set; } = PipeShape.Linear;
    public int PortMask { get; private set; } = 10;
    public int ConnectionMask { get; private set; }

    public void ApplyShape(PipeShape shape, int rotationIndex)
    {
        Shape = shape;
        PortMask = PipeTopology.GetPortMask(shape, rotationIndex);
        ConnectionMask &= PortMask;
        Sprite sprite = linear;
        switch (shape)
        {
            case PipeShape.Bend: sprite = bend; break;
            case PipeShape.Tline: sprite = tee; break;
            case PipeShape.Cross: sprite = cross; break;
        }

        // Never overwrite an existing visible sprite with null during a reimport.
        var renderer = GetComponent<SpriteRenderer>();
        if (renderer != null && (sprite != null || linear != null))
            renderer.sprite = sprite != null ? sprite : linear;
        transform.rotation = Quaternion.Euler(0, 0, PipeTopology.NormalizeRotation(rotationIndex) * 90f);
    }

    public void SetConnections(int mask)
    {
        ConnectionMask = mask & PortMask;
    }
}

public static class PipeTopology
{
    // Mask: up=1, right=2, down=4, left=8.
    public static readonly Vector3Int[] Directions =
    {
        Vector3Int.up, Vector3Int.right, Vector3Int.down, Vector3Int.left
    };

    public static int NormalizeRotation(int turns) => ((turns % 4) + 4) % 4;

    public static int GetPortMask(PipeShape shape, int rotationIndex)
    {
        int mask;
        switch (shape)
        {
            case PipeShape.Bend: mask = 12; break; // left + down
            case PipeShape.Tline: mask = 14; break; // left + right + down
            case PipeShape.Cross: mask = 15; break;
            default: mask = 10; break; // left + right
        }

        for (int turns = NormalizeRotation(rotationIndex); turns > 0; turns--)
            mask = ((mask >> 1) | (mask << 3)) & 15;

        return mask;
    }

    // Every legal two-, three- or four-way mask maps to an existing sprite and rotation.
    public static bool TryGetShapeForMask(int mask, out PipeShape shape, out int rotation)
    {
        for (int type = 0; type < 4; type++)
            for (int turns = 0; turns < 4; turns++)
                if (GetPortMask((PipeShape)type, turns) == mask)
                {
                    shape = (PipeShape)type;
                    rotation = turns;
                    return true;
                }
        shape = PipeShape.Linear;
        rotation = 0;
        return false;
    }

    public static int GetConnectionMask(Vector3Int cell, int ports, Func<Vector3Int, int> getPorts)
    {
        int mask = 0;
        for (int i = 0; i < Directions.Length; i++)
        {
            if ((ports & (1 << i)) == 0) continue;
            int opposite = 1 << ((i + 2) % 4);
            if ((getPorts(cell + Directions[i]) & opposite) != 0)
                mask |= 1 << i;
        }
        return mask;
    }

    public static int CountConnections(int mask)
    {
        int count = 0;
        for (int i = 0; i < 4; i++)
            if ((mask & (1 << i)) != 0) count++;
        return count;
    }

    // A cycle is only possible via mutually connected openings. Adjacent but
    // disconnected pipes (such as parallel lines) do not form graph edges.
    public static bool WouldCreateCycle(Vector3Int cell, int candidatePorts, Func<Vector3Int, int> getPorts)
    {
        int candidateConnections = GetConnectionMask(cell, candidatePorts, getPorts);
        if (CountConnections(candidateConnections) < 2) return false;

        var visited = new HashSet<Vector3Int>();
        var queue = new Queue<Vector3Int>();

        for (int i = 0; i < Directions.Length; i++)
        {
            if ((candidateConnections & (1 << i)) == 0) continue;
            Vector3Int start = cell + Directions[i];
            if (!visited.Add(start)) return true;
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                Vector3Int current = queue.Dequeue();
                int connected = GetConnectionMask(current, getPorts(current), getPorts);
                for (int j = 0; j < Directions.Length; j++)
                {
                    if ((connected & (1 << j)) == 0) continue;
                    Vector3Int next = current + Directions[j];
                    if (next != cell && visited.Add(next))
                        queue.Enqueue(next);
                }
            }
        }

        return false;
    }
}
