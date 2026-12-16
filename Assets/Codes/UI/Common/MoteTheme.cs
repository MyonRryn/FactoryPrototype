using TMPro;
using UnityEngine;

[CreateAssetMenu(menuName = "MOTE/UI Theme")]
public sealed class MoteTheme : ScriptableObject
{
    public Color background = new Color32(37, 41, 48, 255);
    public Color panel = new Color32(52, 58, 67, 255);
    public Color slot = new Color32(28, 32, 38, 255);
    public Color border = new Color32(80, 88, 100, 255);
    public Color accent = new Color32(242, 184, 75, 255);
    public Color success = new Color32(130, 200, 120, 255);
    public Color danger = new Color32(227, 107, 98, 255);
    public Color ink = new Color32(232, 230, 223, 255);
    public Color muted = new Color32(157, 165, 175, 255);
    public Color shadow = new Color32(23, 25, 29, 255);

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
            if (part && part.isActiveAndEnabled) part.SetVerticesDirty();
        foreach (var label in Resources.FindObjectsOfTypeAll<MoteLabel>())
            if (label && label.isActiveAndEnabled && label.gameObject.scene.IsValid()) label.Apply();
    }
#endif
}
