using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewBuilding", menuName = "Factory Game/Building")]
public class BuildingData : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private string buildingId;
    [SerializeField] private string buildingName;
    [SerializeField] private string category;
    [SerializeField] private int categoryOrder;
    [SerializeField] private int displayOrder;
    [SerializeField, Range(0, 8)] private int quickSlot;

    [Header("Visual / Prefab")]
    [SerializeField] private GameObject prefab;
    [SerializeField] private Sprite icon;

    [Header("Placement")]
    [SerializeField] private Vector2Int footprintSize = Vector2Int.one;
    [SerializeField] private bool requireResourceOnAnchor;
    [SerializeField] private bool allowRotation = true;

    [Header("Cost")]
    [SerializeField] private List<ItemAmount> costs = new List<ItemAmount>();

    [Header("Progression")]
    [Tooltip("이 연구를 완료해야 건축 UI와 단축키에서 사용할 수 있어. 비어 있으면 연구 제한이 없어.")]
    [SerializeField] private string unlockResearchId;
    [SerializeField] private int unlockTier;

    [TextArea]
    [SerializeField] private string description;

    public string BuildingId => buildingId;
    public string DisplayName => string.IsNullOrWhiteSpace(buildingName) ? buildingId : buildingName;
    public string Category => string.IsNullOrWhiteSpace(category) ? "기타" : category;
    public int CategoryOrder => categoryOrder;
    public int DisplayOrder => displayOrder;
    public int QuickSlot => Mathf.Clamp(quickSlot, 0, 8);
    public GameObject Prefab => prefab;
    public Sprite Icon => icon;
    public Vector2Int FootprintSize => new Vector2Int(
        Mathf.Max(1, footprintSize.x),
        Mathf.Max(1, footprintSize.y)
    );
    public bool RequireResourceOnAnchor => requireResourceOnAnchor;
    public bool AllowRotation => allowRotation;
    public IReadOnlyList<ItemAmount> Costs => costs;
    public string UnlockResearchId => unlockResearchId == null
        ? string.Empty
        : unlockResearchId.Trim();
    public int UnlockTier => Mathf.Max(0, unlockTier);
    public string Description => description ?? string.Empty;

#if UNITY_EDITOR
    public void ApplyCompiledData(
        string compiledBuildingId,
        string compiledBuildingName,
        string compiledCategory,
        int compiledCategoryOrder,
        int compiledDisplayOrder,
        int compiledQuickSlot,
        GameObject compiledPrefab,
        Sprite compiledIcon,
        Vector2Int compiledFootprintSize,
        bool compiledRequireResourceOnAnchor,
        bool compiledAllowRotation,
        List<ItemAmount> compiledCosts,
        string compiledUnlockResearchId,
        int compiledUnlockTier,
        string compiledDescription
    )
    {
        buildingId = compiledBuildingId == null ? string.Empty : compiledBuildingId.Trim();
        buildingName = string.IsNullOrWhiteSpace(compiledBuildingName)
            ? buildingId
            : compiledBuildingName.Trim();
        category = string.IsNullOrWhiteSpace(compiledCategory)
            ? "기타"
            : compiledCategory.Trim();
        categoryOrder = compiledCategoryOrder;
        displayOrder = compiledDisplayOrder;
        quickSlot = Mathf.Clamp(compiledQuickSlot, 0, 8);
        prefab = compiledPrefab;
        icon = compiledIcon;
        footprintSize = new Vector2Int(
            Mathf.Max(1, compiledFootprintSize.x),
            Mathf.Max(1, compiledFootprintSize.y)
        );
        requireResourceOnAnchor = compiledRequireResourceOnAnchor;
        allowRotation = compiledAllowRotation;
        costs = compiledCosts ?? new List<ItemAmount>();
        unlockResearchId = compiledUnlockResearchId == null
            ? string.Empty
            : compiledUnlockResearchId.Trim();
        unlockTier = Mathf.Max(0, compiledUnlockTier);
        description = compiledDescription ?? string.Empty;
    }
#endif
}
