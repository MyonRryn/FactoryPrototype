using UnityEngine;

/// <summary>
/// 바이오매스 연소기에 E로 접근해서
/// 기존 상자 UI를 재사용해 연료를 넣고 빼게 해.
/// </summary>
public class BiomassBurnerInteractable
    : ProximityInteractableBehaviour
{
    [SerializeField]
    private BuildingInventory fuelInventory;

    [SerializeField]
    private ChestUIController chestUI;

    private BuildingInstance buildingInstance;


    public override string InteractionName
    {
        get
        {
            ResolveReferences();

            if (buildingInstance != null &&
                buildingInstance.BuildingData != null)
            {
                return
                    buildingInstance
                        .BuildingData
                        .DisplayName;
            }

            return "바이오매스 연소기";
        }
    }


    private void Awake()
    {
        ResolveReferences();
    }


    public override void Interact(
        PlayerInventory playerInventory)
    {
        ResolveReferences();

        if (fuelInventory == null)
        {
            Debug.LogWarning(
                "[BiomassBurner] " +
                "BuildingInventory가 없어."
            );

            return;
        }

        if (chestUI == null)
        {
            Debug.LogWarning(
                "[BiomassBurner] " +
                "씬에 ChestUIController가 없어."
            );

            return;
        }

        chestUI.Open(
            fuelInventory,
            playerInventory
        );
    }


    private void ResolveReferences()
    {
        if (fuelInventory == null)
        {
            fuelInventory =
                GetComponent<BuildingInventory>();

            if (fuelInventory == null)
            {
                fuelInventory =
                    GetComponentInChildren<
                        BuildingInventory
                    >(true);
            }
        }

        if (buildingInstance == null)
        {
            buildingInstance =
                GetComponent<BuildingInstance>();

            if (buildingInstance == null)
            {
                buildingInstance =
                    GetComponentInParent<
                        BuildingInstance
                    >();
            }
        }

        if (chestUI == null)
        {
            chestUI =
                FindFirstObjectByType<
                    ChestUIController
                >();
        }
    }


#if UNITY_EDITOR
    private void OnValidate()
    {
        ResolveReferences();
    }
#endif
}
