# MOTE 건축 UI · 건물 JSON 설정 가이드

## 1. 이번 구조의 기준

건물 정보는 `Data/Source/buildings.json`이 원본이야.

JSON을 저장하면 `GameDataAssetPostprocessor`가 자동으로 전체 데이터를 컴파일하고, 아래 에셋을 만들어.

- 개별 건물 데이터: `Data/Generated/Buildings/*.asset`
- 런타임 카탈로그: `Assets/Resources/MOTE/BuildingCatalog.asset`

수동 컴파일은 Unity 상단 메뉴에서 할 수 있어.

- `MOTE > Data > Compile Buildings`
- `MOTE > Data > Compile All`

`BuildingPlacer`는 실행할 때 `BuildingCatalog`를 자동으로 읽기 때문에, 기존 Inspector의 단일 건축 비용 목록을 직접 관리하지 않아도 돼.

---

## 2. buildings.json 필드

```json
{
  "id": "merger",
  "name": "병합기",
  "category": "물류",
  "categoryOrder": 1,
  "displayOrder": 1,
  "quickSlot": 3,
  "prefabId": "Merger",
  "iconId": "",
  "footprintWidth": 1,
  "footprintHeight": 1,
  "requireResourceOnAnchor": false,
  "allowRotation": true,
  "costs": [
    {
      "itemId": "iron_plate",
      "amount": 3
    },
    {
      "itemId": "iron_rod",
      "amount": 2
    }
  ],
  "unlockTier": 0,
  "description": "세 방향의 입력을 하나로 합친다.",
  "disabled": false
}
```

### 필드 의미

- `id`: 건물 고유 ID. 영문 소문자, 숫자, `_`만 사용할 수 있어.
- `name`: UI에 표시할 이름이야.
- `category`: 건축 UI의 카테고리 이름이야. 같은 문자열끼리 한 카테고리로 묶여.
- `categoryOrder`: 카테고리 순서야. 낮을수록 먼저 나와.
- `displayOrder`: 같은 카테고리 안에서 건물 순서야.
- `quickSlot`: 기존 숫자 단축키야. `1~8`은 해당 숫자 키, `0`은 단축키 없음이야. 중복할 수 없어.
- `prefabId`: 프로젝트 안의 **프리팹 파일명 또는 프리팹 이름과 정확히 같아야 해.**
- `iconId`: 건축 UI 아이콘 Sprite 이름이야. 비워두면 프리팹에서 처음 찾은 SpriteRenderer의 Sprite를 사용해.
- `footprintWidth`, `footprintHeight`: 회전 전 기준 점유 칸 크기야.
- `requireResourceOnAnchor`: `true`면 기준 칸에 광맥이 있어야 설치할 수 있어.
- `allowRotation`: `false`면 R 회전을 막아.
- `costs`: 건축 재료 배열이야. 여러 종류를 자유롭게 넣을 수 있어.
- `unlockTier`: 이후 연구·해금 시스템에서 사용할 수 있는 값이야. 현재 UI는 별도 필터링하지 않아.
- `description`: 이후 상세 설명 UI에 사용할 수 있어.
- `disabled`: `true`면 컴파일 대상에서 제외돼.

압축 파일에 들어 있는 비용 값은 작동 예시이자 임시 밸런스야. 실제 비용에 맞게 바꾸면 돼.

---

## 3. prefabId 확인

현재 예시 JSON에는 아래 이름을 넣어뒀어.

- `Miner`
- `Conveyor`
- `Merger`
- `Splitter`
- `Storage`
- `Smelter`
- `Constructor`
- `Hub`

프로젝트의 실제 프리팹 파일명이 다르면 `prefabId`만 실제 이름으로 바꿔야 해.

컴파일 후 Console에 아래 경고가 나오면 이름이 맞지 않는 상태야.

```text
[Building Compiler] '건물ID'의 prefabId 프리팹을 찾지 못했어
```

---

## 4. 건축 메뉴 UI 배치

