using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class PowerCable : MonoBehaviour
{
    private LineRenderer lineRenderer;
    private bool initialized;
    private bool positionsSet;
    private Vector3 lastA, lastB;

    public PowerNode NodeA { get; private set; }
    public PowerNode NodeB { get; private set; }

    public bool IsInitialized => initialized;


    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();

        lineRenderer.positionCount = 2;
        lineRenderer.useWorldSpace = true;
    }


    private void LateUpdate()
    {
        if (!initialized)
            return;

        if (NodeA == null || NodeB == null)
        {
            Destroy(gameObject);
            return;
        }

        UpdatePositions();
    }


    public void Initialize(
        PowerNode nodeA,
        PowerNode nodeB)
    {
        if (initialized)
        {
            if (NodeA != null) NodeA.UnregisterCable(this);
            if (NodeB != null) NodeB.UnregisterCable(this);
        }
        NodeA = nodeA;
        NodeB = nodeB;
        initialized = true;
        positionsSet = false;
        if (NodeA != null) NodeA.RegisterCable(this);
        if (NodeB != null) NodeB.RegisterCable(this);

        UpdatePositions();
    }


    public void UpdatePositions()
    {
        if (lineRenderer == null)
            lineRenderer = GetComponent<LineRenderer>();

        if (NodeA == null || NodeB == null)
            return;

        Vector3 a = NodeA.ConnectionPosition;
        Vector3 b = NodeB.ConnectionPosition;
        if (!positionsSet || a != lastA || b != lastB)
        {
            lineRenderer.SetPosition(0, a);
            lineRenderer.SetPosition(1, b);
            lastA = a;
            lastB = b;
            positionsSet = true;
        }
    }


    /// <summary>
    /// 전력망 연결까지 끊고 전선을 제거해.
    /// 전선 해체 기능에서 사용하면 돼.
    /// </summary>
    public void DisconnectAndDestroy()
    {
        DisconnectNetwork();
        Destroy(gameObject);
    }


    private void OnDestroy()
    {
        DisconnectNetwork();
    }


    private void DisconnectNetwork()
    {
        if (!initialized)
            return;

        initialized = false;
        if (NodeA != null) NodeA.UnregisterCable(this);
        if (NodeB != null) NodeB.UnregisterCable(this);

        if (NodeA != null &&
            NodeB != null &&
            PowerNetworkManager.Instance != null &&
            NodeA.IsConnectedTo(NodeB))
        {
            PowerNetworkManager.Instance.Disconnect(
                NodeA,
                NodeB
            );
        }
    }
}

