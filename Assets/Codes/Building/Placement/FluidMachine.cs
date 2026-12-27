using System.Collections.Generic;
using UnityEngine;

public sealed class FluidMachine : MonoBehaviour, IDirectionalReceiver, IMachineStatusProvider, IBeltReceiverPreview
{
    public bool CanReceiveItem(ItemData item, Direction incomingMoveDirection)
        => CanReceiveCoalFrom(incomingMoveDirection) && item != null &&
           item.ItemId == CoalItemId && Coal < item.MaxStack;

    public MachineStatus GetMachineStatus()
    {
        if (kind == Kind.Pump)
        {
            if (motor == null)
                return MachineStatus.Idle("설비 초기화 대기");
            if (!OutputConnected)
                return MachineStatus.Output("출력 파이프 미연결");
            if (StoredLiters >= CapacityLiters)
                return MachineStatus.Output("물 저장 공간 부족");
            if (!motor.HasPower)
                return motor.WantsPower ? MachineStatus.PowerFailure(motor)
                    : MachineStatus.Idle("펌프 가동 대기");
            return Running ? MachineStatus.Running("물 공급 중")
                : MachineStatus.Idle("펌프 가동 대기");
        }
        if (kind == Kind.Generator)
        {
            if (plant == null)
                return MachineStatus.Idle("설비 초기화 대기");
            if (GeneratorTripped || (GeneratorPowerNode != null &&
                GeneratorPowerNode.Network != null && GeneratorPowerNode.Network.IsTripped))
                return MachineStatus.Power("전력망 차단 / 재가동 필요");
            if (!HasCoal && !HasCoolingWater)
                return MachineStatus.Input("석탄과 냉각수 부족");
            if (!HasCoal)
                return MachineStatus.Input("석탄 부족");
            if (!HasCoolingWater)
                return MachineStatus.Input("냉각수 부족");
            return plant.IsProducing ? MachineStatus.Running("발전 중")
                : MachineStatus.Idle("발전 대기");
        }
        return MachineStatus.Idle("대기 중");
    }

    public enum Kind { Pump, Tank, Valve, Generator }
    public Kind kind;
    public Sprite waterTile;
    public Sprite[] frames;
    public int Capacity => kind == Kind.Tank ? 100 : kind == Kind.Valve ? 2 : 20;
    public float Rate { get; private set; } = 60;
    public const string CoalItemId = "coal";
    public const float CoalBurnSeconds = 15f;
    public const float WaterPacketLiters = 0.5f;
    public const float WaterBurnSeconds = 1f;
    public int Coal { get; private set; }
    public ItemData FuelItem => fuel != null ? fuel : ItemDatabase.Instance != null
        ? ItemDatabase.Instance.GetItemData(CoalItemId) : null;
    public int CoalCapacity => FuelItem != null ? FuelItem.MaxStack : 200;
    public float RemainingCoalSeconds => Mathf.Max(0f, coalTime);
    public bool HasCoal => coalTime > 0f || Coal > 0;
    public bool HasCoolingWater => waterTime > 0f || Stored > 0;
    public float GenerationMW => plant != null ? plant.CurrentGeneration : 0f;
    public float MaxGenerationMW => plant != null ? plant.MaxGeneration : 120f;
    public bool GeneratorTripped => plant != null && plant.IsTripped;
    public PowerNode GeneratorPowerNode => plant != null ? plant.PowerNode : null;
    public IReadOnlyList<float> GenerationHistory => generationHistory;
    public bool CanGenerate => HasCoal && HasCoolingWater;
    public int Stored { get; private set; }
    public bool Running { get; private set; }

    // UI observations; these values do not change the simulation or its scheduling.
    public float CapacityLiters => Capacity * WaterPacketLiters;
    public float StoredLiters { get; private set; }
    public int LinkedPortCount { get; private set; }
    public bool InputConnected { get; private set; }
    public bool OutputConnected { get; private set; }
    public float InflowLitersPerMinute { get; private set; }
    public float OutflowLitersPerMinute { get; private set; }
    public int NetFlowDirection { get; private set; } // local port 0 = left, port 1 = right
    public bool HasFlowSample => flowSamples > 0;
    public float PumpPowerMW => motor != null && motor.HasPower ? motor.CurrentConsumption : 0f;
    public float PumpMaxPowerMW => motor != null ? motor.MaxConsumption : 3f;
    public bool PumpHasPower => motor != null && motor.HasPower;
    public IReadOnlyList<float> StorageHistory => storageHistory;

