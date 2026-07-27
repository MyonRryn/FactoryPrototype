using UnityEngine;
using UnityEngine.Serialization;

public class MinerBuilding : MonoBehaviour
{
    [Header("Production")]
    [SerializeField] private ItemData producedItem;

    [FormerlySerializedAs("producedItemType")]
    [SerializeField, HideInInspector] private ItemType legacyProducedItemType = ItemType.IronOre;

    [SerializeField] private float productionInterval = 1f;
    [SerializeField] private int productionAmount = 1;

    [Header("Storage")]
    [SerializeField] private int maxStorageAmount = 100;

    private int storedAmount;
    private float productionTimer;

    public int StoredAmount => storedAmount;
    public int MaxStorageAmount => maxStorageAmount;
    public ItemData ProducedItem => LegacyItemReference.Resolve(producedItem, legacyProducedItemType);

    private void Update()
    {
        Produce();
    }

    private void Produce()
    {
        if (ProducedItem == null || storedAmount >= maxStorageAmount)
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

    public void SetProducedItemType(ItemData item)
    {
        producedItem = item;
    }

    public void CollectTo(PlayerInventory inventory)
    {
        ItemData item = ProducedItem;

        if (inventory == null)
        {
            Debug.LogWarning("회수할 PlayerInventory가 없어.");
            return;
        }

        if (item == null)
        {
            Debug.LogWarning("채굴기에 생산 아이템이 연결되어 있지 않아.");
            return;
        }

        if (storedAmount <= 0)
        {
            Debug.Log("채굴기에 저장된 자원이 없어.");
            return;
        }

        inventory.AddItem(item, storedAmount);
        Debug.Log("채굴기 회수: " + item + " +" + storedAmount);
        storedAmount = 0;
    }

    public void PrintStorage()
    {
        Debug.Log("채굴기 저장량: " + storedAmount + " / " + maxStorageAmount);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        productionInterval = Mathf.Max(0.05f, productionInterval);
        productionAmount = Mathf.Max(1, productionAmount);
        maxStorageAmount = Mathf.Max(1, maxStorageAmount);
        storedAmount = Mathf.Clamp(storedAmount, 0, maxStorageAmount);
    }
#endif
}
