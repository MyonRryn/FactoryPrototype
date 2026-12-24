using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class BuildingCostUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject root;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private Transform rowContainer;
    [SerializeField] private BuildingCostRowUI rowPrefab;
    [SerializeField] private PlayerInventory playerInventory;

    private readonly List<BuildingCostRowUI> rows = new List<BuildingCostRowUI>();
    private IReadOnlyList<ItemAmount> currentItems;
    private bool showOwnedAmount;

    private void Awake()
    {
        if (root == null)
        {
            Debug.LogWarning("BuildingCostUI의 Root가 연결되어 있지 않아. 항상 활성화된 컨트롤러의 자식 패널을 연결해야 해.", this);
        }

        Hide();
    }

    private void OnEnable()
    {
        if (playerInventory != null)
        {
            playerInventory.OnInventoryChanged += Refresh;
        }
    }

    private void OnDisable()
    {
        if (playerInventory != null)
        {
            playerInventory.OnInventoryChanged -= Refresh;
        }
    }

    public void ShowBuildCost(BuildingData building)
    {
        ShowBuildCost(building, 1);
    }

    public void ShowBuildCost(BuildingData building, int count)
    {
        if (building == null || count <= 0)
        {
            Hide();
            return;
        }

        if (count == 1)
        {
            currentItems = building.Costs;
        }
        else
        {
            var totals = new Dictionary<ItemData, int>(ItemDataComparer.Instance);
            if (building.Costs != null)
            {
                foreach (var cost in building.Costs)
                {
                    if (cost == null || cost.item == null || cost.amount <= 0) continue;
                    totals.TryGetValue(cost.item, out int amount);
                    totals[cost.item] = amount + cost.amount * count;
                }
            }
            var costs = new List<ItemAmount>();
            foreach (var pair in totals)
                costs.Add(new ItemAmount { item = pair.Key, amount = pair.Value });
            currentItems = costs;
        }
        showOwnedAmount = true;

        if (titleText != null)
        {
            titleText.text = building.DisplayName + (count > 1 ? $" ×{count}" : "") + " 건축 재료";
        }

        Refresh();
    }

    public void ShowDismantleRefund(IReadOnlyList<ItemAmount> refunds)
    {
        currentItems = refunds;
        showOwnedAmount = false;

        if (titleText != null)
        {
            titleText.text = "해체 시 회수";
        }

        Refresh();
    }

    public void Hide()
    {
        currentItems = null;

        if (root != null)
        {
            root.SetActive(false);
        }
    }

    private void Refresh()
    {
        if (currentItems == null || currentItems.Count == 0)
        {
            if (root != null)
            {
                root.SetActive(false);
            }

            return;
        }

        if (root != null)
        {
            root.SetActive(true);
        }

        EnsureRows(currentItems.Count);

        for (int i = 0; i < rows.Count; i++)
        {
            bool active = i < currentItems.Count;
            rows[i].gameObject.SetActive(active);

            if (!active)
            {
                continue;
            }

            ItemAmount itemAmount = currentItems[i];
            int ownedAmount = 0;

            if (showOwnedAmount &&
                playerInventory != null &&
                itemAmount != null &&
                itemAmount.item != null)
            {
                ownedAmount = playerInventory.GetItemCount(itemAmount.item);
            }

            rows[i].Bind(itemAmount, ownedAmount, showOwnedAmount);
        }
    }

    private void EnsureRows(int count)
    {
        if (rowPrefab == null || rowContainer == null)
        {
            return;
        }

        while (rows.Count < count)
        {
            BuildingCostRowUI row = Instantiate(rowPrefab, rowContainer);
            rows.Add(row);
        }
    }
}
