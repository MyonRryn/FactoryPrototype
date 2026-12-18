using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class PipeBuilding : MonoBehaviour
{
    [SerializeField] private Sprite linear;
    [SerializeField] private Sprite bend;
    [SerializeField] private Sprite tee;
    [SerializeField] private Sprite cross;

    // Actual links are independent of the decorative open ends of a linear sprite.
    public int ConnectionMask { get; private set; }

    public void ApplyConnections(int mask, int preferredRotation)
    {
        ConnectionMask = mask & 15;
        int count = PipeTopology.CountConnections(ConnectionMask);
        int turns = ((preferredRotation % 4) + 4) % 4;
        Sprite sprite = linear;

        if (count == 1)
            turns = (ConnectionMask & 5) != 0 ? 1 : 0;
        else if (count == 2)
        {
            if (ConnectionMask == 5 || ConnectionMask == 10)
                turns = PipeTopology.FindRotation(10, ConnectionMask);
            else
            {
                sprite = bend;
                turns = PipeTopology.FindRotation(12, ConnectionMask);
            }
        }
        else if (count == 3)
        {
            sprite = tee;
            turns = PipeTopology.FindRotation(14, ConnectionMask);
        }
        else if (count == 4)
        {
            sprite = cross;
            turns = 0;
        }

        GetComponent<SpriteRenderer>().sprite = sprite != null ? sprite : linear;
        transform.rotation = Quaternion.Euler(0, 0, turns * 90f);
    }
}

public static class PipeTopology
{
    // Mask: up=1, right=2, down=4, left=8.
    public static readonly Vector3Int[] Directions =
    {
        Vector3Int.up, Vector3Int.right, Vector3Int.down, Vector3Int.left
    };

    public static int GetMask(Vector3Int cell, Func<Vector3Int, bool> hasPipe)
    {
        int mask = 0;
        for (int i = 0; i < Directions.Length; i++)
            if (hasPipe(cell + Directions[i])) mask |= 1 << i;
        return mask;
    }

    public static int CountConnections(int mask)
    {
        int count = 0;
        for (int i = 0; i < 4; i++)
            if ((mask & (1 << i)) != 0) count++;
        return count;
    }

    public static int FindRotation(int canonical, int target)
    {
        for (int turns = 0; turns < 4; turns++)
        {
            if (canonical == target) return turns;
            canonical = ((canonical >> 1) | (canonical << 3)) & 15;
        }
        return 0;
    }

    // A new cell creates a loop if two of its neighbors already belong to
    // the same connected component, even if that connection is far away.
    public static bool WouldCreateCycle(Vector3Int cell, Func<Vector3Int, bool> hasPipe)
    {
        if (CountConnections(GetMask(cell, hasPipe)) < 2) return false;
        var visited = new HashSet<Vector3Int>();
        var queue = new Queue<Vector3Int>();

        foreach (Vector3Int direction in Directions)
        {
            Vector3Int start = cell + direction;
            if (!hasPipe(start)) continue;
            if (!visited.Add(start)) return true;
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                Vector3Int current = queue.Dequeue();
                foreach (Vector3Int offset in Directions)
                {
                    Vector3Int next = current + offset;
                    if (next != cell && hasPipe(next) && visited.Add(next))
                        queue.Enqueue(next);
                }
            }
        }
        return false;
    }
}