    private const int FlowWindow = 5;
    private const int MaxHistorySamples = 61;
    private readonly int[] incomingSamples = new int[FlowWindow];
    private readonly int[] outgoingSamples = new int[FlowWindow];
    private readonly int[] directionSamples = new int[FlowWindow];
    private readonly float[] secondsSamples = new float[FlowWindow];
    private readonly List<float> storageHistory = new List<float>(MaxHistorySamples);
    private readonly List<float> generationHistory = new List<float>(MaxHistorySamples);
    private int incomingPackets, outgoingPackets, outgoingDirection, flowSamples, flowWrite;
    private float sampleSeconds;

    internal void RecordFluidIncoming()
    {
        if (kind != Kind.Generator) incomingPackets++;
    }

    internal void RecordFluidOutgoing(int portIndex)
    {
        if (kind == Kind.Generator) return;
        outgoingPackets++;
        if (kind == Kind.Valve)
            outgoingDirection += portIndex == 0 ? -1 : portIndex == 1 ? 1 : 0;
    }

    internal void ObserveFluid(float seconds, int packets, int linked, bool input, bool output)
    {
        StoredLiters = packets * WaterPacketLiters;
        LinkedPortCount = linked;
        InputConnected = input;
        OutputConnected = output;
        sampleSeconds += seconds;
        if (sampleSeconds < 0.9999f) return;

        incomingSamples[flowWrite] = incomingPackets;
        outgoingSamples[flowWrite] = outgoingPackets;
        directionSamples[flowWrite] = outgoingDirection;
        secondsSamples[flowWrite] = sampleSeconds;
        flowWrite = (flowWrite + 1) % FlowWindow;
        flowSamples = Mathf.Min(flowSamples + 1, FlowWindow);
        incomingPackets = outgoingPackets = outgoingDirection = 0;
        sampleSeconds = 0f;

        int received = 0, sent = 0, direction = 0;
        float elapsed = 0f;
        for (int i = 0; i < flowSamples; i++)
        {
            received += incomingSamples[i];
            sent += outgoingSamples[i];
            direction += directionSamples[i];
            elapsed += secondsSamples[i];
        }
        InflowLitersPerMinute = elapsed > 0 ? received * 30f / elapsed : 0f;
        OutflowLitersPerMinute = elapsed > 0 ? sent * 30f / elapsed : 0f;
        NetFlowDirection = direction > 0 ? 1 : direction < 0 ? -1 : 0;

        if (kind == Kind.Tank)
        {
            if (storageHistory.Count >= MaxHistorySamples) storageHistory.RemoveAt(0);
            storageHistory.Add(StoredLiters);
        }
        else if (kind == Kind.Generator)
        {
            if (generationHistory.Count >= MaxHistorySamples) generationHistory.RemoveAt(0);
            generationHistory.Add(GenerationMW);
        }
    }

    private float coalTime, waterTime, extraction;
    private PowerConsumer motor;
    private PowerProducer plant;
    private Direction incoming;
    private Vector3Int inlet;
    private ItemData fuel;
    private SpriteRenderer visual;
    private Sprite idle;

    private void Awake()
    {
        visual = GetComponent<SpriteRenderer>();
        // A reimported or missing idle sprite must not break placement.
        if (visual != null && visual.sprite == null && frames != null)
            foreach (var frame in frames)
                if (frame != null)
                {
                    visual.sprite = frame;
                    break;
                }
    }

