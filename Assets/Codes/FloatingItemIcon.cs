using UnityEngine;

public class FloatingItemIcon : MonoBehaviour
{
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private float lifeTime = 0.8f;
    [SerializeField] private float riseDistance = 0.8f;
    [SerializeField] private float startScale = 1f;
    [SerializeField] private float endScale = 0.8f;

    [SerializeField] private int sortingOrder = 100;

    private Vector3 startPosition;
    private Vector3 endPosition;
    private float timer;

    private void Awake()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }
    }

    public void Initialize(Sprite iconSprite)
    {

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        spriteRenderer.sprite = iconSprite;
        spriteRenderer.sortingOrder = sortingOrder;

        startPosition = transform.position;
        endPosition = startPosition + Vector3.up * riseDistance;

        transform.localScale = Vector3.one * startScale;

        timer = 0f;
    }

    private void Update()
    {
        timer += Time.deltaTime;

        float t = timer / lifeTime;
        t = Mathf.Clamp01(t);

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

        if (timer >= lifeTime)
        {
            Destroy(gameObject);
        }
    }
}