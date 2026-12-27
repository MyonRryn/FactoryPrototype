using System;
using System.Collections.Generic;
using UnityEngine;

public enum PipeShape
{
    Linear,
    Bend,
    Tline,
    Cross
}

[RequireComponent(typeof(SpriteRenderer))]
public class PipeBuilding : MonoBehaviour
{
    [SerializeField] private Sprite linear;
    [SerializeField] private Sprite bend;
    [SerializeField] private Sprite tee;
    [SerializeField] private Sprite cross;

    [Header("Fluid Visualization")]
    [SerializeField] private Sprite linearInside;
    [SerializeField] private Sprite bendInside;
    [SerializeField] private Sprite teeInside;
    [SerializeField] private Sprite crossInside;

    private SpriteRenderer fluidOverlay;
    private SpriteRenderer baseRenderer;
    private SpriteRenderer markerFrame, markerFill, mergedHover;
    private bool mergedVisual;
    private float mergedInteriorScale = 1f;
    private Vector3 mergedInteriorPosition;
    private Quaternion mergedInteriorRotation = Quaternion.identity;
    private static Sprite pixelSprite;

    public SpriteRenderer BaseRenderer
    {
        get
        {
            if (baseRenderer == null) baseRenderer = GetComponent<SpriteRenderer>();
            return baseRenderer;
        }
    }
    public Sprite LinearArtwork => linear;
    public bool HasMergedVisual => mergedVisual;

