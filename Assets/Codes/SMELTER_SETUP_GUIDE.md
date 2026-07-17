# 제련기 적용 안내

이번 수정은 기존 `RecipeData`, `ItemAmount`, `MachineType.Refiner`, `ItemOnBelt`, `LogisticsRegistry` 구조를 그대로 사용해.
별도의 제작 데이터 체계를 새로 만들지 않고, 현재 코드 위에 실제 제작 동작을 연결한 형태야.

## 수정·추가된 파일

- `SmelterBuilding.cs` 신규 추가
- `ProductionMachineVisual.cs` 신규 추가 — 비가동 이미지와 가동 프레임 애니메이션 관리
- `BuildingInventory.cs` 제작용 수량 조회·공간 검사·아이템 제거 기능 추가
- `BuildingPlacer.cs` 6번 키 설치, 회전 초기화, 고스트 비활성화, 해체 시 내용물 회수 연결

## 1. 철주괴 레시피 만들기

Project 창에서 아래 메뉴를 선택해.

`Create > Factory Game > Recipe`

예시는 다음과 같아.

- Recipe Id: `iron_ingot`
- Recipe Name: `철주괴`
- Machine Type: `Refiner`
- Craft Time: `2`
- Inputs
  - Item: 철광석 `ItemData`
  - Amount: `1`
- Outputs
  - Item: 철주괴 `ItemData`
  - Amount: `1`

`RecipeData`는 `ItemType`이 아니라 `ItemData` 자산을 받으므로, 철광석과 철주괴 `ItemData`가 먼저 존재해야 해.
두 자산이 `ItemDatabase`에도 등록되어 있는지 확인해.

## 2. 제련기 프리팹 구성하기

권장 계층은 아래와 같아.

```text
Smelter
├─ Visual
├─ InputBuffer
└─ OutputBuffer
```

### Smelter 루트

다음 컴포넌트를 붙여.

- `SmelterBuilding`
- 필요하다면 `BoxCollider2D`
- `BuildingInstance`는 없어도 설치할 때 자동으로 추가돼

`SmelterBuilding` 필드 연결은 다음과 같아.

- Grid: 비워도 실행 중 자동 탐색하지만 직접 연결하는 편이 안정적이야
- Input Inventory: `InputBuffer`의 `BuildingInventory`
- Output Inventory: `OutputBuffer`의 `BuildingInventory`
- Item On Belt Prefab: 기존 컨베이어에서 쓰는 `ItemOnBelt` 프리팹
- Recipe: 앞에서 만든 철주괴 레시피
- Machine Visual: `Visual` 오브젝트의 `ProductionMachineVisual`

### Visual

제련기 이미지를 표시하는 자식 오브젝트야. 다음 컴포넌트를 붙여.

- `SpriteRenderer`
- `ProductionMachineVisual`

`ProductionMachineVisual` 필드는 다음처럼 연결해.

- Sprite Renderer: 같은 오브젝트의 `SpriteRenderer`
- Idle Sprite: 비가동 이미지 1장
- Active Frames: Size를 `4`로 설정하고 가동 이미지 4장을 재생 순서대로 등록
- Frames Per Second: 우선 `8` 권장

이 방식은 별도의 Animator Controller나 Animation Clip이 필요 없어.
제작이 시작되면 첫 번째 프레임부터 반복 재생하고, 재료 부족이나 출력 막힘으로 정지하면 즉시 Idle Sprite로 돌아가.

### InputBuffer

빈 자식 오브젝트를 만들고 `BuildingInventory`를 붙여.

- Slot Count: 우선 `1` 권장

### OutputBuffer

다른 빈 자식 오브젝트를 만들고 `BuildingInventory`를 붙여.

- Slot Count: 우선 `1` 권장

입력과 출력에는 반드시 서로 다른 `BuildingInventory`를 연결해.

## 3. 기본 방향

제련기 프리팹의 기본 방향은 오른쪽이야.

```text
입력 벨트 → [ 입력 칸 | 출력 칸 ] → 출력 벨트
```

- 크기: `2 x 1`
- 입력: 뒤쪽 점유 칸
- 출력 원점: 앞쪽 점유 칸
- 실제 출력 대상: 출력 원점 바로 다음 칸

R키로 회전하면 입력과 출력 방향도 함께 회전해.

## 4. BuildingPlacer에 등록하기

