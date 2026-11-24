using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

public class PickupCodeCanvas : MonoBehaviour
{
    [SerializeField] private float refreshInterval = 0.5f;

    private TextMeshProUGUI codeListText;
    private Package[] packages;

    private IEnumerator Start()
    {
        codeListText = GetComponentInChildren<TextMeshProUGUI>(true);

        if (codeListText == null)
        {
            Debug.LogError("PickupCodePanel 下没有找到 TextMeshProUGUI。");
            yield break;
        }

        // 等一帧，让 CustomerSpawner 先生成本轮取件码。
        yield return null;

        // 包含已送达后隐藏的包裹，以便清单继续显示它们的状态。
        packages = FindObjectsOfType<Package>(true);

        while (true)
        {
            RefreshCodeList();
            yield return new WaitForSeconds(refreshInterval);
        }
    }

    private void RefreshCodeList()
    {
        if (codeListText == null || packages == null)
            return;

        List<Package> sortedPackages = new List<Package>();

        foreach (Package package in packages)
        {
            if (package != null)
                sortedPackages.Add(package);
        }

        sortedPackages.Sort((a, b) =>
            string.CompareOrdinal(a.pickupCode, b.pickupCode));

        StringBuilder text = new StringBuilder();
        text.AppendLine("包裹取件码");
        text.AppendLine("--------------------");

        foreach (Package package in sortedPackages)
        {
            string code = string.IsNullOrEmpty(package.pickupCode)
                ? "编号生成中..."
                : package.pickupCode;

            text.Append(code);
            text.Append("   ");
            text.AppendLine(GetStatus(package));
        }

        codeListText.text = text.ToString();
    }

    private string GetStatus(Package package)
    {
        switch (package.currentState)
        {
            case PackageState.InWarehouse:
                return "仓库中";

            case PackageState.HeldByPlayer:
                return "玩家手持";

            case PackageState.OnShelf:
                return "货架上";

            case PackageState.HeldByCustomer:
                return "顾客持有";

            case PackageState.Delivered:
                return "已交付";

            default:
                return "未知";
        }
    }
}