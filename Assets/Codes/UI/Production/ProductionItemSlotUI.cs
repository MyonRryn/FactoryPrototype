using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 제작/제련/채굴 UI에서 사용하는 한 개의 아이템 표시 슬롯이야.
/// 중앙 아이콘, 우하단 내부 개수, 아래 이름 + 1회 필요/생산 개수를 담당해.
/// </summary>
public class ProductionItemSlotUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Button button;
    [SerializeField] private Image itemImage;
    [SerializeField] private TMP_Text internalAmountText;
    [SerializeField] private TMP_Text recipeAmountText;

    [Header("Icon Style")]
    [SerializeField] private bool tintAsSilhouette = true;
    [SerializeField] private Color silhouetteColor =
        new Color(1f, 1f, 1f, 1f);

    private Action clickAction;

    private void Awake()
    {
        if (button == null)
            button = GetComponent<Button>();

        if (button != null)
            button.onClick.AddListener(HandleClick);
    }

    private void OnDestroy()
    {
        if (button != null)
            button.onClick.RemoveListener(HandleClick);
    }

    public void Bind(
        ItemData itemData,
        int recipeAmount,
        int internalAmount,
        Action onClick = null
    )
    {
        ItemHover.Bind(gameObject, itemData);
        clickAction = onClick;

        Sprite icon = itemData != null ? itemData.Icon : null;

        if (itemImage != null)
        {
            itemImage.sprite = icon;
            itemImage.gameObject.SetActive(icon != null);

            if (icon != null)
                itemImage.color = Color.white;
        }

        if (recipeAmountText != null)
        {
            recipeAmountText.text = itemData == null
                ? string.Empty
                : $"{itemData.DisplayName} ×{Mathf.Max(0, recipeAmount)}";
        }

        SetInternalAmount(internalAmount);

        if (button != null)
            button.interactable = clickAction != null;
    }

    public void SetInternalAmount(int amount)
    {
        if (internalAmountText != null)
            internalAmountText.text = Mathf.Max(0, amount).ToString();
    }

    public void Clear()
    {
        ItemHover.Bind(gameObject, null);
        clickAction = null;

        if (itemImage != null)
        {
            itemImage.sprite = null;
            itemImage.gameObject.SetActive(false);
        }

        if (internalAmountText != null)
            internalAmountText.text = "0";

        if (recipeAmountText != null)
            recipeAmountText.text = string.Empty;

        if (button != null)
            button.interactable = false;
    }

    private void HandleClick()
    {
        clickAction?.Invoke();
    }
}
