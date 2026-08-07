using UnityEngine;

/// <summary>
/// 채굴기의 플레이어 상호작용용 래퍼야.
/// MinerOutput이 함께 있으면 실제 생산/저장은 MinerOutput 하나만 담당해서
/// 생산이 이중으로 진행되지 않게 해.
/// MinerOutput이 없는 구형 프리팹에서는 기존 자체 생산 방식을 유지해.
/// </summary>
public class MinerBuilding : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private MinerOutput minerOutput;

    [Header("Legacy Production Fallback")]
    [SerializeField] private ItemType producedItemType = ItemType.IronOre;
    [SerializeField] private float productionInterval = 1f;
    [SerializeField] private int productionAmount = 1;

    [Header("Legacy Storage Fallback")]
    [SerializeField] private int maxStorageAmount = 100;

    private int storedAmount;
    private float productionTimer;

    public ItemType ProducedItemType =>
        minerOutput != null ? minerOutput.OutputItemType : producedItemType;

    public int StoredAmount =>
        minerOutput != null ? minerOutput.StoredAmount : storedAmount;

    public int MaxStorageAmount =>
        minerOutput != null ? minerOutput.StorageCapacity : maxStorageAmount;

    public float ProductionInterval =>
        minerOutput != null ? minerOutput.SecondsPerOutput : Mathf.Max(0.05f, productionInterval);

    public int ProductionAmount => Mathf.Max(1, productionAmount);

    public float NormalizedProductionProgress =>
        minerOutput != null
            ? minerOutput.NormalizedProductionProgress
            : Mathf.Clamp01(productionTimer / ProductionInterval);

    private void Awake()
    {
        ResolveReferences();
    }

    private void Update()
    {
        // MinerOutput이 있으면 실제 생산은 그쪽에서만 진행해.
        if (minerOutput != null)
        {
            return;
        }

        ProduceLegacy();
    }

    private void ProduceLegacy()
    {
        if (storedAmount >= maxStorageAmount)
        {
            return;
        }

        productionTimer += Time.deltaTime;

        while (productionTimer >= ProductionInterval &&
               storedAmount < maxStorageAmount)
        {
            productionTimer -= ProductionInterval;

            int remainingSpace = maxStorageAmount - storedAmount;
            int amountToAdd = Mathf.Min(ProductionAmount, remainingSpace);
            storedAmount += amountToAdd;
        }
    }

    public void SetProducedItemType(ItemType itemType)
    {
        producedItemType = itemType;
        ResolveReferences();

        if (minerOutput != null)
        {
            minerOutput.SetOutputItemType(itemType);
        }
    }

    public void CollectTo(PlayerInventory inventory)
    {
        if (inventory == null)
        {
            Debug.LogWarning("회수할 PlayerInventory가 없어.");
            return;
        }

        ResolveReferences();

        if (minerOutput != null)
        {
            int collected = minerOutput.CollectTo(inventory);

            if (collected > 0)
            {
                Debug.Log("채굴기 회수: " + ProducedItemType + " +" + collected);
            }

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
        Debug.Log(
            "채굴기 저장량: " +
            StoredAmount + " / " + MaxStorageAmount
        );
    }

    private void ResolveReferences()
    {
        if (minerOutput == null)
        {
            minerOutput = GetComponent<MinerOutput>();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        productionInterval = Mathf.Max(0.05f, productionInterval);
        productionAmount = Mathf.Max(1, productionAmount);
        maxStorageAmount = Mathf.Max(1, maxStorageAmount);

        if (minerOutput == null)
        {
            minerOutput = GetComponent<MinerOutput>();
        }
    }
#endif
}
