using System.Collections.Generic;
using UnityEngine;

public enum MachineStatusKind
{
    Running, InputShortage, PowerUnavailable, OutputBlocked, Idle
}

public readonly struct MachineStatus
{
    public readonly MachineStatusKind Kind;
    public readonly string Reason;

    private MachineStatus(MachineStatusKind kind, string reason)
    {
        Kind = kind;
        Reason = reason;
    }

    public static MachineStatus Running(string reason) => new MachineStatus(MachineStatusKind.Running, reason);
    public static MachineStatus Input(string reason) => new MachineStatus(MachineStatusKind.InputShortage, reason);
    public static MachineStatus Power(string reason) => new MachineStatus(MachineStatusKind.PowerUnavailable, reason);
    public static MachineStatus Output(string reason) => new MachineStatus(MachineStatusKind.OutputBlocked, reason);
    public static MachineStatus Idle(string reason) => new MachineStatus(MachineStatusKind.Idle, reason);

    public static MachineStatus PowerFailure(PowerConsumer consumer)
    {
        PowerNode node = consumer != null ? consumer.PowerNode : null;
        if (node != null && node.Network != null && node.Network.IsTripped)
            return Power("전력망 차단 / 재가동 필요");
        if (node != null && node.ConnectionCount == 0)
            return Power("전선 미연결");
        return Power("전력 부족");
    }
}

// Only machines that actively produce or consume resources provide a status.
public interface IMachineStatusProvider
{
    MachineStatus GetMachineStatus();
}

[DisallowMultipleComponent]
public sealed class MachineStatusIndicator : MonoBehaviour
{
    private const float BadgeSize = 4f / 16f; // half the width and height, one quarter of the area
    private const float GlyphSourceSize = 8f / 16f;
    private const float CornerInset = 1f / 16f;
    private static Sprite plateSprite;
    private static readonly Color PlateColor = new Color32(34, 38, 45, 255);
    private static readonly Color[] Colors =
    {
        new Color32(120, 184, 90, 255), // running
        new Color32(229, 195, 85, 255), // input
        new Color32(207, 90, 90, 255), // power
        new Color32(229, 138, 69, 255), // output
        new Color32(140, 146, 155, 255) // idle
    };
    private MonoBehaviour machine;
    private IMachineStatusProvider provider;
    private MachineStatusTooltip controller;
    private SpriteRenderer plate, glyph;
    private MachineStatus status;
    private bool wasVisible;
    private Sprite[] sprites;

    public MachineStatus CurrentStatus => status;
    public Color StatusColor => Colors[(int)status.Kind];
    public bool IsVisible => plate != null && plate.enabled && plate.gameObject.activeInHierarchy;
    public Vector3 BadgePosition => plate != null ? plate.transform.position : transform.position;

    // Called exclusively for accepted installations, never for building ghosts.
    internal static void AttachTo(BuildingInstance instance, Grid grid, BuildingPlacer placer)
    {
        if (instance == null || placer == null) return;
        var seen = new HashSet<GameObject>();
        MonoBehaviour[] behaviours = instance.GetComponentsInChildren<MonoBehaviour>(true);
        foreach (MonoBehaviour component in behaviours)
        {
            if (!(component is IMachineStatusProvider source)) continue;
            if (component is FluidMachine fluid &&
                fluid.kind != FluidMachine.Kind.Pump && fluid.kind != FluidMachine.Kind.Generator)
                continue;
            // MinerBuilding delegates to MinerOutput when applicable, so the pair has one badge.
            if (component is MinerOutput && component.GetComponentInParent<MinerBuilding>() != null)
                continue;
            if (!seen.Add(component.gameObject) || component.GetComponent<MachineStatusIndicator>() != null)
                continue;

            if (!placer.TryGetComponent<MachineStatusTooltip>(out var tooltip))
                tooltip = placer.gameObject.AddComponent<MachineStatusTooltip>();
            var indicator = component.gameObject.AddComponent<MachineStatusIndicator>();
            indicator.Initialize(component, source, instance, grid, tooltip);
        }
    }

