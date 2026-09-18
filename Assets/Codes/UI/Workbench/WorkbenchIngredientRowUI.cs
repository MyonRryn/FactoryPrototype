using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WorkbenchIngredientRowUI : MonoBehaviour
{
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text itemNameText;
    [SerializeField] private TMP_Text amountText;

    public void Bind(
        ItemData item,
        int currentAmount,
        int requiredAmount
    )
    {
        if (iconImage != null)
        {
            Sprite icon = item != null ? item.icon : null;
            iconImage.sprite = icon;
            iconImage.gameObject.SetActive(icon != null);
        }

        if (itemNameText != null)
        {
            string itemName = item != null
                ? item.DisplayName
                : "알 수 없는 아이템";

            itemNameText.text =
                $"{itemName} x {requiredAmount}";
        }

        if (amountText != null)
        {
            amountText.text =
                $"{currentAmount} / {requiredAmount}";
        }
    }
}