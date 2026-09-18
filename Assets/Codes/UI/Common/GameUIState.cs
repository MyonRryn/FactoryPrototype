public static class GameUIState
{
    private static object modalOwner;

    public static bool IsModalOpen => modalOwner != null;

    public static bool TryOpenModal(object owner)
    {
        if (owner == null)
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
