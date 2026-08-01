using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewResearch", menuName = "Factory Game/Research")]
public class ResearchData : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private string researchId;
    [SerializeField] private string researchName;
    [SerializeField, Min(1)] private int tier = 1;
    [SerializeField] private int displayOrder;

    [Header("Research")]
    [SerializeField, Min(0f)] private float rechargeSeconds;
    [SerializeField] private List<ItemAmount> requirements = new List<ItemAmount>();

    [Header("Unlocks")]
    [SerializeField] private List<string> unlockBuildingIds = new List<string>();
    [SerializeField] private List<string> unlockFeatureIds = new List<string>();
    [SerializeField, Min(0)] private int unlockTier;

    [Header("Visual")]
    [SerializeField] private Sprite icon;

    [TextArea]
    [SerializeField] private string description;

    public string ResearchId => researchId;
    public string DisplayName => string.IsNullOrWhiteSpace(researchName)
        ? researchId
        : researchName;
    public int Tier => Mathf.Max(1, tier);
    public int DisplayOrder => displayOrder;
    public float RechargeSeconds => Mathf.Max(0f, rechargeSeconds);
    public IReadOnlyList<ItemAmount> Requirements => requirements;
    public IReadOnlyList<string> UnlockBuildingIds => unlockBuildingIds;
    public IReadOnlyList<string> UnlockFeatureIds => unlockFeatureIds;
    public int UnlockTier => Mathf.Max(0, unlockTier);
    public Sprite Icon => icon;
    public string Description => description ?? string.Empty;

#if UNITY_EDITOR
    public void ApplyCompiledData(
        string compiledResearchId,
        string compiledResearchName,
        int compiledTier,
        int compiledDisplayOrder,
        float compiledRechargeSeconds,
        List<ItemAmount> compiledRequirements,
        List<string> compiledUnlockBuildingIds,
        List<string> compiledUnlockFeatureIds,
        int compiledUnlockTier,
        Sprite compiledIcon,
        string compiledDescription
    )
    {
        researchId = compiledResearchId == null
            ? string.Empty
            : compiledResearchId.Trim();
        researchName = string.IsNullOrWhiteSpace(compiledResearchName)
            ? researchId
            : compiledResearchName.Trim();
        tier = Mathf.Max(1, compiledTier);
        displayOrder = compiledDisplayOrder;
        rechargeSeconds = Mathf.Max(0f, compiledRechargeSeconds);
        requirements = compiledRequirements ?? new List<ItemAmount>();
        unlockBuildingIds = compiledUnlockBuildingIds ?? new List<string>();
        unlockFeatureIds = compiledUnlockFeatureIds ?? new List<string>();
        unlockTier = Mathf.Max(0, compiledUnlockTier);
        icon = compiledIcon;
        description = compiledDescription ?? string.Empty;
    }
#endif
}
