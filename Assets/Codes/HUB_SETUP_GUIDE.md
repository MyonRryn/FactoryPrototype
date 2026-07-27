# MOTE 허브 설치 가이드

## 0. 셀 번호

가로 5 × 세로 3은 총 15칸이므로 인덱스는 `0~14`야.

```text
┌────┬────┬────┬────┬────┐
│  0 │  1 │  2 │  3 │  4 │
│    │로봇│작업│상자│    │
├────┼────┼────┼────┼────┤
│  5 │  6 │  7 │  8 │  9 │
├────┼────┼────┼────┼────┤
│ 10 │ 11 │ 12 │ 13 │ 14 │
└────┴────┴────┴────┴────┘
```

허브는 회전하지 않고 항상 이 방향으로만 설치돼. 허브 설치 중에는 `R`키를 눌러도 방향이 바뀌지 않아.

또한 허브는 전체 공정에 하나만 설치할 수 있어. 이미 허브가 있다면 8번 키로 설치 모드에 들어가지 않으며, 기존 허브를 해체하면 다시 설치할 수 있어.

---

## 1. 허브 프리팹

권장 계층은 다음과 같아.

```text
Hub
├─ FloorVisual
├─ RobotSeat
├─ Workbench
└─ Chest
```

### Hub 루트 컴포넌트

- `BuildingInstance`
- `HubBuilding`
- `PlayerPassableBuilding`
- `BuildingInventory`
  - Slot Count: `12`

`HubBuilding`의 RequireComponent 때문에 `BuildingInstance`, `PlayerPassableBuilding`은 자동으로 붙을 수 있어.

### 자식 컴포넌트

- `RobotSeat`: `HubRobotSeat`
- `Workbench`: `HubWorkbench`
- `Chest`: `HubChest`

### HubBuilding / Interactive Cells

리스트 크기를 3으로 만들고 다음처럼 연결해.

| Cell Index | Target |
|---:|---|
| 1 | RobotSeat의 `HubRobotSeat` |
| 2 | Workbench의 `HubWorkbench` |
| 3 | Chest의 `HubChest` |

Target에는 GameObject가 아니라 해당 MonoBehaviour 컴포넌트를 드래그해.

---

## 2. BuildingPlacer

`Building Recipes`에 허브 항목을 8번째, 인덱스 7로 추가해.

- Building Name: `Hub`
- Prefab: 허브 프리팹
- Cost: 원하는 값
- Footprint Size: `(5, 3)`
- Require Resource On Anchor: `false`

수정 코드에서는 기본적으로 `8`키가 `hubBuildRecipeIndex = 7`을 사용해.

- 허브 회전: 불가능, 항상 Rotation Index `0`
- 최대 설치 수: 전체 공정에 `1개`
- 재설치 조건: 기존 허브를 해체한 뒤 가능

`PlayerPassableBuilding`이 붙은 허브는 5×3 설치 공간을 차지해. 허브 바닥의 Collider는 꺼지지만, `RobotSeat`, `Workbench`, `Chest` 아래의 Collider는 활성화되어 세 기능물은 통과할 수 없어.

---

## 3. 작업대 레시피

기존 `RecipeData`를 그대로 사용해.

작업대에서 사용할 RecipeData의 설정은 다음과 같아.

- Machine Type: `Workbench`
- Craft Time: 버튼을 한 사이클 누르는 시간
- Inputs: 플레이어 인벤토리에서 소모할 아이템
- Outputs: 플레이어 인벤토리에 들어갈 결과물

`MachineType.Workbench`는 기존 ScriptableObject의 enum 숫자가 밀리지 않도록 enum 마지막에 추가했어.

허브 프리팹의 `HubWorkbench / Available Recipes`에 작업대 레시피들을 연결해.

---

## 4. 작업대 UI 계층

`WorkbenchUIController`가 붙은 오브젝트는 항상 활성 상태로 두고, 실제 패널만 Root에 연결해서 비활성화해야 해.

```text
Canvas
└─ WorkbenchUISystem                ← 활성 상태
   ├─ WorkbenchUIController
   └─ WorkbenchPanel                ← Root, 시작 시 비활성
      ├─ RecipeListPanel
      │  └─ ScrollView
      │     └─ Viewport
      │        └─ Content
      ├─ RecipeDetailPanel
      │  ├─ RecipeIcon
      │  ├─ RecipeNameText
      │  ├─ CraftTimeText
      │  ├─ OutputText
      │  ├─ IngredientContent
      │  ├─ StatusText
      │  └─ HoldCraftButton
      │     └─ ProgressFill
      ├─ PlayerInventoryPanel
      │  └─ PlayerInventoryGridUI
      └─ CloseButton
```

### 레시피 목록 프리팹

`WorkbenchRecipeEntryUI`를 붙이고 다음을 연결해.

- Button
- Icon Image
- Name Text

ScrollView의 Content에는 `VerticalLayoutGroup`과 `ContentSizeFitter`를 두면 돼.

### 재료 행 프리팹

`WorkbenchIngredientRowUI`를 붙이고 다음을 연결해.

- Icon Image
- Item Name Text
- Amount Text

