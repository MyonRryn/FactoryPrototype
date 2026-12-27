using System.Collections.Generic;
using UnityEngine;

public partial class BuildingPlacer
{
    private sealed class PipeVisualRun
    {
        public GameObject root;
        public SpriteRenderer typeMarker;
        public readonly List<WaterNode> nodes = new List<WaterNode>();
    }

    private readonly List<PipeVisualRun> pipeVisualRuns = new List<PipeVisualRun>();
    private readonly HashSet<PipeBuilding> mergedHighlightedPipes = new HashSet<PipeBuilding>();
    private bool pipeRunsDirty = true;

    private static bool IsLinearPipe(WaterNode node, int mask)
        => node != null && node.pipe != null && node.pipe.Shape == PipeShape.Linear &&
            node.pipe.PortMask == mask;

    // Only true socket peers qualify, never merely adjacent or parallel pipes.
    private static WaterNode FindLinearPeer(WaterNode node, Vector3Int direction, int mask)
    {
        foreach (var port in node.ports)
        {
            if (port.dir != direction || port.peer == null) continue;
            var peer = port.peer.owner;
            if (IsLinearPipe(peer, mask)) return peer;
        }
        return null;
    }

    private void EnsurePipeVisualRuns()
    {
        if (!pipeRunsDirty) return;
        ClearPipeVisualRuns();
        pipeRunsDirty = false;

        var visited = new HashSet<WaterNode>();
        foreach (var node in waterNodes.Values)
        {
            if (node.pipe == null || node.pipe.Shape != PipeShape.Linear || visited.Contains(node))
                continue;
            int mask = node.pipe.PortMask;
            if (mask != 10 && mask != 5) continue;
            var direction = mask == 10 ? Vector3Int.right : Vector3Int.up;
            var first = node;
            WaterNode previous;
            // The direction is monotonic on the grid; this also avoids crossing a bend/valve/tank.
            while ((previous = FindLinearPeer(first, -direction, mask)) != null &&
                   !visited.Contains(previous))
                first = previous;

            var run = new PipeVisualRun();
            var current = first;
            while (current != null && visited.Add(current))
            {
                run.nodes.Add(current);
                current = FindLinearPeer(current, direction, mask);
            }

            if (run.nodes.Count > 1 && CreatePipeVisualRun(run, mask == 10))
                pipeVisualRuns.Add(run);
        }
    }

    private bool CreatePipeVisualRun(PipeVisualRun run, bool horizontal)
    {
        var first = run.nodes[0].pipe;
        var last = run.nodes[run.nodes.Count - 1].pipe;
        var source = first.BaseRenderer;
        var sprite = first.LinearArtwork;
        if (source == null || sprite == null || sprite.border.x <= 0f || sprite.border.z <= 0f)
            return false;

        var root = new GameObject("Connected Straight Pipe");
        root.layer = source.gameObject.layer;
        Quaternion rotation = horizontal ? Quaternion.identity : Quaternion.Euler(0, 0, 90);
        root.transform.SetPositionAndRotation((first.transform.position + last.transform.position) * 0.5f, rotation);
        root.transform.SetParent(buildingParent != null ? buildingParent : transform, true);
        run.root = root;

        float length = Vector3.Distance(first.transform.position, last.transform.position) + sprite.bounds.size.x;
        var renderer = root.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.drawMode = SpriteDrawMode.Sliced;
        renderer.size = new Vector2(length, sprite.bounds.size.y);
        renderer.sharedMaterial = source.sharedMaterial;
        renderer.sortingLayerID = source.sortingLayerID;
        renderer.sortingOrder = source.sortingOrder;
        renderer.color = source.color;

        // The source tile has a 4×4 dark meter in its center. The 9-slice stretches
        // that area, so cover the strip with the original pipe body gray and restore
        // one fixed-size meter at the exact center of the whole run.
        PipeBuilding.SolidSprite(root.transform, source, "Continuous Body",
            Mathf.Max(0f, length - 2f / 16f), 4f / 16f, new Color32(80, 80, 80, 255), 1);
        PipeBuilding.SolidSprite(root.transform, source, "Fluid Type Frame",
            4f / 16f, 4f / 16f, PipeBuilding.MarkerFrameColor, 3);
        run.typeMarker = PipeBuilding.SolidSprite(root.transform, source, "Fluid Type Color",
            2f / 16f, 2f / 16f, PipeBuilding.FluidTypeColor, 4);
        run.typeMarker.enabled = false;

        for (int i = 0; i < run.nodes.Count; i++)
            run.nodes[i].pipe.SetMergedVisual(true, i > 0, i < run.nodes.Count - 1, rotation);
        return true;
    }

    private void RefreshPipeRunMarkers(bool visible)
    {
        foreach (var run in pipeVisualRuns)
        {
            if (run.typeMarker == null) continue;
            bool containsFluid = false;
            if (visible)
                foreach (var node in run.nodes)
                    if (node.packets.Count > 0 || RecentlyFlowed(node))
                    {
                        containsFluid = true;
                        break;
                    }
            bool enabled = visible && containsFluid;
            if (run.typeMarker.enabled != enabled) run.typeMarker.enabled = enabled;
        }
    }

    private void ClearPipeVisualRuns()
    {
        foreach (var run in pipeVisualRuns)
        {
            foreach (var node in run.nodes)
                if (node.pipe != null) node.pipe.SetMergedVisual(false);
            if (run.root != null)
            {
                run.root.SetActive(false);
                Destroy(run.root);
            }
        }
        pipeVisualRuns.Clear();
        pipeRunsDirty = true;
    }
}
