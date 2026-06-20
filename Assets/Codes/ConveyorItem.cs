using UnityEngine;

public class ConveyorItem : MonoBehaviour
{
    [SerializeField] private ItemType itemType;

    public ItemType ItemType => itemType;

    public void Initialize(ItemType type)
    {
        itemType = type;
    }
}