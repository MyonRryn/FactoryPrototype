# ItemData / GameDataCompiler 호환 수정

## 수정한 컴파일 오류

- `ItemData.ApplyCompiledData(...)` 누락
- `RecipeData.ApplyCompiledData(...)` 누락
- `ItemData.LegacyType` 누락
- `ItemData.ItemId` 호환 문제
- `ItemDatabase.GetItemDataByLegacyType(...)` 누락
- JSON의 `component` 카테고리를 `ItemCategory.Part`로 읽지 못하던 문제

## 함께 수정한 데이터 문제

- `iron_rod` 레시피가 철봉 대신 철판을 출력하던 오류
- JSON에는 있지만 기존 `ItemType`에 없던 항목 추가
  - IronRod
  - Screws
  - CopperWire
  - Cable
  - CopperPlate

기존 `ItemType` 값 0~7의 순서는 유지했기 때문에 기존 씬·프리팹 직렬화 값은 밀리지 않아.

## 적용 후 Unity에서 할 일

1. 기존 `Assets/Codes`를 백업해.
2. 이 압축의 파일로 기존 코드를 덮어써.
3. Unity의 컴파일이 끝날 때까지 기다려.
4. 상단 메뉴에서 `MOTE > Data > Compile All`을 한 번 실행해.
5. Console을 Clear한 뒤 새 오류가 있는지 확인해.

`items.json`, `recipes.json`, Generated 에셋도 함께 들어 있으므로 폴더 단위로 덮어쓰는 편이 안전해.
