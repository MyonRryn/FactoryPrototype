using UnityEngine;

public class ConveyorItem : MonoBehaviour
{
    [SerializeField] private ItemData item;

    public ItemData Item => item;

    public void Initialize(ItemData newItem)
    {
        item = newItem;
    }
}
