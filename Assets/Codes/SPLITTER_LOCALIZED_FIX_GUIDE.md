# 분배기 막힌 출력 로컬 수정

이번 수정은 분배기만 직접 수정한다.

- 첫 출력 컨베이어가 이미 아이템을 품고 있으면 그 방향을 현재 후보에서 건너뜀
- 비어 있는 다른 출력으로 계속 분배함
- 공용 `IReceiverAvailability` 인터페이스를 제거함
- 채굴기 → 컨베이어를 포함한 기존 물류 연결 방식은 원래 구조로 복구함

## 교체해야 하는 파일

- SplitterBuilding.cs
- LogisticsRegistry.cs
- ConveyorTransport.cs
- MergerBuilding.cs
- StorageInputReceiver.cs
- SmelterBuilding.cs
- ConstructorBuilding.cs

플레이 모드를 종료한 상태에서 파일을 교체하고 Unity 컴파일이 끝난 뒤 다시 실행한다.
