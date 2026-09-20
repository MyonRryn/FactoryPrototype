using UnityEngine;

/// <summary>
/// 바이오매스 연소기에 붙여서
/// E 키로 발전기 전용 UI를 열게 해.
/// </summary>
public class BiomassBurnerInteractable
    : ProximityInteractableBehaviour
{
    [SerializeField]
    private GeneratorUIController generatorUI;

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

        if (generatorUI == null)
        {
            Debug.LogWarning(
                "씬에 GeneratorUIController가 없어."
            );

            return;
        }

        GameObject targetBuilding =
            buildingInstance != null
                ? buildingInstance.gameObject
                : gameObject;

        generatorUI.Open(
            targetBuilding,
            playerInventory
        );
    }


    private void ResolveReferences()
    {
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

        if (generatorUI == null)
        {
            generatorUI =
                FindFirstObjectByType<
                    GeneratorUIController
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