`BuildingPlacer` 인스펙터의 `Building Recipes` 리스트에 6번째 항목을 추가해.
인덱스는 `5`야.

권장 설정은 다음과 같아.

- Building Name: `Smelter`
- Prefab: 만든 제련기 프리팹
- Cost Item Type: 원하는 건설 재료
- Cost Amount: 원하는 수량
- Footprint Size: `2, 1`
- Require Resource On Anchor: `false`

`Smelter Build Recipe Index`는 기본값 `5`로 추가되어 있어.
게임 중 숫자 `6`을 누르면 제련기 설치 모드가 시작돼.

## 5. 동작 순서

```text
철광석 벨트 유입
→ 입력 버퍼 저장
→ 레시피 재료와 출력 공간 확인
→ 2초 동안 제작
→ 철광석 1개 소모
→ 출력 버퍼에 철주괴 1개 생성
→ 출력 벨트가 받을 수 있을 때 배출
```

출력 벨트가 막히면 철주괴는 출력 버퍼에 남아.
출력 버퍼가 가득 차면 다음 제작은 시작하지 않아.
레시피 재료가 아닌 아이템은 입력받지 않아.

## 6. 테스트 체크리스트

- 숫자 6으로 제련기를 설치할 수 있음
- R키 회전 후에도 입력·출력 방향이 맞음
- 철광석만 입력받음
- 철광석 1개가 2초 후 철주괴 1개로 바뀜
- 출력 벨트가 없으면 완성품이 출력 버퍼에 남음
- 출력 버퍼가 가득 차면 제작이 멈춤
- 출력 벨트를 연결하면 보관 중인 철주괴가 다시 배출됨
- F키로 해체하면 입력 버퍼와 출력 버퍼의 아이템이 플레이어에게 반환됨
- 가동 중에는 4프레임 Active Animation이 반복되고, 정지 중에는 Idle Sprite가 표시됨

## 현재 범위

이번 제련기는 프리팹 하나당 레시피 하나를 고정해서 사용하는 1차 구조야.
철·구리·금 제련기를 각각 만들려면 같은 프리팹을 복제하고 다른 `RecipeData`를 연결하면 돼.
이후 제작 UI가 필요해지는 시점에 레시피 선택 방식으로 확장할 수 있어.

## 7. 저장소가 0.5칸 왼쪽으로 밀릴 때

저장소가 정확히 반 칸 왼쪽으로 보이는 가장 흔한 원인은 `Building Recipes`의 저장소 항목이 `1 x 1`로 설정된 상태에서 2칸 너비 스프라이트를 사용하는 경우야.

먼저 `BuildingPlacer > Building Recipes > Storage`에서 아래 값을 확인해.

- Footprint Size: `2, 1`
- 저장소 프리팹 루트 Transform Position: `0, 0, 0`
- 저장소의 시각 자식 오브젝트 Local Position: `0, 0, 0`
- 2칸 너비 스프라이트의 Pivot: `Center`

현재 배치 코드는 점유하는 모든 셀의 중앙에 프리팹 루트를 놓으므로, `2 x 1`이라면 별도의 0.5 보정값이 필요하지 않아.
`Footprint Size`가 `1 x 1`이면 2칸짜리 그림의 중심이 한 칸 중심에 놓여 정확히 반 칸 왼쪽으로 튀어나와 보여.

Footprint가 이미 `2, 1`인데도 밀려 있다면 코드가 아니라 프리팹 또는 스프라이트 피벗 문제야. 이때 루트 위치를 억지로 옮기지 말고, `Visual` 자식의 Local Position과 Sprite Editor의 Pivot을 중앙으로 맞추는 편이 입력 칸·충돌·해체 판정을 어긋나지 않게 해.

## 입력 아이템 필터

입력 벨트의 아이템은 현재 연결된 레시피의 `Inputs` 목록에 포함된 경우에만 들어가.
목록에 없는 아이템은 수신 함수가 `false`를 반환하므로 파괴되거나 저장되지 않고 벨트 끝에 그대로 남아.

`InputBuffer`에는 `BuildingInventory`만 붙이고, 모든 아이템을 받는 `StorageInputReceiver`는 붙이지 마.
`StorageInputReceiver`가 같은 입력 칸에 등록되면 제작 건물의 레시피 필터를 우회할 수 있어.
