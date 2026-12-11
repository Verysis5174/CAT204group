using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class CustomerSpawner : MonoBehaviour
{
    public GameObject customerPrefab;
    public Transform[] checkoutZones;
    public Transform player;

    [Header("顾客生成区域")]
    public BoxCollider spawnArea;
    public Transform entrancePoint;

    [Header("开局准备")]
    [FormerlySerializedAs("firstSpawnDelay")]
    [InspectorName("准备时间（秒）")]
    [Tooltip("开始游戏后，第一批顾客可以进店前留给玩家的备货时间。")]
    [SerializeField, Min(0f)] private float preparationSeconds = 60f;
    [SerializeField] private bool startShiftOnLoad;

    [Header("顾客生成间隔（秒）")]
    [SerializeField, Min(0.1f)] private float minSpawnInterval = 2f;
    [SerializeField, Min(0.1f)] private float maxSpawnInterval = 30f;

    [Header("Opening stock")]
    [SerializeField] private Transform warehouse;
    [SerializeField] private Transform openingStock;
    [SerializeField, Min(1)] private int openingPackageCount = 32;
    [SerializeField] private OpeningPackageAppearance[] openingAppearances;

    [Header("班次和墙钟")]
    [SerializeField, Min(1f)]
    [InspectorName("整局时长（秒，含准备）")]
    [Tooltip("从准备开始到游戏内 20:00 的现实秒数。整局时长至少比准备时间多 1 秒。")]
    private float totalShiftSeconds = 720f;

    private void OnValidate()
    {
        totalShiftSeconds = Mathf.Max(preparationSeconds + 1f, totalShiftSeconds);
    }
    [SerializeField] private Vector3 wallClockPosition = new Vector3(-4.09f, 2.55f, -16.035f);
    [SerializeField] private float wallClockYaw = 180f;

    private StationShift shift;
    private StationVisuals stationVisuals;
    private float nextSpawnTime;
    private bool isSpawnTimerStarted;
    private bool preparationFinished;
    private bool thiefSpawned;
    private float guaranteedThiefTime;

    [Header("顾客耐心")]
    [SerializeField, Min(1f)] private float stationaryHelpWait = 30f;
    [SerializeField, Min(1f)] private float approachingHelpWait = 15f;
    [SerializeField, Min(1f)] private float assistedWaitMin = 20f;
    [SerializeField, Min(1f)] private float assistedWaitMax = 30f;
    [Tooltip("还剩多少秒时显示不耐烦。")]
    [SerializeField, Min(0f)] private float warningSecondsRemaining = 10f;
    [Tooltip("还剩多少秒时显示生气。")]
    [SerializeField, Min(0f)] private float angrySecondsRemaining = 5f;
    [SerializeField] private GameObject keyGuidePrefab;
    [SerializeField] private GameObject ruleBookPrefab;
    [SerializeField] private GameObject businessNoticePrefab;
    [SerializeField] private GameObject settingsPrefab;
    [SerializeField] private GameObject resultPrefab;
    private DepotUI.StationGuide stationGuide;

    void Start()
    {
        if (spawnArea != null && spawnArea.GetComponent<CustomerSpawnArea>() == null)
            spawnArea.gameObject.AddComponent<CustomerSpawnArea>();

        shift = gameObject.AddComponent<StationShift>();
        PlayerController controller = player != null ? player.GetComponent<PlayerController>() : null;
        Camera view = controller != null ? controller.ViewCamera : null;
        if (view == null)
            view = Camera.main;
        shift.Initialize(view != null ? view.transform : null, wallClockPosition, wallClockYaw, preparationSeconds);
        stationVisuals = GetComponent<StationVisuals>();
        if (stationVisuals != null)
            stationVisuals.Initialize(player, view);

        stationGuide = DepotUI.StationGuide.Install(keyGuidePrefab, ruleBookPrefab, businessNoticePrefab, settingsPrefab, resultPrefab);
        StationDoor.HighlightWarehouseDoor();
        PrepareOpeningStock();
        GenerateRandomPickupCodes();
        ApplyOpeningAppearances();
        ShelfWayfinding.AddLabels(warehouse);
        if (startShiftOnLoad)
            BeginSpawning();
    }

    public bool TryUseWarehouseDoor(Transform view)
    {
        return stationVisuals != null && stationVisuals.TryUseDoor(view);
    }

    public void BeginSpawning()
    {
        if (isSpawnTimerStarted || shift == null)
            return;

        isSpawnTimerStarted = true;
        nextSpawnTime = Time.time + Mathf.Max(0f, preparationSeconds);
        float serviceSeconds = totalShiftSeconds - preparationSeconds;
        guaranteedThiefTime = nextSpawnTime + Mathf.Max(1f, serviceSeconds) * 0.5f;
        shift.StartShift(preparationSeconds, serviceSeconds);
    }

    private void PrepareOpeningStock()
    {
        if (warehouse == null || openingStock == null)
            return;

        openingStock.SetParent(warehouse, true);
        openingStock.localPosition = Vector3.zero;
        int packageLayer = LayerMask.NameToLayer("Package");
        var stock = new List<Package>();
        foreach (Transform child in openingStock)
        {
            if (!child.gameObject.activeInHierarchy || !child.CompareTag("Package"))
                continue;

            // Some of the original scene boxes only have physics and rendering.
            if (!child.TryGetComponent(out Package package))
                package = child.gameObject.AddComponent<Package>();

            if (packageLayer >= 0)
                child.gameObject.layer = packageLayer;
            stock.Add(package);
        }

        // The scene can use an empty container. Build the gameplay box before applying its visual.
        if (stock.Count == 0)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Warehouse Package 01";
            box.tag = "Package";
            if (packageLayer >= 0)
                box.layer = packageLayer;
            box.transform.SetParent(openingStock, false);
            box.transform.localScale = Vector3.one * 0.3f;
            box.AddComponent<Rigidbody>();
            stock.Add(box.AddComponent<Package>());
            box.transform.localPosition = new Vector3(-4.55f, -0.67f, -5.1f);
        }

        while (stock.Count < openingPackageCount)
        {
            Package copy = Instantiate(stock[0], openingStock);
            copy.name = $"Warehouse Package {stock.Count + 1:00}";
            stock.Add(copy);
        }

        var racks = new List<MeshCollider>();
        foreach (Transform child in warehouse)
        {
            if (child.name.StartsWith("ShelfInWarehouse-") && child.TryGetComponent(out MeshCollider rack))
                racks.Add(rack);
        }
        for (int i = 0; i < stock.Count; i++)
        {
            // Four columns between the warehouse racks, with the adjacent aisle free.
            Vector3 offset = new Vector3(-4.55f + (i % 4) * 0.48f, -0.72f, -5.1f + ((i / 4) % 10) * 0.56f);
            stock[i].transform.localScale = Vector3.one * 0.36f;
            stock[i].transform.position = warehouse.TransformPoint(offset);
            if (racks.Count == 0 || i >= racks.Count * 4) continue;
            MeshCollider rack = racks[i % racks.Count];
            Bounds bounds = rack.bounds;
            Vector3 point = bounds.center;
            int position = (i / racks.Count) % 2;
            Vector3 row = bounds.size.x > bounds.size.z ? Vector3.right : Vector3.forward;
            point += row * ((position - 0.5f) * 0.56f);
            point.y = bounds.min.y + bounds.size.y * (i < racks.Count * 2 ? 0.72f : 0.46f);
            if (rack.Raycast(new Ray(point, Vector3.down), out RaycastHit support, bounds.size.y))
                stock[i].transform.position = support.point + Vector3.up * 0.185f;
        }
    }

    private void ApplyOpeningAppearances()
    {
        if (openingStock == null || openingAppearances == null || openingAppearances.Length == 0)
            return;

        foreach (Package package in openingStock.GetComponentsInChildren<Package>())
            openingAppearances[Random.Range(0, openingAppearances.Length)]?.Apply(package);
    }

    private void GenerateRandomPickupCodes()
    {
        var slotIDs = new HashSet<string>();
        var availableSlots = new List<string>();
        foreach (ShelfSlot slot in FindObjectsOfType<ShelfSlot>())
        {
            if (!slot.isActiveAndEnabled ||
                (warehouse != null && slot.transform.IsChildOf(warehouse)) ||
                string.IsNullOrWhiteSpace(slot.slotID) ||
                !slotIDs.Add(slot.slotID))
                continue;

            for (int position = 0; position < ShelfSlot.MaxPackages; position++)
                availableSlots.Add(slot.slotID);
        }

        Package[] packages = FindObjectsOfType<Package>();
        if (packages.Length > availableSlots.Count || packages.Length > 9000)
        {
            Debug.LogError($"Cannot assign {packages.Length} packages to {availableSlots.Count} shelf positions.");
            return;
        }

        var serials = new HashSet<int>();
        foreach (Package package in packages)
        {
            int index = Random.Range(0, availableSlots.Count);
            string slotID = availableSlots[index];
            int lastIndex = availableSlots.Count - 1;
            availableSlots[index] = availableSlots[lastIndex];
            availableSlots.RemoveAt(lastIndex);

            int serial = Random.Range(1000, 10000);
            while (!serials.Add(serial))
                serial = serial == 9999 ? 1000 : serial + 1;

            package.targetSlotID = slotID;
            string[] parts = slotID.Split('-');
            string location = parts.Length == 3 && int.TryParse(parts[1], out int level)
                ? $"{parts[0]}-{level}"
                : slotID;
            package.pickupCode = $"{location}-{serial}";
        }
    }

    void Update()
    {
        if (!isSpawnTimerStarted || StationShift.IsClosed)
            return;

        if (Time.time < nextSpawnTime)
            return;

        if (!preparationFinished)
        {
            preparationFinished = true;
            StationAudio.Play("start");
            if (stationGuide != null) stationGuide.ShowBusiness();
        }

        int roll = Random.Range(0, 100);
        int customerCount = 1;

        if (roll >= 95)
            customerCount = 3;
        else if (roll >= 80)
            customerCount = 2;

        for (int i = 0; i < customerCount; i++)
        {
            bool forceThief = !thiefSpawned && Time.time >= guaranteedThiefTime;
            if (!TrySpawnCustomer(forceThief))
                break;
        }

        float longestInterval = Mathf.Max(minSpawnInterval, maxSpawnInterval);
        nextSpawnTime = Time.time + Random.Range(minSpawnInterval, longestInterval);
        if (!thiefSpawned && Time.time < guaranteedThiefTime)
            nextSpawnTime = Mathf.Min(nextSpawnTime, guaranteedThiefTime);
    }

    bool TrySpawnCustomer(bool forceThief)
    {
        // 先决定生成哪种顾客。
        CustomerType type;

        if (forceThief || Random.value < 0.08f)
            type = CustomerType.Thief;
        else
            type = (CustomerType)Random.Range(0, 3);

        ShelfSlot targetSlot = null;
        Package targetPackage = null;
        if (!forceThief)
        {
            ShelfSlot availableSlot = ShelfSlot.FindAvailableSlot(out Package availablePackage);
            if (availableSlot == null)
                return false;

            // Thieves select a parcel after patrolling.
            if (type != CustomerType.Thief)
            {
                targetSlot = availableSlot;
                targetPackage = availablePackage;
            }
        }

        string targetSlotID = targetSlot != null ? targetSlot.slotID : string.Empty;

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

        if (stationVisuals != null)
            stationVisuals.ApplyCustomer(customerObj);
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
        ai.ConfigurePatience(stationaryHelpWait, approachingHelpWait,
            new Vector2(assistedWaitMin, assistedWaitMax), warningSecondsRemaining, angrySecondsRemaining);

        if (targetSlot != null)
            ai.SetClaimedSlot(targetSlot);
        if (type == CustomerType.Thief)
        {
            thiefSpawned = true;
            if (player != null && player.TryGetComponent(out PlayerController controller))
                controller.ShowThought("I heard a strange sound.", "...Did someone suspicious slip in?");
        }

        return true;
    }
}