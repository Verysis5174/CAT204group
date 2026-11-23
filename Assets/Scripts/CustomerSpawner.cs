using UnityEngine;

public class CustomerSpawner : MonoBehaviour
{
    public GameObject customerPrefab;
    public Transform[] checkoutZones;
    public Transform player;

    [Header("生成与进门")]
    public BoxCollider spawnArea;
    public Transform entrancePoint;
    public float spawnInterval = 10f;
    private float timer;

    void Update()
    {
        timer += Time.deltaTime;
        if (timer >= spawnInterval)
        {
            timer = 0;
            SpawnCustomer();
        }
    }

    void SpawnCustomer()
    {
        ShelfSlot[] allSlots = FindObjectsOfType<ShelfSlot>();
        ShelfSlot targetSlot = null;

        foreach (var slot in allSlots)
        {
            if (slot.isOccupied && slot.currentPackage != null)
            {
                targetSlot = slot;
                break;
            }
        }

        if (targetSlot == null)
        {
            Debug.Log("❌ 没找到已入库的包裹，停止生成。");
            return;
        }

        Vector3 spawnPos = new Vector3(0, 0, 10);
        if (spawnArea != null)
        {
            Bounds bounds = spawnArea.bounds;
            float randomX = Random.Range(bounds.min.x, bounds.max.x);
            float randomZ = Random.Range(bounds.min.z, bounds.max.z);
            spawnPos = new Vector3(randomX, bounds.min.y + 0.1f, randomZ);
        }

        GameObject customerObj = Instantiate(customerPrefab, spawnPos, Quaternion.identity);
        CustomerAI ai = customerObj.GetComponent<CustomerAI>();
        if (ai == null) ai = customerObj.AddComponent<CustomerAI>();

        // 【新增】决定顾客类型（概率控制）
        CustomerType type;
        float roll = Random.value; // 生成 0.0 到 1.0 之间的随机数

        if (roll < 0.08f) // 8% 的概率生成小偷
        {
            type = CustomerType.Thief;
        }
        else
        {
            // 剩下的概率，在原来的 0, 1, 2 里面随机挑一个
            type = (CustomerType)Random.Range(0, 3);
        }

        Transform randomCheckout = null;
        if (checkoutZones != null && checkoutZones.Length > 0)
        {
            int randomIndex = Random.Range(0, checkoutZones.Length);
            randomCheckout = checkoutZones[randomIndex];
        }

        ai.Setup(type, targetSlot.slotID, targetSlot.currentPackage.GetComponent<Package>(), randomCheckout, player, spawnPos, entrancePoint);
    }
}