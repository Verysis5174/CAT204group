using UnityEngine;

public class CustomerSpawner : MonoBehaviour
{
    public GameObject customerPrefab;
    public Transform[] checkoutZones;
    public Transform player;

    [Header("生成与进门")]
    public BoxCollider spawnArea;
    public Transform entrancePoint;

    [Header("顾客生成时间（秒）")]
    [SerializeField, Min(0f)] private float firstSpawnDelay = 60f;
    [SerializeField, Min(0.1f)] private float minSpawnInterval = 2f;
    [SerializeField, Min(0.1f)] private float maxSpawnInterval = 30f;

    private float nextSpawnTime;

    void Start()
    {
        nextSpawnTime = Time.time + firstSpawnDelay;
    }

    void Update()
    {
        if (Time.time < nextSpawnTime)
            return;

        int roll = Random.Range(0, 100);
        int customerCount = 1;

        if (roll >= 95)
            customerCount = 3;
        else if (roll >= 80)
            customerCount = 2;

        for (int i = 0; i < customerCount; i++)
        {
            // 没有包裹可认领时，结束这一批。
            if (!TrySpawnCustomer())
                break;
        }

        float longestInterval = Mathf.Max(minSpawnInterval, maxSpawnInterval);
        nextSpawnTime = Time.time + Random.Range(minSpawnInterval, longestInterval);
    }

    bool TrySpawnCustomer()
    {
        ShelfSlot[] allSlots = FindObjectsOfType<ShelfSlot>();
        ShelfSlot targetSlot = null;

        foreach (var slot in allSlots)
        {
            if (slot.isOccupied && slot.currentPackage != null && !slot.isClaimed)
            {
                targetSlot = slot;
                break;
            }
        }

        if (targetSlot == null)
            return false;

        // 同一批的下一位顾客会跳过这个包裹。
        targetSlot.isClaimed = true;

        Vector3 spawnPos = new Vector3(0, 0, 10);
        if (spawnArea != null)
        {
            Bounds bounds = spawnArea.bounds;
            float randomX = Random.Range(bounds.min.x, bounds.max.x);
            float randomZ = Random.Range(bounds.min.z, bounds.max.z);
            spawnPos = new Vector3(randomX, bounds.min.y + 0.1f, randomZ);
        }

        GameObject customerObj = Instantiate(customerPrefab, spawnPos, Quaternion.identity);
        CustomerAI ai = customerObj.AddComponent<CustomerAI>();
        CustomerType type = (CustomerType)Random.Range(0, 3);

        Transform randomCheckout = null;
        if (checkoutZones != null && checkoutZones.Length > 0)
        {
            int randomIndex = Random.Range(0, checkoutZones.Length);
            randomCheckout = checkoutZones[randomIndex];
        }

        ai.Setup(
            type, targetSlot.slotID, targetSlot.currentPackage.GetComponent<Package>(),
            randomCheckout, player, spawnPos, entrancePoint);

        return true;
    }
}