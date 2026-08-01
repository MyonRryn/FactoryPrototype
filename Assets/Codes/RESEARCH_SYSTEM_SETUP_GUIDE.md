# MOTE 연구 시스템 적용 가이드

## 1. 데이터 컴파일

새로 추가된 `Data/Source/research.json`에는 구글 스프레드시트의 1티어 연구 5개가 들어 있어.

Unity에서 다음 메뉴를 실행해.

```text
MOTE → Data → Compile All
```

컴파일이 끝나면 아래 에셋이 생성돼.

```text
Assets/Resources/MOTE/ResearchCatalog.asset
Assets/.../Data/Generated/Research/*.asset
```

`프레임`과 `콘크리트`도 연구 재료로 필요해서 `items.json`과 `ItemType`에 추가했어. 아직 아이콘이 없다면 텍스트만 표시되고, 나중에 `items.json`의 `iconId`와 `worldSpriteId`를 채우면 돼.

---

## 2. RobotSeat 설정

기존 `HubRobotSeat` 스크립트가 `ProximityInteractableBehaviour`를 상속하도록 바뀌었어. 그래서 Workbench와 Chest처럼 플레이어가 가까이 가면 자동으로 등록되고 `[E] 연구`가 떠.

권장 구조는 아래와 같아.

```text
Hub
├─ RobotDockPoint
├─ RobotDockZone
└─ RobotSeat
   ├─ Collider2D
   ├─ HubRobotSeat
   └─ ResearchStation       // 없어도 실행 중 자동 추가됨
```

`HubRobotSeat`에서 다음을 연결해.

```text
Seat Anchor     → RobotDockPoint 또는 로봇이 충전할 정확한 위치
Research Station → 같은 오브젝트의 ResearchStation, 비워도 자동 탐색
Research UI     → 씬의 ResearchUIController, 비워도 자동 탐색
```

`ResearchStation`에서 다음을 연결해.

```text
Robot               → 씬의 RobotFollower, 비워도 자동 탐색
Recharge Dock Point → Seat Anchor와 같은 위치
Research Catalog    → ResearchCatalog, 비워도 Resources에서 자동 로드
```

RobotSeat에 있던 Collider는 `BuildingPlacer.SetupHubPartCollision()`에서 기존처럼 활성화돼.

---

## 3. 연구 UI 권장 구조

`ResearchUIController`가 붙는 컨트롤러 오브젝트는 항상 활성화해두고, 실제로 껐다 켜는 패널을 자식 `Root`로 연결해.

```text
ResearchUIControllerObject
├─ ResearchUIController
└─ ResearchRoot
   ├─ CloseButton
   ├─ LeftTierArea
   │  └─ TierContent
   ├─ RightArea
   │  ├─ ResearchTopArea
   │  │  └─ ResearchContent
   │  ├─ ResearchIcon
   │  ├─ ResearchNameText
   │  ├─ DescriptionText
   │  ├─ RechargeTimeText
   │  ├─ StatusText
   │  ├─ RequirementContent
   │  └─ ResearchButton
   └─ PlayerInventoryArea
      └─ PlayerInventoryGridUI
```

### 왼쪽 티어 버튼 프리팹

`ResearchTierButtonUI`를 붙이고 아래를 연결해.

```text
Button
Tier Text
Selected Indicator    // 선택 표시 오브젝트, 없어도 됨
Locked Indicator      // 잠금 표시 오브젝트, 없어도 됨
```

`TierContent`에는 `VerticalLayoutGroup`을 사용하는 게 좋아.

### 위쪽 연구 버튼 프리팹

`ResearchEntryButtonUI`를 붙이고 아래를 연결해.

```text
Button
Icon Image
Name Text
State Text
Selected Indicator
Completed Indicator
```

`ResearchContent`에는 `HorizontalLayoutGroup`을 사용해. 현재 1티어 데이터가 정확히 5개라 버튼 5개가 가로로 생성돼.

### 필요 아이템 프리팹

`ResearchRequirementSlotUI`를 붙이고 아래를 연결해.

```text
Button
Icon Image
Item Name Text
Amount Text
Hint Text
```

아이템 슬롯을 크게 만들고 `RequirementContent`에 `HorizontalLayoutGroup`이나 `GridLayoutGroup`을 사용하면 돼.

- 오른쪽 플레이어 인벤토리에서 아이템 스택을 클릭하면 현재 선택한 연구에 필요한 수량만 들어가.
- 필요 아이템 슬롯을 클릭하면 이미 넣은 해당 아이템을 전부 돌려받아.
- 필요한 수량이 모두 채워져야 `연구` 버튼이 활성화돼.

### ResearchUIController 연결

```text
Root                     → ResearchRoot
Close Button             → CloseButton
Tier Container           → TierContent
Tier Button Prefab       → ResearchTierButtonUI 프리팹
Research Container       → ResearchContent
Research Button Prefab   → ResearchEntryButtonUI 프리팹
Research Icon            → ResearchIcon
Research Name Text       → ResearchNameText
Description Text         → DescriptionText
Recharge Time Text       → RechargeTimeText
Status Text              → StatusText
Requirement Container    → RequirementContent
Requirement Slot Prefab  → ResearchRequirementSlotUI 프리팹
Research Button          → 실제 연구 버튼
Research Button Text     → 버튼 안의 TMP Text
Player Grid              → PlayerInventoryGridUI
```

---

## 4. 연구 완료와 재충전

연구 버튼을 누르면 다음 순서로 동작해.

```text
필요 아이템 확인
→ 넣어둔 아이템 소모
→ 연구 완료 저장
→ 해금 적용
→ 로봇이 충전 위치로 이동
→ 도착한 뒤 재충전 시간 시작
→ 재충전 완료 후 허브 안이면 정지, 허브 밖이면 플레이어 추적
```

재충전 중에는 다음 기능이 모두 막혀.

```text
다른 연구 재료 투입
넣은 연구 재료 회수
새 연구 실행
플레이어 추적
```

연구 UI를 열어 재충전 남은 시간을 확인하는 건 가능해.

---

## 5. 현재 적용된 해금

### 기초 채굴

완료 전에는 아래 건물이 건축 UI와 숫자 단축키에서 막혀.

```text
miner       채굴기
smelter     기초 제련기
constructor 기초 제작기
storage     저장소
```

### 허브 확장 I

완료하면 모든 `PlayerInventoryGridUI`의 표시 슬롯이 6칸 늘어나.

### 나머지 연구

아직 해당 기능이나 건물 자체가 코드에 없어서 해금 플래그만 저장해.

```csharp
ResearchProgression.IsFeatureUnlocked("scan");
ResearchProgression.IsFeatureUnlocked("basic_power");
ResearchProgression.IsFeatureUnlocked("hub_expansion_1");
ResearchProgression.IsFeatureUnlocked("beginner_constructor");
ResearchProgression.IsTierUnlocked(2);
```

나중에 바이오매스 연소기 건물의 ID를 `biomass_burner`로 추가하면 별도 수정 없이 기초 전력 연구에 자동 연결돼.

---

## 6. 테스트용 연구 초기화

완료 연구는 PlayerPrefs에 저장돼. 테스트 중 처음부터 다시 확인하려면 임시 버튼이나 디버그 코드에서 아래를 한 번 호출해.

```csharp
ResearchProgression.ResetProgressForDebug();
```

배포용 UI에서는 이 기능을 노출하지 않는 편이 좋아.
