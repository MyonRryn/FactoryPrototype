using TMPro;
using UnityEngine;

/// <summary>
/// 화면 한쪽에 현재 상황에 맞는 조작 안내를 표시해.
/// 실제 문구는 전부 Inspector에서 직접 입력할 수 있어.
/// </summary>
public class KeyGuideUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TMP_Text guideText;
    [SerializeField] private ModeBorderUI modeBorderUI;
    [SerializeField] private PlayerInteractionController interactionController;

    [Header("Visibility")]
    [Tooltip("인벤토리·작업대처럼 Modal UI가 열리면 키 안내를 숨겨.")]
    [SerializeField] private bool hideWhenModalOpen = true;

    [Tooltip("공통 문구와 상황별 문구 사이에 넣을 문자열이야. 기본값은 줄바꿈이야.")]
    [SerializeField] private string sectionSeparator = "\n";

    [Header("Guide Text - Common")]
    [Tooltip("상황과 관계없이 항상 위에 표시할 문구야. 비워두면 표시하지 않아.")]
    [TextArea(2, 8)]
    [SerializeField] private string commonText = "";

    [Header("Guide Text - Context")]
    [Tooltip("특별한 상황이 없을 때 표시할 문구야.")]
    [TextArea(2, 8)]
    [SerializeField] private string defaultText = "";

    [Tooltip("건물 설치 모드일 때 표시할 문구야.")]
    [TextArea(2, 8)]
    [SerializeField] private string buildModeText = "";

    [Tooltip("해체 모드일 때 표시할 문구야.")]
    [TextArea(2, 8)]
    [SerializeField] private string dismantleModeText = "";

    [Tooltip("전선 연결 모드일 때 표시할 문구야.")]
    [TextArea(2, 8)]
    [SerializeField] private string powerModeText =
        "좌클릭 : 연결 대상 선택\n우클릭 / ESC : 취소";

    [Tooltip("작업대·상자·생산 건물처럼 상호작용 가능한 오브젝트가 선택됐을 때 표시할 문구야.")]
    [TextArea(2, 8)]
    [SerializeField] private string objectInteractionText = "";

    [Tooltip("채굴 가능한 광물이 선택됐을 때 표시할 문구야.")]
    [TextArea(2, 8)]
    [SerializeField] private string miningText = "";

    [TextArea(2, 8)]
    [SerializeField] private string fluidModeText =
        "[P / ESC / 우클릭] 유체 모드 종료\n[E] 설비 정보\n회색: 비어 있음 / 파란색: 물";

    [SerializeField] private string fluidModeEntryText = "[P] 유체 모드";

    private string lastRenderedText;
    private bool lastVisible;

    private void Awake()
    {
        if (guideText == null)
        {
            guideText = GetComponent<TMP_Text>();
        }

        if (modeBorderUI == null)
        {
            modeBorderUI = FindFirstObjectByType<ModeBorderUI>();
        }

        if (interactionController == null)
        {
            interactionController = FindFirstObjectByType<PlayerInteractionController>();
        }

        Refresh(force: true);
    }

    private void LateUpdate()
    {
        Refresh(force: false);
    }

    public void Refresh(bool force = false)
    {
        if (guideText == null)
        {
            return;
        }

        bool visible = !(hideWhenModalOpen && GameUIState.IsModalOpen);
        string contextText = visible ? GetContextText() : string.Empty;
        string renderedText = visible ? Combine(commonText, contextText) : string.Empty;
        if (visible && WorldLayerController.IsReady)
        {
            if (WorldLayerController.IsSurface)
            {
                renderedText = modeBorderUI != null && modeBorderUI.CurrentMode == ModeBorderUI.Mode.Build
                    ? "[좌클릭] 설치" + sectionSeparator + "[ESC / 우클릭] 취소"
                    : "[E] 채집 / 이동" + sectionSeparator + "[E 길게] 나무" +
                      sectionSeparator + "[Q] 건축" + sectionSeparator + "[I] 인벤토리";
            }
        }
        bool shouldShowText = visible && !string.IsNullOrWhiteSpace(renderedText);

        if (force || lastVisible != shouldShowText)
        {
            guideText.enabled = shouldShowText;
            lastVisible = shouldShowText;
        }

        if (force || lastRenderedText != renderedText)
        {
            guideText.text = renderedText;
            lastRenderedText = renderedText;
        }
    }

    private string GetContextText()
    {
        // 설치/해체 모드가 상호작용 안내보다 우선해.
        if (modeBorderUI != null)
        {
            switch (modeBorderUI.CurrentMode)
            {
                case ModeBorderUI.Mode.Build:
                    return buildModeText;

                case ModeBorderUI.Mode.Dismantle:
                    return dismantleModeText;

                case ModeBorderUI.Mode.Power:
                    return powerModeText;

                case ModeBorderUI.Mode.Fluid:
                    return fluidModeText;
            }
        }

        if (interactionController != null)
        {
            switch (interactionController.CurrentGuideTarget)
            {
                case PlayerInteractionController.GuideTargetType.Mining:
                    return Combine(miningText, fluidModeEntryText);

                case PlayerInteractionController.GuideTargetType.Object:
                    return Combine(objectInteractionText, fluidModeEntryText);
            }
        }

        return Combine(defaultText, fluidModeEntryText);
    }

    private string Combine(string first, string second)
    {
        bool hasFirst = !string.IsNullOrWhiteSpace(first);
        bool hasSecond = !string.IsNullOrWhiteSpace(second);

        if (hasFirst && hasSecond)
        {
            return first.TrimEnd() + sectionSeparator + second.TrimStart();
        }

        if (hasFirst)
        {
            return first;
        }

        if (hasSecond)
        {
            return second;
        }

        return string.Empty;
    }
}





