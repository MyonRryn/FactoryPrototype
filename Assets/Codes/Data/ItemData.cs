using System;
using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "NewItem", menuName = "Factory Game/Item")]
public class ItemData : ScriptableObject
{
    [Header("Identity")]
    public string itemId;
    public string legacyType;
    public string itemName;

    [FormerlySerializedAs("itemType")]
    [SerializeField, HideInInspector]
    private ItemType legacySerializedItemType;

    [Header("Visual")]
    public Sprite icon;
    public Sprite worldSprite;

    [Header("Data")]
    public ItemCategory category;
    public int tier;
    [Min(1)] public int maxStack = 999;

    [TextArea]
    public string description;

    public string ItemId => itemId;
    public string LegacyType => string.IsNullOrWhiteSpace(legacyType)
        ? DeriveLegacyType(itemId)
        : legacyType;
    public string DisplayName => string.IsNullOrWhiteSpace(itemName)
        ? (!string.IsNullOrWhiteSpace(itemId) ? itemId : name)
        : itemName;

    public string ItemName => itemName;
    public Sprite Icon => icon;
    public Sprite WorldSprite => worldSprite != null ? worldSprite : icon;
    public ItemCategory Category => category;
    public int Tier => tier;
    public int MaxStack => Mathf.Max(1, maxStack);
    public string Description => description;

    /// <summary>
    /// 기존 런타임 코드가 아직 ItemType을 사용하는 동안 제공하는 임시 호환 프로퍼티야.
    /// legacyType 또는 itemId를 ItemType으로 해석해.
    /// </summary>
    public ItemType itemType
    {
        get
        {
            if (TryGetLegacyItemType(out ItemType result))
            {
                return result;
            }

            Debug.LogWarning(
                $"ItemData '{name}'({itemId})를 ItemType으로 변환할 수 없어. " +
                "해당 코드는 ItemData 직접 참조 방식으로 바꿔야 해.",
                this
            );

            return default;
        }
    }

    public bool TryGetLegacyItemType(out ItemType result)
    {
        string resolvedLegacyType = LegacyType;

        if (!string.IsNullOrWhiteSpace(resolvedLegacyType) &&
            Enum.TryParse(resolvedLegacyType.Trim(), true, out result))
        {
            return true;
        }

        string enumName = ConvertIdToEnumName(itemId);

        if (!string.IsNullOrEmpty(enumName) &&
            Enum.TryParse(enumName, true, out result))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(itemId))
        {
            result = legacySerializedItemType;
            return true;
        }

        result = default;
        return false;
    }

#if UNITY_EDITOR
    public void ApplyCompiledData(
        string compiledItemId,
        string compiledLegacyType,
        string compiledItemName,
        ItemCategory compiledCategory,
        int compiledMaxStack,
        Sprite compiledIcon,
        Sprite compiledWorldSprite,
        int compiledTier,
        string compiledDescription
    )
    {
        itemId = compiledItemId == null ? string.Empty : compiledItemId.Trim();
        legacyType = string.IsNullOrWhiteSpace(compiledLegacyType)
            ? DeriveLegacyType(itemId)
            : compiledLegacyType.Trim();

        if (TryGetLegacyItemType(out ItemType resolvedItemType))
        {
            legacySerializedItemType = resolvedItemType;
        }

        itemName = compiledItemName == null ? string.Empty : compiledItemName.Trim();
        category = compiledCategory;
        maxStack = Mathf.Max(1, compiledMaxStack);
        icon = compiledIcon;
        worldSprite = compiledWorldSprite != null ? compiledWorldSprite : compiledIcon;
        tier = Mathf.Max(0, compiledTier);
        description = compiledDescription ?? string.Empty;
    }
#endif

    private static string DeriveLegacyType(string id)
    {
        string candidate = ConvertIdToEnumName(id);

        return !string.IsNullOrEmpty(candidate) &&
               Enum.TryParse(candidate, true, out ItemType _)
            ? candidate
            : string.Empty;
    }

    private static string ConvertIdToEnumName(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return string.Empty;
        }

        string[] parts = id.Trim().Split('_');
        System.Text.StringBuilder builder = new System.Text.StringBuilder();

        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i];

            if (string.IsNullOrEmpty(part))
            {
                continue;
            }

            builder.Append(char.ToUpperInvariant(part[0]));

            if (part.Length > 1)
            {
                builder.Append(part.Substring(1));
            }
        }

        return builder.ToString();
    }
}

public enum ItemCategory
{
    Ore = 0,
    Ingot = 1,
    Part = 2,
    Alien = 3
}
