using UnityEngine;

public class DirectionalStaticVisual : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Transform visualRoot;

    [Header("Base Direction")]
    [SerializeField] private Direction spriteBaseDirection = Direction.Right;

    private void Awake()
    {
        AutoAssignReferences();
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

#if UNITY_EDITOR
    private void OnValidate()
    {
        AutoAssignReferences();
    }
#endif
}