    // One world pixel at the same 16 PPU as the building artwork.
    private static Sprite PixelSprite
    {
        get
        {
            if (pixelSprite == null)
            {
                pixelSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1),
                    new Vector2(0.5f, 0.5f), 16f, 0, SpriteMeshType.FullRect);
                pixelSprite.name = "Runtime Pipe Pixel";
            }
            return pixelSprite;
        }
    }

    internal static SpriteRenderer SolidSprite(Transform parent, SpriteRenderer source,
        string name, float width, float height, Color color, int orderOffset)
    {
        var obj = new GameObject(name);
        obj.layer = source.gameObject.layer;
        obj.transform.SetParent(parent, false);
        obj.transform.localScale = new Vector3(width * 16f, height * 16f, 1f);
        var renderer = obj.AddComponent<SpriteRenderer>();
        renderer.sprite = PixelSprite;
        renderer.sharedMaterial = source.sharedMaterial;
        renderer.sortingLayerID = source.sortingLayerID;
        renderer.sortingOrder = source.sortingOrder + orderOffset;
        renderer.color = color;
        return renderer;
    }

    internal static readonly Color MarkerFrameColor = new Color32(53, 53, 53, 255);
    internal static Color FluidTypeColor => WaterColor; // 0.3 transports water only.

    private static readonly Color EmptyColor = new Color32(42, 51, 59, 255);
    private static readonly Color WaterColor = new Color32(70, 143, 201, 255);
    private static readonly Color FullColor = new Color32(133, 197, 240, 255);

    // PortMask describes the player-selected openings; ConnectionMask only
    // describes real links to compatible neighbors.
    public PipeShape Shape { get; private set; } = PipeShape.Linear;
    public int PortMask { get; private set; } = 10;
    public int ConnectionMask { get; private set; }

    public void ApplyShape(PipeShape shape, int rotationIndex)
    {
        Shape = shape;
        PortMask = PipeTopology.GetPortMask(shape, rotationIndex);
        ConnectionMask &= PortMask;
        Sprite sprite = linear;
        switch (shape)
        {
            case PipeShape.Bend: sprite = bend; break;
            case PipeShape.Tline: sprite = tee; break;
            case PipeShape.Cross: sprite = cross; break;
        }

        // Never overwrite an existing visible sprite with null during a reimport.
        var renderer = GetComponent<SpriteRenderer>();
        if (renderer != null && (sprite != null || linear != null))
            renderer.sprite = sprite != null ? sprite : linear;
        transform.rotation = Quaternion.Euler(0, 0, PipeTopology.NormalizeRotation(rotationIndex) * 90f);

        // The child shares the pipe transform, so bends and branches stay aligned.
        if (fluidOverlay != null)
            fluidOverlay.sprite = GetInsideSprite();
    }

    private Sprite GetInsideSprite()
    {
        switch (Shape)
        {
            case PipeShape.Bend: return bendInside;
            case PipeShape.Tline: return teeInside;
            case PipeShape.Cross: return crossInside;
            default: return linearInside;
        }
    }

    // The topology remains tile based. Only the redundant base sprite is hidden.
    internal void SetMergedVisual(bool merged, bool joinNegative = false, bool joinPositive = false,
        Quaternion runRotation = default)
    {
        mergedVisual = merged;
        if (BaseRenderer != null) BaseRenderer.forceRenderingOff = merged;

        // The linear mask has a one-pixel transparent cap on each end.
        // Expand only at internal seams, retaining both outer caps.
        float left = joinNegative ? -0.5f : -7f / 16f;
        float right = joinPositive ? 0.5f : 7f / 16f;
        mergedInteriorScale = merged ? (right - left) / (14f / 16f) : 1f;
        mergedInteriorRotation = merged ? Quaternion.Inverse(transform.rotation) * runRotation : Quaternion.identity;
        mergedInteriorPosition = merged
            ? mergedInteriorRotation * new Vector3((left + right) * 0.5f, 0f, 0f)
            : Vector3.zero;
        UpdateOverlayTransform();
        if (merged)
        {
            if (markerFrame != null) markerFrame.enabled = false;
            if (markerFill != null) markerFill.enabled = false;
        }
        else
        {
            SetMergedDismantleHighlight(false, Color.clear);
        }
    }

    private void UpdateOverlayTransform()
    {
        if (fluidOverlay == null || BaseRenderer == null) return;
        fluidOverlay.transform.localPosition = mergedInteriorPosition;
        fluidOverlay.transform.localRotation = mergedInteriorRotation;
        fluidOverlay.transform.localScale = new Vector3(mergedInteriorScale, 1f, 1f);
        fluidOverlay.sortingOrder = BaseRenderer.sortingOrder + (mergedVisual ? 2 : 1);
    }

    internal void SetMergedDismantleHighlight(bool visible, Color tint)
    {
        if (!visible || !mergedVisual)
        {
            if (mergedHover != null) mergedHover.enabled = false;
            return;
        }
        if (mergedHover == null)
            mergedHover = SolidSprite(transform, BaseRenderer, "Merged Pipe Selection",
                1f, 10f / 16f, tint, 5);
        tint.a = 0.65f;
        mergedHover.color = tint;
        mergedHover.enabled = true;
    }

    private void SetTypeMarker(bool visible, bool containsFluid)
    {
        if (!visible || mergedVisual || BaseRenderer == null)
        {
            if (markerFrame != null) markerFrame.enabled = false;
            if (markerFill != null) markerFill.enabled = false;
            return;
        }
        if (markerFrame == null)
            markerFrame = SolidSprite(transform, BaseRenderer, "Fluid Type Frame",
                4f / 16f, 4f / 16f, MarkerFrameColor, 3);
        if (markerFill == null)
            markerFill = SolidSprite(transform, BaseRenderer, "Fluid Type Color",
                2f / 16f, 2f / 16f, FluidTypeColor, 4);
        if (!markerFrame.enabled) markerFrame.enabled = true;
        if (markerFill.color != FluidTypeColor) markerFill.color = FluidTypeColor;
        if (markerFill.enabled != containsFluid) markerFill.enabled = containsFluid;
    }

    public void SetFluidVisualization(bool visible, float fill, bool recentlyFlowed)
    {
        if (!visible)
        {
            if (fluidOverlay != null) fluidOverlay.enabled = false;
            SetTypeMarker(false, false);
            return;
        }

        var inside = GetInsideSprite();
        if (baseRenderer == null) baseRenderer = GetComponent<SpriteRenderer>();
        if (inside == null || baseRenderer == null || baseRenderer.sprite == null)
        {
            if (fluidOverlay != null) fluidOverlay.enabled = false;
            SetTypeMarker(false, false);
            return;
        }

        if (fluidOverlay == null)
        {
            var overlay = new GameObject("Fluid Interior");
            overlay.layer = gameObject.layer;
            overlay.transform.SetParent(transform, false);
            fluidOverlay = overlay.AddComponent<SpriteRenderer>();
            fluidOverlay.sharedMaterial = baseRenderer.sharedMaterial;
            UpdateOverlayTransform();
        }

        if (fluidOverlay.sprite != inside) fluidOverlay.sprite = inside;
        if (fluidOverlay.sortingLayerID != baseRenderer.sortingLayerID)
            fluidOverlay.sortingLayerID = baseRenderer.sortingLayerID;
        int overlayOrder = baseRenderer.sortingOrder + (mergedVisual ? 2 : 1);
        if (fluidOverlay.sortingOrder != overlayOrder)
            fluidOverlay.sortingOrder = overlayOrder;
        if (fluidOverlay.flipX != baseRenderer.flipX) fluidOverlay.flipX = baseRenderer.flipX;
        if (fluidOverlay.flipY != baseRenderer.flipY) fluidOverlay.flipY = baseRenderer.flipY;
        Color color = fill > 0f
            ? Color.Lerp(WaterColor, FullColor, Mathf.Clamp01((fill - 0.5f) * 2f))
            : recentlyFlowed ? WaterColor : EmptyColor;
        if (fluidOverlay.color != color) fluidOverlay.color = color;
        if (fluidOverlay.enabled != baseRenderer.enabled) fluidOverlay.enabled = baseRenderer.enabled;
        SetTypeMarker(baseRenderer.enabled, fill > 0f || recentlyFlowed);
    }

    public void SetConnections(int mask)
    {
        ConnectionMask = mask & PortMask;
    }
}

