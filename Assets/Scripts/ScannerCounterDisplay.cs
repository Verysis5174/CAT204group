using TMPro;
using UnityEngine;

public class ScannerCounterDisplay : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI countText;
    [SerializeField, Min(0.1f)] private float refreshInterval = 0.25f;

    private float refreshTimer;

    private void Start()
    {
        RefreshCount();
    }

    private void Update()
    {
        refreshTimer += Time.deltaTime;

        if (refreshTimer < refreshInterval)
            return;

        refreshTimer = 0f;
        RefreshCount();
    }

    private void RefreshCount()
    {
        if (countText == null)
            return;

        // 包含已被顾客结账后隐藏的包裹，再根据状态决定是否计数。
        Package[] packages = FindObjectsOfType<Package>(true);
        int unstockedCount = 0;

        foreach (Package package in packages)
        {
            if (package == null)
                continue;

            if (package.currentState == PackageState.InWarehouse ||
                package.currentState == PackageState.HeldByPlayer)
            {
                unstockedCount++;
            }
        }

        countText.text = $"未入库：{unstockedCount}";
    }
}