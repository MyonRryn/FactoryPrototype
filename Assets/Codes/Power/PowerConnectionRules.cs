using UnityEngine;

public static class PowerConnectionRules
{
    public const float DefaultMaxDistance = 6f;


    public static bool CanConnect(
        PowerNode nodeA,
        PowerNode nodeB,
        float maxDistance,
        out string reason)
    {
        reason = string.Empty;

        if (nodeA == null || nodeB == null)
        {
            reason = "연결할 전력 노드가 없어.";
            return false;
        }

#if UNITY_EDITOR
        if (nodeA.IsEditorStressFixture != nodeB.IsEditorStressFixture)
        {
            reason = "테스트 전력망은 실제 공정과 연결할 수 없어.";
            return false;
        }
#endif

        if (nodeA == nodeB)
        {
            reason = "같은 건물끼리는 연결할 수 없어.";
            return false;
        }

        if (nodeA.IsConnectedTo(nodeB))
        {
            reason = "이미 연결된 전선이 있어.";
            return false;
        }

        if (!nodeA.HasFreeConnection)
        {
            reason =
                $"첫 번째 노드의 연결 슬롯이 가득 찼어. " +
                $"({nodeA.ConnectionCount}/{nodeA.MaxConnections})";

            return false;
        }

        if (!nodeB.HasFreeConnection)
        {
            reason =
                $"두 번째 노드의 연결 슬롯이 가득 찼어. " +
                $"({nodeB.ConnectionCount}/{nodeB.MaxConnections})";

            return false;
        }


        float distance =
            Vector2.Distance(
                nodeA.ConnectionPosition,
                nodeB.ConnectionPosition
            );

        if (distance > maxDistance)
        {
            reason =
                $"전선 거리가 너무 멀어. " +
                $"({distance:0.0}/{maxDistance:0.0})";

            return false;
        }


        bool nodeAIsPole = IsPole(nodeA);
        bool nodeBIsPole = IsPole(nodeB);

        // MOTE 0.2 규칙:
        // 전신주가 반드시 연결의 한쪽에 있어야 해.
        //
        // 전신주 <-> 전신주
        // 전신주 <-> 발전기
        // 전신주 <-> 소비 건물
        //
        // 발전기 <-> 소비 건물 직접 연결 등은 불가능.
        if (!nodeAIsPole && !nodeBIsPole)
        {
            reason = "전신주를 거치지 않고 건물끼리 직접 연결할 수 없어.";
            return false;
        }


        if (!nodeA.CanConnect(nodeB))
        {
            reason = "현재 두 전력 노드를 연결할 수 없어.";
            return false;
        }

        return true;
    }


    /// <summary>
    /// 현재 구조에서는 Producer도 Consumer도 없는 PowerNode를
    /// 전신주 역할의 노드로 판단해.
    /// </summary>
    public static bool IsPole(PowerNode node)
    {
        if (node == null)
            return false;

        bool hasProducer =
            node.GetComponent<PowerProducer>() != null;

        bool hasConsumer =
            node.GetComponent<PowerConsumer>() != null;

        return !hasProducer && !hasConsumer;
    }


    /// <summary>
    /// 거리 기준으로 필요한 케이블 수를 반환해.
    /// 현재 기준: 0~2칸 1개 / 2~4칸 2개 / 4~6칸 3개.
    /// </summary>
    public static int GetCableCost(
        PowerNode nodeA,
        PowerNode nodeB,
        float maxDistance = DefaultMaxDistance)
    {
        if (nodeA == null || nodeB == null)
            return 0;

        float distance =
            Vector2.Distance(
                nodeA.ConnectionPosition,
                nodeB.ConnectionPosition
            );

        if (distance <= 0f)
            return 0;

        float segment =
            Mathf.Max(0.01f, maxDistance / 3f);

        return Mathf.Clamp(
            Mathf.CeilToInt(distance / segment),
            1,
            3
        );
    }
}
