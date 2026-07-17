# 제작기 설정 가이드

## 1. 추가된 코드

- `ConstructorBuilding.cs`
  - 2x2 제작기 입출력
  - 레시피 재료 저장·소비
  - 내부 아이템 경로 이동
  - 중앙에서 결과 아이템으로 변환
  - 출력 막힘 처리
  - 회전 처리
  - 해체 시 내부 아이템 회수
- `AlwaysLoopingSpriteAnimator.cs`
  - 상태와 관계없이 계속 도는 스프라이트 애니메이션
  - 같은 FPS/프레임 수를 사용하면 본체와 전면 덮개가 자동으로 동기화됨
- `BuildingPlacer.cs`
  - 숫자 7 제작기 설치
  - 설치 시 제작기 초기화
  - 고스트 물류 기능 비활성화
  - 해체 시 제작기 내부 재료 회수

## 2. 기본 방향과 이동 경로

회전하지 않은 2x2 제작기는 아래 구조를 기준으로 해.

```text
                  중앙에서
                결과물 변환
                       ↓
          (0,1) ───→ (1,1)
            ↑           │
            │           ↓
입력 ───→ (0,0)       (1,0) ───→ 출력
```

- 입력 벨트: `(0,0)` 왼쪽
- 입력 이동 방향: `Right`
- 출력 벨트: `(1,0)` 오른쪽
- 출력 이동 방향: `Right`
- 제작기의 회전과 함께 모든 칸과 방향도 같이 회전함

## 3. 권장 프리팹 구조

```text
Constructor
├─ BackVisual
├─ InternalItemRoot
├─ FrontCover
├─ InputBuffer
└─ OutputBuffer
```

### Constructor 루트

붙일 컴포넌트:

- `BuildingInstance`
- `ConstructorBuilding`
- 필요하면 `SortingGroup`

`ConstructorBuilding` 연결:

- Grid: 비워둬도 자동 검색하지만 직접 연결 권장
- Input Inventory: `InputBuffer`의 `BuildingInventory`
- Output Inventory: `OutputBuffer`의 `BuildingInventory`
- Item On Belt Prefab: 기존 `ItemOnBelt` 프리팹
- Internal Item Parent: `InternalItemRoot`
- Recipe: 별도로 만든 `MachineType.Constructor` 레시피
- Internal Item Sorting Order: `5` 권장

### InputBuffer / OutputBuffer

각 오브젝트에 서로 다른 `BuildingInventory`를 붙여.

간단한 제작기라면 각각 슬롯 1~2칸으로 시작해도 충분해.

## 4. 하단이 아이템을 가리게 하는 레이어 구조

한 장짜리 제작기 스프라이트만으로는 특정 부분만 아이템 위에 올라오게 할 수 없어.
제작기 그림을 아래 두 층으로 분리해야 해.

1. `BackVisual`
   - 아이템 뒤에 놓일 본체 그림
   - Sorting Order: `0`
2. 내부 아이템
   - `ConstructorBuilding`의 Internal Item Sorting Order
   - Sorting Order: `5`
3. `FrontCover`
   - 아이템을 가릴 하단 전면 부분만 남긴 그림
   - Sorting Order: `10`

```text
FrontCover       Order 10  ← 하단 덮개
Internal Item    Order 5
BackVisual       Order 0
```

이 구조면 아이템이 아래쪽을 지날 때 `FrontCover` 뒤로 자연스럽게 가려져.

### SortingGroup 사용

제작기 루트에 `SortingGroup`을 붙이면 제작기 내부의 상대적인 정렬이 더 안정적이야.
`BackVisual`, 내부 아이템, `FrontCover`는 같은 Sorting Layer 안에서 각각 0, 5, 10을 사용하면 돼.

## 5. 상시 4프레임 애니메이션

`BackVisual`에 다음을 붙여.

- `SpriteRenderer`
- `AlwaysLoopingSpriteAnimator`

설정:

```text
Frames Size: 4
Element 0~3: 제작기 본체 프레임
Frames Per Second: 8 정도
Frame Offset: 0
```

`FrontCover`의 하단 부분도 프레임마다 변한다면, 네 장 모두 하단 덮개만 따로 잘라서 `FrontCover`에도 같은 컴포넌트를 붙여.

```text
BackVisual Frames Per Second: 8
FrontCover Frames Per Second: 8
Frame Offset: 둘 다 0
```

두 애니메이터 모두 `Time.time`을 기준으로 프레임을 고르기 때문에 정확히 동기화돼.
하단 덮개가 움직이지 않는 그림이라면 `FrontCover`는 한 장짜리 정적 스프라이트로 두면 돼.

## 6. 레시피 설정

사용자가 별도로 만드는 레시피에서 아래 항목만 지켜.

```text
Machine Type: Constructor
Craft Time: 내부 아이템이 전체 경로를 도는 시간
Inputs: 필요한 재료
Outputs: 결과물
```

제작 중 화면에 보이는 입력 아이템은 `Inputs` 목록의 첫 번째 유효 아이템이야.
중앙에서 바뀌는 결과 아이템도 `Outputs` 목록의 첫 번째 유효 아이템이야.

여러 개의 재료나 결과 수량도 실제 인벤토리 계산에는 반영되지만, 이동 연출은 한 개의 대표 아이템으로 보여줘.

## 7. BuildingPlacer 설정

`Building Recipes`의 7번째 항목, 즉 인덱스 6에 제작기를 등록해.

```text
Building Name: Constructor
Prefab: 제작기 프리팹
Footprint Size: X 2, Y 2
Require Resource On Anchor: false
```

단축키는 숫자 `7`이야.

## 8. 테스트 항목

- 잘못된 재료는 입력받지 않는지
- `(0,0) → (0,1) → (1,1) → (1,0)`으로 이동하는지
- 두 윗칸 사이 중앙에서 결과물로 바뀌는지
- 출력 벨트가 없거나 막히면 `(1,0)`에서 대기하는지
- 출력이 열리면 벨트로 정상 이동하는지
- 회전 후에도 입출력 위치와 내부 경로가 함께 회전하는지
- 하단 이동 중 `FrontCover`에 가려지는지
- 제작 여부와 무관하게 4프레임 애니메이션이 계속 도는지
- 해체 시 입력 버퍼, 제작 중 재료, 출력 대기 아이템이 모두 회수되는지

## 입력 아이템 필터

입력 벨트의 아이템은 현재 연결된 레시피의 `Inputs` 목록에 포함된 경우에만 들어가.
목록에 없는 아이템은 수신 함수가 `false`를 반환하므로 파괴되거나 저장되지 않고 벨트 끝에 그대로 남아.

`InputBuffer`에는 `BuildingInventory`만 붙이고, 모든 아이템을 받는 `StorageInputReceiver`는 붙이지 마.
`StorageInputReceiver`가 같은 입력 칸에 등록되면 제작 건물의 레시피 필터를 우회할 수 있어.
