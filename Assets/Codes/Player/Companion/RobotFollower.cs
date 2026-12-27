using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public sealed class RobotFollower : MonoBehaviour
{
    public enum RobotState
    {
        FollowingPlayer,
        MovingToDock,
        Docked,
        MovingToRechargeDock,
        Recharging
    }

    [Header("Player")]
    [SerializeField] private Transform player;
    [SerializeField] private string playerTag = "Player";

    [Header("Follow Settings")]
    [Min(0f)]
    [SerializeField] private float moveSpeed = 3f;

    [Tooltip("플레이어와 이 거리 이하가 되면 멈춰")]
    [Min(0f)]
    [SerializeField] private float stopDistance = 1.2f;

    [Tooltip("플레이어와 이 거리 이상이 되면 다시 따라가기 시작해")]
    [Min(0f)]
    [SerializeField] private float resumeDistance = 1.5f;

    [Header("Dock Settings")]
    [Tooltip("허브의 지정 위치로 이동할 때의 속도야")]
    [Min(0f)]
    [SerializeField] private float dockMoveSpeed = 3f;

    [Tooltip("지정 위치에 도착했다고 판정할 거리야")]
    [Min(0.001f)]
    [SerializeField] private float dockArrivalDistance = 0.05f;

    [Header("Visual")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Tooltip("원본 스프라이트가 오른쪽을 바라보고 있는지 설정해")]
    [SerializeField] private bool spriteFacesRight = true;

    private PlayerMovement playerMovement;
    private Rigidbody2D rb;
    private Transform dockPoint;
    private bool followMovementActive;
    private bool remainDockedAfterRecharge;
    private float rechargeRemaining;

    private RobotState currentState = RobotState.FollowingPlayer;

    public event Action OnRechargeStateChanged;

    public RobotState CurrentState => currentState;
    public bool IsDocked =>
        currentState == RobotState.Docked ||
        currentState == RobotState.Recharging;
    public bool IsMovingToRechargeDock =>
        currentState == RobotState.MovingToRechargeDock;
    public bool IsRecharging =>
        currentState == RobotState.MovingToRechargeDock ||
        currentState == RobotState.Recharging;
    public float RechargeRemaining => Mathf.Max(0f, rechargeRemaining);
    public Transform CurrentDockPoint => dockPoint;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }
    }

    private void Start()
    {
        FindPlayerIfNeeded();
    }

    private void Update()
    {
        if (currentState != RobotState.Recharging)
        {
            return;
        }

        rechargeRemaining = Mathf.Max(
            0f,
            rechargeRemaining - Time.deltaTime
        );

        if (rechargeRemaining <= 0f)
        {
            FinishRecharge();
        }
    }

    private void FixedUpdate()
    {
        switch (currentState)
        {
            case RobotState.FollowingPlayer:
                UpdatePlayerFollow();
                break;

            case RobotState.MovingToDock:
                UpdateDockMovement(false);
                break;

            case RobotState.Docked:
                KeepDocked();
                break;

            case RobotState.MovingToRechargeDock:
                UpdateDockMovement(true);
                break;

            case RobotState.Recharging:
                KeepDocked();
                break;
        }
    }

    public void SnapToPlayerIfFollowing()
    {
        if (currentState != RobotState.FollowingPlayer || player == null || rb == null) return;
        bool changedScene = gameObject.scene != player.gameObject.scene;
        if (changedScene)
        {
            StopMoving();
            var world = WorldLayerController.Instance;
            if (world == null || !world.TryTransferActor(gameObject, player.gameObject.scene)) return;
        }
        Vector3 position = player.position + new Vector3(.7f, -.6f, 0);
        position.z = transform.position.z;
        StopMoving();
        rb.position = position;
        transform.position = position;
        if (changedScene) Physics2D.SyncTransforms();
        followMovementActive = false;
    }

    private void UpdatePlayerFollow()
    {
        if (player == null)
        {
            FindPlayerIfNeeded();
            StopMoving();
            return;
        }

        // Same XY does not mean the same world. Following resumes by transferring
        // the real rigidbody into the player's scene.
        if (gameObject.scene != player.gameObject.scene)
        {
            SnapToPlayerIfFollowing();
            return;
        }
        Vector2 robotPosition = rb.position;
        Vector2 playerPosition = player.position;

        Vector2 offset = playerPosition - robotPosition;
        float distance = offset.magnitude;

        UpdateFollowMovementState(distance);

        if (!followMovementActive || distance <= Mathf.Epsilon)
        {
            StopMoving();
            return;
        }

        Vector2 moveDirection = offset / distance;
        if (playerMovement == null || playerMovement.transform != player)
        {
            playerMovement = player.GetComponent<PlayerMovement>();
        }

        // 기존 씬의 속도 3 설정이 남아 있어도 플레이어를 따라잡을 수 있어.
        float followSpeed = playerMovement != null
            ? Mathf.Max(moveSpeed, playerMovement.MoveSpeed * 1.2f)
            : moveSpeed;
        float approachSpeed = Mathf.Max(0f, distance - stopDistance) /
                              Time.fixedDeltaTime;
        rb.linearVelocity = moveDirection * Mathf.Min(followSpeed, approachSpeed);
        UpdateSpriteDirection(moveDirection);
    }

    private void UpdateFollowMovementState(float distance)
    {
        if (followMovementActive)
        {
            if (distance <= stopDistance)
            {
                followMovementActive = false;
            }
        }
        else if (distance >= resumeDistance)
        {
            followMovementActive = true;
        }
    }

    private void UpdateDockMovement(bool isRechargeMovement)
    {
        if (dockPoint == null)
        {
            if (isRechargeMovement)
            {
                StartRechargeCountdown();
            }
            else
            {
                ResumeFollowingPlayer();
            }

            return;
        }

        if (!EnsureDockScene()) return;
        Vector2 robotPosition = rb.position;
        Vector2 destination = dockPoint.position;
        Vector2 offset = destination - robotPosition;
        float distance = offset.magnitude;

        if (distance <= dockArrivalDistance)
        {
            rb.position = destination;
            StopMoving();

            if (isRechargeMovement)
            {
                StartRechargeCountdown();
            }
            else
            {
                currentState = RobotState.Docked;
            }

            return;
        }

        currentState = isRechargeMovement
            ? RobotState.MovingToRechargeDock
            : RobotState.MovingToDock;

        Vector2 moveDirection = offset / distance;
        rb.linearVelocity = moveDirection * dockMoveSpeed;
        UpdateSpriteDirection(moveDirection);
    }

    private void KeepDocked()
    {
        if (dockPoint != null && EnsureDockScene())
        {
            rb.position = dockPoint.position;
        }

        StopMoving();
    }

    // A remote recharge request uses the shared ladder endpoint in the dock's
    // world, then continues ordinary dock movement in that world's physics.
    private bool EnsureDockScene()
    {
        if (dockPoint == null || gameObject.scene == dockPoint.gameObject.scene) return true;
        StopMoving();
        var world = WorldLayerController.Instance;
        if (world == null || !world.TryTransferActor(gameObject, dockPoint.gameObject.scene))
            return false;
        Vector3 entry = dockPoint.position;
        if (world.TryGetWorldEntryPosition(dockPoint.gameObject.scene, out Vector3 ladderEntry))
            entry = ladderEntry;
        entry.z = transform.position.z;
        rb.position = entry;
        transform.position = entry;
        Physics2D.SyncTransforms();
        return true;
    }

    /// <summary>
    /// 허브나 다른 시설의 지정 위치로 이동시켜.
    /// 재충전 중이면 충전이 끝난 뒤에도 이 위치에 남도록 예약해.
    /// </summary>
    public void DockAt(Transform newDockPoint)
    {
        if (newDockPoint == null)
        {
            return;
        }

        dockPoint = newDockPoint;
        followMovementActive = false;

        if (IsRecharging)
        {
            remainDockedAfterRecharge = true;
            return;
        }

        currentState = RobotState.MovingToDock;
    }

    /// <summary>
    /// 연구가 끝난 뒤 로봇을 지정 위치에서 재충전시켜.
    /// 충전 시간은 로봇이 충전 위치에 도착한 순간부터 흐르기 시작해.
    /// </summary>
    public void BeginRecharge(
        float durationSeconds,
        Transform rechargeDockPoint
    )
    {
        rechargeRemaining = Mathf.Max(0f, durationSeconds);

        if (rechargeDockPoint != null)
        {
            dockPoint = rechargeDockPoint;
        }

        followMovementActive = false;
        remainDockedAfterRecharge = true;

        if (dockPoint == null || IsAtDockPoint())
        {
            StartRechargeCountdown();
        }
        else
        {
            currentState = RobotState.MovingToRechargeDock;
            OnRechargeStateChanged?.Invoke();
        }
    }

    /// <summary>
    /// 지정 위치 대기를 끝내고 플레이어 추적으로 돌아가.
    /// 재충전 중이면 즉시 움직이지 않고, 충전이 끝난 뒤 추적을 재개해.
    /// </summary>
    public void ResumeFollowingPlayer()
    {
        if (IsRecharging)
        {
            remainDockedAfterRecharge = false;
            return;
        }

        dockPoint = null;
        followMovementActive = false;
        currentState = RobotState.FollowingPlayer;
        StopMoving();
    }

    public void SetPlayer(Transform newPlayer)
    {
        player = newPlayer;
    }

    private void StartRechargeCountdown()
    {
        if (dockPoint != null)
        {
            if (!EnsureDockScene())
            {
                currentState = RobotState.MovingToRechargeDock;
                return;
            }
            rb.position = dockPoint.position;
        }

        StopMoving();
        currentState = RobotState.Recharging;
        OnRechargeStateChanged?.Invoke();

        if (rechargeRemaining <= 0f)
        {
            FinishRecharge();
        }
    }

    private void FinishRecharge()
    {
        rechargeRemaining = 0f;

        if (remainDockedAfterRecharge && dockPoint != null)
        {
            currentState = RobotState.Docked;
            KeepDocked();
        }
        else
        {
            dockPoint = null;
            followMovementActive = false;
            currentState = RobotState.FollowingPlayer;
            StopMoving();
        }

        OnRechargeStateChanged?.Invoke();
    }

    private bool IsAtDockPoint()
    {
        if (dockPoint == null || rb == null || gameObject.scene != dockPoint.gameObject.scene)
        {
            return false;
        }

        return Vector2.Distance(rb.position, dockPoint.position) <=
               dockArrivalDistance;
    }

    private void UpdateSpriteDirection(Vector2 moveDirection)
    {
        if (spriteRenderer == null)
        {
            return;
        }

        if (Mathf.Abs(moveDirection.x) < 0.05f)
        {
            return;
        }

        bool movingLeft = moveDirection.x < 0f;

        spriteRenderer.flipX = spriteFacesRight
            ? movingLeft
            : !movingLeft;
    }

    private void FindPlayerIfNeeded()
    {
        if (player != null || string.IsNullOrWhiteSpace(playerTag))
        {
            return;
        }

        GameObject playerObject =
            GameObject.FindGameObjectWithTag(playerTag);

        if (playerObject != null)
        {
            player = playerObject.transform;
        }
    }

    private void StopMoving()
    {
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
        }
    }

    private void OnDisable()
    {
        StopMoving();
    }

    private void OnValidate()
    {
        moveSpeed = Mathf.Max(0f, moveSpeed);
        dockMoveSpeed = Mathf.Max(0f, dockMoveSpeed);
        stopDistance = Mathf.Max(0f, stopDistance);
        resumeDistance = Mathf.Max(
            stopDistance + 0.01f,
            resumeDistance
        );
        dockArrivalDistance = Mathf.Max(
            0.001f,
            dockArrivalDistance
        );
    }
}



