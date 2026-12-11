using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class CustomerHelpUI
{
    private static Canvas dialogue;
    private static CustomerAI speaker;
    private static CursorLockMode previousLock;
    private static bool previousVisibility;

    public static bool IsOpen => dialogue != null;
    public static bool IsSpeaker(CustomerAI customer) => IsOpen && speaker == customer;

    public static bool Open(CustomerAI customer, string request)
    {
        if (IsOpen)
            return false;

        var root = new GameObject("Customer Help Dialogue", typeof(RectTransform),
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        dialogue = root.GetComponent<Canvas>();
        dialogue.renderMode = RenderMode.ScreenSpaceOverlay;
        dialogue.sortingOrder = 100;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);

        RectTransform panel = Panel(root.transform, "Dialogue", new Vector2(0.17f, 0.08f),
            new Vector2(0.83f, 0.34f), new Color32(24, 24, 28, 248));
        RectTransform message = Panel(panel, "Message", new Vector2(0.045f, 0.33f),
            new Vector2(0.955f, 0.94f), Color.clear);
        Label(message, request, 26, TextAlignmentOptions.MidlineLeft);

        RectTransform reply = Panel(panel, "Got it", new Vector2(0.75f, 0.07f),
            new Vector2(0.955f, 0.31f), new Color32(40, 92, 71, 255));
        Button button = reply.gameObject.AddComponent<Button>();
        button.targetGraphic = reply.GetComponent<Image>();
        Label(reply, "Got it", 24, TextAlignmentOptions.Center);
        button.onClick.AddListener(() => {
            Close(customer);
            StationAudio.Play("button", 0.2f);
            StationAudio.Play("reply", 0.82f);
            if (customer != null)
                customer.AcceptHelpRequest();
        });

        StationAudio.Play("open", 0.2f);
        root.AddComponent<StationAudio>().SpeakRequest(customer.wantedSlotID);
        speaker = customer;
        previousLock = Cursor.lockState;
        previousVisibility = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        return true;
    }

    public static void Dismiss()
    {
        if (IsOpen)
            Close(speaker);
    }

    public static void Close(CustomerAI customer)
    {
        if (!IsSpeaker(customer))
            return;

        AudioSource voice = dialogue.GetComponent<AudioSource>();
        if (voice != null)
            voice.Stop();
        Object.Destroy(dialogue.gameObject);
        dialogue = null;
        speaker = null;
        Cursor.lockState = previousLock;
        Cursor.visible = previousVisibility;
    }

    public static Transform CreatePickupArrow(Renderer target)
    {
        Transform arrow = CreateArrow(null);
        Bounds bounds = target.bounds;
        arrow.name = "Pickup Arrow";
        arrow.position = new Vector3(bounds.center.x, bounds.max.y + 0.25f, bounds.center.z);
        arrow.localScale = Vector3.one * 0.0029f;
        arrow.SetParent(target.transform, true);
        arrow.gameObject.SetActive(true);
        return arrow;
    }

    public static Color PickupPulse(bool aimed)
    {
        float pulse = Mathf.SmoothStep(0f, 1f, Mathf.PingPong(Time.unscaledTime * 2.6f, 1f));
        return Color.Lerp(aimed ? new Color(1f, 0.72f, 0.08f) : new Color(0.49f, 0.28f, 0.04f),
            Color.white, pulse);
    }

    public static Transform CreateArrow(Transform parent)
    {
        var root = new GameObject("Help Arrow", typeof(RectTransform), typeof(Canvas));
        root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rect = root.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.localPosition = Vector3.up * 2.65f;
        rect.localScale = Vector3.one * 0.005f;
        rect.sizeDelta = new Vector2(100, 100);

        for (int face = 0; face < 2; face++)
        {
            RectTransform side = Panel(rect, "Arrow Face", Vector2.zero, Vector2.one, Color.clear);
            side.localRotation = Quaternion.Euler(0, face * 180f, 0);
            Color red = new Color32(255, 32, 42, 255);
            Panel(side, "Shaft", new Vector2(0.42f, 0.3f), new Vector2(0.58f, 0.85f), red);
            Panel(side, "Left point", new Vector2(0.24f, 0.31f), new Vector2(0.57f, 0.47f), red)
                .localRotation = Quaternion.Euler(0, 0, -45);
            Panel(side, "Right point", new Vector2(0.43f, 0.31f), new Vector2(0.76f, 0.47f), red)
                .localRotation = Quaternion.Euler(0, 0, 45);
        }

        root.SetActive(false);
        return rect;
    }

    private static RectTransform Panel(Transform parent, string name, Vector2 min, Vector2 max, Color color)
    {
        var rect = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        Attach(rect, parent, min, max);
        var image = rect.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = color.a > 0f;
        return rect;
    }

    private static void Label(Transform parent, string value, float size, TextAlignmentOptions alignment)
    {
        var label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI))
            .GetComponent<TextMeshProUGUI>();
        Attach(label.rectTransform, parent, Vector2.zero, Vector2.one);
        label.text = value;
        label.fontSize = size;
        label.alignment = alignment;
        label.raycastTarget = false;
    }

    private static void Attach(RectTransform rect, Transform parent, Vector2 min, Vector2 max)
    {
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
