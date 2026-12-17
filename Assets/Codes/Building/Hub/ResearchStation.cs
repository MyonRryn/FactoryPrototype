using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 허브의 로봇 좌석에서 연구 재료 보관, 연구 완료, 로봇 재충전을 관리해.
/// </summary>
public sealed class ResearchStation : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RobotFollower robot;
    [SerializeField] private Transform rechargeDockPoint;

    [Header("Data")]
    [SerializeField] private ResearchCatalog researchCatalog;

    private readonly Dictionary<string, Dictionary<ItemData, int>> depositedByResearch =
        new Dictionary<string, Dictionary<ItemData, int>>(StringComparer.Ordinal);

    public event Action OnStationChanged;

    public RobotFollower Robot => robot;
    public Transform RechargeDockPoint => rechargeDockPoint;
    public ResearchCatalog Catalog => researchCatalog;
    public bool IsRecharging => robot != null && robot.IsRecharging;
    public float RechargeRemaining => robot != null
        ? robot.RechargeRemaining
        : 0f;
    public bool IsMovingToRechargeDock =>
        robot != null && robot.IsMovingToRechargeDock;

    private void Awake()
    {
        ResolveReferences();
    }

    private void OnEnable()
    {
        ResolveReferences();

        if (robot != null)
        {
            robot.OnRechargeStateChanged += HandleRobotRechargeChanged;
        }

        ResearchProgression.OnProgressChanged += HandleProgressChanged;
    }

    private void OnDisable()
    {
        if (robot != null)
        {
            robot.OnRechargeStateChanged -= HandleRobotRechargeChanged;
        }

        ResearchProgression.OnProgressChanged -= HandleProgressChanged;
    }

    public void ConfigureDockPoint(Transform dockPoint)
    {
        if (dockPoint != null)
        {
            rechargeDockPoint = dockPoint;
        }

        ResolveReferences();
    }

    public IReadOnlyList<ResearchData> GetResearchesForTier(int tier)
    {
        List<ResearchData> result = new List<ResearchData>();

        if (researchCatalog == null || researchCatalog.Researches == null)
        {
            return result;
        }

        for (int i = 0; i < researchCatalog.Researches.Count; i++)
        {
            ResearchData research = researchCatalog.Researches[i];

            if (research != null && research.Tier == tier)
            {
                result.Add(research);
            }
        }

        result.Sort((a, b) =>
        {
            int orderCompare = a.DisplayOrder.CompareTo(b.DisplayOrder);

            return orderCompare != 0
                ? orderCompare
                : string.Compare(
                    a.DisplayName,
                    b.DisplayName,
                    StringComparison.CurrentCulture
                );
        });

        return result;
    }

    public List<int> GetAvailableTiers()
    {
        List<int> tiers = new List<int>();

        if (researchCatalog == null || researchCatalog.Researches == null)
        {
            return tiers;
        }

        HashSet<int> uniqueTiers = new HashSet<int>();

        for (int i = 0; i < researchCatalog.Researches.Count; i++)
        {
            ResearchData research = researchCatalog.Researches[i];

            if (research != null && uniqueTiers.Add(research.Tier))
            {
                tiers.Add(research.Tier);
            }
        }

        tiers.Sort();
        return tiers;
    }

    public int GetDepositedAmount(
        ResearchData research,
        ItemData itemType
    )
    {
        if (research == null || itemType == null ||
            !depositedByResearch.TryGetValue(
                research.ResearchId,
                out Dictionary<ItemData, int> deposited
            ) ||
            !deposited.TryGetValue(itemType, out int amount))
        {
            return 0;
        }

        return amount;
    }

    public bool TryDepositFromPlayer(
        ResearchData research,
        ItemData itemType,
        int requestedAmount,
        PlayerInventory playerInventory
    )
    {
        if (research == null ||
            itemType == null ||
            playerInventory == null ||
            requestedAmount <= 0 ||
            IsRecharging ||
            ResearchProgression.IsCompleted(research.ResearchId))
        {
            return false;
        }

        int requiredAmount = GetRequiredAmount(research, itemType);

        if (requiredAmount <= 0)
        {
            return false;
        }

        int currentAmount = GetDepositedAmount(research, itemType);
        int remainingNeed = requiredAmount - currentAmount;

        if (remainingNeed <= 0)
        {
            return false;
        }

        int moveAmount = Mathf.Min(
            requestedAmount,
            remainingNeed,
            playerInventory.GetItemCount(itemType)
        );

        if (moveAmount <= 0 ||
            !playerInventory.RemoveItem(itemType, moveAmount))
        {
            return false;
        }

        Dictionary<ItemData, int> deposited = GetOrCreateDeposit(research);
        deposited[itemType] = currentAmount + moveAmount;

        OnStationChanged?.Invoke();
        return true;
    }

    public bool TryWithdrawToPlayer(
        ResearchData research,
        ItemData itemType,
        PlayerInventory playerInventory
    )
    {
        if (research == null ||
            itemType == null ||
            playerInventory == null ||
            IsRecharging ||
            !depositedByResearch.TryGetValue(
                research.ResearchId,
                out Dictionary<ItemData, int> deposited
            ) ||
            !deposited.TryGetValue(itemType, out int amount) ||
            amount <= 0)
        {
            return false;
        }

        deposited.Remove(itemType);
        playerInventory.AddItem(itemType, amount);
        OnStationChanged?.Invoke();
        return true;
    }

    public bool HasAllRequirementsDeposited(ResearchData research)
    {
        if (research == null || research.Requirements == null)
        {
            return false;
        }

        bool foundRequirement = false;

        for (int i = 0; i < research.Requirements.Count; i++)
        {
            ItemAmount requirement = research.Requirements[i];

            if (requirement == null ||
                requirement.item == null ||
                requirement.amount <= 0)
            {
                continue;
            }

            foundRequirement = true;

            if (GetDepositedAmount(
                    research,
                    requirement.item
                ) < requirement.amount)
            {
                return false;
            }
        }

        return foundRequirement;
    }

