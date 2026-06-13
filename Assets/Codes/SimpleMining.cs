using UnityEngine;

public class SimpleMining : MonoBehaviour
{
    public Transform ore;
    public float miningDistance = 1.5f;

    private PlayerInventory inventory;

    void Awake()
    {
        inventory = GetComponent<PlayerInventory>();
    }

    void Update()
    {
        if (ore == null)
        {
            return;
        }

        if (inventory == null)
        {
            Debug.LogWarning("PlayerInventory가 Player에 붙어있지 않아.");
            return;
        }

        float distance = Vector3.Distance(transform.position, ore.position);

        if (distance <= miningDistance && Input.GetKeyDown(KeyCode.E))
        {
            inventory.AddItem(ItemType.IronOre, 1);
        }

        if (Input.GetKeyDown(KeyCode.I))
        {
            inventory.PrintInventory();
        }
    }
}