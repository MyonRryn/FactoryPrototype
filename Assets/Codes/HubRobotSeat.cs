using UnityEngine;

public class HubRobotSeat : MonoBehaviour, IHubInteractable
{
    [SerializeField] private Transform seatAnchor;

    public string InteractionName => "로봇 자리";
    public Transform SeatAnchor => seatAnchor;

    public void Interact(PlayerInventory playerInventory)
    {
        Debug.Log(
            "로봇 자리와 상호작용했어. " +
            "로봇 시스템이 완성되면 이 지점에 배치 UI를 연결하면 돼."
        );
    }
}
