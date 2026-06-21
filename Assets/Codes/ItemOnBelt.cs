using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public class ItemOnBelt : MonoBehaviour
{
    public ItemType ItemType { get; private set; }

    private SpriteRenderer spriteRenderer;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void Initialize(ItemType itemType, Sprite icon)
    {
        ItemType = itemType;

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