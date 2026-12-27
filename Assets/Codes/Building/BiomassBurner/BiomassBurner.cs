using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(PowerNode))]
[RequireComponent(typeof(PowerProducer))]
public class BiomassBurner : MonoBehaviour, IMachineStatusProvider
{
    public MachineStatus GetMachineStatus()
    {
        if (powerProducer == null || powerNode == null || fuelInventory == null)
            return MachineStatus.Idle("설비 초기화 대기");
        if (powerProducer.IsTripped || (powerNode.Network != null && powerNode.Network.IsTripped))
            return MachineStatus.Power("전력망 차단 / 재가동 필요");
        if (powerNode.ConnectionCount <= 0)
            return MachineStatus.Idle("전선 미연결");
        if (burnOnlyWhenPowerRequested && !HasPowerDemand())
            return MachineStatus.Idle("전력 수요 없음");
        if (IsBurning)
            return MachineStatus.Running("발전 중");
        // Fuel references are resolved by the machine's own lifecycle.
        if (fuelItemsResolved && !CanGeneratePower)
            return MachineStatus.Input("연료 부족");
        return MachineStatus.Idle("발전 대기");
    }

    [Serializable]
    private class FuelDefinition
    {
        public string itemId;
        [Min(0.05f)] public float burnSeconds = 1f;

        [NonSerialized] public ItemData itemData;

        public FuelDefinition(
            string itemId,
            float burnSeconds)
        {
            this.itemId = itemId;
            this.burnSeconds = burnSeconds;
        }
    }


    [Header("References")]
    [SerializeField]
    private BuildingInventory fuelInventory;

    [SerializeField]
    private PowerProducer powerProducer;

    [SerializeField]
    private PowerNode powerNode;

    [Header("Visual")]
    [SerializeField]
    private ProductionMachineVisual machineVisual;


    [Header("Generation")]
    [SerializeField, Min(0f)]
    private float generationMW = 30f;

    [Tooltip(
        "켜두면 실제 전력 수요가 있을 때만 연료를 태워. " +
        "수요가 0이면 현재 연료의 남은 시간도 멈춰."
    )]
    [SerializeField]
    private bool burnOnlyWhenPowerRequested = true;


    [Header("Fuel")]
    [SerializeField]
    private List<FuelDefinition> fuels =
        new List<FuelDefinition>()
        {
            new FuelDefinition("grass", 1f),
            new FuelDefinition("wood", 2f)
        };


    private FuelDefinition currentFuel;
    private float remainingBurnTime;
    private bool fuelItemsResolved;


    public float GenerationMW => generationMW;

    public bool CanGeneratePower
    {
        get
        {
            if (!isActiveAndEnabled)
                return false;
            if (currentFuel != null && remainingBurnTime > 0f)
                return true;
            if (fuelInventory == null)
                return false;
            if (!fuelItemsResolved)
                ResolveFuelItems();
            foreach (FuelDefinition fuel in fuels)
            {
                if (fuel != null && fuel.itemData != null &&
                    fuelInventory.HasItem(fuel.itemData, 1))
                    return true;
            }
            return false;
        }
    }

    internal void StopForPowerTrip()
    {
        SetProducing(false);
    }

    public bool IsBurning =>
        currentFuel != null &&
        remainingBurnTime > 0f &&
        powerProducer != null &&
        powerProducer.IsProducing;

    public ItemData CurrentFuelItem =>
        currentFuel != null
            ? currentFuel.itemData
            : null;

    public float RemainingBurnTime =>
        Mathf.Max(0f, remainingBurnTime);

    public float CurrentFuelBurnDuration =>
        currentFuel != null
            ? Mathf.Max(0.05f, currentFuel.burnSeconds)
            : 0f;

    public BuildingInventory FuelInventory =>
        fuelInventory;

    public PowerNode PowerNode =>
        powerNode;


    private void Awake()
    {
        ResolveReferences();
        RemoveCoalFuel();
        if (fuelInventory != null)
            fuelInventory.SetItemFilter(IsFuel);

        if (powerProducer != null)
        {
            powerProducer.SetMaxGeneration(
                generationMW
            );

            powerProducer.SetProducing(false);
        }

        SetActiveVisual(false);
    }


    private void Start()
    {
        ResolveFuelItems();
    }


    private void OnDisable()
    {
        if (powerProducer != null)
        {
            powerProducer.SetProducing(false);
        }

        SetActiveVisual(false);
    }


    private void Update()
    {
        ResolveReferences();

        if (!fuelItemsResolved)
        {
            ResolveFuelItems();
        }

        if (powerProducer == null ||
            powerNode == null ||
            fuelInventory == null)
        {
            SetProducing(false);
            return;
        }


        // 부하가 줄거나 전선을 다시 연결해도 수동 재가동 전에는 멈춰.
        if (powerProducer.IsTripped ||
            (powerNode.Network != null && powerNode.Network.IsTripped))
        {
            SetProducing(false);
            return;
        }

        // 전선조차 연결되지 않았다면 연료를 소모하지 않아.
        if (powerNode.ConnectionCount <= 0)
        {
            SetProducing(false);
            return;
        }


        // 기본값은 실제 소비 수요가 있을 때만 발전.
        // 수요가 사라지면 현재 연료의 남은 시간도 그대로 보존해.
        if (burnOnlyWhenPowerRequested &&
            !HasPowerDemand())
        {
            SetProducing(false);
            return;
        }


        if (currentFuel == null ||
            remainingBurnTime <= 0f)
        {
            if (!TryLoadNextFuel())
            {
                SetProducing(false);
                return;
            }
        }


        SetProducing(true);

        remainingBurnTime -= Time.deltaTime;

        if (remainingBurnTime <= 0f)
        {
            currentFuel = null;
            remainingBurnTime = 0f;

            // 같은 프레임에 다음 연료를 하나 꺼내서
            // 발전이 한 프레임 끊기는 현상을 막아.
            if (TryLoadNextFuel())
            {
                SetProducing(true);
            }
            else
            {
                SetProducing(false);
            }
        }
    }


