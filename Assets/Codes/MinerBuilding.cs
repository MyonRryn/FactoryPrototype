using UnityEngine;

public class MinerBuilding : MonoBehaviour
{
    [Header("Production")]
    [SerializeField] private ItemType producedItemType = ItemType.IronOre;
    [SerializeField] private float productionInterval = 1f;
    [SerializeField] private int productionAmount = 1;

    [Header("Storage")]
    [SerializeField] private int maxStorageAmount = 100;

    private int storedAmount = 0;
    private float productionTimer = 0f;

    public int StoredAmount => storedAmount;
    public int MaxStorageAmount => maxStorageAmount;

    void Update()
    {
        Produce();
    }

    private void Produce()
    {
        if (storedAmount >= maxStorageAmount)
        {
            return;
        }

        productionTimer += Time.deltaTime;

        while (productionTimer >= productionInterval && storedAmount < maxStorageAmount)
        {
            productionTimer -= productionInterval;

            int remainingSpace = maxStorageAmount - storedAmount;
            int amountToAdd = Mathf.Min(productionAmount, remainingSpace);

            storedAmount += amountToAdd;
        }
    }

    public void SetProducedItemType(ItemType itemType)
    {
        producedItemType = itemType;
    }

    public void CollectTo(PlayerInventory inventory)
    {
        if (inventory == null)
        {
            Debug.LogWarning("회수할 PlayerInventory가 없어.");
            return;
        }

        if (storedAmount <= 0)
        {
            Debug.Log("채굴기에 저장된 자원이 없어.");
            return;
        }

        inventory.AddItem(producedItemType, storedAmount);

        Debug.Log("채굴기 회수: " + producedItemType + " +" + storedAmount);

        storedAmount = 0;
    }

    public void PrintStorage()
    {
        Debug.Log("채굴기 저장량: " + storedAmount + " / " + maxStorageAmount);
    }
}