using UnityEngine;

/// <summary>
/// 제작기/제련기/채굴기에 붙여서 E 키로 공통 생산 건물 UI를 열게 해.
/// </summary>
public class ProductionBuildingInteractable : ProximityInteractableBehaviour
{
    [SerializeField] private ProductionMachineUIController productionUI;

    private BuildingInstance buildingInstance;

    public override string InteractionName
    {
        get
        {
            ResolveReferences();

            if (buildingInstance != null && buildingInstance.BuildingData != null)
                return buildingInstance.BuildingData.DisplayName;

            return "건물 열기";
        }
    }

    private void Awake()
    {
        ResolveReferences();
    }

    public override void Interact(PlayerInventory playerInventory)
    {
        ResolveReferences();

        if (productionUI == null)
        {
            Debug.LogWarning("씬에 ProductionMachineUIController가 없어.");
            return;
        }

        GameObject targetBuilding =
            buildingInstance != null
                ? buildingInstance.gameObject
                : gameObject;

        productionUI.Open(targetBuilding, playerInventory);
    }

    private void ResolveReferences()
    {
        if (buildingInstance == null)
        {
            buildingInstance = GetComponent<BuildingInstance>();

            if (buildingInstance == null)
                buildingInstance = GetComponentInParent<BuildingInstance>();
        }

        if (productionUI == null)
            productionUI = FindFirstObjectByType<ProductionMachineUIController>();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (buildingInstance == null)
        {
            buildingInstance = GetComponent<BuildingInstance>();

            if (buildingInstance == null)
                buildingInstance = GetComponentInParent<BuildingInstance>();
        }
    }
#endif
}
