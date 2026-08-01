using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuildingCategoryButtonUI : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private TMP_Text labelText;
    [Tooltip("선택된 카테고리일 때 켜둘 선택 표시야. 배경, 좌측 막대 같은 오브젝트를 연결하면 돼.")]
    [SerializeField] private GameObject selectedIndicator;

    private string category;

    public string Category => category;

    public void Bind(string newCategory, Action<string> onClick)
    {
        gameObject.SetActive(true);

        category = newCategory ?? string.Empty;

        if (labelText != null)
        {
            labelText.text = category;
        }

        if (button == null)
        {
            button = GetComponent<Button>();
        }

        if (button != null)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClick?.Invoke(category));
        }

        SetSelected(false);
    }

    public void SetSelected(bool selected)
    {
        if (selectedIndicator != null)
        {
            selectedIndicator.SetActive(selected);
        }

        // 별도 선택 표시를 연결하지 않아도 현재 카테고리는 눌리지 않는 상태로 보여.
        if (button == null)
        {
            button = GetComponent<Button>();
        }

        if (button != null)
        {
            button.interactable = !selected;
        }
    }
}
