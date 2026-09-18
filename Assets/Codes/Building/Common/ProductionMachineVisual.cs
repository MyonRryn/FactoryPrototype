using UnityEngine;

/// <summary>
/// 제작 건물의 비가동 스프라이트와 가동 프레임 애니메이션을 관리해.
/// 제련기뿐 아니라 이후 제작기에도 그대로 재사용할 수 있어.
/// </summary>
public class ProductionMachineVisual : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Idle")]
    [SerializeField] private Sprite idleSprite;

    [Header("Active Animation")]
    [SerializeField] private Sprite[] activeFrames;

    [Min(0.01f)]
    [SerializeField] private float framesPerSecond = 8f;

    private bool isActive;
    private float frameTimer;
    private int frameIndex;

    public bool IsActive => isActive;

    private void Awake()
    {
        AutoAssignReferences();

        if (idleSprite == null && spriteRenderer != null)
        {
            idleSprite = spriteRenderer.sprite;
        }

        ApplyIdleSprite();
    }

    private void Update()
    {
        if (!isActive || spriteRenderer == null)
        {
            return;
        }

        if (activeFrames == null || activeFrames.Length == 0)
        {
            return;
        }

        float secondsPerFrame = 1f / Mathf.Max(0.01f, framesPerSecond);
        frameTimer += Time.deltaTime;

        while (frameTimer >= secondsPerFrame)
        {
            frameTimer -= secondsPerFrame;
            frameIndex = (frameIndex + 1) % activeFrames.Length;
            ApplyActiveFrame();
        }
    }

    public void SetActive(bool active)
    {
        AutoAssignReferences();

        if (isActive == active)
        {
            return;
        }

        isActive = active;
        frameTimer = 0f;
        frameIndex = 0;

        if (isActive)
        {
            ApplyActiveFrame();
        }
        else
        {
            ApplyIdleSprite();
        }
    }

    private void ApplyActiveFrame()
    {
        if (spriteRenderer == null)
        {
            return;
        }

        if (activeFrames == null || activeFrames.Length == 0)
        {
            ApplyIdleSprite();
            return;
        }

        frameIndex = Mathf.Clamp(frameIndex, 0, activeFrames.Length - 1);

        Sprite frame = activeFrames[frameIndex];

        if (frame != null)
        {
            spriteRenderer.sprite = frame;
        }
    }

    private void ApplyIdleSprite()
    {
        if (spriteRenderer == null || idleSprite == null)
        {
            return;
        }

        spriteRenderer.sprite = idleSprite;
    }

    private void AutoAssignReferences()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        AutoAssignReferences();
        framesPerSecond = Mathf.Max(0.01f, framesPerSecond);

        if (!Application.isPlaying && spriteRenderer != null && idleSprite != null)
        {
            spriteRenderer.sprite = idleSprite;
        }
    }
#endif
}
