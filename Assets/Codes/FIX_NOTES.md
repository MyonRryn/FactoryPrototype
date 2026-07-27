# 허브 충돌·근접 상호작용·채굴 차단 수정

## 수정된 문제

1. 허브 전체가 `PlayerPassableBuilding`으로 처리되어 작업대·상자·로봇 좌석 Collider까지 비활성화되던 문제
2. 허브 상호작용이 E가 아니라 해당 셀 마우스 클릭으로만 실행되던 문제
3. 상호작용 가능 대상 위에 E 안내가 없던 문제
4. 건물이나 허브 바닥 아래의 광물을 수동 채굴할 수 있던 문제

## 새 동작

- 허브 바닥: 이동 가능
- RobotSeat / Workbench / Chest: 이동 충돌
- Workbench / Chest: 가까이에서 E 한 번
- 광물: 가까이에서 E 홀드
- 대상 위에 `[E] ...` 안내 UI 표시
- Workbench / Chest가 광물보다 상호작용 우선
- 모든 설치 건물의 점유 셀 아래 광물 채굴 차단
- 허브 5×3 바닥 아래 광물도 채굴 차단

## 반드시 확인할 Unity 설정

- MainCanvas 아래에 `InteractionPromptUI` 생성
- Player에 `PlayerInteractionController` 추가 권장
  - 빠뜨린 경우 `SimpleMining`이 실행 시 자동으로 추가함
- `SimpleMining`에 Grid / ResourceMap / BuildingPlacer 연결
- PlayerMovement의 Obstacle Layer Mask를 사용한다면 허브 자식들의 Layer 포함
- RobotSeat / Workbench / Chest Collider 크기 확인
