using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuildingCostRowUI : MonoBehaviour
{
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text itemNameText;
    [SerializeField] private TMP_Text amountText;

    public void Bind(ItemAmount itemAmount, int ownedAmount, bool showOwnedAmount)
    {
        if (itemAmount == null || itemAmount.item == null)
        {
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);

        if (iconImage != null)
        {
            iconImage.raycastTarget = true;
            ItemHover.Bind(iconImage.gameObject, itemAmount.item);
            iconImage.sprite = itemAmount.item.Icon;
            iconImage.enabled = itemAmount.item.Icon != null;
        }

        if (itemNameText != null)
        {
            itemNameText.text = itemAmount.item.DisplayName;
        }

        if (amountText != null)
        {
            var theme = MoteTheme.Shared;
            if (theme != null)
                amountText.color = showOwnedAmount && ownedAmount < itemAmount.amount
                    ? theme.danger : theme.success;
            amountText.text = showOwnedAmount
                ? ownedAmount + " / " + Mathf.Max(0, itemAmount.amount)
                : "+" + Mathf.Max(0, itemAmount.amount);
        }
    }
}
