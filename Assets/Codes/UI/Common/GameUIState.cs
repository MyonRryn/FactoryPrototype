using UnityEngine;

public static class GameUIState
{
    private static object modalOwner;
    private static int blockedPlayerInteractionFrame = -1;

    public static bool IsModalOpen => modalOwner != null || ItemOverlay.Blocking;

    /// <summary>
    /// UI가 E로 닫힌 바로 그 프레임에 플레이어 상호작용이 다시 실행되는 걸 막아.
    /// </summary>
    public static bool IsPlayerInteractionBlockedThisFrame =>
        blockedPlayerInteractionFrame == Time.frameCount;

    public static void BlockPlayerInteractionForCurrentFrame()
    {
        blockedPlayerInteractionFrame = Time.frameCount;
    }

    public static bool TryOpenModal(object owner)
    {
        if (owner == null || ItemOverlay.Blocking)
        {
            return false;
        }

        if (modalOwner != null && !ReferenceEquals(modalOwner, owner))
        {
            return false;
        }

        modalOwner = owner;
        return true;
    }

    public static void CloseModal(object owner)
    {
        if (owner == null)
        {
            return;
        }

        if (ReferenceEquals(modalOwner, owner))
        {
            modalOwner = null;
        }
    }

    public static bool IsOwnedBy(object owner)
    {
        return owner != null && ReferenceEquals(modalOwner, owner);
    }
}
