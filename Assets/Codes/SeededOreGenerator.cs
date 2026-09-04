using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// 월드 시드를 기준으로 광맥의 위치와 모양을 결정해.
///
/// 실제 광물 등록, 조회, 오브젝트 생성은 ResourceMap이 담당해.
/// </summary>
[RequireComponent(typeof(ResourceMap))]
public class SeededOreGenerator : MonoBehaviour
{
    [Serializable]
    private class ResourceVeinEntry
    {
        [Header("Resource")]
        [Tooltip("생성할 자원의 ItemData를 직접 연결해.")]
        public ItemData resourceItem;

        [FormerlySerializedAs("resourceType")]
        [SerializeField, HideInInspector]
        private ItemType legacyResourceType = ItemType.IronOre;

        public GameObject nodePrefab;

        [Tooltip("같은 자원을 여러 항목으로 쓸 때 서로 다른 값을 넣어.")]
        public int seedOffset;

        public ItemData ResolveItemData()
        {
            return LegacyItemReference.Resolve(resourceItem, legacyResourceType);
        }

        [Header("Vein Count")]
        [Min(0)]
        public int veinCount = 10;

        [Header("Nodes Per Vein")]
        [Min(1)]
        public int minNodesPerVein = 5;

        [Min(1)]
        public int maxNodesPerVein = 12;

        [Header("Shape")]
        [Min(1)]
        public int maxRadius = 4;

        [Tooltip("다른 광맥 중심과 떨어져야 하는 최소 셀 거리야.")]
        [Min(0)]
        public int minCenterDistance = 6;
    }

    [Header("References")]
    [SerializeField] private ResourceMap resourceMap;

    [Header("Seed")]
    [SerializeField] private int seed = 12345;
    [SerializeField] private bool generateOnStart = true;

    [Header("Generation Area")]
    [SerializeField] private Vector2Int minCell =
        new Vector2Int(-50, -50);

    [SerializeField] private Vector2Int maxCell =
        new Vector2Int(49, 49);

    [Header("Resource Settings")]
    [SerializeField]
    private List<ResourceVeinEntry> resourcesToSpawn =
        new List<ResourceVeinEntry>();

    private readonly List<Vector2Int> generatedVeinCenters =
        new List<Vector2Int>();

    private static readonly Vector2Int[] Directions =
    {
        new Vector2Int(1, 0),
        new Vector2Int(-1, 0),
        new Vector2Int(0, 1),
        new Vector2Int(0, -1),

        new Vector2Int(1, 1),
        new Vector2Int(1, -1),
        new Vector2Int(-1, 1),
        new Vector2Int(-1, -1)
    };

    public int Seed => seed;

    private void Reset()
    {
        resourceMap = GetComponent<ResourceMap>();
    }

    private void Awake()
    {
        if (resourceMap == null)
        {
            resourceMap = GetComponent<ResourceMap>();
        }
    }

    private void Start()
    {
        if (generateOnStart)
        {
            Generate();
        }
    }

    [ContextMenu("Generate Seeded Resources")]
    public void Generate()
    {
        if (resourceMap == null)
        {
            Debug.LogWarning(
                "SeededOreGenerator에 ResourceMap이 연결되어 있지 않아."
            );
            return;
        }

        NormalizeGenerationArea();

        resourceMap.ClearResources();
        generatedVeinCenters.Clear();

        int totalCreatedCount = 0;

        for (int i = 0; i < resourcesToSpawn.Count; i++)
        {
            totalCreatedCount += GenerateResourceVeins(
                resourcesToSpawn[i]
            );
        }

        Debug.Log(
            "시드 " + seed +
            " 광물 생성 완료: 총 " +
            totalCreatedCount + "개"
        );
    }

    public void SetSeed(int newSeed)
    {
        seed = newSeed;
    }

    public void SetSeedAndGenerate(int newSeed)
    {
        seed = newSeed;
        Generate();
    }

    public void SetSeedFromText(string seedText)
    {
        seed = StableHash(seedText);
    }

    public void SetTextSeedAndGenerate(string seedText)
    {
        SetSeedFromText(seedText);
        Generate();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (resourcesToSpawn == null)
        {
            return;
        }

        for (int i = 0; i < resourcesToSpawn.Count; i++)
        {
            ResourceVeinEntry entry = resourcesToSpawn[i];

            if (entry == null || entry.resourceItem != null)
            {
                continue;
            }

            entry.resourceItem = entry.ResolveItemData();
        }
    }
#endif

