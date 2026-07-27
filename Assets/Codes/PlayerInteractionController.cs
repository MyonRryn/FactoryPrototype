using UnityEngine;

/// <summary>
/// 플레이어 주변의 작업대·상자·광물을 고르고 E 입력과 안내 UI를 처리해.
/// 작업대와 상자를 광물보다 우선해.
/// </summary>
[RequireComponent(typeof(PlayerInventory))]
[RequireComponent(typeof(SimpleMining))]
public class PlayerInteractionController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private SimpleMining simpleMining;
    [SerializeField] private InteractionPromptUI interactionPromptUI;

    [Header("Interaction")]
    [SerializeField] private KeyCode interactionKey = KeyCode.E;
    [SerializeField] private float objectInteractionRange = 1.5f;

    private void Awake()
    {
        if (playerInventory == null)
        {
            playerInventory = GetComponent<PlayerInventory>();
        }

        if (simpleMining == null)
        {
            simpleMining = GetComponent<SimpleMining>();
        }

        if (interactionPromptUI == null)
        {
            interactionPromptUI = FindFirstObjectByType<InteractionPromptUI>();
        }
    }

    private void Update()
    {
        if (GameUIState.IsModalOpen)
        {
            HidePrompt();
            return;
        }

        // 작업대·상자를 먼저 찾기 때문에 허브 아래 광물이 있어도
        // E가 작업대/상자 상호작용에 우선 사용돼.
        ProximityInteractableBehaviour objectTarget =
            ProximityInteractableRegistry.FindClosest(
                transform.position,
                objectInteractionRange,
                playerInventory
            );

        if (objectTarget != null)
        {
            ShowPrompt(
                objectTarget.PromptWorldPosition,
                "[" + interactionKey + "] " + objectTarget.InteractionName
            );

            if (Input.GetKeyDown(interactionKey))
            {
                objectTarget.Interact(playerInventory);
            }

            return;
        }

        if (simpleMining != null &&
            simpleMining.TryGetClosestMineableResource(
                out Vector3Int resourceCell,
                out ItemType resourceType
            ))
        {
            ResourceMap resourceMap = simpleMining.ResourceMap;
            Vector3 promptPosition = transform.position + Vector3.up;

            if (resourceMap != null &&
                resourceMap.TryGetResourcePromptWorldPosition(
                    resourceCell,
                    out Vector3 resourcePromptPosition
                ))
            {
                promptPosition = resourcePromptPosition;
            }

            ShowPrompt(
                promptPosition,
                "[" + interactionKey + "] 길게 눌러 채굴"
            );

            if (Input.GetKey(interactionKey))
            {
                simpleMining.TryMineCellWithCooldown(
                    resourceCell,
                    resourceType
                );
            }

            return;
        }

        HidePrompt();
    }

    private void ShowPrompt(Vector3 worldPosition, string message)
    {
        if (interactionPromptUI != null)
        {
            interactionPromptUI.Show(worldPosition, message);
        }
    }

    private void HidePrompt()
    {
        if (interactionPromptUI != null)
        {
            interactionPromptUI.Hide();
        }
    }
}
