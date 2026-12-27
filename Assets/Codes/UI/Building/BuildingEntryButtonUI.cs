using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BuildingEntryButtonUI : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;

    public void SetUnavailable(string label)
    {
        if (nameText != null) nameText.text = label;
        if (button != null) button.interactable = false;
    }

    public void Bind(BuildingData building, Action<BuildingData> onClick)
    {
        if (building == null)
        {
            gameObject.SetActive(false);
            return;
        }

        gameObject.SetActive(true);

        if (nameText != null)
        {
            nameText.text = building.DisplayName;
        }

        if (iconImage != null)
        {
            iconImage.sprite = building.Icon;
            iconImage.enabled = building.Icon != null;
        }

        if (button == null)
        {
            button = GetComponent<Button>();
        }

        if (button != null)
        {
            button.interactable = true;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClick?.Invoke(building));
        }
    }
}

