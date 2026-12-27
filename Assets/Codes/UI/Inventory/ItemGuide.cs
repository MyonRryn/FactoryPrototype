using System.Collections.Generic;
using UnityEngine;

public static class ItemGuide
{
    public static string Brief(ItemData item)
    {
        switch (item.ItemId)
        {
            case "iron_ore": return "철을 얻는 광석";
            case "gold_ore": return "금을 얻는 광석";
            case "copper_ore": return "구리를 얻는 광석";
            case "coal": return "발전용 연료";
            case "grass": return "지상에서 채집하는 연료";
            case "wood": return "나무에서 얻는 연료";
            case "limestone": return "콘크리트 원료";
            case "iron_ingot": return "철 부품의 소재";
            case "gold_ingot": return "정밀 부품용 금속";
            case "copper_ingot": return "전선의 소재";
            case "iron_plate": return "얇게 편 철";
            case "iron_rod": return "나사의 소재";
            case "screws": return "부품 고정용 나사";
            case "copper_wire": return "전류를 전하는 선";
            case "cable": return "전력을 잇는 케이블";
            case "copper_plate": return "얇게 편 구리";
            case "frame": return "구조물의 뼈대";
            case "concrete": return "건축용 자재";
            case "reinforced_plate": return "강도를 높인 철판";
            case "steel_plate": return "강철 가공품";
            case "accurate_part": return "정밀 기계용 부품";
            case "circuit": return "전자 부품의 기반";
            case "accurate_circuit": return "고성능 회로 기판";
            case "steel_ingot": return "강철 부품의 소재";
            case "speed_wire": return "고속 신호용 전선";
            default:
                string line = (item.Description ?? "").Split('\n')[0].Trim();
                return line.Length > 24 ? line.Substring(0, 23) + "…" : line;
        }
    }

    private static string Machine(MachineType type) => type.ToString() switch
    {
        "Workbench" => "작업대", "Constructor" => "제작기", "Refiner" => "제련기",
        "Assembler" => "조립기", "Refinery" => "정제소", "Manual" => "수동", "Miner" => "채굴기",
        _ => type.ToString()
    };

    public static List<string> Pages(ItemData item)
    {
        var pages = new List<string>();
        var live = new HashSet<string>();
        var catalog = Resources.Load<RecipeCatalog>("MOTE/RecipeCatalog");
        if (catalog)
        foreach (var recipe in catalog.Recipes)
        {
            if (!recipe || recipe.outputs == null) continue;
            foreach (var output in recipe.outputs)
            {
                if (!ItemDataIdentity.Same(output.item, item)) continue;
                live.Add(recipe.recipeId);
                string station = recipe.machineTypes != null && recipe.machineTypes.Count > 0
                    ? string.Join(" / ", recipe.machineTypes.ConvertAll(Machine)) : Machine(recipe.machineType);
                string body = $"{station}    ·    {recipe.craftTime:0.##}초    ·    생산 {output.amount}개\n\n";
                foreach (var input in recipe.inputs)
                    if (input.item) body += $"{input.item.DisplayName}    × {input.amount}\n";
                pages.Add(body);
            }
        }

        // Source-only designs never grant a recipe. Live catalog entries supersede them.
        void Design(string id, string result, string info)
        {
            if (item.ItemId == result && !live.Contains(id)) pages.Add("미등록 설계도  ·  제작 불가\n" + info);
        }
        Design("accurate_circuit_electric_constructor", "accurate_circuit", "전기 제작기   ·   6초   ·   생산 1개\n회로 기판    × 1\n구리 전선    × 3\n정밀 부품    × 1");
        Design("accurate_circuit_workbench", "accurate_circuit", "작업대   ·   3초   ·   생산 1개\n회로 기판    × 1\n구리 전선    × 3\n정밀 부품    × 1");
        Design("accurate_part_electric_constructor", "accurate_part", "전기 제작기   ·   6초   ·   생산 1개\n회로 기판    × 1\n구리 전선    × 3");
        Design("accurate_part_workbench", "accurate_part", "작업대   ·   3초   ·   생산 1개\n회로 기판    × 1\n구리 전선    × 3");
        Design("circuit_beginning_constructor", "circuit", "기초 제작기   ·   4초   ·   생산 1개\n구리 전선    × 2\n구리판    × 1");
        Design("circuit_workbench", "circuit", "작업대   ·   2초   ·   생산 1개\n구리 전선    × 2\n구리판    × 1");
        Design("frame_beginning_constructor", "frame", "기초 제작기   ·   12초   ·   생산 1개\n철봉    × 2\n나사    × 6");
        Design("frame_workbench", "frame", "작업대   ·   6초   ·   생산 1개\n철봉    × 2\n나사    × 6");
        Design("reinforced_plate_beginning_constructor", "reinforced_plate", "기초 제작기   ·   12초   ·   생산 1개\n프레임    × 1\n철판    × 1");
        Design("reinforced_plate_workbench", "reinforced_plate", "작업대   ·   6초   ·   생산 1개\n프레임    × 1\n철판    × 1");
        Design("speed_wire_electric_constructor", "speed_wire", "전기 제작기   ·   6초   ·   생산 6개\n금 주괴    × 2");
        Design("speed_wire_workbench", "speed_wire", "제작기   ·   3초   ·   생산 6개\n금 주괴    × 2");
        Design("steel_ingot_beginning_smelter", "steel_ingot", "기초 제련기   ·   3초   ·   생산 1개\n철 광석    × 1\n석탄    × 1");
        Design("steel_ingot_workbench", "steel_ingot", "작업대   ·   1.5초   ·   생산 1개\n철 광석    × 1\n석탄    × 1");
        Design("steel_plate_constructor", "steel_plate", "제작기   ·   3초   ·   생산 3개\n강철 주괴    × 2");
        Design("steel_plate_workbench", "steel_plate", "작업대   ·   1.5초   ·   생산 3개\n강철 주괴    × 2");
        if (pages.Count == 0)
            pages.Add(item.ItemId switch
            {
                "iron_ore" or "gold_ore" or "copper_ore" or "limestone" or "coal"
                    => item.DisplayName + " 광맥에서 채굴",
                "grass" => "지상에서 풀 또는 덤불 채집",
                "wood" => "지상에서 나무 채집",
                _ => "등록된 제작법이 없어"
            });
        return pages;
    }
}

