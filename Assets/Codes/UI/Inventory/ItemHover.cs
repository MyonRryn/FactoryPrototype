using UnityEngine;
using UnityEngine.EventSystems;

public sealed class ItemHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private ItemData item;
    private bool inside;
    private bool shifted;
    private InventorySlotUI slot;

    public static void Bind(GameObject target, ItemData data)
    {
        if (!target.TryGetComponent<ItemHover>(out var hover))
            hover = target.AddComponent<ItemHover>();
        hover.slot = target.GetComponent<InventorySlotUI>();
        hover.item = data;
        if (!data) ItemOverlay.Leave(hover);
    }

    public void OnPointerEnter(PointerEventData e) { inside = true; Refresh(); }
    public void OnPointerExit(PointerEventData e) => ResetHover();
    private void OnDisable() => ResetHover();
    private void ResetHover()
    {
        inside = shifted = false;
        ItemOverlay.Leave(this);
    }

    private void Update() { if (inside) Refresh(); }

    private void Refresh()
    {
        if (!item || ItemOverlay.Blocking || Input.GetMouseButton(0)) return;
        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        if ((shift && !shifted) || Input.GetMouseButtonDown(2))
            ItemOverlay.Guide(this, item);
        else ItemOverlay.Hover(this, item, slot ? slot.PageHint : null);
        shifted = shift;
    }
}
