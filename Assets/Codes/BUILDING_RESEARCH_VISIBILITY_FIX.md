# 건축 UI 연구 잠금 수정

- `BuildingData`에 `unlockResearchId`를 추가했어.
- 미완료 연구가 지정된 건물은 건축 UI의 목록과 카테고리에서 생성되지 않아.
- 숫자 단축키나 코드에서 직접 건축 모드를 호출해도 같은 검사로 차단돼.
- 현재 연결은 다음과 같아.
  - `basic_mining`: 채굴기, 기초 제련기, 기초 제작기, 저장소
  - `basic_logistics`: 컨베이어, 병합기, 분배기
- `basic_logistics` 연구는 아직 데이터에 없으므로 세 물류 건물은 이후 해당 연구를 추가하고 완료하기 전까지 숨겨져.
- 허브는 연구 제한 없이 기존처럼 표시돼.

적용 후 Unity 메뉴에서 `MOTE > Data > Compile All`을 한 번 실행해야 기존 BuildingData 에셋에 새 필드가 반영돼.

기존 테스트에서 `basic_mining`을 이미 완료했다면 PlayerPrefs에 완료 상태가 남아 있으므로 해당 네 건물은 계속 보여. 새 게임 상태를 확인하려면 `ResearchProgression.ResetProgressForDebug()`를 한 번 호출하거나 해당 PlayerPrefs 키를 지워야 해.
