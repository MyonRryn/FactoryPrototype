# ItemData + JSON 전환 가이드

## 적용 순서

1. 이 폴더의 코드를 기존 코드와 교체해.
2. Unity의 스크립트 컴파일이 끝날 때까지 콘솔을 확인해.
3. 상단 메뉴에서 `MOTE > Data > Compile All`을 실행해.
4. 다음 에셋이 자동 생성되는지 확인해.

```text
Data/Generated/Items/*.asset
Data/Generated/Recipes/*.asset
Assets/Resources/MOTE/ItemCatalog.asset
Assets/Resources/MOTE/RecipeCatalog.asset
```

`items.json`이나 `recipes.json`을 저장하면 이후에는 자동으로 다시 컴파일돼.
최초 적용 때는 새 AssetPostprocessor가 아직 컴파일되기 전일 수 있으므로 메뉴를 한 번 직접 실행하는 게 안전해.

## 런타임 구조

- 플레이어 인벤토리: `Dictionary<ItemData, int>`
- 건물 인벤토리: 슬롯마다 `ItemData` 참조 저장
- 컨베이어 아이템: `ItemOnBelt.Item`
- 레시피 입출력: `ItemAmount.item`
- 자원 노드와 채굴 결과: `ItemData`
- 건물 설치 비용: `ItemData`

아이템 비교는 `itemId`를 기준으로 하는 `ItemDataComparer`를 사용해.
예전 수동 ItemData 에셋과 새로 생성된 ItemData 에셋이 같은 `itemId`를 가지면 같은 아이템으로 취급돼.

## 기존 ItemType 호환

`ItemType`은 기존 씬과 프리팹에 저장된 enum 값을 읽기 위한 숨겨진 마이그레이션 계층으로만 남아 있어.
새 시스템과 새 아이템에서는 사용하지 않아.

다음 기존 필드는 자동으로 `legacyType`을 통해 새 ItemData를 찾게 돼.

- ResourceMap의 자원 종류
- MinerBuilding의 생산 아이템
- MinerOutput의 출력 아이템
- BuildingPlacer의 건설 비용
- 기존 아이콘 오버라이드 목록

새 아이템은 `items.json`에만 추가하고 `legacyType`은 생략하면 돼.

## 기존 RecipeData 마이그레이션

아이템 컴파일 시 프로젝트의 기존 `RecipeData` 에셋을 검사해.
기존 입력·출력 ItemData의 `itemId`가 JSON 아이템과 같으면 생성된 ItemData 참조로 자동 교체해.

기존 ItemData에 `itemId`가 비어 있으면 자동 변환할 수 없으므로 해당 레시피에서 생성된 ItemData 에셋을 직접 연결해야 해.

## JSON 원본

```text
Data/Source/items.json
Data/Source/recipes.json
```

사람이 수정하는 파일은 `Source`의 JSON이고, `Generated` 폴더는 컴파일러가 관리해.
생성된 에셋을 직접 수정해도 다음 컴파일 때 JSON 값으로 덮어써져.

## Sprite 검색 규칙

컴파일러는 `iconId`와 `worldSpriteId`가 다음 중 하나와 정확히 일치하는 Sprite를 찾아.

- Sprite 이름
- 이미지 파일 이름

대소문자는 구분하지 않아.
찾지 못하면 컴파일은 계속되지만 Unity Console에 경고가 출력돼.

## 금 아이템 legacyType

기존 enum 이름은 `GoldOre`, `GoldIngot`이므로 JSON의 `legacyType`도 그 이름을 사용해야 해.
내부 ID는 현재 작성한 방향을 유지해 `golden_ore`, `golden_ingot`으로 뒀어.

## 레시피 비활성화

레시피를 삭제하지 않고 컴파일 대상에서 제외하려면 다음 필드를 추가해.

```json
"disabled": true
```

필드가 없거나 `false`면 정상적으로 컴파일돼.
