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
    [SerializeField] private PowerConsumer powerConsumer;

    [Header("Production Fallback")]
    [SerializeField] private ItemData producedItem;
    [SerializeField] private float productionInterval = 1f;
    [SerializeField] private int productionAmount = 1;

    [Header("Storage Fallback")]
    [SerializeField] private int maxStorageAmount = 100;

    private int storedAmount;
    private float productionTimer;

    public ItemData ProducedItem =>
        minerOutput != null ? minerOutput.OutputItem : producedItem;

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

    private void OnDisable()
    {
        if (minerOutput == null && powerConsumer != null)
        {
            powerConsumer.SetPowerDemand(false);
        }
    }

    private void Update()
    {
        // MinerOutput이 있으면 전력 수요와 실제 생산 모두 그쪽에서 담당해.
        if (minerOutput != null)
        {
            return;
        }

        bool wantsPower =
            producedItem != null &&
            storedAmount < maxStorageAmount;

        if (powerConsumer != null)
        {
            powerConsumer.SetPowerDemand(wantsPower);

            if (!wantsPower || !powerConsumer.HasPower)
            {
                return;
            }
        }
        else if (!wantsPower)
        {
            return;
        }

        ProduceFallback();
    }

    private void ProduceFallback()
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

    public void SetProducedItem(ItemData item)
    {
        producedItem = item;
        ResolveReferences();

        if (minerOutput != null)
        {
            minerOutput.SetOutputItem(item);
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
                Debug.Log("채굴기 회수: " + ProducedItem + " +" + collected);
            }

            return;
        }

        if (storedAmount <= 0)
        {
            Debug.Log("채굴기에 저장된 자원이 없어.");
            return;
        }

        inventory.AddItem(producedItem, storedAmount);
        Debug.Log("채굴기 회수: " + producedItem + " +" + storedAmount);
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

        if (powerConsumer == null)
        {
            powerConsumer = GetComponent<PowerConsumer>();
        }

        if (powerConsumer == null)
        {
            powerConsumer = GetComponentInParent<PowerConsumer>();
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

        if (powerConsumer == null)
        {
            powerConsumer = GetComponent<PowerConsumer>();
        }

        if (powerConsumer == null)
        {
            powerConsumer = GetComponentInParent<PowerConsumer>();
        }
    }
#endif
}