표시는 `현재 보유량 / 필요 수량` 형식이야.

### 길게 누르기 버튼

버튼 오브젝트에 `HoldCraftButtonUI`를 붙여.

- Progress Fill: Image Type을 `Filled`로 설정
- Progress Text: `길게 눌러 제작`을 표시할 TMP Text

버튼에서 손을 떼거나 포인터가 버튼 밖으로 나가면 미완성 진행도는 0으로 돌아가.
누르고 있는 동안 한 사이클이 끝날 때마다 한 번 제작하고, 재료가 남아 있으면 다음 사이클을 바로 시작해.

---

## 5. 상자 UI 계층

상자 역시 컨트롤러 오브젝트는 활성 상태로 두고 실제 패널만 Root로 연결해.

```text
Canvas
└─ ChestUISystem                    ← 활성 상태
   ├─ ChestUIController
   └─ ChestPanel                    ← Root, 시작 시 비활성
      ├─ ChestInventoryPanel
      │  └─ BuildingInventoryGridUI
      ├─ PlayerInventoryPanel
      │  └─ PlayerInventoryGridUI
      ├─ HintText
      └─ CloseButton
```

상자 슬롯은 루트 허브의 `BuildingInventory`에 저장돼. Slot Count를 12로 설정하면 돼.

현재 동작은 다음과 같아.

- 플레이어 슬롯 클릭: 해당 표시 스택을 상자로 이동
- 상자 슬롯 클릭: 해당 상자 슬롯 전체를 플레이어에게 이동
- 상자가 가득 차면 들어갈 수 있는 수량만 이동
- Escape 또는 CloseButton으로 닫기

---

## 6. 인벤토리 슬롯 버튼 프리팹

상자와 작업대 오른쪽 인벤토리가 함께 쓰는 프리팹이야.

- 루트: `Button`
- 컴포넌트: `InventorySlotButtonUI`
- 자식: Icon Image, Amount TMP Text, 선택 사항인 Name TMP Text

`PlayerInventoryGridUI`의 Slot Count는 기존 인벤토리 UI와 맞춰 `24`로 두면 돼.

플레이어 인벤토리의 실제 데이터 구조는 기존처럼 아이템별 총수량 딕셔너리야. UI에서만 `maxStack` 기준으로 여러 칸에 나눠 보여줘.

---

## 7. 입력 잠금

작업대나 상자 UI가 열려 있는 동안 다음 동작이 막혀.

- 플레이어 WASD 이동
- 건물 설치/해체 단축키
- 월드 좌클릭 상호작용
- I키로 일반 인벤토리 열기

Escape로 현재 모달 UI를 닫으면 다시 입력할 수 있어.

---

## 8. 해체

허브 루트의 `BuildingInventory`에 상자 아이템이 들어 있으므로, 기존 해체 로직의 일반 저장소 회수 분기를 통해 플레이어 인벤토리로 반환돼.

따라서 `BuildingInventory`는 반드시 허브 루트에 두는 편이 안전해.

---

## 9. 필요한 EventSystem

`HoldCraftButtonUI`, 레시피 버튼, 인벤토리 슬롯 버튼은 Unity UI 포인터 이벤트를 사용해.
씬에 `EventSystem`이 하나 있어야 해.


---

## 10. 허브 내부 충돌 설정

허브는 **바닥만 통과 가능**하고 아래 세 기능물은 플레이어를 막아.

```text
Hub                         ← 바닥/루트 Collider는 비활성화
├─ FloorVisual              ← 통과 가능
├─ RobotSeat                ← 충돌함
├─ Workbench                ← 충돌함
└─ Chest                    ← 충돌함
```

설치될 때 `BuildingPlacer`가 다음 순서로 처리해.

1. 허브 아래의 모든 `Collider2D`를 먼저 비활성화해.
2. `HubRobotSeat`, `HubWorkbench`, `HubChest`가 붙은 오브젝트 아래의 Collider만 다시 활성화해.
3. 해당 기능물에 Collider가 하나도 없다면 기본 `0.9 × 0.9` 크기의 `BoxCollider2D`를 자동 생성해.
4. 기능물 Collider의 `Is Trigger`는 자동으로 꺼져.

자동 생성 크기는 `BuildingPlacer / Hub Part Collision`에서 조절할 수 있어.

- Default Hub Part Collider Size: 기본 `(0.9, 0.9)`
- Default Hub Part Collider Offset: 기본 `(0, 0)`

이미 각 기능물에 `BoxCollider2D`를 직접 넣었다면 그 크기와 Offset이 유지돼. 이미지보다 충돌 범위가 크거나 작다면 각 자식의 Collider를 직접 조절하는 편이 좋아.

`PlayerMovement`에서 `Use Obstacle Layer Mask`를 켰다면 허브 기능물의 Layer가 `Obstacle Layer Mask`에 포함되어야 실제로 막혀.

---

## 11. 플레이어 근접 상호작용

Player 오브젝트에 `PlayerInteractionController`를 추가해.

```text
Player
├─ PlayerInventory
├─ PlayerMovement
├─ SimpleMining
└─ PlayerInteractionController
```

