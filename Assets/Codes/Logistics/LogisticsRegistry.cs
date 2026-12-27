using Unity.Profiling;
using System.Collections.Generic;
using UnityEngine;

public interface IBeltReceiver
{
    bool TryReceive(ItemOnBelt item);
}

public interface IDirectionalReceiver : IBeltReceiver
{
    bool TryReceiveFromDirection(ItemOnBelt item, Direction inputMoveDirection, float initialTimer = 0f);
}

// Optional, non-consuming check before a producer instantiates a world item.
public interface IBeltReceiverPreview
{
    bool CanReceiveItem(ItemData item, Direction incomingMoveDirection);
}

public static class LogisticsRegistry
{
    private static readonly Dictionary<Vector3Int, IBeltReceiver> receiversByCell = new();
    internal static readonly ProfilerMarker OutputProfiler = new ProfilerMarker("MOTE.Logistics.Output");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry()
    {
        receiversByCell.Clear();
    }

    public static void Register(Vector3Int cell, IBeltReceiver receiver)
    {
        receiversByCell[cell] = receiver;
    }

    public static void Unregister(Vector3Int cell, IBeltReceiver receiver)
    {
        if (receiversByCell.TryGetValue(cell, out IBeltReceiver currentReceiver))
        {
            if (ReferenceEquals(currentReceiver, receiver))
            {
                receiversByCell.Remove(cell);
            }
        }
    }

    public static bool TryGetReceiver(Vector3Int cell, out IBeltReceiver receiver)
    {
        return receiversByCell.TryGetValue(cell, out receiver);
    }
}