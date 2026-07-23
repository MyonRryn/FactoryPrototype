public interface IHubInteractable
{
    string InteractionName { get; }

    void Interact(PlayerInventory playerInventory);
}
