using TMPro;
using UnityEngine;

[CreateAssetMenu(menuName = "MOTE/UI Theme")]
public sealed class MoteTheme : ScriptableObject
{
    public Color background = new Color32(38, 42, 51, 255);
    public Color panel = new Color32(80, 88, 102, 255);
    public Color slot = new Color32(53, 59, 70, 255);
    public Color border = new Color32(118, 127, 140, 255);
    public Color accent = new Color32(213, 163, 78, 255);
    public Color success = new Color32(120, 184, 90, 255);
    public Color danger = new Color32(198, 92, 80, 255);
    public Color ink = new Color32(229, 226, 217, 255);
    public Color muted = new Color32(157, 165, 175, 255);
    public Color shadow = new Color32(21, 24, 30, 255);

    [Header("Pixel UI sprites")]
    public Sprite windowSprite;
    public Sprite panelSprite;
    public Sprite slotSprite;
    public Sprite hoveredSlotSprite;
    public Sprite selectedSlotSprite;
    public Sprite disabledSlotSprite;
    public Sprite buttonSprite;
    public Sprite buttonPushedSprite;
    public Sprite accentButtonSprite;
    public Sprite accentButtonPushedSprite;
    public Sprite scrollThumbSprite;
    public Sprite fluidGaugeSprite;
    public Sprite valveIndicatorSprite;
    public Sprite waterIconSprite;
    [Tooltip("Running, InputShortage, PowerUnavailable, OutputBlocked, Idle")]
    public Sprite[] machineStatusSprites = new Sprite[5];
    public Color fluid = new Color32(70, 143, 201, 255);
    [Min(1f)] public float spritePixelSize = 1.5f;

    public TMP_FontAsset font;
    [Range(1, 4)] public int stroke = 2;
    [Range(2, 10)] public int marker = 5;
    [Range(12, 36)] public int bodySize = 20;
    [Range(16, 48)] public int titleSize = 28;

    private static MoteTheme shared;
    public static MoteTheme Shared
    {
        get
        {
            if (!shared) shared = Resources.Load<MoteTheme>("MoteTheme");
            return shared;
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += Refresh;
    }

    private void Refresh()
    {
        if (!this) return;
        foreach (var part in Resources.FindObjectsOfTypeAll<MoteSurface>())
            if (part && part.isActiveAndEnabled) part.SetAllDirty();
        foreach (var label in Resources.FindObjectsOfTypeAll<MoteLabel>())
            if (label && label.isActiveAndEnabled && label.gameObject.scene.IsValid()) label.Apply();
    }
#endif
}
