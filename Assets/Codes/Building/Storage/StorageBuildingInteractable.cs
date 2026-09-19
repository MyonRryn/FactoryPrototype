using UnityEngine;

/// <summary>
/// 일반 저장소를 E 키로 열 수 있게 하는 근접 상호작용 컴포넌트야.
/// 저장소의 BuildingInventory를 ChestUIController에 연결해.
/// </summary>
[RequireComponent(typeof(BuildingInventory))]
public class StorageBuildingInteractable : ProximityInteractableBehaviour
{
    [Header("Storage Interaction")]
    [SerializeField] private BuildingInventory storageInventory;
    [SerializeField] private ChestUIController chestUI;

    private BuildingInstance buildingInstance;

    public override string InteractionName
    {
        get
        {
            ResolveReferences();

            if (buildingInstance != null &&
                buildingInstance.BuildingData != null)
            {
                return buildingInstance.BuildingData.DisplayName;
            }

            return "저장소 열기";
        }
    }

    private void Awake()
    {
        ResolveReferences();
    }

    public override bool CanInteract(PlayerInventory playerInventory)
    {
        ResolveReferences();

        return base.CanInteract(playerInventory) &&
               storageInventory != null;
    }

    public override void Interact(PlayerInventory playerInventory)
    {
        ResolveReferences();

        if (playerInventory == null)
        {
            return;
        }

        if (storageInventory == null)
        {
            Debug.LogWarning(
                $"{name}: 저장소의 BuildingInventory를 찾지 못했어.",
                this
            );
            return;
        }

        if (chestUI == null)
        {
            Debug.LogWarning(
                $"{name}: 씬에서 ChestUIController를 찾지 못했어.",
                this
            );
            return;
        }

        chestUI.Open(storageInventory, playerInventory);
    }

    private void ResolveReferences()
    {
        if (storageInventory == null)
        {
            storageInventory = GetComponent<BuildingInventory>();

            if (storageInventory == null)
            {
                storageInventory = GetComponentInParent<BuildingInventory>();
            }
        }

        if (buildingInstance == null)
        {
            buildingInstance = GetComponent<BuildingInstance>();

            if (buildingInstance == null)
            {
                buildingInstance = GetComponentInParent<BuildingInstance>();
            }
        }

        if (chestUI == null)
        {
            chestUI = FindFirstObjectByType<ChestUIController>();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        ResolveReferences();
    }
#endif
}
