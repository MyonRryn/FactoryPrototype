using UnityEngine;
using UnityEngine.UI;

public class ModeBorderUI : MonoBehaviour
{
    [SerializeField] private Image borderImage;

    [Header("Colors")]
    [SerializeField] private Color noneColor = new Color(1f, 1f, 1f, 0f);
    [SerializeField] private Color buildColor = new Color(0.3f, 0.7f, 1f, 0.35f);
    [SerializeField] private Color dismantleColor = new Color(1f, 0.75f, 0.25f, 0.35f);

    public enum Mode
    {
        None,
        Build,
        Dismantle
    }

    public Mode CurrentMode { get; private set; } = Mode.None;

    private void Awake()
    {
        SetMode(Mode.None);
    }

    public void SetMode(Mode mode)
    {
        CurrentMode = mode;

        if (borderImage == null) return;

        switch (mode)
        {
            case Mode.Build:
                borderImage.color = buildColor;
                break;

            case Mode.Dismantle:
                borderImage.color = dismantleColor;
                break;

            default:
                borderImage.color = noneColor;
                break;
        }
    }
}