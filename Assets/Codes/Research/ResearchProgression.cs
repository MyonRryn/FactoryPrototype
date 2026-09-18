using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 완료된 연구와 해금 상태를 저장하고 조회해.
/// 완료 정보는 PlayerPrefs에 저장되므로 플레이를 다시 시작해도 유지돼.
/// </summary>
public static class ResearchProgression
{
    private const string CompletedResearchSaveKey = "MOTE.CompletedResearch.v1";
    private const char Separator = '|';

    private static readonly HashSet<string> completedResearchIds =
        new HashSet<string>(StringComparer.Ordinal);

    private static bool loaded;
    private static ResearchCatalog cachedCatalog;

    public static event Action OnProgressChanged;

    public static bool IsCompleted(string researchId)
    {
        EnsureLoaded();

        return !string.IsNullOrWhiteSpace(researchId) &&
               completedResearchIds.Contains(researchId.Trim());
    }

    public static bool Complete(ResearchData research)
    {
        if (research == null || string.IsNullOrWhiteSpace(research.ResearchId))
        {
            return false;
        }

        EnsureLoaded();

        if (!completedResearchIds.Add(research.ResearchId))
        {
            return false;
        }

        Save();
        OnProgressChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// BuildingData에 지정된 연구와 티어를 모두 만족해야 해금돼.
    /// 명시적인 unlockResearchId가 있으면 연구 카탈로그가 아직 없더라도 잠금 상태를 유지해.
    /// </summary>
    public static bool IsBuildingUnlocked(BuildingData building)
    {
        if (building == null)
        {
            return false;
        }

        string requiredResearchId = building.UnlockResearchId;

        if (!string.IsNullOrWhiteSpace(requiredResearchId) &&
            !IsCompleted(requiredResearchId))
        {
            return false;
        }

        if (building.UnlockTier > 1 &&
            !IsTierUnlocked(building.UnlockTier))
        {
            return false;
        }

        // 구형 BuildingData와의 호환을 위해 연구 데이터의 unlockBuildingIds도 확인해.
        if (string.IsNullOrWhiteSpace(requiredResearchId))
        {
            return IsBuildingUnlocked(building.BuildingId);
        }

        return true;
    }

    /// <summary>
    /// 구형 데이터 호환용 검사야. 연구 카탈로그에 명시된 건물만 해당 연구 전까지 잠겨.
    /// 새 건물 데이터에서는 unlockResearchId를 사용하는 편이 더 안전해.
    /// </summary>
    public static bool IsBuildingUnlocked(string buildingId)
    {
        if (string.IsNullOrWhiteSpace(buildingId))
        {
            return true;
        }

        EnsureLoaded();
        ResearchCatalog catalog = GetCatalog();

        if (catalog == null || catalog.Researches == null)
        {
            return true;
        }

        bool controlledByResearch = false;

        for (int i = 0; i < catalog.Researches.Count; i++)
        {
            ResearchData research = catalog.Researches[i];

            if (research == null || research.UnlockBuildingIds == null)
            {
                continue;
            }

            for (int j = 0; j < research.UnlockBuildingIds.Count; j++)
            {
                if (!string.Equals(
                        research.UnlockBuildingIds[j],
                        buildingId,
                        StringComparison.Ordinal
                    ))
                {
                    continue;
                }

                controlledByResearch = true;

                if (IsCompleted(research.ResearchId))
                {
                    return true;
                }
            }
        }

        return !controlledByResearch;
    }

    public static bool IsFeatureUnlocked(string featureId)
    {
        if (string.IsNullOrWhiteSpace(featureId))
        {
            return false;
        }

        EnsureLoaded();
        ResearchCatalog catalog = GetCatalog();

        if (catalog == null || catalog.Researches == null)
        {
            return false;
        }

        for (int i = 0; i < catalog.Researches.Count; i++)
        {
            ResearchData research = catalog.Researches[i];

            if (research == null ||
                !IsCompleted(research.ResearchId) ||
                research.UnlockFeatureIds == null)
            {
                continue;
            }

            for (int j = 0; j < research.UnlockFeatureIds.Count; j++)
            {
                if (string.Equals(
                        research.UnlockFeatureIds[j],
                        featureId,
                        StringComparison.Ordinal
                    ))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static bool IsTierUnlocked(int tier)
    {
        if (tier <= 1)
        {
            return true;
        }

        EnsureLoaded();
        ResearchCatalog catalog = GetCatalog();

        if (catalog == null || catalog.Researches == null)
        {
            return false;
        }

        for (int i = 0; i < catalog.Researches.Count; i++)
        {
            ResearchData research = catalog.Researches[i];

            if (research != null &&
                research.UnlockTier >= tier &&
                IsCompleted(research.ResearchId))
            {
                return true;
            }
        }

        return false;
    }

    public static int GetInventorySlotBonus()
    {
        int bonus = 0;

        if (IsFeatureUnlocked("inventory_slots_plus_6"))
        {
            bonus += 6;
        }

        if (IsFeatureUnlocked("inventory_slots_plus_12"))
        {
            bonus += 12;
        }

        return bonus;
    }

    public static IReadOnlyCollection<string> GetCompletedResearchIds()
    {
        EnsureLoaded();
        return completedResearchIds;
    }

    public static void ResetProgressForDebug()
    {
        completedResearchIds.Clear();
        loaded = true;
        PlayerPrefs.DeleteKey(CompletedResearchSaveKey);
        PlayerPrefs.Save();
        OnProgressChanged?.Invoke();
    }

    private static void EnsureLoaded()
    {
        if (loaded)
        {
            return;
        }

        loaded = true;
        completedResearchIds.Clear();

        string serialized = PlayerPrefs.GetString(
            CompletedResearchSaveKey,
            string.Empty
        );

        if (string.IsNullOrEmpty(serialized))
        {
            return;
        }

        string[] ids = serialized.Split(Separator);

        for (int i = 0; i < ids.Length; i++)
        {
            string id = ids[i].Trim();

            if (!string.IsNullOrEmpty(id))
            {
                completedResearchIds.Add(id);
            }
        }
    }

    private static void Save()
    {
        List<string> sortedIds = new List<string>(completedResearchIds);
        sortedIds.Sort(StringComparer.Ordinal);

        PlayerPrefs.SetString(
            CompletedResearchSaveKey,
            string.Join(Separator.ToString(), sortedIds)
        );
        PlayerPrefs.Save();
    }

    private static ResearchCatalog GetCatalog()
    {
        if (cachedCatalog == null)
        {
            cachedCatalog = Resources.Load<ResearchCatalog>(
                "MOTE/ResearchCatalog"
            );
        }

        return cachedCatalog;
    }
}