public static class PipeTopology
{
    // Mask: up=1, right=2, down=4, left=8.
    public static readonly Vector3Int[] Directions =
    {
        Vector3Int.up, Vector3Int.right, Vector3Int.down, Vector3Int.left
    };

    public static int NormalizeRotation(int turns) => ((turns % 4) + 4) % 4;

    public static int GetPortMask(PipeShape shape, int rotationIndex)
    {
        int mask;
        switch (shape)
        {
            case PipeShape.Bend: mask = 12; break; // left + down
            case PipeShape.Tline: mask = 14; break; // left + right + down
            case PipeShape.Cross: mask = 15; break;
            default: mask = 10; break; // left + right
        }

        for (int turns = NormalizeRotation(rotationIndex); turns > 0; turns--)
            mask = ((mask >> 1) | (mask << 3)) & 15;

        return mask;
    }

    // Every legal two-, three- or four-way mask maps to an existing sprite and rotation.
    public static bool TryGetShapeForMask(int mask, out PipeShape shape, out int rotation)
    {
        for (int type = 0; type < 4; type++)
            for (int turns = 0; turns < 4; turns++)
                if (GetPortMask((PipeShape)type, turns) == mask)
                {
                    shape = (PipeShape)type;
                    rotation = turns;
                    return true;
                }
        shape = PipeShape.Linear;
        rotation = 0;
        return false;
    }

    public static int GetConnectionMask(Vector3Int cell, int ports, Func<Vector3Int, int> getPorts)
    {
        int mask = 0;
        for (int i = 0; i < Directions.Length; i++)
        {
            if ((ports & (1 << i)) == 0) continue;
            int opposite = 1 << ((i + 2) % 4);
            if ((getPorts(cell + Directions[i]) & opposite) != 0)
                mask |= 1 << i;
        }
        return mask;
    }

    public static int CountConnections(int mask)
    {
        int count = 0;
        for (int i = 0; i < 4; i++)
            if ((mask & (1 << i)) != 0) count++;
        return count;
    }

    // A cycle is only possible via mutually connected openings. Adjacent but
    // disconnected pipes (such as parallel lines) do not form graph edges.
    public static bool WouldCreateCycle(Vector3Int cell, int candidatePorts, Func<Vector3Int, int> getPorts)
    {
        int candidateConnections = GetConnectionMask(cell, candidatePorts, getPorts);
        if (CountConnections(candidateConnections) < 2) return false;

        var visited = new HashSet<Vector3Int>();
        var queue = new Queue<Vector3Int>();

        for (int i = 0; i < Directions.Length; i++)
        {
            if ((candidateConnections & (1 << i)) == 0) continue;
            Vector3Int start = cell + Directions[i];
            if (!visited.Add(start)) return true;
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                Vector3Int current = queue.Dequeue();
                int connected = GetConnectionMask(current, getPorts(current), getPorts);
                for (int j = 0; j < Directions.Length; j++)
                {
                    if ((connected & (1 << j)) == 0) continue;
                    Vector3Int next = current + Directions[j];
                    if (next != cell && visited.Add(next))
                        queue.Enqueue(next);
                }
            }
        }

        return false;
    }
}

