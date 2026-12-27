using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public sealed class HubRobotDockZone : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RobotFollower robot;
    [SerializeField] private Transform robotDockPoint;

    [Tooltip("Player 최상위 오브젝트를 직접 연결해")]
    [SerializeField] private Transform playerRoot;

    [Header("Debug")]
    [SerializeField] private bool showDebugLogs = true;

    private Collider2D zoneCollider;
    private Collider2D[] playerColliders;

    private bool wasPlayerInside;

    private void Awake()
    {
        zoneCollider = GetComponent<Collider2D>();
        zoneCollider.isTrigger = true;

        FindReferencesIfNeeded();
        CachePlayerColliders();

        if (robot == null)
            Debug.LogError($"[{name}] RobotFollower가 연결되지 않았어.", this);

        if (robotDockPoint == null)
            Debug.LogError($"[{name}] RobotDockPoint가 연결되지 않았어.", this);

        if (playerRoot == null)
            Debug.LogError($"[{name}] Player Root가 연결되지 않았어.", this);

        if (playerColliders == null || playerColliders.Length == 0)
        {
            Debug.LogError(
                $"[{name}] 플레이어 하위에서 Collider2D를 찾지 못했어.",
                this
            );
        }
    }

    private void FixedUpdate()
    {
        bool isPlayerInside = CheckPlayerInside();

        if (isPlayerInside == wasPlayerInside)
            return;

        wasPlayerInside = isPlayerInside;

        if (isPlayerInside)
            EnterHub();
        else
            ExitHub();
    }

    private bool CheckPlayerInside()
    {
        if (zoneCollider == null ||
            !zoneCollider.enabled ||
            playerRoot == null || playerRoot.gameObject.scene != gameObject.scene)
        {
            return false;
        }

        if (playerColliders == null || playerColliders.Length == 0)
            CachePlayerColliders();

        Bounds zoneBounds = zoneCollider.bounds;

        foreach (Collider2D playerCollider in playerColliders)
        {
            if (playerCollider == null)
                continue;

            if (!playerCollider.enabled)
                continue;

            if (!playerCollider.gameObject.activeInHierarchy)
                continue;

            if (zoneBounds.Intersects(playerCollider.bounds))
                return true;
        }

        return false;
    }

    private void EnterHub()
    {
        if (showDebugLogs)
        {
            Debug.Log(
                $"[{name}] 플레이어가 허브 영역에 들어왔어.",
                this
            );
        }

        if (robot == null || robotDockPoint == null)
            return;

        robot.DockAt(robotDockPoint);
    }

    private void ExitHub()
    {
        if (showDebugLogs)
        {
            Debug.Log(
                $"[{name}] 플레이어가 허브 영역에서 나갔어.",
                this
            );
        }

        if (robot != null)
            robot.ResumeFollowingPlayer();
    }

    private void FindReferencesIfNeeded()
    {
        if (robot == null)
            robot = FindFirstObjectByType<RobotFollower>();

        if (playerRoot == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");

            if (playerObject != null)
                playerRoot = playerObject.transform;
        }
    }

    private void CachePlayerColliders()
    {
        if (playerRoot == null)
        {
            playerColliders = null;
            return;
        }

        playerColliders =
            playerRoot.GetComponentsInChildren<Collider2D>(true);
    }

    private void OnDisable()
    {
        if (wasPlayerInside && robot != null)
            robot.ResumeFollowingPlayer();

        wasPlayerInside = false;
    }

    private void OnValidate()
    {
        Collider2D currentCollider = GetComponent<Collider2D>();

        if (currentCollider != null)
            currentCollider.isTrigger = true;
    }

    private void OnDrawGizmosSelected()
    {
        Collider2D currentCollider = GetComponent<Collider2D>();

        if (currentCollider != null)
        {
            Bounds bounds = currentCollider.bounds;

            Gizmos.DrawWireCube(
                bounds.center,
                bounds.size
            );
        }

        if (robotDockPoint != null)
        {
            Gizmos.DrawWireSphere(
                robotDockPoint.position,
                0.15f
            );
        }
    }
}