    private int GenerateResourceVeins(ResourceVeinEntry entry)
    {
        if (entry == null)
        {
            return 0;
        }

        ItemData resourceItem = entry.ResolveItemData();

        if (resourceItem == null)
        {
            Debug.LogWarning(
                "SeededOreGenerator의 자원 항목에 ItemData가 연결되어 있지 않아."
            );
            return 0;
        }

        if (!resourceItem.TryGetLegacyItemType(out ItemType runtimeItemType))
        {
            Debug.LogWarning(
                $"자원 '{resourceItem.DisplayName}'({resourceItem.ItemId})을 " +
                "현재 런타임 ItemType으로 변환할 수 없어. " +
                "자원/인벤토리 계통의 ItemData 전환 전까지는 ItemType 호환 값이 필요해.",
                resourceItem
            );
            return 0;
        }

        if (entry.nodePrefab == null)
        {
            Debug.LogWarning(
                resourceItem.DisplayName +
                " 노드 프리팹이 연결되어 있지 않아."
            );
            return 0;
        }

        int minNodes = Mathf.Max(1, entry.minNodesPerVein);
        int maxNodes = Mathf.Max(
            minNodes,
            entry.maxNodesPerVein
        );

        string resourceSeedKey = !string.IsNullOrWhiteSpace(resourceItem.ItemId)
            ? resourceItem.ItemId
            : resourceItem.name;

        int resourceSeed = CombineSeed(
            seed,
            StableHash(resourceSeedKey)
        );

        resourceSeed = CombineSeed(
            resourceSeed,
            entry.seedOffset
        );

        System.Random random =
            new System.Random(resourceSeed & 0x7FFFFFFF);

        int createdVeinCount = 0;
        int createdNodeCount = 0;
        int attemptCount = 0;
        int maxAttempts = Mathf.Max(
            100,
            entry.veinCount * 100
        );

        while (
            createdVeinCount < entry.veinCount &&
            attemptCount < maxAttempts
        )
        {
            attemptCount++;

            Vector2Int center = GetRandomCell(random);
            Vector3Int centerCell = ToCell3(center);

            if (resourceMap.HasAnyResource(centerCell))
            {
                continue;
            }

            if (!IsFarEnoughFromExistingCenters(
                    center,
                    entry.minCenterDistance
                ))
            {
                continue;
            }

            int targetNodeCount = random.Next(
                minNodes,
                maxNodes + 1
            );

            List<Vector2Int> veinCells = CreateVeinCells(
                center,
                targetNodeCount,
                Mathf.Max(1, entry.maxRadius),
                random
            );

            if (veinCells.Count < minNodes)
            {
                continue;
            }

            int createdThisVein = 0;

            for (int i = 0; i < veinCells.Count; i++)
            {
                if (resourceMap.TryCreateResourceNode(
                        ToCell3(veinCells[i]),
                        runtimeItemType,
                        entry.nodePrefab
                    ))
                {
                    createdThisVein++;
                }
            }

            if (createdThisVein <= 0)
            {
                continue;
            }

            generatedVeinCenters.Add(center);
            createdVeinCount++;
            createdNodeCount += createdThisVein;
        }

        if (createdVeinCount < entry.veinCount)
        {
            Debug.LogWarning(
                resourceItem.DisplayName +
                " 광맥 생성 부족: " +
                createdVeinCount + "/" +
                entry.veinCount +
                ". 생성 범위, 광맥 크기, 반경, 중심 거리를 확인해."
            );
        }
        else
        {
            Debug.Log(
                resourceItem.DisplayName +
                " 광맥 생성 완료: " +
                createdVeinCount +
                "개 광맥, " +
                createdNodeCount +
                "개 노드"
            );
        }

        return createdNodeCount;
    }

    private List<Vector2Int> CreateVeinCells(
        Vector2Int center,
        int targetNodeCount,
        int maxRadius,
        System.Random random
    )
    {
        List<Vector2Int> veinCells =
            new List<Vector2Int>();

        HashSet<Vector2Int> veinSet =
            new HashSet<Vector2Int>();

        List<Vector2Int> frontier =
            new List<Vector2Int>();

        HashSet<Vector2Int> frontierSet =
            new HashSet<Vector2Int>();

        veinCells.Add(center);
        veinSet.Add(center);

        AddFrontierNeighbours(
            center,
            center,
            maxRadius,
            veinSet,
            frontier,
            frontierSet
        );

        while (
            veinCells.Count < targetNodeCount &&
            frontier.Count > 0
        )
        {
            int selectedIndex = SelectFrontierIndex(
                frontier,
                veinSet,
                center,
                maxRadius,
                random
            );

            Vector2Int selectedCell =
                frontier[selectedIndex];

            frontier.RemoveAt(selectedIndex);
            frontierSet.Remove(selectedCell);

            if (!IsInsideGenerationArea(selectedCell))
            {
                continue;
            }

            if (resourceMap.HasAnyResource(
                    ToCell3(selectedCell)
                ))
            {
                continue;
            }

            if (!veinSet.Add(selectedCell))
            {
                continue;
            }

            veinCells.Add(selectedCell);

            AddFrontierNeighbours(
                selectedCell,
                center,
                maxRadius,
                veinSet,
                frontier,
                frontierSet
            );
        }

        return veinCells;
    }

