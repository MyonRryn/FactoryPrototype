using UnityEngine;

public class SimpleMining : MonoBehaviour
{
    public Transform ore;
    public float miningDistance = 1.5f;

    private int ironOreCount = 0;

    void Update()
    {
        float distance = Vector3.Distance(transform.position, ore.position);

        if (distance <= miningDistance && Input.GetKeyDown(KeyCode.E))
        {
            ironOreCount += 1;
            Debug.Log("철광석: " + ironOreCount);
        }
    }
}