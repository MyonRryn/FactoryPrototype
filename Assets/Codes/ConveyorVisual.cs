using UnityEngine;

public class ConveyorVisual : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Transform visualRoot;

    [Header("Visual Sets")]
    [SerializeField] private ConveyorVisualSet[] visualSets;

    [Header("Animation")]
    [SerializeField] private float frameInterval = 0.15f;

    [Header("Base Direction")]
    [SerializeField] private Direction spriteBaseDirection = Direction.Right;

    private Sprite[] currentFrames;
    private int currentFrameIndex;
    private float timer;

    public ConveyorVisualKind CurrentKind { get; private set; }

    private void Awake()
    {
        AutoAssignReferences();
    }

    private void Update()
    {
        if (spriteRenderer == null)
            return;

        if (currentFrames == null || currentFrames.Length == 0)
            return;

        timer += Time.deltaTime;

        if (timer >= frameInterval)
        {
            timer -= frameInterval;
            currentFrameIndex = (currentFrameIndex + 1) % currentFrames.Length;
            spriteRenderer.sprite = currentFrames[currentFrameIndex];
        }
    }

    public void SetVisual(ConveyorVisualKind kind)
    {
        AutoAssignReferences();

        CurrentKind = kind;
        currentFrames = FindFrames(kind);

        currentFrameIndex = 0;
        timer = 0f;

        if (currentFrames != null && currentFrames.Length > 0 && spriteRenderer != null)
        {
            spriteRenderer.sprite = currentFrames[0];
        }
    }

    public void SetDirection(Direction direction)
    {
        AutoAssignReferences();

        if (visualRoot == null)
            return;

        float rotationZ = GetRotationZ(spriteBaseDirection, direction);
        visualRoot.localRotation = Quaternion.Euler(0f, 0f, rotationZ);
    }

    private void AutoAssignReferences()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (visualRoot == null)
        {
            if (spriteRenderer != null)
                visualRoot = spriteRenderer.transform;
            else
                visualRoot = transform;
        }
    }

    private Sprite[] FindFrames(ConveyorVisualKind kind)
    {
        if (visualSets == null)
            return null;

        for (int i = 0; i < visualSets.Length; i++)
        {
            if (visualSets[i].kind == kind)
                return visualSets[i].frames;
        }

        return null;
    }

    private float GetRotationZ(Direction from, Direction to)
    {
        int fromIndex = DirectionToIndex(from);
        int toIndex = DirectionToIndex(to);

        int diff = toIndex - fromIndex;

        return -90f * diff;
    }

    private int DirectionToIndex(Direction direction)
    {
        switch (direction)
        {
            case Direction.Up:
                return 0;

            case Direction.Right:
                return 1;

            case Direction.Down:
                return 2;

            case Direction.Left:
                return 3;

            default:
                return 1;
        }
    }
}