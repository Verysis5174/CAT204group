using System.Collections.Generic;
using UnityEngine;

public class CustomerSpawner : MonoBehaviour
{
    public GameObject customerPrefab;
    public Transform[] checkoutZones;
    public Transform player;

    [Header("顾客生成区域")]
    public BoxCollider spawnArea;
    public Transform entrancePoint;

    [Header("顾客生成时间（秒）")]
    [SerializeField, Min(0f)] private float firstSpawnDelay = 60f;
    [SerializeField, Min(0.1f)] private float minSpawnInterval = 2f;
    [SerializeField, Min(0.1f)] private float maxSpawnInterval = 30f;

    private float nextSpawnTime;
    private bool isSpawnTimerStarted;

    void Start()
    {
        if (spawnArea != null && spawnArea.GetComponent<CustomerSpawnArea>() == null)
            spawnArea.gameObject.AddComponent<CustomerSpawnArea>();

        GenerateRandomPickupCodes();
    }

    public void BeginSpawning()
    {
        if (isSpawnTimerStarted)
            return;

        isSpawnTimerStarted = true;
        nextSpawnTime = Time.time + firstSpawnDelay;
    }

    private void GenerateRandomPickupCodes()
    {
        ShelfSlot[] allSlots = FindObjectsOfType<ShelfSlot>();
        Package[] allPackages = FindObjectsOfType<Package>();

        HashSet<string> slotIDs = new HashSet<string>();

        foreach (ShelfSlot slot in allSlots)
        {
            if (slot != null && !string.IsNullOrWhiteSpace(slot.slotID))
                slotIDs.Add(slot.slotID);
        }

        if (slotIDs.Count == 0)
        {
            Debug.LogError("没有找到带有有效 slotID 的 ShelfSlot，无法生成包裹取件码。");
            return;
        }

        // 每个货架层最多准备 4 个编号位置。
        // 例如：04-02-L-01 到 04-02-L-04。
        List<string> availableCodes = new List<string>();

        foreach (string slotID in slotIDs)
        {
            for (int position = 1; position <= 4; position++)
                availableCodes.Add($"{slotID}-{position:00}");
        }

        if (allPackages.Length > availableCodes.Count)
        {
            Debug.LogError(
                $"包裹数量为 {allPackages.Length}，超过可用的唯一取件码数量 {availableCodes.Count}。");
            return;
        }

        // 打乱全部编号，避免包裹每次都按固定顺序分配。
        for (int i = availableCodes.Count - 1; i > 0; i--)
        {
            int randomIndex = Random.Range(0, i + 1);
            string temp = availableCodes[i];
            availableCodes[i] = availableCodes[randomIndex];
            availableCodes[randomIndex] = temp;
        }

        for (int i = 0; i < allPackages.Length; i++)
        {
            Package package = allPackages[i];
            if (package == null)
                continue;

            string pickupCode = availableCodes[i];
            int lastDash = pickupCode.LastIndexOf('-');

            package.pickupCode = pickupCode;
            package.targetSlotID = pickupCode.Substring(0, lastDash);

            Debug.Log(
                $"包裹 {package.name}：取件码 {package.pickupCode}，目标货架层 {package.targetSlotID}");
        }
    }

    void Update()
    {
        if (!isSpawnTimerStarted)
            return;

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
            if (!TrySpawnCustomer())
                break;
        }

        float longestInterval = Mathf.Max(minSpawnInterval, maxSpawnInterval);
        nextSpawnTime = Time.time + Random.Range(minSpawnInterval, longestInterval);
    }

    bool TrySpawnCustomer()
    {
        // 先决定生成哪种顾客。
        CustomerType type;

        if (Random.value < 0.08f)
            type = CustomerType.Thief;
        else
            type = (CustomerType)Random.Range(0, 3);

        ShelfSlot targetSlot = null;
        Package targetPackage = null;
        string targetSlotID = string.Empty;

        // 普通顾客生成时就认领包裹。
        // 小偷生成时不认领，等巡逻结束后再随机找已入库包裹。
        if (type != CustomerType.Thief)
        {
            ShelfSlot[] allSlots = FindObjectsOfType<ShelfSlot>();

            foreach (var slot in allSlots)
            {
                if (slot == null ||
                    !slot.isOccupied ||
                    slot.currentPackage == null ||
                    slot.isClaimed)
                {
                    continue;
                }

                Package package = slot.currentPackage.GetComponent<Package>();

                if (package == null ||
                    !package.gameObject.activeInHierarchy ||
                    package.holder != null)
                {
                    continue;
                }

                targetSlot = slot;
                targetPackage = package;
                break;
            }

            if (targetSlot == null)
                return false;

            targetSlot.isClaimed = true;
            targetSlotID = targetSlot.slotID;
        }

        Vector3 spawnPos = new Vector3(0, 0, 10);

        if (spawnArea != null)
        {
            Bounds bounds = spawnArea.bounds;
            float randomX = Random.Range(bounds.min.x, bounds.max.x);
            float randomZ = Random.Range(bounds.min.z, bounds.max.z);
            spawnPos = new Vector3(randomX, bounds.min.y + 0.1f, randomZ);
        }

        GameObject customerObj =
            Instantiate(customerPrefab, spawnPos, Quaternion.identity);

        CustomerAI ai = customerObj.AddComponent<CustomerAI>();

        Transform randomCheckout = null;

        if (checkoutZones != null && checkoutZones.Length > 0)
        {
            int randomIndex = Random.Range(0, checkoutZones.Length);
            randomCheckout = checkoutZones[randomIndex];
        }

        ai.Setup(
            type,
            targetSlotID,
            targetPackage,
            randomCheckout,
            player,
            spawnPos,
            entrancePoint);

        if (targetSlot != null)
            ai.SetClaimedSlot(targetSlot);

        return true;
    }
}