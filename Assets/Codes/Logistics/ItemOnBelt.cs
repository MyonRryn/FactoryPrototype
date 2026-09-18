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

    public void Initialize(ItemData item, Sprite icon)
    {
        Item = item;

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        if (icon != null)
        {
            spriteRenderer.sprite = icon;
        }
    }
}