    private void Initialize(MonoBehaviour owner, IMachineStatusProvider source,
        BuildingInstance instance, Grid grid, MachineStatusTooltip tooltip)
    {
        machine = owner;
        provider = source;
        controller = tooltip;
        MoteTheme theme = MoteTheme.Shared;
        sprites = theme != null ? theme.machineStatusSprites : null;

        // Prefer the machine's own layer and render bounds, notably for the Hub's child burner.
        SpriteRenderer top = null;
        Bounds visualBounds = new Bounds(transform.position, Vector3.one);
        bool hasVisual = false;
        foreach (SpriteRenderer renderer in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (renderer.sprite == null) continue;
            if (top == null || renderer.sortingOrder > top.sortingOrder) top = renderer;
            if (!hasVisual) visualBounds = renderer.bounds;
            else visualBounds.Encapsulate(renderer.bounds);
            hasVisual = true;
        }

        Bounds bounds = visualBounds;
        if (instance.gameObject == gameObject && grid != null && instance.OccupiedCells.Count > 0)
        {
            Vector3 first = grid.GetCellCenterWorld(instance.OccupiedCells[0]);
            bounds = new Bounds(first, Vector3.zero);
            foreach (Vector3Int cell in instance.OccupiedCells)
                bounds.Encapsulate(grid.GetCellCenterWorld(cell));
            // The badge aligns with the installed footprint in world space, independent of rotation.
            Vector3 strideX = grid.GetCellCenterWorld(instance.OccupiedCells[0] + Vector3Int.right) - first;
            Vector3 strideY = grid.GetCellCenterWorld(instance.OccupiedCells[0] + Vector3Int.up) - first;
            bounds.Expand(new Vector3(Mathf.Abs(strideX.x) + Mathf.Abs(strideY.x),
                Mathf.Abs(strideX.y) + Mathf.Abs(strideY.y), 0f));
        }

        if (plateSprite == null)
        {
            plateSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1),
                new Vector2(.5f, .5f), 1f / BadgeSize);
            plateSprite.name = "Machine Status Plate";
        }

        var badge = new GameObject("Machine Status");
        badge.layer = gameObject.layer;
        badge.transform.position = new Vector3(
            bounds.max.x - BadgeSize * .5f - CornerInset,
            bounds.max.y - BadgeSize * .5f - CornerInset,
            transform.position.z);
        badge.transform.SetParent(transform, true);
        plate = badge.AddComponent<SpriteRenderer>();
        plate.sprite = plateSprite;
        plate.color = PlateColor;

        var icon = new GameObject("Status Glyph");
        icon.layer = gameObject.layer;
        icon.transform.SetParent(badge.transform, false);
        icon.transform.localScale = Vector3.one * (BadgeSize / GlyphSourceSize);
        glyph = icon.AddComponent<SpriteRenderer>();
        if (top != null)
        {
            plate.sortingLayerID = glyph.sortingLayerID = top.sortingLayerID;
            if (top.sharedMaterial != null)
                plate.sharedMaterial = glyph.sharedMaterial = top.sharedMaterial;
        }
        plate.sortingOrder = (top != null ? top.sortingOrder : 0) + 6;
        glyph.sortingOrder = plate.sortingOrder + 1;
        controller.Register(this);
        Refresh(controller.ShouldShow, true);
    }

    internal void Refresh(bool show, bool sample)
    {
        if (plate == null) return;
        bool visible = show && machine != null && machine.isActiveAndEnabled;
        if (visible && (sample || !wasVisible))
        {
            status = provider.GetMachineStatus();
            int index = (int)status.Kind;
            Sprite sprite = sprites != null && index < sprites.Length ? sprites[index] : null;
            if (glyph.sprite != sprite) glyph.sprite = sprite;
            Color color = StatusColor;
            if (glyph.color != color) glyph.color = color;
            // A missing glyph still has a colored, visible status plate.
            Color plateColor = sprite != null ? PlateColor : color;
            if (plate.color != plateColor) plate.color = plateColor;
        }
        if (visible != wasVisible)
        {
            plate.enabled = glyph.enabled = visible;
            wasVisible = visible;
        }
        else if (!visible && (plate.enabled || glyph.enabled))
        {
            plate.enabled = glyph.enabled = false;
        }
    }

    internal bool Contains(Vector2 world)
    {
        if (!IsVisible) return false;
        Vector3 pos = BadgePosition;
        return Mathf.Abs(world.x - pos.x) <= BadgeSize * .5f &&
               Mathf.Abs(world.y - pos.y) <= BadgeSize * .5f;
    }

    private void OnDestroy()
    {
        if (controller != null) controller.Unregister(this);
    }
}
