using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;

    [Header("Collision")]
    [SerializeField] private LayerMask obstacleLayerMask;
    [SerializeField] private bool useObstacleLayerMask = false;
    [SerializeField] private float skinWidth = 0.02f;
    [SerializeField] private bool slideOnWall = true;

    [Header("Animation")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Action Sprite")]
    [SerializeField] private Sprite miningSprite;
    [SerializeField] private float miningSpriteDuration = 0.25f;

    [Header("Facing")]
    [SerializeField] private bool spriteFacesRightByDefault = true;

    public float MoveSpeed => Mathf.Max(0f, moveSpeed);

    private Rigidbody2D rb;
    private Collider2D playerCollider;

    private Vector2 moveInput;
    private ContactFilter2D movementFilter;
    private RaycastHit2D[] castHits = new RaycastHit2D[8];

    private readonly int isMovingHash = Animator.StringToHash("IsMoving");
    private bool hasIsMovingParameter = false;

    private Sprite defaultSprite;
    private Coroutine miningSpriteRoutine;
    private bool isShowingActionSprite = false;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        playerCollider = GetComponent<Collider2D>();

        if (playerCollider == null)
        {
            playerCollider = GetComponentInChildren<Collider2D>();
        }

        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        if (spriteRenderer != null)
        {
            defaultSprite = spriteRenderer.sprite;
        }

        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        SetupMovementFilter();
        CheckAnimatorParameters();

        if (playerCollider == null)
        {
            Debug.LogWarning("Player 또는 Player의 자식 오브젝트에 Collider2D가 없어. 충돌 이동을 하려면 Collider2D가 필요해.");
        }

        if (spriteRenderer == null)
        {
            Debug.LogWarning("Player 또는 Player의 자식 오브젝트에 SpriteRenderer가 없어. 좌우 반전을 하려면 SpriteRenderer가 필요해.");
        }
    }

    public void TeleportTo(Vector3 position)
    {
        moveInput = Vector2.zero;
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.position = position;
        }
        transform.position = position;
    }

    private void Update()
    {
        moveInput = Vector2.zero;

        if (GameUIState.IsModalOpen || (WorldLayerController.Instance != null && !WorldLayerController.IsReady))
        {
            UpdateAnimation();
            return;
        }

        if (Input.GetKey(KeyCode.W))
            moveInput.y += 1f;

        if (Input.GetKey(KeyCode.S))
            moveInput.y -= 1f;

        if (Input.GetKey(KeyCode.A))
            moveInput.x -= 1f;

        if (Input.GetKey(KeyCode.D))
            moveInput.x += 1f;

        moveInput = moveInput.normalized;

        UpdateFacingDirection();
        UpdateAnimation();
    }

    private void FixedUpdate()
    {
        Vector2 movement = moveInput * moveSpeed * Time.fixedDeltaTime;

        if (playerCollider == null)
        {
            rb.MovePosition(rb.position + movement);
            return;
        }

        MoveWithCollision(movement);
    }

    private void UpdateFacingDirection()
    {
        if (spriteRenderer == null)
        {
            return;
        }

        if (moveInput.x > 0.01f)
        {
            spriteRenderer.flipX = !spriteFacesRightByDefault;
        }
        else if (moveInput.x < -0.01f)
        {
            spriteRenderer.flipX = spriteFacesRightByDefault;
        }
    }

    private void UpdateAnimation()
    {
        if (isShowingActionSprite)
        {
            return;
        }

        if (animator == null)
        {
            return;
        }

        if (!hasIsMovingParameter)
        {
            return;
        }

        bool isMoving = moveInput.sqrMagnitude > 0.01f;

        animator.SetBool(isMovingHash, isMoving);
    }

    public void PlayMiningSprite()
    {
        if (spriteRenderer == null)
        {
            return;
        }

        if (miningSprite == null)
        {
            Debug.LogWarning("Mining Sprite가 연결되어 있지 않아.");
            return;
        }

        if (miningSpriteRoutine != null)
        {
            StopCoroutine(miningSpriteRoutine);
        }

        miningSpriteRoutine = StartCoroutine(ShowMiningSpriteRoutine());
    }

    private IEnumerator ShowMiningSpriteRoutine()
    {
        isShowingActionSprite = true;

        bool animatorWasEnabled = false;

        if (animator != null)
        {
            animatorWasEnabled = animator.enabled;
            animator.enabled = false;
        }

        spriteRenderer.sprite = miningSprite;

        yield return new WaitForSeconds(miningSpriteDuration);

        if (defaultSprite != null)
        {
            spriteRenderer.sprite = defaultSprite;
        }

        if (animator != null)
        {
            animator.enabled = animatorWasEnabled;
        }

        isShowingActionSprite = false;
        miningSpriteRoutine = null;
    }

    private void SetupMovementFilter()
    {
        movementFilter = new ContactFilter2D();
        movementFilter.useTriggers = false;

        if (useObstacleLayerMask)
        {
            movementFilter.useLayerMask = true;
            // Water is always a movement obstacle, even in a scene that filters other obstacles.
            int waterLayer = LayerMask.NameToLayer("Water");
            int mask = obstacleLayerMask.value;
            if (waterLayer >= 0) mask |= 1 << waterLayer;
            movementFilter.SetLayerMask(mask);
        }
        else
        {
            movementFilter.useLayerMask = false;
        }
    }

    private void CheckAnimatorParameters()
    {
        if (animator == null)
        {
            return;
        }

        AnimatorControllerParameter[] parameters = animator.parameters;

        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].name == "IsMoving" &&
                parameters[i].type == AnimatorControllerParameterType.Bool)
            {
                hasIsMovingParameter = true;
                return;
            }
        }

        Debug.LogWarning("Animator에 Bool 파라미터 'IsMoving'이 없어. Animator Controller의 Parameters에 IsMoving을 추가해야 해.");
    }

    private void MoveWithCollision(Vector2 movement)
    {
        if (movement == Vector2.zero)
        {
            return;
        }

        Vector2 direction = movement.normalized;
        float distance = movement.magnitude;

        float allowedDistance = GetAllowedMoveDistance(direction, distance);

        rb.MovePosition(rb.position + direction * allowedDistance);

        if (!slideOnWall)
        {
            return;
        }

        if (allowedDistance >= distance)
        {
            return;
        }

        Vector2 remainingMovement = movement - direction * allowedDistance;

        if (remainingMovement.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        Vector2 slideMovement = GetSlideMovement(remainingMovement);

        if (slideMovement.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        Vector2 slideDirection = slideMovement.normalized;
        float slideDistance = slideMovement.magnitude;

        float allowedSlideDistance = GetAllowedMoveDistance(slideDirection, slideDistance);

        rb.MovePosition(rb.position + slideDirection * allowedSlideDistance);
    }

    private float GetAllowedMoveDistance(Vector2 direction, float distance)
    {
        int hitCount = playerCollider.Cast(
            direction,
            movementFilter,
            castHits,
            distance + skinWidth
        );

        if (hitCount <= 0)
        {
            return distance;
        }

        float closestDistance = distance;

        for (int i = 0; i < hitCount; i++)
        {
            if (castHits[i].collider == null)
            {
                continue;
            }

            float hitDistance = castHits[i].distance - skinWidth;

            if (hitDistance < closestDistance)
            {
                closestDistance = hitDistance;
            }
        }

        if (closestDistance < 0f)
        {
            closestDistance = 0f;
        }

        return closestDistance;
    }

    private Vector2 GetSlideMovement(Vector2 remainingMovement)
    {
        Vector2 direction = remainingMovement.normalized;
        float distance = remainingMovement.magnitude;

        int hitCount = playerCollider.Cast(
            direction,
            movementFilter,
            castHits,
            distance + skinWidth
        );

        if (hitCount <= 0)
        {
            return remainingMovement;
        }

        RaycastHit2D closestHit = castHits[0];

        for (int i = 1; i < hitCount; i++)
        {
            if (castHits[i].collider != null &&
                castHits[i].distance < closestHit.distance)
            {
                closestHit = castHits[i];
            }
        }

        Vector2 normal = closestHit.normal;
        Vector2 slideMovement = remainingMovement - Vector2.Dot(remainingMovement, normal) * normal;

        return slideMovement;
    }
}



