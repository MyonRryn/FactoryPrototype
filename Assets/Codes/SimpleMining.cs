using UnityEngine;

public class SimpleMining : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Grid grid;
    [SerializeField] private ResourceMap resourceMap;

    [Header("Mining Settings")]
    [SerializeField] private int miningRange = 1;
    [SerializeField] private int miningAmount = 1;
    [SerializeField] private float miningCooldown = 0.5f;

    [Header("Debug")]
    [SerializeField] private KeyCode printInventoryKey = KeyCode.None;

    private PlayerInventory inventory;
    private PlayerMovement playerMovement;

    private float nextMiningTime = 0f;

    void Awake()
    {
        inventory = GetComponent<PlayerInventory>();
        playerMovement = GetComponent<PlayerMovement>();
    }

    void Update()
    {
        if (Input.GetKey(KeyCode.E))
        {
            TryMineWithCooldown();
        }

        if (printInventoryKey != KeyCode.None && Input.GetKeyDown(printInventoryKey))
        {
            if (inventory != null)
            {
                inventory.PrintInventory();
            }
        }
    }

    private void TryMineWithCooldown()
    {
        if (Time.time < nextMiningTime)
        {
            return;
        }

        nextMiningTime = Time.time + miningCooldown;

        TryMine();
    }

    private void TryMine()
    {
        if (grid == null)
        {
            Debug.LogWarning("SimpleMining에 Grid가 연결되어 있지 않아.");
            return;
        }

        if (resourceMap == null)
        {
            Debug.LogWarning("SimpleMining에 ResourceMap이 연결되어 있지 않아.");
            return;
        }

        if (inventory == null)
        {
            Debug.LogWarning("PlayerInventory가 Player에 붙어있지 않아.");
            return;
        }

        Vector3Int playerCell = grid.WorldToCell(transform.position);

        bool foundResource = resourceMap.TryFindClosestResourceCell(
            playerCell,
            miningRange,
            out Vector3Int resourceCell,
            out ItemData resourceType
        );

        if (!foundResource)
        {
            Debug.Log("주변에 채굴 가능한 광석이 없어.");
            return;
        }

        inventory.AddItem(resourceType, miningAmount);
        AudioManager.Play(SoundType.PlayerMine);

        if (playerMovement != null)
        {
            playerMovement.PlayMiningSprite();
        }

        Debug.Log("수동 채굴 성공: " + resourceType + " +" + miningAmount + " / 위치: " + resourceCell);
    }
}
