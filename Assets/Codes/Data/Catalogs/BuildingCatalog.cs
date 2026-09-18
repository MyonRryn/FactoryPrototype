using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "BuildingCatalog", menuName = "Factory Game/Building Catalog")]
public class BuildingCatalog : ScriptableObject
{
    [SerializeField] private List<BuildingData> buildings = new List<BuildingData>();

    public IReadOnlyList<BuildingData> Buildings => buildings;

#if UNITY_EDITOR
    public void SetBuildings(List<BuildingData> newBuildings)
    {
        buildings = newBuildings ?? new List<BuildingData>();
    }
#endif
}
