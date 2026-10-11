using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class PowerCable : MonoBehaviour
{
    private LineRenderer lineRenderer;
    private bool initialized;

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
        NodeA = nodeA;
        NodeB = nodeB;
        initialized = true;

        UpdatePositions();
    }


    public void UpdatePositions()
    {
        if (lineRenderer == null)
            lineRenderer = GetComponent<LineRenderer>();

        if (NodeA == null || NodeB == null)
            return;

        lineRenderer.SetPosition(
            0,
            NodeA.ConnectionPosition
        );

        lineRenderer.SetPosition(
            1,
            NodeB.ConnectionPosition
        );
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

