using UnityEngine;

/// <summary>
/// 작업대와 상자처럼 월드에 놓이는 근접 상호작용 대상의 공통 기반이야.
/// </summary>
public abstract class ProximityInteractableBehaviour : MonoBehaviour, IProximityInteractable
{
    [Header("Proximity Interaction")]
    [Tooltip("거리 계산 기준점이야. 비워두면 이 오브젝트의 위치를 사용해.")]
    [SerializeField] private Transform interactionPoint;

    [Tooltip("E 안내 UI가 따라갈 위치야. 비워두면 스프라이트 위쪽을 자동 계산해.")]
    [SerializeField] private Transform promptAnchor;

    [Tooltip("Prompt Anchor가 없을 때 스프라이트 위에 더해지는 높이야.")]
    [SerializeField] private float automaticPromptPadding = 0.15f;

    public abstract string InteractionName { get; }

    public Vector3 InteractionWorldPosition =>
        interactionPoint != null ? interactionPoint.position : transform.position;

    public Vector3 PromptWorldPosition
    {
        get
        {
            if (promptAnchor != null)
            {
                return promptAnchor.position;
            }

            SpriteRenderer spriteRenderer = GetComponentInChildren<SpriteRenderer>();

            if (spriteRenderer != null)
            {
                Bounds bounds = spriteRenderer.bounds;
                return new Vector3(
                    bounds.center.x,
                    bounds.max.y + automaticPromptPadding,
                    transform.position.z
                );
            }

            return transform.position + Vector3.up * 0.75f;
        }
    }

    protected virtual void OnEnable()
    {
        ProximityInteractableRegistry.Register(this);
    }

    protected virtual void OnDisable()
    {
        ProximityInteractableRegistry.Unregister(this);
    }

    public virtual bool CanInteract(PlayerInventory playerInventory)
    {
        return playerInventory != null && isActiveAndEnabled;
    }

    public abstract void Interact(PlayerInventory playerInventory);
}
