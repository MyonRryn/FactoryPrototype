# MOTE 코드 정리 내역 — 2026-09-18

## 1. ItemType 제거

기존 `ItemType` enum 기반 아이템 식별을 제거하고 `ItemData` 기반으로 통일했다.

주요 변경 대상:

- 플레이어/건물 인벤토리
- 컨베이어 운송 아이템
- 채굴기 산출물
- 제작기/제련기 레시피 입력
- 연구 재료
- 광물 맵
- 시드 기반 광물 생성
- 인벤토리/생산/연구 UI
- JSON 데이터 컴파일러

삭제된 레거시 코드:

- `ItemType.cs`
- `LegacyItemReference.cs`
- JSON/Generated ItemData의 `legacyType` 관련 필드

아이템 비교는 `ItemDataIdentity`와 `ItemDataComparer`를 기준으로 한다.

## 2. 제거한 미사용 기능

정적 참조 검사를 통해 현재 코드 경로에서 사용되지 않는 것이 확실한 부분만 제거했다.

- 구형 `ConveyorItem` 운송 경로
- `ConveyorVisualSet`
- `ConveyorBuilding` 안의 사용되지 않는 구형 단일 아이템 보관/전달 API

씬/프리팹 직렬화만으로 사용될 가능성이 있는 `MonoBehaviour`는 보수적으로 유지했다.

## 3. 유지한 기능

### SeededOreGenerator

시드 기반 자원 생성 기능은 유지했다.

생성 알고리즘과 시드 처리 방식은 바꾸지 않았으며, 자원 종류만 `ItemData`를 직접 전달하도록 수정했다.

### 호환용 런타임 보조 코드

프리팹/씬 정보가 이번 코드 압축 파일에 포함되어 있지 않아 실제 직렬화 사용 여부를 확인할 수 없는 일부 보조 로직은 유지했다.

대표적으로 채굴기 fallback 처리와 HubWorkbench의 추가 레시피 목록처럼 Unity Inspector에서 연결될 수 있는 항목은 삭제하지 않았다.

## 4. 폴더 구조 변경

건물 코드는 아래 규칙으로 이동했다.

```text
Codes/Building/<건물 이름>/
```

공통 건물 기능은 `Building/Common`, 배치 기능은 `Building/Placement`에 둔다.

나머지 코드는 Data, Logistics, Player, UI, World, System 등 역할 기준으로 분리했다.

기존 `.meta` 파일을 각 스크립트와 함께 이동했기 때문에 Unity GUID는 유지된다.

## 5. 프로젝트에 적용한 뒤 확인할 것

이 압축 파일에는 Unity 씬/프리팹 전체가 없기 때문에 코드 밖의 직렬화 참조까지 자동 검증할 수는 없다.

프로젝트에 덮어쓴 뒤 다음 항목을 한 번 확인한다.

1. Unity Console에서 컴파일 오류가 없는지 확인
2. Inspector에서 Missing Script가 생기지 않았는지 확인
3. 과거 `ItemType` enum을 직접 저장하던 커스텀 컴포넌트가 별도로 존재한다면 `ItemData` 참조를 다시 지정
4. 채굴기 설치 후 광물 종류가 올바르게 연결되는지 확인
5. 컨베이어 → 병합기/분배기 → 저장소/생산 건물 물류 흐름 확인
6. 연구 재료 납품과 작업대/제작기/제련기 레시피 표시 확인
7. 같은 `ItemId`를 가진 ItemData가 서로 다른 에셋 인스턴스여도 같은 아이템으로 처리되는지 확인


## 레시피 소스 분리

- 기존 `Data/Source/recipes.json` 단일 파일을 제거했다.
- 레시피는 `Data/Source/recipes/<recipeId>.json` 형식으로 관리한다.
- 각 파일의 루트에는 레시피 객체 하나만 둔다.
- `MOTE/Data/Compile Recipes`와 자동 데이터 컴파일은 해당 폴더의 모든 `.json`을 합쳐 `RecipeCatalog`를 만든다.
- 레시피 JSON 추가/수정/삭제/이동 시 자동 재컴파일 대상이 된다.

## 6. 정적 검사 결과

정리 후 다음 항목을 확인했다.

- `ItemType` 참조 없음
- `LegacyItemReference` 참조 없음
- `legacyType` 직렬화 필드 없음
- `ConveyorItem` 참조 없음
- `ConveyorVisualSet` 참조 없음
- `Data/Source`의 모든 JSON 파싱 성공
- C# 괄호/전처리기 기본 구조 검사 통과

실제 Unity 컴파일과 씬/프리팹 직렬화 검증은 Unity Editor에서 최종 확인이 필요하다.
