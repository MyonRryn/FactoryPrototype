using UnityEngine;

public class FloatingItemIcon : MonoBehaviour
{
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private float lifeTime = 0.8f;
    [SerializeField] private float riseDistance = 0.8f;
    [SerializeField] private float startScale = 1f;
    [SerializeField] private float endScale = 0.8f;

    [SerializeField] private int sortingOrder = 100;

    [Header("Sprite Override Protection")]
    [Tooltip("Animator나 반복 스프라이트 애니메이터가 아이콘을 다시 덮어쓰는 일을 막아.")]
    [SerializeField] private bool disableSpriteOverrideComponents = true;

    private Vector3 startPosition;
    private Vector3 endPosition;
    private float timer;

    private void Awake()
    {
        AutoAssignRenderer();
    }

    public void Initialize(Sprite iconSprite)
    {
        AutoAssignRenderer();

        if (spriteRenderer == null)
        {
            Debug.LogWarning("FloatingItemIcon에 SpriteRenderer가 없어.", this);
            return;
        }

        if (disableSpriteOverrideComponents)
        {
            DisableSpriteOverrideComponents();
        }

        spriteRenderer.sprite = iconSprite;
        spriteRenderer.sortingOrder = sortingOrder;

        Color startColor = spriteRenderer.color;
        startColor.a = 1f;
        spriteRenderer.color = startColor;

        startPosition = transform.position;
        endPosition = startPosition + Vector3.up * riseDistance;

        transform.localScale = Vector3.one * startScale;
        timer = 0f;
    }

    private void Update()
    {
        timer += Time.deltaTime;

        float safeLifeTime = Mathf.Max(0.01f, lifeTime);
        float t = Mathf.Clamp01(timer / safeLifeTime);

        transform.position = Vector3.Lerp(startPosition, endPosition, t);
        transform.localScale = Vector3.Lerp(
            Vector3.one * startScale,
            Vector3.one * endScale,
            t
        );

        if (spriteRenderer != null)
        {
            Color color = spriteRenderer.color;
            color.a = 1f - t;
            spriteRenderer.color = color;
        }

        if (timer >= safeLifeTime)
        {
            Destroy(gameObject);
        }
    }

    private void AutoAssignRenderer()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
        }
    }

    private void DisableSpriteOverrideComponents()
    {
        Animator[] animators = GetComponentsInChildren<Animator>(true);

        for (int i = 0; i < animators.Length; i++)
        {
            animators[i].enabled = false;
        }

        AlwaysLoopingSpriteAnimator[] spriteAnimators =
            GetComponentsInChildren<AlwaysLoopingSpriteAnimator>(true);

        for (int i = 0; i < spriteAnimators.Length; i++)
        {
            spriteAnimators[i].enabled = false;
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        lifeTime = Mathf.Max(0.01f, lifeTime);
        startScale = Mathf.Max(0f, startScale);
        endScale = Mathf.Max(0f, endScale);
        AutoAssignRenderer();
    }
#endif
}
