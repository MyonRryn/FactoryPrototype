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

    public float MaxGeneration => maxGeneration;

    public float CurrentGeneration =>
        isProducing ? maxGeneration : 0f;

    public bool IsProducing => isProducing;

    public PowerNode PowerNode => powerNode;


    private void Awake()
    {
        powerNode = GetComponent<PowerNode>();
    }


    /// <summary>
    /// 발전기를 켜거나 꺼.
    /// 이후 연료 시스템이나 정전 시스템에서 호출하면 돼.
    /// </summary>
    public void SetProducing(bool value)
    {
        isProducing = value;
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
