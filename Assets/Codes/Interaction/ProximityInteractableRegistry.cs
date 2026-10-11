using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 활성화된 근접 상호작용 대상을 모아두고 현재 선택할 대상을 찾아줘.
/// </summary>
public static class ProximityInteractableRegistry
{
    private static readonly List<ProximityInteractableBehaviour> interactables =
        new List<ProximityInteractableBehaviour>();

    public static void Register(ProximityInteractableBehaviour interactable)
    {
        if (interactable == null || interactables.Contains(interactable))
        {
            return;
        }

        interactables.Add(interactable);
    }

    public static void Unregister(ProximityInteractableBehaviour interactable)
    {
        if (interactable == null)
        {
            return;
        }

        interactables.Remove(interactable);
    }

    /// <summary>
    /// Grid 칸 수를 기준으로 마우스 아래의 상호작용 대상을 찾아.
    /// 마우스가 플레이어 기준 range 칸 밖이면 선택하지 않아.
    /// </summary>
    public static ProximityInteractableBehaviour FindUnderPointer(
        Vector3 pointerWorldPosition,
        Vector3 playerPosition,
        int range,
        Grid grid,
        PlayerInventory playerInventory
    )
    {
        if (grid == null ||
            !IsWithinGridRange(playerPosition, pointerWorldPosition, range, grid))
        {
            return null;
        }

        ProximityInteractableBehaviour best = null;
        float bestDistanceToPointerSqr = float.PositiveInfinity;

        for (int i = interactables.Count - 1; i >= 0; i--)
        {
            ProximityInteractableBehaviour candidate = interactables[i];

            if (candidate == null)
            {
                interactables.RemoveAt(i);
                continue;
            }

            if (!candidate.CanInteract(playerInventory) ||
                !candidate.ContainsPointer(pointerWorldPosition))
            {
                continue;
            }

            Vector3 pointerDelta =
                candidate.InteractionWorldPosition - pointerWorldPosition;
            pointerDelta.z = 0f;

            float distanceSqr = pointerDelta.sqrMagnitude;

            if (distanceSqr >= bestDistanceToPointerSqr)
            {
                continue;
            }

            bestDistanceToPointerSqr = distanceSqr;
            best = candidate;
        }

        return best;
    }

    /// <summary>
    /// Grid 칸 수를 기준으로 플레이어 주변의 가장 가까운 상호작용 대상을 찾아.
    /// </summary>
    public static ProximityInteractableBehaviour FindClosest(
        Vector3 playerPosition,
        int range,
        Grid grid,
        PlayerInventory playerInventory
    )
    {
        if (grid == null)
        {
            return null;
        }

        ProximityInteractableBehaviour closest = null;
        int closestDistanceSqr = int.MaxValue;
        Vector3Int playerCell = grid.WorldToCell(playerPosition);
        range = Mathf.Max(0, range);

        for (int i = interactables.Count - 1; i >= 0; i--)
        {
            ProximityInteractableBehaviour candidate = interactables[i];

            if (candidate == null)
            {
                interactables.RemoveAt(i);
                continue;
            }

            if (!candidate.SupportsAutomaticSelection ||
                !candidate.CanInteract(playerInventory))
            {
                continue;
            }

            Vector3Int candidateCell =
                grid.WorldToCell(candidate.InteractionWorldPosition);

            int dx = candidateCell.x - playerCell.x;
            int dy = candidateCell.y - playerCell.y;

            if (Mathf.Abs(dx) > range || Mathf.Abs(dy) > range)
            {
                continue;
            }

            int distanceSqr = dx * dx + dy * dy;

            if (distanceSqr >= closestDistanceSqr)
            {
                continue;
            }

            closestDistanceSqr = distanceSqr;
            closest = candidate;
        }

        return closest;
    }

    // 기존 코드와의 호환을 위해 월드 거리 기반 오버로드도 유지해.
    public static ProximityInteractableBehaviour FindUnderPointer(
        Vector3 pointerWorldPosition,
        Vector3 playerPosition,
        float range,
        PlayerInventory playerInventory
    )
    {
        Vector3 pointerDeltaFromPlayer = pointerWorldPosition - playerPosition;
        pointerDeltaFromPlayer.z = 0f;

        float rangeSqr = range * range;

        if (pointerDeltaFromPlayer.sqrMagnitude > rangeSqr)
        {
            return null;
        }

        ProximityInteractableBehaviour best = null;
        float bestDistanceToPointerSqr = float.PositiveInfinity;

        for (int i = interactables.Count - 1; i >= 0; i--)
        {
            ProximityInteractableBehaviour candidate = interactables[i];

            if (candidate == null)
            {
                interactables.RemoveAt(i);
                continue;
            }

            if (!candidate.CanInteract(playerInventory) ||
                !candidate.ContainsPointer(pointerWorldPosition))
            {
                continue;
            }

            Vector3 pointerDelta =
                candidate.InteractionWorldPosition - pointerWorldPosition;
            pointerDelta.z = 0f;

            float distanceSqr = pointerDelta.sqrMagnitude;

            if (distanceSqr >= bestDistanceToPointerSqr)
            {
                continue;
            }

            bestDistanceToPointerSqr = distanceSqr;
            best = candidate;
        }

        return best;
    }

    public static ProximityInteractableBehaviour FindClosest(
        Vector3 playerPosition,
        float range,
        PlayerInventory playerInventory
    )
    {
        ProximityInteractableBehaviour closest = null;
        float closestDistanceSqr = range * range;

        for (int i = interactables.Count - 1; i >= 0; i--)
        {
            ProximityInteractableBehaviour candidate = interactables[i];

            if (candidate == null)
            {
                interactables.RemoveAt(i);
                continue;
            }

            if (!candidate.SupportsAutomaticSelection ||
                !candidate.CanInteract(playerInventory))
            {
                continue;
            }

            Vector3 delta = candidate.InteractionWorldPosition - playerPosition;
            delta.z = 0f;

            float distanceSqr = delta.sqrMagnitude;

            if (distanceSqr > closestDistanceSqr)
            {
                continue;
            }

            closestDistanceSqr = distanceSqr;
            closest = candidate;
        }

        return closest;
    }

    private static bool IsWithinGridRange(
        Vector3 fromWorldPosition,
        Vector3 toWorldPosition,
        int range,
        Grid grid
    )
    {
        range = Mathf.Max(0, range);

        Vector3Int fromCell = grid.WorldToCell(fromWorldPosition);
        Vector3Int toCell = grid.WorldToCell(toWorldPosition);

        int dx = Mathf.Abs(toCell.x - fromCell.x);
        int dy = Mathf.Abs(toCell.y - fromCell.y);

        return dx <= range && dy <= range;
    }
}

