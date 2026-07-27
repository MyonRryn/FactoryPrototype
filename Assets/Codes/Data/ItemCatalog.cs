using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ItemCatalog", menuName = "Factory Game/Item Catalog")]
public class ItemCatalog : ScriptableObject
{
    [SerializeField] private List<ItemData> items = new List<ItemData>();

    public IReadOnlyList<ItemData> Items => items;

#if UNITY_EDITOR
    public void SetItems(List<ItemData> newItems)
    {
        items = newItems ?? new List<ItemData>();
    }
#endif
}
