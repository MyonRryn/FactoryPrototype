using Unity.Profiling;
using System.Collections.Generic;
using UnityEngine;

public class PowerNetworkManager : MonoBehaviour
{
    private static readonly ProfilerMarker TickProfiler = new ProfilerMarker("MOTE.Power.Tick");
    public static PowerNetworkManager Instance { get; private set; }

    private readonly List<PowerNetwork> networks = new();

    public IReadOnlyList<PowerNetwork> Networks => networks;


    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }


    private void Update()
    {
        using var profile = TickProfiler.Auto();
        // Keep the original per-frame timing: demand, fuel and trips can change
        // during machine updates. Recalculate without allocating temporary lists.
        foreach (PowerNetwork network in networks)
        {
            network?.RecalculatePower();
        }
    }


    public void RegisterNode(PowerNode node)
    {
        if (node == null)
            return;

        if (node.Network != null)
            return;

        PowerNetwork network =
            new PowerNetwork();

        network.AddNode(node);

        networks.Add(network);
    }


    public void UnregisterNode(PowerNode node)
    {
        if (node == null)
            return;

        PowerNode[] connectedNodes =
            new PowerNode[node.ConnectionCount];

        for (int i = 0; i < node.ConnectionCount; i++)
        {
            connectedNodes[i] = node.Connections[i];
        }


        foreach (PowerNode connected in connectedNodes)
        {
            Disconnect(node, connected);
        }


        PowerNetwork network =
            node.Network;

        if (network == null)
            return;

        network.RemoveNode(node);


        if (network.IsEmpty)
        {
            networks.Remove(network);
        }
    }


    public bool Connect(
        PowerNode nodeA,
        PowerNode nodeB)
    {
        if (nodeA == null || nodeB == null)
            return false;

        if (!nodeA.CanConnect(nodeB))
            return false;


        nodeA.RegisterConnection(nodeB);
        nodeB.RegisterConnection(nodeA);


        PowerNetwork networkA =
            nodeA.Network;

        PowerNetwork networkB =
            nodeB.Network;


        if (networkA == null &&
            networkB == null)
        {
            PowerNetwork newNetwork =
                new PowerNetwork();

            newNetwork.AddNode(nodeA);
            newNetwork.AddNode(nodeB);

            networks.Add(newNetwork);

            return true;
        }


        if (networkA == null)
        {
            networkB.AddNode(nodeA);
            networkB.RecalculatePower();

            return true;
        }


        if (networkB == null)
        {
            networkA.AddNode(nodeB);
            networkA.RecalculatePower();

            return true;
        }


        if (networkA == networkB)
        {
            networkA.RecalculatePower();
            return true;
        }


        networkA.Merge(networkB);

        networks.Remove(networkB);

        networkA.RecalculatePower();

        return true;
    }


    public bool Disconnect(
        PowerNode nodeA,
        PowerNode nodeB)
    {
        if (nodeA == null || nodeB == null)
            return false;

        if (!nodeA.IsConnectedTo(nodeB))
            return false;


        PowerNetwork previousNetwork =
            nodeA.Network;


        nodeA.UnregisterConnection(nodeB);
        nodeB.UnregisterConnection(nodeA);


        if (previousNetwork != null)
        {
            RebuildNetwork(previousNetwork);
        }


        return true;
    }


#if UNITY_EDITOR
    // Removing the benchmark fixture is not a benchmark of player dismantling.
    // Verify ownership of every affected network first, then release only those
    // networks in one pass instead of rebuilding them once per destroyed cable.
    public bool EditorReleaseStressFixture(IReadOnlyList<PowerNode> fixture)
    {
        if (!Application.isPlaying || fixture == null) return false;
        var owned = new HashSet<PowerNode>();
        var affected = new HashSet<PowerNetwork>();
        foreach (PowerNode node in fixture)
        {
            if (node == null) continue;
            if (!node.IsEditorStressFixture) return false;
            owned.Add(node);
            if (node.Network != null) affected.Add(node.Network);
        }
        foreach (PowerNetwork network in affected)
            foreach (PowerNode node in network.Nodes)
                if (node != null && !owned.Contains(node)) return false;
        foreach (PowerNode node in owned)
            foreach (PowerNode peer in node.Connections)
                if (peer != null && !owned.Contains(peer)) return false;

        foreach (PowerNode node in owned) node.EditorClearStressConnections();
        foreach (PowerNetwork network in affected)
        {
            networks.Remove(network);
            network.Clear();
        }
        return true;
    }
#endif

    private void RebuildNetwork(
        PowerNetwork oldNetwork)
    {
        if (oldNetwork == null)
            return;


        List<PowerNode> oldNodes =
            new List<PowerNode>();


        foreach (PowerNode node in oldNetwork.Nodes)
        {
            if (node != null)
                oldNodes.Add(node);
        }


        networks.Remove(oldNetwork);

        oldNetwork.Clear();


        HashSet<PowerNode> allowedNodes =
            new HashSet<PowerNode>(oldNodes);

        HashSet<PowerNode> visited =
            new HashSet<PowerNode>();


        foreach (PowerNode startNode in oldNodes)
        {
            if (startNode == null)
                continue;

            if (visited.Contains(startNode))
                continue;


            PowerNetwork newNetwork =
                new PowerNetwork();

            Queue<PowerNode> queue =
                new Queue<PowerNode>();


            queue.Enqueue(startNode);
            visited.Add(startNode);


            while (queue.Count > 0)
            {
                PowerNode current =
                    queue.Dequeue();

                newNetwork.AddNode(current, false);


                foreach (PowerNode connected in current.Connections)
                {
                    if (connected == null)
                        continue;

                    if (!allowedNodes.Contains(connected))
                        continue;

                    if (visited.Contains(connected))
                        continue;

                    visited.Add(connected);
                    queue.Enqueue(connected);
                }
            }


            newNetwork.RecalculatePower();
            networks.Add(newNetwork);
        }
    }
}
