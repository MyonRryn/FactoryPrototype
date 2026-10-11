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
    public override bool SupportsAutomaticSelection => false;


    public override bool ContainsPointer(Vector3 worldPosition)
    {
        // 충돌용 콜라이더나 근접 자동 선택으로 옆 칸까지 선택하지 않아.
        Vector3 localPoint = transform.InverseTransformPoint(worldPosition);
        return localPoint.x >= -0.5f && localPoint.x < 0.5f &&
               localPoint.y >= -0.5f && localPoint.y < 0.5f;
    }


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

        generatorUI.Open(
            gameObject,
            playerInventory
        );
    }


    private void ResolveReferences()
    {
        if (buildingInstance == null)
        {
            buildingInstance =
                GetComponent<BuildingInstance>();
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

