using UnityEngine;

/// <summary>
/// 허브의 로봇 좌석이자 연구 상호작용 지점이야.
/// 작업대와 상자처럼 가까이 가면 [E] 연구 안내가 표시돼.
/// </summary>
public class HubRobotSeat : ProximityInteractableBehaviour, IHubInteractable
{
    [SerializeField] private Transform seatAnchor;
    [SerializeField] private ResearchStation researchStation;
    [SerializeField] private ResearchUIController researchUI;

    public override string InteractionName => "연구";
    public Transform SeatAnchor => seatAnchor;

    private void Awake()
    {
        ResolveReferences();
    }

    public override void Interact(PlayerInventory playerInventory)
    {
        ResolveReferences();

        if (researchStation == null)
        {
            Debug.LogWarning("HubRobotSeat에 ResearchStation이 없어.", this);
            return;
        }

        if (researchUI == null)
        {
            Debug.LogWarning("씬에 ResearchUIController가 없어.", this);
            return;
        }

        researchUI.Open(researchStation, playerInventory);
    }

    private void ResolveReferences()
    {
        if (researchStation == null)
        {
            researchStation = GetComponent<ResearchStation>();
        }

        if (researchStation == null)
        {
            researchStation = GetComponentInParent<ResearchStation>();
        }

        if (researchStation == null && Application.isPlaying)
        {
            researchStation = gameObject.AddComponent<ResearchStation>();
        }

        if (researchStation != null)
        {
            researchStation.ConfigureDockPoint(seatAnchor);
        }

        if (researchUI == null)
        {
            researchUI = FindFirstObjectByType<ResearchUIController>();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (researchStation == null)
        {
            researchStation = GetComponent<ResearchStation>();
        }
    }
#endif
}
