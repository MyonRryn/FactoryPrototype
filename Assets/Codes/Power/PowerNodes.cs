using System.Collections.Generic;
using UnityEngine;

public class PowerNode : MonoBehaviour
{
    [Header("Connection")]
    [SerializeField, Min(1)]
    private int maxConnections = 1;

    [SerializeField]
    private Transform connectionPoint;

    private readonly List<PowerNode> connections = new();
    private readonly List<PowerCable> cables = new();

    internal void RegisterCable(PowerCable cable)
    {
        if (cable != null && !cables.Contains(cable)) cables.Add(cable);
    }
    internal void UnregisterCable(PowerCable cable) => cables.Remove(cable);
    private bool hasStarted;


    internal PowerConsumer Consumer { get; private set; }
    internal PowerProducer Producer { get; private set; }
    internal void BindConsumer(PowerConsumer consumer) => Consumer = consumer;
    internal void BindProducer(PowerProducer producer) => Producer = producer;

    private void Awake()
    {
        ResolveConnectionPoint();
        Consumer = GetComponent<PowerConsumer>();
        Producer = GetComponent<PowerProducer>();
    }

    private void ResolveConnectionPoint()
    {
        // An explicitly assigned transform always wins (including prefab overrides).
        if (connectionPoint != null) return;

        // Fluid machines add their PowerNode at placement time, so their prefab
        // may only contain the named child, without a serialized node reference.
        foreach (Transform child in transform)
        {
            if (string.Equals(child.name, "ConnectionPoint", System.StringComparison.OrdinalIgnoreCase))
            {
                connectionPoint = child;
                return;
            }
        }

        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child == transform) continue;
            if (string.Equals(child.name, "ConnectionPoint", System.StringComparison.OrdinalIgnoreCase))
            {
                connectionPoint = child;
                return;
            }
        }
    }


    private void Start()
    {
        hasStarted = true;
        if (PowerNetworkManager.Instance != null)
        {
            PowerNetworkManager.Instance.RegisterNode(this);
        }
    }


    private void OnEnable()
    {
        if (hasStarted && PowerNetworkManager.Instance != null)
        {
            PowerNetworkManager.Instance.RegisterNode(this);
        }
    }


    private void OnDisable()
    {
        // Each cable registers with both endpoints. Avoid a scene-wide scan on
        // every building demolished, especially during area dismantling.
        while (cables.Count > 0)
        {
            int last = cables.Count - 1;
            PowerCable cable = cables[last];
            cables.RemoveAt(last);
            if (cable != null) cable.DisconnectAndDestroy();
        }

        if (PowerNetworkManager.Instance != null)
        {
            PowerNetworkManager.Instance.UnregisterNode(this);
        }

        if (TryGetComponent(out PowerConsumer consumer))
        {
            consumer.SetPowerState(false);
        }
    }


    internal void SetConnectionLimit(int limit) => maxConnections = Mathf.Max(1, limit);

#if UNITY_EDITOR
    // Developer-only synthetic nodes are isolated from real placed buildings.
    public bool IsEditorStressFixture { get; private set; }

    public void EditorConfigureStressFixture(int connectionLimit)
    {
        if (!Application.isPlaying || ConnectionCount != 0 || Network != null) return;
        IsEditorStressFixture = true;
        SetConnectionLimit(connectionLimit);
    }

    internal void EditorClearStressConnections()
    {
        if (IsEditorStressFixture) connections.Clear();
    }
#endif
    public int MaxConnections => maxConnections;

    public int ConnectionCount => connections.Count;

    public bool HasFreeConnection =>
        connections.Count < maxConnections;

    public IReadOnlyList<PowerNode> Connections =>
        connections;

    public Vector3 ConnectionPosition =>
        connectionPoint != null
            ? connectionPoint.position
            : transform.position;

    public PowerNetwork Network { get; private set; }


    public bool CanConnect(PowerNode target)
    {
        if (target == null)
            return false;

        if (target == this)
            return false;

        if (!isActiveAndEnabled || !target.isActiveAndEnabled)
            return false;

        if (IsConnectedTo(target))
            return false;

        if (!HasFreeConnection)
            return false;

        if (!target.HasFreeConnection)
            return false;

        return true;
    }


    public bool IsConnectedTo(PowerNode target)
    {
        return target != null &&
               connections.Contains(target);
    }


    internal bool RegisterConnection(PowerNode target)
    {
        if (target == null)
            return false;

        if (connections.Contains(target))
            return false;

        connections.Add(target);

        return true;
    }


    internal bool UnregisterConnection(PowerNode target)
    {
        if (target == null)
            return false;

        return connections.Remove(target);
    }


    internal void SetNetwork(PowerNetwork network)
    {
        Network = network;
    }
}
