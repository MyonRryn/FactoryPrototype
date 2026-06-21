using UnityEngine;

public class MinerOutput : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Grid grid;

    [Tooltip("아이템이 나갈 벨트 칸의 중심 위치")]
    [SerializeField] private Transform outputPoint;

    [Tooltip("벨트 위에 올라갈 아이템 프리팹")]
    [SerializeField] private ItemOnBelt itemOnBeltPrefab;

    [Header("Output Item")]
    [SerializeField] private ItemType outputItemType;
    [SerializeField] private Sprite outputItemIcon;

    [Header("Miner Setting")]
    [Tooltip("채굴기 v1: 2초당 1개")]
    [SerializeField] private float secondsPerOutput = 2f;

    [SerializeField] private int storageCapacity = 100;

    [SerializeField] private int storedAmount;

    private float outputTimer;

    private void Awake()
    {
        ResolveGrid();
    }

    private void Update()
    {
        outputTimer += Time.deltaTime;

        if (outputTimer < secondsPerOutput)
        {
            return;
        }

        outputTimer -= secondsPerOutput;

        TickOutput();
    }

    private void TickOutput()
    {
        // 저장된 아이템이 있으면 먼저 저장분부터 뱉음
        if (storedAmount > 0)
        {
            if (TryPlaceItemOnOutputBelt())
            {
                storedAmount--;
            }
            else
            {
                TryStoreOne();
            }

            return;
        }

        // 저장된 아이템이 없으면 새 아이템을 바로 출력 시도
        if (TryPlaceItemOnOutputBelt())
        {
            return;
        }

        // 앞 칸 벨트가 없거나 막혀 있으면 내부 저장
        TryStoreOne();
    }

    private bool TryPlaceItemOnOutputBelt()
    {
        if (grid == null || outputPoint == null || itemOnBeltPrefab == null)
        {
            return false;
        }

        Vector3Int outputCell = grid.WorldToCell(outputPoint.position);

        if (!LogisticsRegistry.TryGetReceiver(outputCell, out IBeltReceiver receiver))
        {
            return false;
        }

        ItemOnBelt item = Instantiate(itemOnBeltPrefab);
        item.Initialize(outputItemType, outputItemIcon);

        if (receiver.TryReceive(item))
        {
            return true;
        }

        Destroy(item.gameObject);
        return false;
    }

    private void TryStoreOne()
    {
        if (storedAmount >= storageCapacity)
        {
            return;
        }

        storedAmount++;
    }

    private void ResolveGrid()
    {
        if (grid != null)
        {
            return;
        }

        grid = FindFirstObjectByType<Grid>();
    }

    private void OnValidate()
    {
        secondsPerOutput = Mathf.Max(0.05f, secondsPerOutput);
        storageCapacity = Mathf.Max(0, storageCapacity);
        storedAmount = Mathf.Clamp(storedAmount, 0, storageCapacity);
    }

    private void OnDrawGizmosSelected()
    {
        if (outputPoint == null)
        {
            return;
        }

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(outputPoint.position, Vector3.one * 0.8f);
    }
}