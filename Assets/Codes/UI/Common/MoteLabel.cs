using TMPro;
using UnityEngine;

[ExecuteAlways, RequireComponent(typeof(TextMeshProUGUI))]
public sealed class MoteLabel : MonoBehaviour
{
    public enum Role { Body, Title, Hint, Success, Error, Primary, Count }
    public Role role;

    private void OnEnable() => Apply();
#if UNITY_EDITOR
    private void OnValidate() => UnityEditor.EditorApplication.delayCall += Apply;
#endif

    public void Apply()
    {
        if (!this || !isActiveAndEnabled) return;
        var t = MoteTheme.Shared;
        if (!t) return;
        var label = GetComponent<TextMeshProUGUI>();
        if (t.font) label.font = t.font;
        label.fontSize = role == Role.Title ? t.titleSize :
            role == Role.Count ? Mathf.Max(12, t.bodySize - 4) : t.bodySize;
        label.color = role switch
        {
            Role.Hint => t.muted,
            Role.Success => t.success,
            Role.Error => t.danger,
            Role.Primary => t.shadow,
            _ => t.ink
        };
    }
}
