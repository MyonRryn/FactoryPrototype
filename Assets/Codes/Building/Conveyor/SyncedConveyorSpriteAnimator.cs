using UnityEngine;

public class SyncedConveyorSpriteAnimator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Animation Frames")]
    [SerializeField] private Sprite[] frames;

    [Header("Setting")]
    [SerializeField] private float framesPerSecond = 8f;

    private void Awake()
    {
        AutoAssignReferences();
    }

    private void LateUpdate()
    {
        UpdateSpriteByGlobalTime();
    }

    public void SetFrames(Sprite[] newFrames)
    {
        frames = newFrames;
        UpdateSpriteByGlobalTime();
    }

    private void UpdateSpriteByGlobalTime()
    {
        if (spriteRenderer == null)
        {
            return;
        }

        if (frames == null || frames.Length == 0)
        {
            return;
        }

        float safeFps = Mathf.Max(0.01f, framesPerSecond);
        int frameIndex = Mathf.FloorToInt(Time.time * safeFps) % frames.Length;

        if (spriteRenderer.sprite != frames[frameIndex]) spriteRenderer.sprite = frames[frameIndex];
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
    }
#endif
}