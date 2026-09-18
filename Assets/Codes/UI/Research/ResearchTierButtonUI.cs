using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ResearchTierButtonUI : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private TMP_Text tierText;
    [SerializeField] private GameObject selectedIndicator;
    [SerializeField] private GameObject lockedIndicator;

    private int tier;
    private Action<int> selected;

    public int Tier => tier;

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

    public void Bind(int targetTier, Action<int> onSelected)
    {
        tier = targetTier;
        selected = onSelected;

        if (tierText != null)
        {
            tierText.text = $"{tier}티어";
        }

        RefreshState(false);
    }

    public void RefreshState(bool isSelected)
    {
        bool unlocked = ResearchProgression.IsTierUnlocked(tier);

        if (button != null)
        {
            button.interactable = unlocked;
        }

        if (selectedIndicator != null)
        {
            selectedIndicator.SetActive(isSelected);
        }

        if (lockedIndicator != null)
        {
            lockedIndicator.SetActive(!unlocked);
        }
    }

    private void HandleClick()
    {
        if (ResearchProgression.IsTierUnlocked(tier))
        {
            selected?.Invoke(tier);
        }
    }
}
