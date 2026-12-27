using UnityEngine;

[RequireComponent(typeof(PowerNode))]
public class PowerProducer : MonoBehaviour
{
    [Header("Power Production")]
    [SerializeField, Min(0f)]
    private float maxGeneration = 30f;

    [SerializeField]
    private bool isProducing = true;

    private PowerNode powerNode;
    private FluidMachine coalPlant;
    private BiomassBurner biomassBurner;

    public bool IsTripped { get; private set; }

    public float MaxGeneration => maxGeneration;

    public float CurrentGeneration =>
        isProducing && !IsTripped ? maxGeneration : 0f;

    public bool IsProducing => isProducing && !IsTripped;

    // 재가동 판정은 실제 출력이 아닌, 연료가 준비된 발전 가능량으로 해.
    public float AvailableGeneration => !isActiveAndEnabled ? 0f :
        coalPlant != null ? (coalPlant.CanGenerate ? maxGeneration : 0f) :
        biomassBurner != null
            ? (biomassBurner.CanGeneratePower ? maxGeneration : 0f)
            : maxGeneration;

    public PowerNode PowerNode => powerNode;


    private void Awake()
    {
        powerNode = GetComponent<PowerNode>();
        if (powerNode != null) powerNode.BindProducer(this);
        coalPlant = GetComponent<FluidMachine>();
        biomassBurner = GetComponent<BiomassBurner>();
    }


    /// <summary>
    /// 발전기를 켜거나 꺼.
    /// 이후 연료 시스템이나 정전 시스템에서 호출하면 돼.
    /// </summary>
    public void SetProducing(bool value)
    {
        isProducing = value && !IsTripped;
    }


    internal void Trip()
    {
        IsTripped = true;
        isProducing = false;
        if (biomassBurner != null)
            biomassBurner.StopForPowerTrip();
    }

    internal void ResetTrip()
    {
        IsTripped = false;
        // 연소기는 다음 Update에서 연료와 수요를 확인하고 켜져.
        if (biomassBurner == null && coalPlant == null)
            isProducing = true;
    }

    /// <summary>
    /// 발전기의 최대 발전량을 변경해.
    /// 업그레이드나 데이터 적용 등에 사용할 수 있어.
    /// </summary>
    public void SetMaxGeneration(float value)
    {
        maxGeneration = Mathf.Max(0f, value);
    }
}

