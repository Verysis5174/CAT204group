using UnityEngine;

public class MinimapIcon : MonoBehaviour
{
    public Transform player;
    public RectTransform playerIcon;

    void Update()
    {
        if (player == null || playerIcon == null) return;

        // 箭头永远在 RawImage 正中心
        playerIcon.anchoredPosition = Vector2.zero;

        // 箭头旋转表示玩家朝向
        playerIcon.localRotation = Quaternion.Euler(0, 0, -player.eulerAngles.y);
    }
}