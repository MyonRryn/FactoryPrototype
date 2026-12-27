using UnityEngine;

[RequireComponent(typeof(PowerNode))]
public class PowerConsumer : MonoBehaviour
{
    [Header("Power Consumption")]
    [SerializeField, Min(0f)]
    private float maxConsumption = 1f;

    [SerializeField]
    private bool wantsPower;

    private PowerNode powerNode;

    public float MaxConsumption => maxConsumption;

    public float CurrentConsumption =>
        wantsPower ? maxConsumption : 0f;

    public bool WantsPower => wantsPower;

    public bool HasPower { get; private set; }

    public PowerNode PowerNode => powerNode;


    private void Awake()
    {
        powerNode = GetComponent<PowerNode>();
        if (powerNode != null) powerNode.BindConsumer(this);
    }


    /// <summary>
    /// 현재 건물이 작동하려고 하는지 설정해.
    ///
    /// 예:
    /// 제작 재료 있음 + 출력 공간 있음 + 레시피 설정됨
    /// -> true
    ///
    /// 대기 중
    /// -> false
    /// </summary>
    public void SetPowerDemand(bool value)
    {
        wantsPower = value;

        if (!wantsPower)
            HasPower = false;
    }


    /// <summary>
    /// 전력망이 실제 전력 공급 여부를 설정해.
    /// PowerNetwork에서 호출할 예정이야.
    /// </summary>
    internal void SetPowerState(bool value)
    {
        HasPower = value && wantsPower;
    }


    /// <summary>
    /// 최대 소비 전력을 변경해.
    /// 건물 데이터 적용이나 업그레이드에 사용할 수 있어.
    /// </summary>
    public void SetMaxConsumption(float value)
    {
        maxConsumption = Mathf.Max(0f, value);
    }
}