    public bool IsFuel(ItemData itemData)
    {
        if (itemData == null)
        {
            return false;
        }

        if (!fuelItemsResolved)
        {
            ResolveFuelItems();
        }

        for (int i = 0; i < fuels.Count; i++)
        {
            FuelDefinition fuel = fuels[i];

            if (fuel == null ||
                fuel.itemData == null)
            {
                continue;
            }

            if (ItemDataIdentity.Same(
                    fuel.itemData,
                    itemData))
            {
                return true;
            }
        }

        return false;
    }


    public float GetFuelBurnSeconds(
        ItemData itemData)
    {
        if (itemData == null)
        {
            return 0f;
        }

        if (!fuelItemsResolved)
        {
            ResolveFuelItems();
        }

        for (int i = 0; i < fuels.Count; i++)
        {
            FuelDefinition fuel = fuels[i];

            if (fuel == null ||
                fuel.itemData == null)
            {
                continue;
            }

            if (ItemDataIdentity.Same(
                    fuel.itemData,
                    itemData))
            {
                return Mathf.Max(
                    0.05f,
                    fuel.burnSeconds
                );
            }
        }

        return 0f;
    }


    private bool HasPowerDemand()
    {
        PowerNetwork network =
            powerNode != null
                ? powerNode.Network
                : null;

        if (network == null)
        {
            return false;
        }

        return network.CurrentConsumption > 0.001f;
    }


    private bool TryLoadNextFuel()
    {
        if (fuelInventory == null)
        {
            return false;
        }

        ResolveFuelItems();

        // Inspector의 Fuel 목록 순서가 우선순위야.
        // 기본: 풀 -> 나무.
        for (int i = 0; i < fuels.Count; i++)
        {
            FuelDefinition fuel =
                fuels[i];

            if (fuel == null ||
                fuel.itemData == null)
            {
                continue;
            }

            if (!fuelInventory.HasItem(
                    fuel.itemData,
                    1))
            {
                continue;
            }

            if (!fuelInventory.RemoveItem(
                    fuel.itemData,
                    1))
            {
                continue;
            }

            currentFuel = fuel;
            remainingBurnTime =
                Mathf.Max(
                    0.05f,
                    fuel.burnSeconds
                );

            return true;
        }

        return false;
    }


    private void RemoveCoalFuel()
    {
        // Older prefab instances may still contain the serialized coal entry.
        if (fuels == null) fuels = new List<FuelDefinition>();
        fuels.RemoveAll(fuel => fuel != null &&
            string.Equals(fuel.itemId?.Trim(), "coal", StringComparison.OrdinalIgnoreCase));
    }

    private void ResolveFuelItems()
    {
        RemoveCoalFuel();
        if (ItemDatabase.Instance == null)
        {
            fuelItemsResolved = false;
            return;
        }

        bool resolvedAny = false;

        for (int i = 0; i < fuels.Count; i++)
        {
            FuelDefinition fuel =
                fuels[i];

            if (fuel == null ||
                string.IsNullOrWhiteSpace(
                    fuel.itemId))
            {
                continue;
            }

            fuel.itemData =
                ItemDatabase.Instance.GetItemData(
                    fuel.itemId
                );

            if (fuel.itemData != null)
            {
                resolvedAny = true;
            }
        }

        // DB가 준비된 시점이면, 일부 연료가 아직 데이터에 없어도
        // 매 프레임 계속 찾지는 않아.
        fuelItemsResolved =
            ItemDatabase.Instance != null;

        if (!resolvedAny)
        {
            Debug.LogWarning(
                "[BiomassBurner] 사용할 수 있는 " +
                "연료 ItemData를 하나도 찾지 못했어.",
                this
            );
        }
    }


    private void ResolveReferences()
    {
        if (powerProducer == null)
        {
            powerProducer =
                GetComponent<PowerProducer>();
        }

        if (powerNode == null)
        {
            powerNode =
                GetComponent<PowerNode>();
        }

        if (fuelInventory == null)
        {
            fuelInventory =
                GetComponent<BuildingInventory>();

            if (fuelInventory == null)
            {
                fuelInventory =
                    GetComponentInChildren<
                        BuildingInventory
                    >(true);
            }
        }

        if (machineVisual == null)
        {
            machineVisual =
                GetComponentInChildren<
                    ProductionMachineVisual
                >(true);
        }
    }


    private void SetProducing(bool value)
    {
        if (powerProducer != null)
        {
            powerProducer.SetProducing(value);
        }

        SetActiveVisual(value);
    }


    private void SetActiveVisual(bool active)
    {
        if (machineVisual == null)
        {
            return;
        }

        machineVisual.SetActive(active);
    }


#if UNITY_EDITOR
    private void OnValidate()
    {
        RemoveCoalFuel();
        generationMW =
            Mathf.Max(0f, generationMW);

        ResolveReferences();

        if (powerProducer != null)
        {
            powerProducer.SetMaxGeneration(
                generationMW
            );
        }

        if (fuels != null)
        {
            for (int i = 0; i < fuels.Count; i++)
            {
                if (fuels[i] != null)
                {
                    fuels[i].burnSeconds =
                        Mathf.Max(
                            0.05f,
                            fuels[i].burnSeconds
                        );
                }
            }
        }
    }
#endif
}