    internal void Install(Vector3Int anchor, int turns)
    {
        visual = GetComponent<SpriteRenderer>();
        idle = visual != null ? visual.sprite : null;
        if (kind == Kind.Tank) storageHistory.Add(0f);
        if (kind == Kind.Pump)
            gameObject.AddComponent<PowerConsumer>().SetMaxConsumption(3);
        motor = GetComponent<PowerConsumer>();
        if (kind != Kind.Generator) return;
        plant = gameObject.AddComponent<PowerProducer>();
        plant.SetMaxGeneration(120);
        plant.SetProducing(false);
        generationHistory.Add(0f);
        GetComponent<PowerNode>().SetConnectionLimit(2);
        inlet = anchor;
        incoming = Direction.Right;
        for (int i = 0; i < turns; i++) incoming = DirectionUtility.TurnLeft(incoming);
        LogisticsRegistry.Register(inlet, this);
    }

    public bool CanReceiveCoalFrom(Direction movement) => plant != null && movement == incoming;

    public bool TryReceive(ItemOnBelt item) => TryReceiveFromDirection(item, incoming);
    public bool TryReceiveFromDirection(ItemOnBelt item, Direction movement, float initialTimer = 0)
    {
        if (!CanReceiveCoalFrom(movement) || item == null || item.Item == null ||
            item.Item.ItemId != CoalItemId || Coal >= item.Item.MaxStack) return false;
        fuel = item.Item;
        Coal++;
        Destroy(item.gameObject);
        return true;
    }

    // Conveyor input and manual inventory transfers share exactly the same coal buffer.
    public int LoadCoal(PlayerInventory inventory, ItemData item, int requested)
    {
        if (kind != Kind.Generator || plant == null || inventory == null ||
            item == null || item.ItemId != CoalItemId || requested <= 0) return 0;
        int moved = Mathf.Min(requested, Mathf.Min(inventory.GetItemCount(item),
            Mathf.Max(0, item.MaxStack - Coal)));
        if (moved <= 0 || !inventory.RemoveItem(item, moved)) return 0;
        fuel = item;
        Coal += moved;
        return moved;
    }

    public int UnloadCoal(PlayerInventory inventory)
    {
        if (kind != Kind.Generator || inventory == null || Coal <= 0 || fuel == null) return 0;
        int recovered = Coal;
        Coal = 0;
        inventory.AddItem(fuel, recovered);
        return recovered;
    }

    private void OnDisable()
    {
        if (plant != null) LogisticsRegistry.Unregister(inlet, this);
    }

    internal void Recover(PlayerInventory inventory)
    {
        UnloadCoal(inventory);
    }

#if UNITY_EDITOR
    public void EditorSeedMixedCoal(ItemData item)
    {
        if (!Application.isPlaying || kind != Kind.Generator || item == null || item.ItemId != CoalItemId) return;
        fuel = item;
        Coal = Mathf.Max(Coal, Mathf.Min(3, item.MaxStack));
    }

    public void EditorEmptyMixedCoal()
    {
        if (!Application.isPlaying || kind != Kind.Generator) return;
        Coal = 0;
        coalTime = 0;
    }
#endif

    public void SetRate(float value) => Rate = Mathf.Clamp(Mathf.Round(value * 2) / 2, 0, 120);

    internal int Step(float seconds, int units, bool connected)
    {
        Stored = units;
        if (motor != null)
        {
            bool demand = connected && units < Capacity;
            motor.SetPowerDemand(demand);
            Running = demand && motor.HasPower;
            if (Running && (extraction += seconds) >= 0.999999f)
            {
                extraction = Mathf.Max(0, extraction - 1);
                Stored++;
            }
        }
        if (plant != null)
        {
            Running = !plant.IsTripped && CanGenerate;
            plant.SetProducing(Running);
            if (Running)
            {
                if (coalTime <= 0) { Coal--; coalTime = CoalBurnSeconds; }
                if (waterTime <= 0) { Stored--; waterTime = WaterBurnSeconds; }
                float elapsed = Mathf.Min(seconds, Mathf.Min(coalTime, waterTime));
                coalTime -= elapsed;
                waterTime -= elapsed;
                if (coalTime < 0.0001f) coalTime = 0;
                if (waterTime < 0.0001f) waterTime = 0;
            }
        }
        if (visual != null && (motor != null || plant != null))
        {
            Sprite frame = Running && frames != null && frames.Length > 0
                ? frames[(int)(Time.time * 8) % frames.Length] : idle;
            if (frame != null && visual.sprite != frame) visual.sprite = frame;
        }
        return Stored;
    }
}

