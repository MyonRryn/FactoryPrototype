using UnityEngine;

/// <summary>
/// 임시 채굴기 전용 4프레임 스프라이트 애니메이터야.
///
/// - Animator / AnimationClip을 사용하지 않아.
/// - Inspector에 4장의 Sprite만 순서대로 넣으면 자동 재생해.
/// - 임시 채굴기가 실제로 채굴 가능한 동안에만 재생해.
/// - 저장공간이 가득 차거나 생산 아이템이 없으면 첫 프레임에서 멈춰.
/// </summary>
public class TemporaryMinerFrameAnimator : MonoBehaviour
{
    private const int RequiredFrameCount = 4;

    [Header("References")]
    [SerializeField] private MinerBuilding minerBuilding;
    [SerializeField] private SpriteRenderer targetRenderer;

    [Header("Frames")]
    [Tooltip("0 → 1 → 2 → 3 순서로 반복해. 정확히 4장을 넣어.")]
    [SerializeField] private Sprite[] frames = new Sprite[RequiredFrameCount];

    [Header("Playback")]
    [Tooltip("한 프레임을 유지하는 시간이야. 0.12면 약 8.3 FPS야.")]
    [SerializeField, Min(0.01f)] private float secondsPerFrame = 0.12f;

    [Tooltip("켜두면 실제 채굴 중일 때만 애니메이션이 돌아가.")]
    [SerializeField] private bool animateOnlyWhileMining = true;

    [Tooltip("채굴이 멈추면 0번 프레임으로 돌아가.")]
    [SerializeField] private bool resetToFirstFrameWhenStopped = true;

    private int currentFrameIndex;
    private float frameTimer;

    private void Awake()
    {
        ResolveReferences();
        ResetAnimation();
    }

    private void OnEnable()
    {
        ResolveReferences();
        ResetAnimation();
    }

    private void Update()
    {
        if (!HasValidFrames())
        {
            return;
        }

        if (!ShouldAnimate())
        {
            frameTimer = 0f;

            if (resetToFirstFrameWhenStopped && currentFrameIndex != 0)
            {
                currentFrameIndex = 0;
                ApplyCurrentFrame();
            }

            return;
        }

        frameTimer += Time.deltaTime;

        while (frameTimer >= secondsPerFrame)
        {
            frameTimer -= secondsPerFrame;

            currentFrameIndex++;
            if (currentFrameIndex >= RequiredFrameCount)
            {
                currentFrameIndex = 0;
            }

            ApplyCurrentFrame();
        }
    }

    private bool ShouldAnimate()
    {
        if (!animateOnlyWhileMining)
        {
            return true;
        }

        if (minerBuilding == null)
        {
            return false;
        }

        // BuildingPlacer의 고스트는 MinerBuilding을 비활성화하므로
        // 고스트 상태에서는 애니메이션도 자동으로 멈춰.
        if (!minerBuilding.isActiveAndEnabled)
        {
            return false;
        }

        // 이 컴포넌트는 임시 채굴기 전용이야.
        if (!minerBuilding.IsTemporary)
        {
            return false;
        }

        // 아직 광맥 정보가 주입되지 않았다면 채굴 중이 아니야.
        if (minerBuilding.ProducedItem == null)
        {
            return false;
        }

        // 내부 저장소가 가득 차면 실제 생산도 멈추므로 애니메이션도 멈춰.
        return minerBuilding.StoredAmount < minerBuilding.MaxStorageAmount;
    }

    private void ResolveReferences()
    {
        if (minerBuilding == null)
        {
            minerBuilding = GetComponent<MinerBuilding>();
        }

        if (minerBuilding == null)
        {
            minerBuilding = GetComponentInParent<MinerBuilding>();
        }

        if (targetRenderer == null)
        {
            targetRenderer = GetComponent<SpriteRenderer>();
        }

        if (targetRenderer == null)
        {
            targetRenderer = GetComponentInChildren<SpriteRenderer>(true);
        }
    }

    private bool HasValidFrames()
    {
        if (targetRenderer == null || frames == null || frames.Length != RequiredFrameCount)
        {
            return false;
        }

        for (int i = 0; i < RequiredFrameCount; i++)
        {
            if (frames[i] == null)
            {
                return false;
            }
        }

        return true;
    }

    private void ApplyCurrentFrame()
    {
        if (!HasValidFrames())
        {
            return;
        }

        targetRenderer.sprite = frames[currentFrameIndex];
    }

    private void ResetAnimation()
    {
        frameTimer = 0f;
        currentFrameIndex = 0;

        if (HasValidFrames())
        {
            ApplyCurrentFrame();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        secondsPerFrame = Mathf.Max(0.01f, secondsPerFrame);
        ResolveReferences();

        if (frames != null && frames.Length == RequiredFrameCount && targetRenderer != null)
        {
            bool firstFrameExists = frames[0] != null;

            if (firstFrameExists && !Application.isPlaying)
            {
                targetRenderer.sprite = frames[0];
            }
        }
    }
#endif
}