건축 메뉴는 **왼쪽 카테고리 영역**과 **오른쪽 건물 영역**을 완전히 분리해서 구성해.

```text
Canvas
└─ BuildingMenuController                 ← 항상 활성화, BuildingMenuUI
   └─ BuildingMenuPanel                   ← root
      ├─ Header
      │  ├─ TitleText                     ← "건축"
      │  └─ CloseButton                   ← 선택 사항
      └─ Body                             ← Horizontal Layout Group
         ├─ CategoryPanel                 ← 왼쪽 고정 폭
         │  └─ CategoryScrollView
         │     └─ Viewport
         │        └─ CategoryContainer    ← 세로 카테고리 버튼 생성
         └─ BuildingPanel                 ← 중앙부터 오른쪽 전체
            ├─ SelectedCategoryText
            ├─ BuildingScrollView
            │  └─ Viewport
            │     └─ BuildingContainer    ← 건물 카드 그리드 생성
            └─ EmptyCategoryMessage       ← 선택 사항
```

### Body

`Body`에는 `Horizontal Layout Group`을 붙여.

- Child Alignment: Upper Left
- Spacing: `16~24`
- Control Child Size Width: 켬
- Control Child Size Height: 켬
- Child Force Expand Width: 켬
- Child Force Expand Height: 켬

### 왼쪽 CategoryPanel

`CategoryPanel`은 메뉴 왼쪽에 고정된 좁은 영역이야. `Layout Element`를 붙여.

- Preferred Width: `180~240`
- Flexible Width: `0`

`CategoryContainer`에는 아래 컴포넌트를 붙여.

- `Vertical Layout Group`
  - Child Alignment: Upper Center
  - Spacing: `6~10`
  - Control Child Size Width: 켬
  - Control Child Size Height: 켬
  - Child Force Expand Width: 켬
  - Child Force Expand Height: 끔
- `Content Size Fitter`
  - Vertical Fit: Preferred Size

따라서 카테고리는 아래처럼 왼쪽에 세로로 쌓여.

```text
[생산]
[물류]
[저장]
[특수]
```

### 오른쪽 BuildingPanel

`BuildingPanel`에는 `Layout Element`를 붙여.

- Flexible Width: `1`

`BuildingContainer`에는 `Grid Layout Group`을 붙여.

- Cell Size: 예시 `160 × 190`
- Spacing: 예시 `12 × 12`
- Start Corner: Upper Left
- Start Axis: Horizontal
- Child Alignment: Upper Left
- Constraint: 화면 크기에 맞춰 `Fixed Column Count`
- Constraint Count: 1920×1080 기준 `4~5`

이 영역에는 **현재 선택한 카테고리에 속한 건물만** 중앙부터 오른쪽 방향으로 나열돼. 카테고리를 누르면 왼쪽 목록은 그대로 있고, 오른쪽 건물 카드들만 교체돼.

### BuildingMenuUI 연결

- `Root`: `BuildingMenuPanel`
- `Building Placer`: 씬의 `BuildingPlacer`
- `Category Container`: 왼쪽 `CategoryScrollView/Viewport/CategoryContainer`
- `Category Button Prefab`: `BuildingCategoryButtonUI`가 붙은 세로 버튼 프리팹
- `Building Container`: 오른쪽 `BuildingScrollView/Viewport/BuildingContainer`
- `Building Button Prefab`: `BuildingEntryButtonUI`가 붙은 건물 카드 프리팹
- `Selected Category Text`: 오른쪽 상단의 현재 카테고리 제목. 선택 사항이야.
- `Empty Category Message`: 건물이 없는 카테고리에서 보여줄 오브젝트. 선택 사항이야.
- `Toggle Key`: 기본 Q

### 카테고리 버튼 프리팹

카테고리 버튼은 가로로 넓고 세로로 낮게 만드는 편이 좋아.

```text
CategoryButton
├─ SelectedIndicator    ← 선택 시 보이는 배경 또는 왼쪽 막대
└─ LabelText
```

