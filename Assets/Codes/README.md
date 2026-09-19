# MOTE Codes

MOTE의 Unity C# 코드와 게임 데이터 소스를 기능별로 정리한 폴더다.

## 폴더 구조

```text
Codes/
├─ Building/                 # 건물 기능
│  ├─ Common/               # 건물 공통 기능과 인터페이스
│  ├─ Placement/            # 건물 배치
│  ├─ Constructor/          # 제작기
│  ├─ Conveyor/             # 컨베이어
│  ├─ Hub/                  # 허브, 작업대, 연구소
│  ├─ Merger/               # 병합기
│  ├─ Miner/                # 채굴기
│  ├─ Smelter/              # 제련기
│  ├─ Splitter/             # 분배기
│  └─ Storage/              # 저장소
├─ Core/                    # 공통 기반 타입
│  └─ Direction/            # 방향 계산
├─ Data/                    # 게임 데이터
│  ├─ Models/               # ItemData, RecipeData 등 데이터 모델
│  ├─ Catalogs/             # 데이터 카탈로그
│  ├─ Runtime/              # 런타임 데이터 조회
│  ├─ Source/               # 원본 JSON 데이터
│  │  └─ recipes/           # 레시피별 개별 JSON
│  └─ Generated/            # JSON으로 생성된 Unity 에셋
├─ Editor/
│  └─ DataCompiler/         # JSON → ScriptableObject 컴파일러
├─ Interaction/             # 근접 상호작용 공통 기능
├─ Logistics/               # 아이템 운송 공통 기능
├─ Player/                  # 플레이어 조작, 채굴, 인벤토리
│  └─ Companion/            # 동행 로봇
├─ Power/                   # 전력
├─ Research/                # 연구 진행 상태
├─ System/                  # 전역 시스템
│  ├─ Audio/
│  ├─ Camera/
│  └─ Visual/
├─ UI/                      # UI 기능
│  ├─ Building/
│  ├─ Common/
│  ├─ Feedback/
│  ├─ Interaction/
│  ├─ Inventory/
│  ├─ Production/
│  ├─ Research/
│  └─ Workbench/
└─ World/                   # 월드 기능
   ├─ Generation/           # 배경/시드 기반 광물 생성
   └─ Resource/             # 자원 맵
```

## 아이템 식별 방식

아이템의 런타임 타입은 `ItemData` 하나로 통일되어 있다.

- `ItemType` enum은 사용하지 않는다.
- 아이템 동일성 비교는 `ItemDataIdentity.Same(...)`을 사용한다.
- `Dictionary<ItemData, ...>`처럼 키 비교가 필요할 때는 `ItemDataComparer.Instance`를 사용한다.
- 가능하면 에셋 인스턴스 자체가 아니라 `ItemData.ItemId`를 기준으로 같은 아이템인지 판단한다.
- 런타임에서 정규화가 필요하면 `ItemDatabase.GetItemData(ItemData)`를 사용한다.

## 데이터 수정 흐름

`Data/Source`가 원본 데이터이며 `Editor/DataCompiler`가 `Data/Generated`의 Unity 에셋을 만든다.

아이템/건물/연구는 기존 단일 JSON을 사용하고, 레시피는 `Data/Source/recipes/*.json`에서 **파일 하나당 레시피 하나**를 읽는다. 레시피 JSON에는 `schemaVersion`이나 `recipes` 배열 래퍼가 필요 없다.

원본 데이터를 새로 추가하거나 수정할 때는 JSON을 수정한 뒤 데이터 컴파일러로 Generated 에셋을 갱신하는 흐름을 유지한다.

## 시드 기반 생성

`World/Generation/SeededOreGenerator.cs`의 시드 기반 광물 생성 기능은 현재 버전에서 유지한다.

기존 생성 규칙과 시드 동작은 유지하면서, 광물 종류 전달 방식만 `ItemType` 대신 `ItemData`를 사용하도록 변경되어 있다.

## 정리 원칙

- 씬/프리팹에 직접 붙을 수 있는 `MonoBehaviour`는 코드상 참조가 없다는 이유만으로 삭제하지 않는다.
- 확실히 사용되지 않는 구형 코드 경로만 제거한다.
- Unity `.meta` 파일은 스크립트와 함께 이동해 기존 GUID를 유지한다.
- 건물 전용 코드는 `Building/<건물 이름>/` 아래에 모은다.

자세한 변경 내용과 Unity 프로젝트 적용 시 확인할 점은 `MIGRATION_NOTES.md`를 참고한다.
