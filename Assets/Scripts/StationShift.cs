using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public class StationShift : MonoBehaviour
{
    private static StationShift current;
    private float startedAt;
    private float preparation;
    private float service;
    private bool started;
    private bool closed;
    private int missedRequests;
    private int ignoredWaitingCustomers;
    private int throws;
    private int caught;
    private int escaped;
    private int unstocked;
    private int checkedOut;
    private int lastMinute = -1;
    private TextMeshProUGUI wallClock;
    private TextMeshProUGUI watchClock;
    private Transform leftHand;
    private Transform rightHand;
    private float watchUntil;

    public static bool IsClosed => current != null && current.closed;

    public void Initialize(Transform view, Vector3 wallPosition, float wallYaw)
    {
        current = this;
        wallClock = CreateClock("Wall Clock", null, wallPosition, Quaternion.Euler(0, wallYaw, 0),
            new Vector2(1.35f, 0.48f));

        if (view == null)
            return;

        leftHand = MakeHand(view, "Left Hand");
        rightHand = MakeHand(view, "Right Hand");
        Cube(leftHand, "Watch Strap", new Vector3(0, 0, -0.046f),
            new Vector3(0.107f, 0.084f, 0.031f), new Color32(27, 32, 36, 255));
        watchClock = CreateClock("Wristwatch", leftHand, new Vector3(0, 0.049f, -0.046f),
            Quaternion.Euler(65, 0, 0), new Vector2(0.103f, 0.055f));
        PositionHands(true);
        RefreshClocks(480);
    }

    public void StartShift(float preparationSeconds, float serviceSeconds)
    {
        if (started)
            return;

        preparation = Mathf.Max(0f, preparationSeconds);
        service = Mathf.Max(1f, serviceSeconds);
        startedAt = Time.time;
        started = true;
    }

    public static void RaiseWatch()
    {
        if (current != null)
            current.watchUntil = Time.time + 2.8f;
    }

    public static void MissedHelp(CustomerType type)
    {
        if (current == null || current.closed)
            return;

        if (type == CustomerType.NeedsHelpAtDoor)
            current.ignoredWaitingCustomers++;
        else if (type == CustomerType.FollowsPlayer)
            current.missedRequests++;
    }

    public static void ThrewCustomer(CustomerType type)
    {
        if (current != null && !current.closed && type != CustomerType.Thief)
            current.throws++;
    }

    public static void ThiefResult(bool recovered)
    {
        if (current == null || current.closed)
            return;

        if (recovered)
            current.caught++;
        else
            current.escaped++;
    }

    private void Update()
    {
        if (!started || closed)
            return;

        float elapsed = Time.time - startedAt;
        if (elapsed >= preparation + service)
        {
            RefreshClocks(1200);
            CloseShift();
            return;
        }

        int minute = elapsed < preparation
            ? 480 + Mathf.FloorToInt(60f * elapsed / preparation)
            : 540 + Mathf.FloorToInt(660f * (elapsed - preparation) / service);
        RefreshClocks(Mathf.Min(1199, minute));
    }

    private void LateUpdate()
    {
        PositionHands(false);
    }

    private void PositionHands(bool immediate)
    {
        if (leftHand == null || rightHand == null)
            return;

        bool raised = Time.time < watchUntil && !closed;
        Vector3 left = raised ? new Vector3(-0.18f, -0.14f, 0.45f) : new Vector3(-0.29f, -0.25f, 0.55f);
        Quaternion angle = Quaternion.Euler(raised ? 12f : 4f, raised ? -7f : -10f, 0);
        float blend = immediate ? 1f : 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
        leftHand.localPosition = Vector3.Lerp(leftHand.localPosition, left, blend);
        leftHand.localRotation = Quaternion.Slerp(leftHand.localRotation, angle, blend);
        rightHand.localPosition = new Vector3(0.29f, -0.25f, 0.55f);
        rightHand.localRotation = Quaternion.Euler(4f, 10f, 0);
    }

    private void RefreshClocks(int minute)
    {
        if (minute == lastMinute)
            return;

        lastMinute = minute;
        string clock = $"{minute / 60:00}:{minute % 60:00}";
        if (wallClock != null)
            wallClock.text = clock;
        if (watchClock != null)
            watchClock.text = clock;
    }

    private void CloseShift()
    {
        var shelved = new System.Collections.Generic.HashSet<Package>();
        foreach (ShelfSlot slot in FindObjectsOfType<ShelfSlot>())
            slot.AddShelvedPackages(shelved);

        foreach (Package package in FindObjectsOfType<Package>(true))
        {
            if (package.currentState == PackageState.Delivered)
            {
                checkedOut++;
            }
            else if (package.gameObject.activeInHierarchy && !shelved.Contains(package))
            {
                unstocked++;
            }
        }

        closed = true;
        CustomerHelpUI.Dismiss();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        StationAudio.Play("start");
    }

    private void OnGUI()
    {
        if (!closed)
            return;

        int reputation = Mathf.Max(0, 100 - missedRequests * 3 - ignoredWaitingCustomers * 4 -
            throws * 5 - Mathf.Min(20, unstocked * 2));
        float width = Mathf.Min(450f, Screen.width - 32f);
        var area = new Rect((Screen.width - width) / 2f, (Screen.height - 300f) / 2f, width, 300f);
        GUILayout.BeginArea(area, GUI.skin.box);
        GUILayout.Space(12);
        GUILayout.Label("20:00  |  SHIFT COMPLETE");
        GUILayout.Space(10);
        GUILayout.Label($"Reputation  {reputation} / 100");
        GUILayout.Label($"Luck  {caught - escaped:+0;-0;0}   (caught {caught}, escaped {escaped})");
        GUILayout.Space(10);
        GUILayout.Label($"Checked-out parcels  {checkedOut}");
        GUILayout.Label($"Unstocked parcels  {unstocked}   (-{Mathf.Min(20, unstocked * 2)})");
        GUILayout.Label($"Missed help  {missedRequests + ignoredWaitingCustomers}   (-{missedRequests * 3 + ignoredWaitingCustomers * 4})");
        GUILayout.Label($"Customers thrown  {throws}   (-{throws * 5})");
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Play again", GUILayout.Height(32)))
            SceneManager.LoadScene(gameObject.scene.name);
        GUILayout.Space(8);
        GUILayout.EndArea();
    }

    private static Transform MakeHand(Transform view, string name)
    {
        var hand = new GameObject(name).transform;
        hand.SetParent(view, false);
        Cube(hand, "Hand", new Vector3(0, 0, 0.035f), new Vector3(0.103f, 0.069f, 0.125f),
            new Color32(211, 158, 116, 255));
        Cube(hand, "Sleeve", new Vector3(0, 0, -0.095f), new Vector3(0.112f, 0.081f, 0.16f),
            new Color32(49, 85, 100, 255));
        return hand;
    }

    private static void Cube(Transform parent, string name, Vector3 position, Vector3 size, Color color)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        Collider shape = cube.GetComponent<Collider>();
        shape.enabled = false;
        Destroy(shape);
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = position;
        cube.transform.localScale = size;
        var renderer = cube.GetComponent<MeshRenderer>();
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_Color", color);
        properties.SetColor("_BaseColor", color);
        renderer.SetPropertyBlock(properties);
    }

    private static TextMeshProUGUI CreateClock(string name, Transform parent, Vector3 position,
        Quaternion rotation, Vector2 size)
    {
        var face = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(Image));
        RectTransform rect = face.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.localPosition = position;
        rect.localRotation = rotation;
        rect.localScale = Vector3.one * 0.001f;
        rect.sizeDelta = size * 1000f;
        face.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        Image panel = face.GetComponent<Image>();
        panel.color = new Color32(19, 26, 29, 255);
        panel.raycastTarget = false;

        var label = new GameObject("Time", typeof(RectTransform), typeof(TextMeshProUGUI))
            .GetComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(rect, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = Vector2.zero;
        label.rectTransform.offsetMax = Vector2.zero;
        label.text = "08:00";
        label.fontSize = size.y * 590f;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color32(164, 244, 211, 255);
        label.raycastTarget = false;
        return label;
    }
}
