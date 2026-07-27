# 변경 요약

## ItemType에서 ItemData로 전환한 영역

- PlayerInventory
- BuildingInventory / InventorySlotData
- ItemOnBelt / ConveyorItem / ConveyorTransport
- MergerBuilding / SplitterBuilding
- ResourceMap / SimpleMining
- MinerBuilding / MinerOutput
- SmelterBuilding / ConstructorBuilding
- BuildingPlacer / BuildingInstance
- 인벤토리·상자·작업대 UI

## 추가된 데이터 파일

- Data/ItemCatalog.cs
- Data/RecipeCatalog.cs
- Data/ItemDataIdentity.cs
- Data/Source/items.json
- Data/Source/recipes.json

## 추가된 에디터 컴파일러

- Editor/GameDataJsonModels.cs
- Editor/GameDataCompiler.cs
- Editor/GameDataAssetPostprocessor.cs

## 마이그레이션 호환

- LegacyItemReference.cs
- ItemType.cs는 기존 직렬화 복구 전용으로 유지
- 기존 RecipeData의 ItemData 참조를 itemId 기준으로 자동 교체
