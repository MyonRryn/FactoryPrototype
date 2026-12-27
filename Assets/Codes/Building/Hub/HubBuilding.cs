using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BuildingInstance))]
[RequireComponent(typeof(PlayerPassableBuilding))]
public class HubBuilding : MonoBehaviour, IBuildingCellInteractable
{
    [Serializable]
    private class InteractionBinding
    {
        [Tooltip("왼쪽 위가 0번인 행 우선 인덱스야.")]
        [Min(0)] public int cellIndex;

        [Tooltip("IHubInteractable을 구현한 컴포넌트를 연결해.")]
        public MonoBehaviour target;

        public IHubInteractable Interactable =>
            target as IHubInteractable;
    }

    [Header("Hub Size")]
    [SerializeField, Min(1)] private int width = 5;
    [SerializeField, Min(1)] private int height = 3;

    [Header("Interactive Cells")]
    [SerializeField]
    private List<InteractionBinding> interactions =
        new List<InteractionBinding>();

    private BuildingInstance buildingInstance;

    private void Awake()
    {
        buildingInstance = GetComponent<BuildingInstance>();
    }

    private HubEdgeArrow arrow;
    private SpriteRenderer[] hubSprites;

    private void LateUpdate()
    {
        if (WorldLayerController.IsSurface)
        {
            if (arrow != null) arrow.enabled = false;
            return;
        }
        // Placement previews share the prefab but have no occupied cells.
        if (buildingInstance.OccupiedCells == null || buildingInstance.OccupiedCells.Count == 0)
            return;

        if (arrow == null)
        {
            hubSprites = GetComponentsInChildren<SpriteRenderer>(true);
            arrow = HubEdgeArrow.Create();
        }

        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        foreach (var sprite in hubSprites)
        {
            if (sprite != null && sprite.enabled && sprite.gameObject.activeInHierarchy && sprite.sprite != null)
                bounds.Encapsulate(sprite.bounds);
        }
        arrow.Track(Camera.main, bounds);
    }

    private void OnDisable()
    {
        if (arrow != null)
            arrow.enabled = false;
    }

    private void OnDestroy()
    {
        if (arrow != null)
            arrow.Dispose();
    }

    public bool TryInteractAtCell(
        Vector3Int worldCell,
        PlayerInventory playerInventory
    )
    {
        if (!TryGetCellIndex(worldCell, out int cellIndex))
        {
            return false;
        }

        for (int i = 0; i < interactions.Count; i++)
        {
            InteractionBinding binding = interactions[i];

            if (binding == null || binding.cellIndex != cellIndex)
            {
                continue;
            }

            IHubInteractable interactable = binding.Interactable;

            if (interactable == null)
            {
                Debug.LogWarning(
                    $"{name}의 허브 {cellIndex}번 칸에 " +
                    "IHubInteractable 대상이 연결되지 않았어."
                );

                return true;
            }

            interactable.Interact(playerInventory);
            return true;
        }

        return false;
    }

    public bool TryGetCellIndex(
        Vector3Int worldCell,
        out int cellIndex
    )
    {
        cellIndex = -1;

        if (buildingInstance == null)
        {
            buildingInstance = GetComponent<BuildingInstance>();
        }

        if (buildingInstance == null)
        {
            return false;
        }

        // 허브는 회전하지 않으므로 월드 셀과 기준 셀의 차이를
        // 그대로 로컬 좌표로 사용해.
        Vector3Int localOffset =
            worldCell - buildingInstance.CellPosition;

        int localX = localOffset.x;
        int localYFromBottom = localOffset.y;

        if (localX < 0 || localX >= width ||
            localYFromBottom < 0 || localYFromBottom >= height)
        {
            return false;
        }

        int rowFromTop = height - 1 - localYFromBottom;
        cellIndex = rowFromTop * width + localX;

        return true;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        width = Mathf.Max(1, width);
        height = Mathf.Max(1, height);

        int maxIndex = width * height - 1;

        if (interactions == null)
        {
            interactions = new List<InteractionBinding>();
            return;
        }

        for (int i = 0; i < interactions.Count; i++)
        {
            InteractionBinding binding = interactions[i];

            if (binding == null)
            {
                continue;
            }

            binding.cellIndex =
                Mathf.Clamp(binding.cellIndex, 0, maxIndex);
        }
    }
#endif
}

