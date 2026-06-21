using UnityEngine;

public class ConveyorVisual : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform visualRoot;
    [SerializeField] private SyncedConveyorSpriteAnimator syncedAnimator;

    [Header("Animation Frames")]
    [SerializeField] private Sprite[] straightFrames;
    [SerializeField] private Sprite[] cornerLeftFrames;
    [SerializeField] private Sprite[] cornerRightFrames;

    private ConveyorVisualKind visualKind = ConveyorVisualKind.Straight;
    private Direction inputMoveDirection = Direction.Right;
    private Direction outputDirection = Direction.Right;
    private ConveyorTurnDirection turnDirection = ConveyorTurnDirection.None;

    private void Awake()
    {
        AutoAssignReferences();
        Refresh();
    }

    public void SetVisual(ConveyorVisualKind newVisualKind)
    {
        visualKind = newVisualKind;
        Refresh();
    }

    public void SetDirection(Direction newOutputDirection)
    {
        outputDirection = newOutputDirection;
        inputMoveDirection = newOutputDirection;
        turnDirection = ConveyorTurnDirection.None;

        Refresh();
    }

    public void SetPath(
        ConveyorVisualKind newVisualKind,
        Direction newInputMoveDirection,
        Direction newOutputDirection,
        ConveyorTurnDirection newTurnDirection
    )
    {
        visualKind = newVisualKind;
        inputMoveDirection = newInputMoveDirection;
        outputDirection = newOutputDirection;
        turnDirection = newTurnDirection;

        Refresh();
    }

    private void Refresh()
    {
        AutoAssignReferences();

        if (visualRoot == null)
        {
            return;
        }

        if (syncedAnimator == null)
        {
            return;
        }

        if (visualKind == ConveyorVisualKind.Corner)
        {
            ApplyCornerVisual();
        }
        else
        {
            ApplyStraightVisual();
        }
    }

    private void ApplyStraightVisual()
    {
        syncedAnimator.SetFrames(straightFrames);

        // Straight 기준 이미지는 Right 방향이라고 가정
        visualRoot.rotation = Quaternion.Euler(
            0f,
            0f,
            DirectionUtility.ToZRotationFromRight(outputDirection)
        );
    }

    private void ApplyCornerVisual()
    {
        if (turnDirection == ConveyorTurnDirection.Left)
        {
            syncedAnimator.SetFrames(cornerLeftFrames);
        }
        else if (turnDirection == ConveyorTurnDirection.Right)
        {
            syncedAnimator.SetFrames(cornerRightFrames);
        }
        else
        {
            syncedAnimator.SetFrames(straightFrames);
        }

        // Corner 기준 이미지는 inputMoveDirection이 Right라고 가정
        visualRoot.rotation = Quaternion.Euler(
            0f,
            0f,
            DirectionUtility.ToZRotationFromRight(inputMoveDirection)
        );
    }

    private void AutoAssignReferences()
    {
        if (visualRoot == null)
        {
            visualRoot = transform;
        }

        if (syncedAnimator == null)
        {
            syncedAnimator = GetComponent<SyncedConveyorSpriteAnimator>();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        AutoAssignReferences();
        Refresh();
    }
#endif
}