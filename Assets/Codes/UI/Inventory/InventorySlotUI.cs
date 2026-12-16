using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class InventorySlotUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Button button;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text amountText;
    [SerializeField] private TMP_Text nameText;

    private Action clickAction;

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
            button.targetGraphic.raycastTarget = clickable;
    }

    private void HandleClick()
    {
        clickAction?.Invoke();
    }
}
