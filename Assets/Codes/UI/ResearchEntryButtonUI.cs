using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ResearchEntryButtonUI : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text stateText;
    [SerializeField] private GameObject selectedIndicator;
    [SerializeField] private GameObject completedIndicator;

    private ResearchData research;
    private Action<ResearchData> selected;

    public ResearchData Research => research;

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
        ResearchData targetResearch,
        Action<ResearchData> onSelected
    )
    {
        research = targetResearch;
        selected = onSelected;

        if (nameText != null)
        {
            nameText.text = research != null
                ? research.DisplayName
                : "알 수 없는 연구";
        }

        if (iconImage != null)
        {
            Sprite icon = research != null ? research.Icon : null;
            iconImage.sprite = icon;
            iconImage.gameObject.SetActive(icon != null);
        }

        RefreshState(false);
    }

    public void RefreshState(bool isSelected)
    {
        bool completed = research != null &&
            ResearchProgression.IsCompleted(research.ResearchId);

        if (selectedIndicator != null)
        {
            selectedIndicator.SetActive(isSelected);
        }

        if (completedIndicator != null)
        {
            completedIndicator.SetActive(completed);
        }

        if (stateText != null)
        {
            stateText.text = completed ? "완료" : string.Empty;
        }
    }

    private void HandleClick()
    {
        if (research != null)
        {
            selected?.Invoke(research);
        }
    }
}
