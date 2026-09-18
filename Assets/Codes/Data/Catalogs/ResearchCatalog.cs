using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "ResearchCatalog", menuName = "Factory Game/Research Catalog")]
public class ResearchCatalog : ScriptableObject
{
    [SerializeField] private List<ResearchData> researches = new List<ResearchData>();

    public IReadOnlyList<ResearchData> Researches => researches;

    public ResearchData FindById(string researchId)
    {
        if (string.IsNullOrWhiteSpace(researchId))
        {
            return null;
        }

        for (int i = 0; i < researches.Count; i++)
        {
            ResearchData research = researches[i];

            if (research != null &&
                string.Equals(
                    research.ResearchId,
                    researchId,
                    System.StringComparison.Ordinal
                ))
            {
                return research;
            }
        }

        return null;
    }

#if UNITY_EDITOR
    public void SetResearches(List<ResearchData> newResearches)
    {
        researches = newResearches ?? new List<ResearchData>();
    }
#endif
}
