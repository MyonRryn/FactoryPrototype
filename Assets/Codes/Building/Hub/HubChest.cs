using UnityEngine;

public class HubChest : ProximityInteractableBehaviour, IHubInteractable
{
    [SerializeField] private BuildingInventory chestInventory;
    [SerializeField] private ChestUIController chestUI;

    public override string InteractionName => "상자";

    private void Awake()
    {
        ResolveReferences();
    }

    public override void Interact(PlayerInventory playerInventory)
    {
        ResolveReferences();

        if (chestInventory == null)
        {
            Debug.LogWarning("허브 상자의 BuildingInventory가 없어.");
            return;
        }

        if (chestUI == null)
        {
            Debug.LogWarning("씬에 ChestUIController가 없어.");
            return;
        }

        chestUI.Open(chestInventory, playerInventory);
    }

    private void ResolveReferences()
    {
        if (chestInventory == null)
        {
            chestInventory = GetComponentInParent<BuildingInventory>();
        }

        if (chestUI == null)
        {
            chestUI = FindFirstObjectByType<ChestUIController>();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (chestInventory == null)
        {
            chestInventory = GetComponentInParent<BuildingInventory>();
        }
    }
#endif
}
