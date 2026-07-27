using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class ItemOnBelt : MonoBehaviour
{
    public ItemData Item { get; private set; }

    private SpriteRenderer spriteRenderer;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void Initialize(ItemData item, Sprite sprite = null)
    {
        Item = item;

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        Sprite resolvedSprite = sprite;

        if (resolvedSprite == null && item != null)
        {
            resolvedSprite = item.WorldSprite;
        }

        if (resolvedSprite != null)
        {
            spriteRenderer.sprite = resolvedSprite;
        }
    }
}
