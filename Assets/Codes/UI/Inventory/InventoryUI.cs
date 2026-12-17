using System.Collections.Generic;
using UnityEngine;

public class InventoryUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private GameObject root;
    [SerializeField] private Transform slotParent;
    [SerializeField] private InventorySlotUI slotPrefab;

    [Header("Inventory View")]
    [SerializeField] private int slotCount = 24;

    [Header("Input")]
    [SerializeField] private KeyCode toggleKey = KeyCode.I;

    private readonly List<InventorySlotUI> slotUIs = new List<InventorySlotUI>();

    public bool IsOpen => root != null && root.activeSelf;

    private void Awake()
    {
        ResolvePlayerInventory();
        BuildSlots();

        if (root != null)
        {
            root.SetActive(false);
        }
    }

    private void OnEnable()
    {
        ResolvePlayerInventory();

        if (playerInventory != null)
        {
            playerInventory.OnInventoryChanged += Refresh;
        }

        Refresh();
    }

    private void OnDisable()
    {
        if (playerInventory != null)
        {
            playerInventory.OnInventoryChanged -= Refresh;
        }
    }

    private void Update()
    {
        if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            Close();
            return;
        }

        if (!Input.GetKeyDown(toggleKey))
        {
            return;
        }

        if (root != null && root.activeSelf)
        {
            Toggle();
            return;
        }

        if (GameUIState.IsModalOpen)
        {
            return;
        }

        Toggle();
    }

    private void ResolvePlayerInventory()
    {
        if (playerInventory != null)
        {
            return;
        }

        playerInventory = FindFirstObjectByType<PlayerInventory>();
    }

    private void BuildSlots()
    {
        if (slotParent == null || slotPrefab == null)
        {
            return;
        }

        for (int i = slotUIs.Count - 1; i >= 0; i--)
        {
            if (slotUIs[i] != null)
            {
                Destroy(slotUIs[i].gameObject);
            }
        }

        slotUIs.Clear();

        for (int i = 0; i < slotCount; i++)
        {
            InventorySlotUI slotUI = Instantiate(slotPrefab, slotParent);
            slotUI.Clear();
            slotUIs.Add(slotUI);
        }
    }

#if UNITY_EDITOR
    public void OpenPreview(PlayerInventory sample)
    {
        root.SetActive(true);
        RenderSlots(sample);
    }
#endif

    private void Refresh() => RenderSlots(playerInventory);

    private void RenderSlots(PlayerInventory source)
    {
        if (slotUIs.Count == 0)
        {
            BuildSlots();
        }

        for (int i = 0; i < slotUIs.Count; i++)
        {
            slotUIs[i].Clear();
        }

        if (source == null)
        {
            return;
        }

        List<KeyValuePair<ItemData, int>> sortedItems = source.GetSortedItems();

        int slotIndex = 0;

        for (int i = 0; i < sortedItems.Count; i++)
        {
            ItemData itemType = sortedItems[i].Key;
            int remainingAmount = sortedItems[i].Value;

            int maxStack = 999;

            if (ItemDatabase.Instance != null)
            {
                maxStack = ItemDatabase.Instance.GetMaxStack(itemType);
            }

            maxStack = Mathf.Max(1, maxStack);

            while (remainingAmount > 0)
            {
                if (slotIndex >= slotUIs.Count)
                {
                    Debug.LogWarning("인벤토리 UI 슬롯이 부족해서 일부 아이템을 표시하지 못했어.");
                    return;
                }

                int stackAmount = Mathf.Min(maxStack, remainingAmount);

                slotUIs[slotIndex].SetItem(itemType, stackAmount);

                remainingAmount -= stackAmount;
                slotIndex++;
            }
        }
    }

    public void Close()
    {
        if (root != null)
        {
            root.SetActive(false);
        }
    }

    private void Toggle()
    {
        if (root == null)
        {
            return;
        }

        root.SetActive(!root.activeSelf);

        if (root.activeSelf)
        {
            Refresh();
        }
    }
}
