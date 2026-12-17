using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ResearchRequirementSlotUI : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text itemNameText;
    [SerializeField] private TMP_Text amountText;
    [SerializeField] private TMP_Text hintText;

    private Action clicked;

    private void Awake()
    {
        if (button == null)
        {
            button = GetComponent<Button>();
        }

        if (button != null)
        {
            button.onClick.AddListener(HandleClick);
        }
    }

    private void OnDestroy()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(HandleClick);
        }
    }

    public void Bind(
        ItemData item,
        int depositedAmount,
        int requiredAmount,
        Action onClick
    )
    {
        ItemHover.Bind(gameObject, item);
        clicked = onClick;

        if (iconImage != null)
        {
            Sprite icon = item != null ? item.Icon : null;
            iconImage.sprite = icon;
            iconImage.gameObject.SetActive(icon != null);
        }

        if (itemNameText != null)
        {
            itemNameText.text = item != null
                ? item.DisplayName
                : "알 수 없는 아이템";
        }

        if (amountText != null)
        {
            var theme = MoteTheme.Shared;
            if (theme != null)
                amountText.color = depositedAmount >= requiredAmount ? theme.success : theme.accent;
            amountText.text = $"{depositedAmount} / {requiredAmount}";
        }

        bool canWithdraw = depositedAmount > 0 && clicked != null;

        if (button != null)
        {
            button.interactable = canWithdraw;
        }

        if (hintText != null)
        {
            hintText.text = canWithdraw
                ? "클릭해서 돌려받기"
                : string.Empty;
        }
    }

    private void HandleClick()
    {
        clicked?.Invoke();
    }
}