    private void AddFrontierNeighbours(
        Vector2Int source,
        Vector2Int center,
        int maxRadius,
        HashSet<Vector2Int> veinSet,
        List<Vector2Int> frontier,
        HashSet<Vector2Int> frontierSet
    )
    {
        int maxRadiusSqr = maxRadius * maxRadius;

        for (int i = 0; i < Directions.Length; i++)
        {
            Vector2Int candidate =
                source + Directions[i];

            if (!IsInsideGenerationArea(candidate))
            {
                continue;
            }

            if (veinSet.Contains(candidate))
            {
                continue;
            }

            if (frontierSet.Contains(candidate))
            {
                continue;
            }

            if (resourceMap.HasAnyResource(
                    ToCell3(candidate)
                ))
            {
                continue;
            }

            Vector2Int centerOffset =
                candidate - center;

            if (centerOffset.sqrMagnitude > maxRadiusSqr)
            {
                continue;
            }

            frontier.Add(candidate);
            frontierSet.Add(candidate);
        }
    }

    private int SelectFrontierIndex(
        List<Vector2Int> frontier,
        HashSet<Vector2Int> veinSet,
        Vector2Int center,
        int maxRadius,
        System.Random random
    )
    {
        double totalWeight = 0.0;
        double[] weights =
            new double[frontier.Count];

        for (int i = 0; i < frontier.Count; i++)
        {
            Vector2Int cell = frontier[i];

            int adjacentCount =
                CountAdjacentVeinCells(
                    cell,
                    veinSet
                );

            float distance =
                Vector2Int.Distance(cell, center);

            float centerWeight =
                Mathf.Max(0f, maxRadius - distance);

            double weight =
                1.0 +
                adjacentCount * 4.0 +
                centerWeight * 0.75;

            weights[i] = weight;
            totalWeight += weight;
        }

        double roll =
            random.NextDouble() * totalWeight;

        for (int i = 0; i < weights.Length; i++)
        {
            roll -= weights[i];

            if (roll <= 0.0)
            {
                return i;
            }
        }

        return weights.Length - 1;
    }

    private static int CountAdjacentVeinCells(
        Vector2Int cell,
        HashSet<Vector2Int> veinSet
    )
    {
        int count = 0;

        for (int i = 0; i < Directions.Length; i++)
        {
            if (veinSet.Contains(
                    cell + Directions[i]
                ))
            {
                count++;
            }
        }

        return count;
    }

    private Vector2Int GetRandomCell(
        System.Random random
    )
    {
        int x = random.Next(
            minCell.x,
            maxCell.x + 1
        );

        int y = random.Next(
            minCell.y,
            maxCell.y + 1
        );

        return new Vector2Int(x, y);
    }

    private bool IsInsideGenerationArea(
        Vector2Int cell
    )
    {
        return
            cell.x >= minCell.x &&
            cell.y >= minCell.y &&
            cell.x <= maxCell.x &&
            cell.y <= maxCell.y;
    }

    private bool IsFarEnoughFromExistingCenters(
        Vector2Int candidate,
        int minimumDistance
    )
    {
        if (minimumDistance <= 0)
        {
            return true;
        }

        int minimumDistanceSqr =
            minimumDistance * minimumDistance;

        for (int i = 0; i < generatedVeinCenters.Count; i++)
        {
            if (
                (candidate - generatedVeinCenters[i])
                .sqrMagnitude <
                minimumDistanceSqr
            )
            {
                return false;
            }
        }

        return true;
    }

    private void NormalizeGenerationArea()
    {
        int minX = Mathf.Min(minCell.x, maxCell.x);
        int minY = Mathf.Min(minCell.y, maxCell.y);
        int maxX = Mathf.Max(minCell.x, maxCell.x);
        int maxY = Mathf.Max(minCell.y, maxCell.y);

        minCell = new Vector2Int(minX, minY);
        maxCell = new Vector2Int(maxX, maxY);
    }

    private static Vector3Int ToCell3(Vector2Int cell)
    {
        return new Vector3Int(
            cell.x,
            cell.y,
            0
        );
    }

    private static int StableHash(string value)
    {
        unchecked
        {
            uint hash = 2166136261;

            if (!string.IsNullOrEmpty(value))
            {
                for (int i = 0; i < value.Length; i++)
                {
                    hash ^= value[i];
                    hash *= 16777619;
                }
            }

            return (int)hash;
        }
    }

    private static int CombineSeed(
        int first,
        int second
    )
    {
        unchecked
        {
            uint value = (uint)first;

            value ^= (uint)second +
                     0x9E3779B9 +
                     (value << 6) +
                     (value >> 2);

            value ^= value >> 16;
            value *= 0x7FEB352D;
            value ^= value >> 15;
            value *= 0x846CA68B;
            value ^= value >> 16;

            return (int)value;
        }
    }
}