`PlayerInteractionController`의 권장 설정은 다음과 같아.

- Player Inventory: Player의 `PlayerInventory`
- Simple Mining: Player의 `SimpleMining`
- Interaction Prompt UI: 아래에서 만들 `InteractionPromptUI`
- Interaction Key: `E`
- Object Interaction Range: `1.5`

참조를 비워두면 같은 Player나 씬에서 자동 탐색하지만, 인스펙터에 직접 연결하는 편이 안전해. PlayerInteractionController를 빠뜨린 경우에도 `SimpleMining / Auto Add Interaction Controller`가 켜져 있으면 실행 시 자동으로 추가돼.

대상 우선순위는 다음과 같아.

1. 작업대 또는 상자
2. 채굴 가능한 광물

그래서 작업대·상자와 광물이 동시에 범위 안에 있어도 E를 누르면 UI가 먼저 열려.

- 작업대: E 한 번 → 작업대 UI 열기
- 상자: E 한 번 → 상자 UI 열기
- 광물: E를 누르고 있기 → 쿨타임마다 반복 채굴

로봇 좌석은 현재 근접 상호작용 대상에 포함되지 않아. `HubRobotSeat`는 충돌만 하고, 로봇 시스템을 붙일 때 별도로 활성화하면 돼.

### 작업대와 상자의 기준점

`HubWorkbench`, `HubChest`에 다음 선택 필드가 새로 생겨.

- Interaction Point: 플레이어와의 거리 계산 기준점
- Prompt Anchor: E 안내 UI가 따라갈 위치
- Automatic Prompt Padding: Prompt Anchor가 없을 때 스프라이트 위에 더할 높이

둘 다 비워도 작동해.

- 거리 기준: 해당 오브젝트의 Transform 위치
- UI 기준: 자식 `SpriteRenderer`의 가장 위쪽

위치를 직접 잡고 싶다면 각각 빈 자식을 만들어 연결해.

```text
Workbench
├─ Visual
├─ InteractionPoint
└─ PromptAnchor             ← 이미지 위쪽에 배치
```

---

## 12. E 안내 UI 만들기

기존 `MainCanvas` 바로 아래에 패널 하나를 만들어.

```text
MainCanvas
└─ InteractionPrompt
   ├─ Image                 ← 선택 사항인 배경
   └─ PromptText            ← TextMeshProUGUI
```

`InteractionPrompt` 루트에 다음 컴포넌트를 붙여.

- `InteractionPromptUI`
- `CanvasGroup`은 RequireComponent로 자동 추가돼

`InteractionPromptUI` 필드를 연결해.

| 필드 | 연결 대상 |
|---|---|
| Canvas | `MainCanvas` |
| World Camera | 게임 카메라, 비우면 Main Camera 자동 탐색 |
| Prompt Rect | `InteractionPrompt` 자신의 RectTransform |
| Prompt Text | 자식 `PromptText` |
| Screen Offset | 기본 `(0, 12)` |

권장 RectTransform 설정은 다음과 같아.

- Anchor: 화면 중앙
- Pivot: `(0.5, 0.5)`
- Raycast Target: 배경 Image와 Text 모두 해제

오브젝트가 범위 안에 있을 때만 CanvasGroup Alpha가 1이 되고, 없으면 0으로 숨겨져.

표시 문구는 다음처럼 나와.

```text
[E] 작업대
[E] 상자
[E] 길게 눌러 채굴
```

---

## 13. 건물 아래 광물 채굴 차단

`BuildingPlacer`는 설치된 건물의 모든 점유 셀을 기록해. `SimpleMining`은 가장 가까운 광물을 찾을 때 이 셀들을 제외해.

따라서 다음 광물은 수동 채굴할 수 없어.

- 채굴기 아래의 광물
- 컨베이어나 저장소 등 일반 건물 아래의 광물
- 허브의 5×3 바닥 아래에 있는 모든 광물
- 허브의 작업대·상자·로봇 좌석 아래의 광물

허브 바닥은 플레이어가 걸을 수 있지만 **설치 공간은 점유하고 있으므로 채굴은 차단돼.**

Player의 `SimpleMining`에서 `Building Placer`에 씬의 `BuildingPlacer`를 연결해. 비워두면 자동 탐색해.

---

## 14. 최종 확인 순서

1. 허브를 광물이 있는 곳에 설치해.
2. 허브 바닥은 걸어 다닐 수 있는지 확인해.
3. RobotSeat, Workbench, Chest에는 몸이 막히는지 확인해.
4. 작업대 가까이 가면 `[E] 작업대`가 이미지 위에 뜨는지 확인해.
5. E를 한 번 눌러 작업대 UI가 열리는지 확인해.
6. 상자도 같은 방식으로 확인해.
7. 건물 없는 광물 가까이에서는 `[E] 길게 눌러 채굴`이 뜨는지 확인해.
8. E를 누르고 있을 때 기존 쿨타임으로 반복 채굴되는지 확인해.
9. 허브 또는 다른 건물 아래의 광물에는 안내가 뜨지 않고 채굴도 되지 않는지 확인해.