#if UNITY_EDITOR
    private bool previewOnly;

    public void ConfigurePreview(ResearchCatalog catalog)
    {
        previewOnly = true;
        researchCatalog = catalog;
    }
#endif

    public bool CanResearch(ResearchData research)
    {
#if UNITY_EDITOR
        // Completion writes PlayerPrefs and moves the real companion.
        if (previewOnly) return false;
#endif
        return research != null &&
               !IsRecharging &&
               ResearchProgression.IsTierUnlocked(research.Tier) &&
               !ResearchProgression.IsCompleted(research.ResearchId) &&
               HasAllRequirementsDeposited(research);
    }

    public bool TryCompleteResearch(ResearchData research)
    {
        if (!CanResearch(research))
        {
            return false;
        }

        if (!ResearchProgression.Complete(research))
        {
            return false;
        }

        depositedByResearch.Remove(research.ResearchId);
        BeginRecharge(research.RechargeSeconds);
        OnStationChanged?.Invoke();
        return true;
    }

    public string GetResearchStatus(ResearchData research)
    {
        if (research == null)
        {
            return "연구를 선택해";
        }

        if (ResearchProgression.IsCompleted(research.ResearchId))
        {
            return "연구 완료";
        }

        if (IsRecharging)
        {
            return IsMovingToRechargeDock
                ? "로봇이 충전 위치로 이동 중이야"
                : "로봇 재충전 중";
        }

        if (!ResearchProgression.IsTierUnlocked(research.Tier))
        {
            return $"{research.Tier}티어가 잠겨 있어";
        }

        return HasAllRequirementsDeposited(research)
            ? "연구 가능"
            : "필요한 재료를 넣어";
    }

    public static string FormatTime(float seconds)
    {
        int totalSeconds = Mathf.Max(0, Mathf.CeilToInt(seconds));
        int minutes = totalSeconds / 60;
        int remainingSeconds = totalSeconds % 60;

        return $"{minutes:00}:{remainingSeconds:00}";
    }

    private void BeginRecharge(float seconds)
    {
        ResolveReferences();

        if (robot == null)
        {
            Debug.LogWarning("연구는 완료됐지만 RobotFollower를 찾지 못해서 재충전 상태를 적용하지 못했어.", this);
            return;
        }

        robot.BeginRecharge(seconds, rechargeDockPoint);
    }

    private int GetRequiredAmount(
        ResearchData research,
        ItemData itemType
    )
    {
        if (research == null || research.Requirements == null)
        {
            return 0;
        }

        int total = 0;

        for (int i = 0; i < research.Requirements.Count; i++)
        {
            ItemAmount requirement = research.Requirements[i];

            if (requirement != null &&
                requirement.item != null &&
                ItemDataIdentity.Same(requirement.item, itemType) &&
                requirement.amount > 0)
            {
                total += requirement.amount;
            }
        }

        return total;
    }

    private Dictionary<ItemData, int> GetOrCreateDeposit(
        ResearchData research
    )
    {
        if (!depositedByResearch.TryGetValue(
                research.ResearchId,
                out Dictionary<ItemData, int> deposited
            ))
        {
            deposited = new Dictionary<ItemData, int>(ItemDataComparer.Instance);
            depositedByResearch.Add(research.ResearchId, deposited);
        }

        return deposited;
    }

    private void ResolveReferences()
    {
        if (robot == null)
        {
            robot = FindFirstObjectByType<RobotFollower>();
        }

        if (researchCatalog == null)
        {
            researchCatalog = Resources.Load<ResearchCatalog>(
                "MOTE/ResearchCatalog"
            );
        }
    }

    private void HandleRobotRechargeChanged()
    {
        OnStationChanged?.Invoke();
    }

    private void HandleProgressChanged()
    {
        OnStationChanged?.Invoke();
    }
}