`BuildingCategoryButtonUI` 연결은 아래와 같아.

- `Button`: 자기 Button
- `Label Text`: 카테고리 이름 TMP Text
- `Selected Indicator`: 현재 카테고리임을 나타낼 오브젝트. 연결하지 않아도 선택된 버튼은 비활성 상태로 표시돼.

### 건물 카드 프리팹

```text
BuildingCardButton
├─ IconImage
└─ NameText
```

`BuildingEntryButtonUI` 연결은 아래와 같아.

- `Button`: 자기 Button
- `Icon Image`: 건물 아이콘 Image
- `Name Text`: 건물 이름 TMP Text

건물 카드는 카테고리 버튼과 다르게, 아이콘이 중심인 정사각형 또는 세로형 카드로 두면 구분이 선명해.

## 5. 건축·해체 재료 HUD 배치

권장 구조는 아래와 같아.

```text
Canvas
└─ BuildingCostController       ← 항상 활성화, BuildingCostUI
   └─ BuildingCostPanel         ← root, 화면 중앙 아래
      ├─ TitleText
      └─ RowContainer
```

`BuildingCostPanel`의 RectTransform은 아래처럼 두면 돼.

- Anchor: Bottom Center
- Pivot: `(0.5, 0)`
- Pos Y: 대략 `120~180`

### BuildingCostUI 연결

- `Root`: `BuildingCostPanel`
- `Title Text`: 제목 TMP Text
- `Row Container`: 재료 행이 생성될 부모
- `Row Prefab`: `BuildingCostRowUI`가 붙은 행 프리팹
- `Player Inventory`: 플레이어 인벤토리

그리고 씬의 `BuildingPlacer`에 있는 `Building Cost UI`에도 이 컴포넌트를 연결해야 해.

### 재료 행 프리팹

`BuildingCostRowUI`를 붙이고 아래를 연결해.

- `Icon Image`: 아이템 아이콘
- `Item Name Text`: 아이템 이름
- `Amount Text`: 수량

건축 중에는 `현재 보유량 / 필요량`으로 표시되고, 해체 중에는 `+회수량`으로 표시돼.

---

## 6. 조작 결과

- Q: 건축 UI 열기·닫기
- 숫자 1~8: `quickSlot`에 연결된 건물의 건축 모드 바로 전환
- 건물 버튼 선택: 건축 UI를 닫고 해당 건축 모드 시작
- R: 회전 가능한 건물 회전
- 좌클릭: 설치
- 설치 성공 후: 같은 건물의 건축 모드 유지
- 우클릭: 건축 모드 해제
- F: 기존 방식 그대로 해체 모드 전환
- 해체 모드에서 건물에 마우스를 올림: 해체 시 회수할 모든 건축 재료 표시
- 해체 좌클릭 후: 해체 모드 유지
- 해체 우클릭: 해체 모드 해제

해체 환급량은 `BuildingPlacer`의 `Dismantle Refund Rate`를 각 재료에 곱한 뒤 내림 처리해.

---

## 7. 적용할 때 확인할 점

1. `buildings.json`의 `itemId`는 반드시 `items.json`에 존재해야 해.
2. `prefabId`는 실제 프리팹 이름과 맞아야 해.
3. UI 컨트롤러와 껐다 켤 Root 패널을 같은 오브젝트로 두면 Q 입력을 받을 컴포넌트까지 비활성화돼. 반드시 부모 컨트롤러와 자식 패널로 나눠야 해.
4. 컴파일 후 `Resources/MOTE/BuildingCatalog.asset`이 생성됐는지 확인해.
5. 건물 프리팹 자체의 기존 `BuildingInstance`는 그대로 둬도 되고, 없으면 설치 순간 자동으로 추가돼.
6. 허브는 기존 규칙대로 하나만 설치할 수 있어. 하나를 설치한 뒤에도 모드는 유지되지만 고스트가 설치 불가 상태로 표시돼.
