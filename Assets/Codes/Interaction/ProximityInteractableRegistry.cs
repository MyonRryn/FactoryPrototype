using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 활성화된 근접 상호작용 대상을 모아두고 가장 가까운 대상을 찾아줘.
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

            if (!candidate.CanInteract(playerInventory))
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
}
