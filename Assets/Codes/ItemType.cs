/// <summary>
/// 기존 씬·프리팹·인벤토리 직렬화 호환용 enum이야.
/// 새 데이터의 기준 식별자는 ItemData.ItemId이며, 기존 값의 순서는 바꾸면 안 돼.
/// </summary>
public enum ItemType
{
    // 기존 값: 직렬화 보존을 위해 순서 고정
    IronOre = 0,
    Coal = 1,
    GoldOre = 2,
    CopperOre = 3,
    IronIngot = 4,
    CopperIngot = 5,
    GoldIngot = 6,
    IronPlate = 7,

    // JSON 데이터와 현재 enum 기반 런타임의 임시 호환을 위해 뒤에만 추가
    IronRod = 8,
    Screws = 9,
    CopperWire = 10,
    Cable = 11,
    CopperPlate = 12,
    Frame = 13,
    Concrete = 14,
    Limestone = 15
}
