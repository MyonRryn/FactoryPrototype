# MOTE Production UI Setup

이 패치는 제작기(ConstructorBuilding), 제련기(SmelterBuilding), 채굴기(MinerBuilding)의 공통 내부 UI를 추가해.

## 추가된 스크립트
- `UI/ProductionMachineUIController.cs`
- `UI/ProductionItemSlotUI.cs`
- `ProductionBuildingInteractable.cs`

## 수정된 스크립트
- `ConstructorBuilding.cs`
- `SmelterBuilding.cs`
- `MinerBuilding.cs`
- `MinerOutput.cs`

## UI가 기대하는 큰 구조

```text
ProductionMachineUI             <- 항상 활성, ProductionMachineUIController
└─ Root                         <- 평소 비활성
   ├─ MainPanel
   │  ├─ StatusLight
   │  ├─ MachineNameText
   │  ├─ RecipeDropdown
   │  ├─ CloseButton
   │  ├─ ProcessingFlow         <- 제작기/제련기
   │  │  ├─ InputSlots
   │  │  ├─ Arrow
   │  │  ├─ OutputSlots
   │  │  ├─ ProgressBar
   │  │  │  └─ Fill
   │  │  └─ TimeText
   │  └─ MinerFlow              <- 채굴기
   │     ├─ MinerSlot
   │     ├─ ProgressBar
   │     │  └─ Fill
   │     └─ TimeText
   └─ PlayerInventoryPanel
      ├─ Title
      └─ PlayerGrid
```

아이템 슬롯 프리팹:

```text
ProductionItemSlot
├─ ItemArea
│  ├─ ItemImage
│  └─ InternalAmountText
└─ RecipeAmountText
```

`ProductionItemSlot` 루트에는 `Button` + `ProductionItemSlotUI`를 붙여.

`ProductionMachineUIController`는 `Root`가 아니라 항상 활성인 부모 `ProductionMachineUI`에 붙이는 걸 권장해.
