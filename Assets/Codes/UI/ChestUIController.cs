using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ChestUIController : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject root;
    [SerializeField] private Button closeButton;
    [SerializeField] private TMP_Text hintText;

    [Header("Inventory Grids")]
    [SerializeField] private BuildingInventoryGridUI chestGrid;
    [SerializeField] private PlayerInventoryGridUI playerGrid;

    private BuildingInventory chestInventory;
    private PlayerInventory playerInventory;

    public bool IsOpen => root != null && root.activeSelf;

    private void Awake()
    {
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(Close);
        }

        if (root != null)
        {
            root.SetActive(false);
        }

        if (hintText != null)
        {
            hintText.text =
                "슬롯을 클릭하면 해당 스택을 반대편으로 옮겨.";
        }
    }

    private void Update()
    {
        if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            Close();
        }
    }

    public void Open(
        BuildingInventory targetChest,
        PlayerInventory targetPlayerInventory
    )
    {
        if (targetChest == null || targetPlayerInventory == null)
        {
            return;
        }

        if (!GameUIState.TryOpenModal(this))
        {
            return;
        }

        InventoryUI ordinaryInventoryUI =
            FindFirstObjectByType<InventoryUI>();

        if (ordinaryInventoryUI != null)
        {
            ordinaryInventoryUI.Close();
        }

        chestInventory = targetChest;
        playerInventory = targetPlayerInventory;

        if (chestGrid != null)
        {
            chestGrid.Bind(chestInventory, MoveChestStackToPlayer);
        }

        if (playerGrid != null)
        {
            playerGrid.Bind(playerInventory, MovePlayerStackToChest);
        }

        if (root != null)
        {
            root.SetActive(true);
        }
    }

    public void Close()
    {
        if (chestGrid != null)
        {
            chestGrid.Unbind();
        }

        if (playerGrid != null)
        {
            playerGrid.Unbind();
        }

        chestInventory = null;
        playerInventory = null;

        if (root != null)
        {
            root.SetActive(false);
        }

        GameUIState.CloseModal(this);
    }

    private void MoveChestStackToPlayer(
        int slotIndex,
        ItemType itemType,
        int amount
    )
    {
        if (chestInventory == null ||
            playerInventory == null ||
            amount <= 0)
        {
            return;
        }

        int removedAmount =
            chestInventory.RemoveFromSlot(slotIndex, amount);

        if (removedAmount <= 0)
        {
            return;
        }

        playerInventory.AddItem(itemType, removedAmount);
    }

    private void MovePlayerStackToChest(
        ItemType itemType,
        int amount
    )
    {
        if (chestInventory == null ||
            playerInventory == null ||
            amount <= 0)
        {
            return;
        }

        int remainingAmount =
            chestInventory.AddItem(itemType, amount);

        int movedAmount = amount - remainingAmount;

        if (movedAmount <= 0)
        {
            return;
        }

        if (!playerInventory.RemoveItem(itemType, movedAmount))
        {
            chestInventory.RemoveItem(itemType, movedAmount);
        }
    }

    private void OnDisable()
    {
        if (GameUIState.IsOwnedBy(this))
        {
            Close();
        }
    }
}
