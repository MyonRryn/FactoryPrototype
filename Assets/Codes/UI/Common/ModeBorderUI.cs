using UnityEngine;
using UnityEngine.UI;

public class ModeBorderUI : MonoBehaviour
{
    [SerializeField] private Image borderImage;

    [Header("Colors")]
    [SerializeField] private Color noneColor =
        new Color(1f, 1f, 1f, 0f);

    [SerializeField] private Color buildColor =
        new Color(0.3f, 0.7f, 1f, 0.35f);

    [SerializeField] private Color dismantleColor =
        new Color(1f, 0.75f, 0.25f, 0.35f);

    [SerializeField] private Color powerColor =
        new Color(0.1f, 0.55f, 1f, 0.25f);


    [SerializeField] private Color fluidColor =
        new Color32(32, 217, 194, 76);

    public enum Mode
    {
        None,
        Build,
        Dismantle,
        Power,
        Fluid
    }


    public Mode CurrentMode
    {
        get;
        private set;
    } = Mode.None;


    private void Awake()
    {
        EnsureBorderImage();
        SetMode(Mode.None);
    }


    private void OnValidate()
    {
        EnsureBorderImage();
    }


    public void SetMode(Mode mode)
    {
        CurrentMode = mode;

        EnsureBorderImage();

        if (borderImage == null)
        {
            Debug.LogWarning(
                "[ModeBorderUI] Border Image를 찾지 못했어.",
                this
            );

            return;
        }


        // 참조된 Image가 꺼져 있었다면 다시 켜.
        if (!borderImage.gameObject.activeSelf)
        {
            borderImage.gameObject.SetActive(true);
        }

        if (!borderImage.enabled)
        {
            borderImage.enabled = true;
        }


        // 화면 전체를 덮는 장식용 UI이므로
        // 마우스 클릭을 막지 않게 유지.
        borderImage.raycastTarget = false;


        switch (mode)
        {
            case Mode.Build:
                borderImage.color =
                    buildColor;
                break;

            case Mode.Dismantle:
                borderImage.color =
                    dismantleColor;
                break;

            case Mode.Power:
                borderImage.color =
                    powerColor;
                break;

            case Mode.Fluid:
                borderImage.color =
                    fluidColor;
                break;

            default:
                borderImage.color =
                    noneColor;
                break;
        }
    }


    private void EnsureBorderImage()
    {
        if (borderImage != null)
            return;


        // ModeBorderUI와 Image가 같은 오브젝트인 경우.
        borderImage =
            GetComponent<Image>();

        if (borderImage != null)
            return;


        // 자식 오브젝트에 기존 Fade/Border Image가 있는 경우.
        borderImage =
            GetComponentInChildren<Image>(
                true
            );
    }
}

