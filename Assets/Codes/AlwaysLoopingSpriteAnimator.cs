using UnityEngine;

/// <summary>
/// 상태와 관계없이 계속 반복되는 스프라이트 애니메이션이야.
/// Time.time을 기준으로 프레임을 고르므로 같은 FPS와 프레임 수를 쓰는
/// 본체와 전면 덮개 애니메이션은 자동으로 동기화돼.
/// </summary>
public class AlwaysLoopingSpriteAnimator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Animation")]
    [SerializeField] private Sprite[] frames;

    [Min(0.01f)]
    [SerializeField] private float framesPerSecond = 8f;

    [Tooltip("같은 애니메이션 안에서 시작 프레임을 어긋나게 할 때 사용해.")]
    [SerializeField] private int frameOffset;

    private void Awake()
    {
        AutoAssignReferences();
        ApplyCurrentFrame();
    }

    private void LateUpdate()
    {
        ApplyCurrentFrame();
    }

    public void SetFrames(Sprite[] newFrames)
    {
        frames = newFrames;
        ApplyCurrentFrame();
    }

    private void ApplyCurrentFrame()
    {
        if (spriteRenderer == null || frames == null || frames.Length == 0)
        {
            return;
        }

        float safeFps = Mathf.Max(0.01f, framesPerSecond);
        int rawIndex = Mathf.FloorToInt(Time.time * safeFps) + frameOffset;
        int frameIndex = rawIndex % frames.Length;

        if (frameIndex < 0)
        {
            frameIndex += frames.Length;
        }

        Sprite frame = frames[frameIndex];

        if (frame != null)
        {
            spriteRenderer.sprite = frame;
        }
    }

    private void AutoAssignReferences()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        AutoAssignReferences();
        framesPerSecond = Mathf.Max(0.01f, framesPerSecond);

        if (!Application.isPlaying)
        {
            ApplyCurrentFrame();
        }
    }
#endif
}
