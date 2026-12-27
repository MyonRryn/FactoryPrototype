using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewRecipe", menuName = "Factory Game/Recipe")]
public class RecipeData : ScriptableObject
{
    public string recipeId;
    public string recipeName;

    [Header("Workbench Display")]
    public string category;
    public int categoryOrder = 9999;
    public int displayOrder = 9999;

    public string Category => string.IsNullOrWhiteSpace(category) ? "기타" : category.Trim();
    public int CategoryOrder => string.IsNullOrWhiteSpace(category) ? 9999 : categoryOrder;
    public int DisplayOrder => displayOrder;

    [Tooltip("이전 단일 머신 데이터와의 호환용이야. 새 데이터는 machineTypes를 사용해.")]
    [HideInInspector]
    public MachineType machineType;

    [Tooltip("이 레시피를 사용할 수 있는 기계 종류들이야.")]
    public List<MachineType> machineTypes = new List<MachineType>();

    public float craftTime = 1f;

    public List<ItemAmount> inputs = new List<ItemAmount>();
    public List<ItemAmount> outputs = new List<ItemAmount>();

    public int unlockTier;

    [System.NonSerialized] private AmountSnapshot inputAmounts;
    [System.NonSerialized] private AmountSnapshot outputAmounts;

    internal Dictionary<ItemData, int> InputAmounts =>
        (inputAmounts ??= new AmountSnapshot()).Read(inputs);
    internal Dictionary<ItemData, int> OutputAmounts =>
        (outputAmounts ??= new AmountSnapshot()).Read(outputs);

    private sealed class AmountSnapshot
    {
        private struct Entry
        {
            public ItemData item;
            public string id;
            public int amount;
        }
        private List<Entry> entries = new List<Entry>();
        private Dictionary<ItemData, int> amounts;

        public Dictionary<ItemData, int> Read(List<ItemAmount> source)
        {
            int count = source != null ? source.Count : 0;
            bool unchanged = amounts != null && entries.Count == count;
            if (unchanged)
            {
                for (int i = 0; i < count; i++)
                {
                    ItemAmount entry = source[i];
                    ItemData item = entry != null ? entry.item : null;
                    if (!ReferenceEquals(entries[i].item, item) ||
                        entries[i].id != (item != null ? item.ItemId : null) ||
                        entries[i].amount != (entry != null ? entry.amount : 0))
                    {
                        unchanged = false;
                        break;
                    }
                }
            }
            if (unchanged) return amounts;

            // Replace rather than clear the previous map: inventory change callbacks may
            // be enumerating the old snapshot while a recipe is edited.
            var map = new Dictionary<ItemData, int>(ItemDataComparer.Instance);
            entries.Clear();
            for (int i = 0; i < count; i++)
            {
                ItemAmount entry = source[i];
                ItemData item = entry != null ? entry.item : null;
                int amount = entry != null ? entry.amount : 0;
                entries.Add(new Entry { item = item, id = item != null ? item.ItemId : null, amount = amount });
                if (item == null || amount <= 0) continue;
                map.TryGetValue(item, out int previous);
                map[item] = previous + amount;
            }
            amounts = map;
            return amounts;
        }
    }

    /// <summary>
    /// 이 레시피를 지정한 기계에서 사용할 수 있는지 확인해.
    /// 새 배열 데이터가 없으면 이전 단일 machineType 값을 대신 사용해.
    /// </summary>
    public bool CanCraftAt(MachineType targetMachineType)
    {
        if (machineTypes != null && machineTypes.Count > 0)
        {
            for (int i = 0; i < machineTypes.Count; i++)
            {
                if (machineTypes[i] == targetMachineType)
                {
                    return true;
                }
            }

            return false;
        }

        return machineType == targetMachineType;
    }

    /// <summary>
    /// 이 레시피가 해당 아이템을 입력 재료로 사용하는지 확인해.
    /// </summary>
    public bool AcceptsInput(ItemData item)
    {
        if (item == null || inputs == null)
        {
            return false;
        }

        for (int i = 0; i < inputs.Count; i++)
        {
            ItemAmount input = inputs[i];

            if (input == null || input.item == null || input.amount <= 0)
            {
                continue;
            }

            if (ItemDataIdentity.Same(input.item, item))
            {
                return true;
            }
        }

        return false;
    }

#if UNITY_EDITOR
    public void ApplyCompiledData(
        string compiledRecipeId,
        string compiledRecipeName,
        List<MachineType> compiledMachineTypes,
        float compiledCraftTime,
        List<ItemAmount> compiledInputs,
        List<ItemAmount> compiledOutputs,
        int compiledUnlockTier,
        string compiledCategory = null,
        int compiledCategoryOrder = 9999,
        int compiledDisplayOrder = 9999
    )
    {
        category = compiledCategory == null ? string.Empty : compiledCategory.Trim();
        categoryOrder = string.IsNullOrWhiteSpace(category) ? 9999 : compiledCategoryOrder;
        displayOrder = string.IsNullOrWhiteSpace(category) ? 9999 : compiledDisplayOrder;
        recipeId = compiledRecipeId == null ? string.Empty : compiledRecipeId.Trim();
        recipeName = compiledRecipeName == null ? string.Empty : compiledRecipeName.Trim();
        machineTypes = compiledMachineTypes != null
            ? new List<MachineType>(compiledMachineTypes)
            : new List<MachineType>();

        // 이전 코드나 기존 에셋이 단일 machineType을 읽더라도
        // 첫 번째 사용 가능 기계를 대표값으로 제공해.
        machineType = machineTypes.Count > 0
            ? machineTypes[0]
            : MachineType.Manual;

        craftTime = Mathf.Max(0.01f, compiledCraftTime);
        inputs = compiledInputs != null
            ? new List<ItemAmount>(compiledInputs)
            : new List<ItemAmount>();
        outputs = compiledOutputs != null
            ? new List<ItemAmount>(compiledOutputs)
            : new List<ItemAmount>();
        unlockTier = Mathf.Max(0, compiledUnlockTier);
    }

    /// <summary>
    /// 이전 단일 머신 방식의 에디터 호출을 깨뜨리지 않기 위한 호환 오버로드야.
    /// </summary>
    public void ApplyCompiledData(
        string compiledRecipeId,
        string compiledRecipeName,
        MachineType compiledMachineType,
        float compiledCraftTime,
        List<ItemAmount> compiledInputs,
        List<ItemAmount> compiledOutputs,
        int compiledUnlockTier
    )
    {
        ApplyCompiledData(
            compiledRecipeId,
            compiledRecipeName,
            new List<MachineType> { compiledMachineType },
            compiledCraftTime,
            compiledInputs,
            compiledOutputs,
            compiledUnlockTier
        );
    }
#endif
}

public enum MachineType
{
    Manual,
    Miner,
    Refiner,
    Constructor,
    Assembler,
    Refinery,
    Workbench
}
