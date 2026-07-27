using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class InventorySlotUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text amountText;
    [SerializeField] private TMP_Text nameText;

    public void SetItem(ItemData itemType, int amount)
    {
        Sprite iconSprite = itemType != null ? itemType.Icon : null;
        string itemName = itemType != null ? itemType.DisplayName : "알 수 없는 아이템";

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
            amountText.gameObject.SetActive(amount > 0);
            amountText.text = amount.ToString();
        }

        if (nameText != null)
        {
            nameText.gameObject.SetActive(true);
            nameText.text = itemName;
        }
    }

    public void Clear()
    {
        if (iconImage != null)
        {
            iconImage.sprite = null;
            iconImage.gameObject.SetActive(false);
        }

        if (amountText != null)
        {
            amountText.text = "";
            amountText.gameObject.SetActive(false);
        }

        if (nameText != null)
        {
            nameText.text = "";
            nameText.gameObject.SetActive(false);
        }
    }
}
