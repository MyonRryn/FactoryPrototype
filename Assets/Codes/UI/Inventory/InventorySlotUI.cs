using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class InventorySlotUI : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler,
    IPointerEnterHandler, IPointerExitHandler
{
    [Header("References")]
    [SerializeField] private Button button;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text amountText;
    [SerializeField] private TMP_Text nameText;

    private Action clickAction;
    private MoteSurface Surface => button ? button.targetGraphic as MoteSurface : GetComponent<MoteSurface>();
    private InventorySlotUI dropTarget;

    private void Awake()
    {
        if (button == null)
        {
            button = GetComponent<Button>();
        }

        if (button != null)
        {
            button.onClick.AddListener(HandleClick);
            SyncInteraction();
        }
    }

    // Runtime-built facility panels use the same hover, split, move and click behavior
    // as the prefab-driven inventory slots.
    public void ConfigureRuntime(Button runtimeButton, Image runtimeIcon, TMP_Text runtimeAmount)
    {
        button = runtimeButton;
        iconImage = runtimeIcon;
        amountText = runtimeAmount;
        nameText = null;
        Clear();
    }

    private void OnDestroy()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(HandleClick);
        }
    }

    public void SetItem(
        ItemData itemType,
        int amount,
        Action onClick = null
    )
    {
        clickAction = onClick;
        ItemHover.Bind(gameObject, itemType);

        Sprite iconSprite = null;
        string itemName = itemType.ToString();

        if (ItemDatabase.Instance != null)
        {
            iconSprite = ItemDatabase.Instance.GetIcon(itemType);
            itemName = ItemDatabase.Instance.GetItemName(itemType);
        }

        if (iconImage != null)
        {
            iconImage.sprite = iconSprite;
            iconImage.gameObject.SetActive(iconSprite != null);
        }

        if (amountText != null)
        {
            amountText.text = amount.ToString();
            amountText.gameObject.SetActive(amount > 0);
        }

        if (nameText != null)
        {
            nameText.text = itemName;
            nameText.gameObject.SetActive(true);
        }

        SyncInteraction();
    }

    public void Clear()
    {
        clickAction = null;
        ItemHover.Bind(gameObject, null);
        owner = null;
        stack = null;
        turnPage = null;

        if (iconImage != null)
        {
            iconImage.sprite = null;
            iconImage.gameObject.SetActive(false);
        }

        if (amountText != null)
        {
            amountText.text = string.Empty;
            amountText.gameObject.SetActive(false);
        }

        if (nameText != null)
        {
            nameText.text = string.Empty;
            nameText.gameObject.SetActive(false);
        }

        SyncInteraction();
    }

    private void SyncInteraction()
    {
        if (button == null) return;

        bool clickable = clickAction != null;
        button.enabled = clickable;
        if (button.targetGraphic != null)
            button.targetGraphic.raycastTarget = true;
        // Empty cells and the standalone backpack remain valid drag destinations.
        if (!clickable && Surface)
            Surface.SetInteraction(false, false, false);
    }

    private Component owner;
    private InventorySlotData stack;
    private int index;
    private Action<int> turnPage;
    private float pressedAt;
    private InventorySlotData pressed, dragged;
    private Component dragOwner;
    public string PageHint { get; private set; }

    public void Link(Component inventory, InventorySlotData part, int position,
        Action<int> change = null, int page = 0, int pages = 1)
    {
        owner = inventory;
        stack = part;
        index = position;
        turnPage = change;
        PageHint = pages > 1 ? $"휠  ·  {page + 1} / {pages} 페이지" : null;
    }

    public void OnScroll(PointerEventData e)
    {
        if (ItemOverlay.Blocking || e.scrollDelta.y == 0) return;
        if (turnPage != null) turnPage.Invoke(e.scrollDelta.y < 0 ? 1 : -1);
        else
        {
            // A continuously scrolling runtime inventory must receive wheel input over its slots.
            var scroll = GetComponentInParent<ScrollRect>();
            if (scroll != null) scroll.OnScroll(e);
        }
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Right || ItemOverlay.Blocking ||
            stack == null || stack.IsEmpty || dragged != null) return;
        pressed = stack;
        pressedAt = Time.unscaledTime;
    }

    private void Update()
    {
        if (pressed != null && Time.unscaledTime - pressedAt >= 0.4f)
            FinishPress(true);
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Right)
            FinishPress(Time.unscaledTime - pressedAt >= 0.4f);
    }

    private void FinishPress(bool custom)
    {
        var part = pressed;
        pressed = null;
        if (part == null || part != stack || part.IsEmpty || !owner || ItemOverlay.Blocking) return;
        if (part.Amount < 2) { ItemOverlay.Notice("2개부터 나눌 수 있어"); return; }
        var inventory = owner;
        bool Divide(int amount)
        {
            if (!inventory) return false;
            return inventory is PlayerInventory player
                ? player.Split(part, amount)
                : ((BuildingInventory)inventory).Split(part, amount);
        }
        if (custom) ItemOverlay.Split(this, part, Divide);
        else if (!Divide(part.Amount / 2)) ItemOverlay.Notice("빈 슬롯이 필요해");
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (e.button != PointerEventData.InputButton.Left || ItemOverlay.Blocking ||
            stack == null || stack.IsEmpty || !owner) return;
        e.eligibleForClick = false;
        pressed = null;
        dragged = stack;
        dragOwner = owner;
        ItemOverlay.BeginDrag(dragged, iconImage ? iconImage.sprite : null);
    }

    public void OnPointerEnter(PointerEventData e)
    {
        if (Surface) Surface.SetSlotPointer(true);
    }

    public void OnPointerExit(PointerEventData e)
    {
        if (Surface) Surface.SetSlotPointer(false);
    }

    private void HighlightTarget(InventorySlotUI target)
    {
        if (dropTarget == target) return;
        if (dropTarget && dropTarget.Surface) dropTarget.Surface.SetDropTarget(false);
        dropTarget = target;
        if (dropTarget && dropTarget.Surface) dropTarget.Surface.SetDropTarget(true);
    }

    public void OnDrag(PointerEventData e)
    {
        if (dragged == null) return;
        var hit = e.pointerCurrentRaycast.gameObject;
        var target = hit ? hit.GetComponentInParent<InventorySlotUI>() : null;
        bool valid = target && target != this && dragOwner && target.owner == dragOwner
            && !ItemOverlay.Blocking && !dragged.IsEmpty;
        if (valid && target.stack != null && !target.stack.IsEmpty &&
            ItemDataIdentity.Same(dragged.Item, target.stack.Item) &&
            target.stack.Amount >= target.stack.Item.MaxStack)
            valid = false;
        HighlightTarget(valid ? target : null);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (dragged == null || e.button != PointerEventData.InputButton.Left) return;
        var source = dragged;
        HighlightTarget(null);
        dragged = null;
        ItemOverlay.EndDrag();
        var hit = e.pointerCurrentRaycast.gameObject;
        var target = hit ? hit.GetComponentInParent<InventorySlotUI>() : null;
        if (!target || !dragOwner || target.owner != dragOwner || ItemOverlay.Blocking) return;
        // An empty cell means move to the end, even if the last stack matches.
        bool merge = target.stack != null && !target.stack.IsEmpty;
        if (dragOwner is PlayerInventory player) player.Move(source, target.index, merge);
        else if (dragOwner is BuildingInventory building) building.Move(source, target.index, merge);
    }

    private void OnDisable()
    {
        HighlightTarget(null);
        if (Surface)
        {
            Surface.SetSlotPointer(false);
            Surface.SetDropTarget(false);
        }
        pressed = null;
        if (dragged != null) ItemOverlay.EndDrag();
        dragged = null;
    }

    private void HandleClick()
    {
        clickAction?.Invoke();
    }
}

