using UnityEngine;

public enum MinerMode
{
    // 기존 프리팹과의 직렬화 호환을 위해 0번은 반드시 Powered로 유지해.
    Powered = 0,
    Temporary = 1
}

/// <summary>
/// 채굴기의 플레이어 상호작용용 래퍼야.
///
/// Powered:
/// - MinerOutput이 있으면 실제 생산/저장/컨베이어 출력은 MinerOutput이 담당해.
/// - PowerConsumer가 있으면 전력이 있어야 생산해.
///
/// Temporary:
/// - 전력을 사용하지 않아.
/// - MinerOutput을 사용하지 않고 MinerBuilding 내부 저장소에만 쌓아.
/// - 컨베이어 출력이 없어.
/// - 플레이어가 직접 회수해야 해.
/// </summary>
public class MinerBuilding : MonoBehaviour, IMachineStatusProvider
{
    public MachineStatus GetMachineStatus()
    {
        if (UsesExternalOutput)
            return minerOutput.GetMachineStatus();
        if (producedItem == null)
            return MachineStatus.Input("채굴할 광물 없음");
        if (storedAmount >= maxStorageAmount)
            return MachineStatus.Output("채굴물 저장 공간 부족");
        if (!IsTemporary && powerConsumer != null && !powerConsumer.HasPower)
            return MachineStatus.PowerFailure(powerConsumer);
        return MachineStatus.Running("채굴 중");
    }

    [Header("Mode")]
    [SerializeField] private MinerMode minerMode = MinerMode.Powered;

    [Header("References")]
    [SerializeField] private MinerOutput minerOutput;
    [SerializeField] private PowerConsumer powerConsumer;

    [Header("Local Production / Temporary Miner")]
    [Tooltip("Temporary 모드 또는 MinerOutput이 없는 fallback 채굴기의 생산 간격이야.")]
    [SerializeField] private ItemData producedItem;
    [SerializeField] private float productionInterval = 5f;
    [SerializeField] private int productionAmount = 1;

    [Header("Local Storage / Temporary Miner")]
    [SerializeField] private int maxStorageAmount = 20;

    private int storedAmount;
    private float productionTimer;

    public MinerMode Mode => minerMode;
    public bool IsTemporary => minerMode == MinerMode.Temporary;

    /// <summary>
    /// BuildingPlacer가 MinerOutput을 초기화해도 되는지 판단할 때 사용해.
    /// Temporary는 항상 false야.
    /// </summary>
    public bool SupportsConveyorOutput =>
        minerMode == MinerMode.Powered && minerOutput != null;

    private bool UsesExternalOutput => SupportsConveyorOutput;

    public ItemData ProducedItem =>
        UsesExternalOutput ? minerOutput.OutputItem : producedItem;

    public int StoredAmount =>
        UsesExternalOutput ? minerOutput.StoredAmount : storedAmount;

    public int MaxStorageAmount =>
        UsesExternalOutput ? minerOutput.StorageCapacity : maxStorageAmount;

    public float ProductionInterval =>
        UsesExternalOutput
            ? minerOutput.SecondsPerOutput
            : Mathf.Max(0.05f, productionInterval);

    public int ProductionAmount => Mathf.Max(1, productionAmount);

    public float NormalizedProductionProgress =>
        UsesExternalOutput
            ? minerOutput.NormalizedProductionProgress
            : Mathf.Clamp01(productionTimer / ProductionInterval);

    private void Awake()
    {
        ResolveReferences();
        ApplyMode();
    }

    private void OnEnable()
    {
        ResolveReferences();
        ApplyMode();
    }

    private void OnDisable()
    {
        if (powerConsumer != null)
        {
            powerConsumer.SetPowerDemand(false);
        }
    }

    private void Update()
    {
        // 정식 채굴기는 MinerOutput이 실제 생산을 담당해.
        if (UsesExternalOutput)
        {
            return;
        }

        bool canProduce =
            producedItem != null &&
            storedAmount < maxStorageAmount;

        if (!canProduce)
        {
            // 정식 채굴기의 fallback 상태라면 수요도 내려줘.
            if (minerMode == MinerMode.Powered && powerConsumer != null)
            {
                powerConsumer.SetPowerDemand(false);
            }

            return;
        }

        if (minerMode == MinerMode.Powered)
        {
            // 정식 채굴기인데 MinerOutput이 없는 구형 프리팹용 fallback이야.
            if (powerConsumer != null)
            {
                powerConsumer.SetPowerDemand(true);

                if (!powerConsumer.HasPower)
                {
                    return;
                }
            }
        }
        else
        {
            // 임시 채굴기는 어떤 경우에도 전력을 요구하지 않아.
            if (powerConsumer != null)
            {
                powerConsumer.SetPowerDemand(false);
            }
        }

        ProduceLocal();
    }

    private void ProduceLocal()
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
        ApplyMode();

        if (UsesExternalOutput)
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

        if (UsesExternalOutput)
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

        if (producedItem == null)
        {
            Debug.LogWarning("채굴기의 생산 아이템이 설정되지 않았어.");
            return;
        }

        inventory.AddItem(producedItem, storedAmount);
        Debug.Log("채굴기 회수: " + producedItem + " +" + storedAmount);
        storedAmount = 0;
    }

    public void PrintStorage()
    {
        Debug.Log(
            (IsTemporary ? "임시 채굴기" : "채굴기") +
            " 저장량: " + StoredAmount + " / " + MaxStorageAmount
        );
    }

    private void ResolveReferences()
    {
        if (minerOutput == null)
        {
            minerOutput = GetComponent<MinerOutput>();
        }

        if (minerOutput == null)
        {
            minerOutput = GetComponentInChildren<MinerOutput>(true);
        }

        if (powerConsumer == null)
        {
            powerConsumer = GetComponent<PowerConsumer>();
        }

        if (powerConsumer == null)
        {
            powerConsumer = GetComponentInParent<PowerConsumer>();
        }

        if (powerConsumer == null)
        {
            powerConsumer = GetComponentInChildren<PowerConsumer>(true);
        }
    }

    private void ApplyMode()
    {
        // Temporary 프리팹을 기존 Miner에서 복제했더라도
        // MinerOutput이 독립적으로 생산하지 못하게 막아.
        if (minerOutput != null)
        {
            minerOutput.enabled = minerMode == MinerMode.Powered;
        }

        if (minerMode == MinerMode.Temporary && powerConsumer != null)
        {
            powerConsumer.SetPowerDemand(false);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        productionInterval = Mathf.Max(0.05f, productionInterval);
        productionAmount = Mathf.Max(1, productionAmount);
        maxStorageAmount = Mathf.Max(1, maxStorageAmount);
        storedAmount = Mathf.Clamp(storedAmount, 0, maxStorageAmount);

        ResolveReferences();
    }
#endif
}
