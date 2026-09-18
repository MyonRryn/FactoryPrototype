using UnityEngine;

/// <summary>
/// 플레이어가 가까이 갔을 때 E 안내를 표시하고 상호작용할 수 있는 대상이야.
/// </summary>
public interface IProximityInteractable
{
    string InteractionName { get; }
    Vector3 InteractionWorldPosition { get; }
    Vector3 PromptWorldPosition { get; }

    bool CanInteract(PlayerInventory playerInventory);
    void Interact(PlayerInventory playerInventory);
}
