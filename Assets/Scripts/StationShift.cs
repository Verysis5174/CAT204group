using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public class StationShift : MonoBehaviour
{
    private static StationShift current;
    private float startedAt;
    private const int OpeningMinute = 9 * 60;
    private const int ClosingMinute = 20 * 60;
    private float preparation;
    private float service;
    private bool started;
    private bool closed;
    private int missedRequests;
    private int ignoredWaitingCustomers;
    private int caught;
    private int escaped;
    private readonly System.Collections.Generic.HashSet<Package> stocked = new System.Collections.Generic.HashSet<Package>();
    public static void ParcelStocked(Package package)
    {
        if (current != null && !current.closed && current.stocked.Add(package))
            AddReputation(3, "Parcel shelved");
    }

    private int reputationEvents;
    private int Reputation { get; set; }
    private readonly System.Collections.Generic.Queue<(string message, int delta, float expires)> recentScores =
        new System.Collections.Generic.Queue<(string, int, float)>();

    private void ShowScore(string reason, int delta, string score)
    {
        if (recentScores.Count == 3)
            recentScores.Dequeue();
        recentScores.Enqueue(($"{delta:+0;-0;0} {score}  {reason}", delta, Time.unscaledTime + 5f));
    }
    private int unstocked;

    public static void AddReputation(int points, string reason)
    {
        if (current != null && !current.closed)
        {
            int previous = current.Reputation;
            current.Reputation = Mathf.Clamp(previous + points, 0, 100);
            int applied = current.Reputation - previous;
            current.reputationEvents += applied;
            current.ShowScore(reason, applied, "Rep");
        }
    }
    private int checkedOut;
    private int lastMinute = -1;
    private TextMeshProUGUI wallClock;
    private TextMeshProUGUI watchClock;
    private Transform leftHand;
    private Transform rightHand;
    private PlayerController player;
    private float placeAnimationStart = float.NegativeInfinity;
    private float attackAt = float.NegativeInfinity;
    public static void AnimateAttack()
    {
        if (current != null) current.attackAt = Time.time;
    }
    private Vector3 releaseLeft;
    private Vector3 releaseRight;
    private static readonly Vector3 RestLeft = new Vector3(-0.29f, -0.25f, 0.55f);
    private static readonly Vector3 RestRight = new Vector3(0.29f, -0.25f, 0.55f);

    public static bool IsClosed => current != null && current.closed;

    public void Initialize(Transform view, Vector3 wallPosition, float wallYaw, float preparationSeconds)
    {
        Time.timeScale = 1f;
        current = this;
        wallClock = CreateClock("Wall Clock", null, wallPosition, Quaternion.Euler(0, wallYaw, 0),
            new Vector2(1.35f, 0.48f));

        if (view == null)
            return;

        player = view.GetComponentInParent<PlayerController>();
        leftHand = MakeHand(view, "Left Hand");
        rightHand = MakeHand(view, "Right Hand");
        Cube(leftHand, "Watch Strap", new Vector3(0, 0, -0.046f),
            new Vector3(0.107f, 0.084f, 0.031f), new Color32(27, 32, 36, 255));
        watchClock = CreateClock("Wristwatch", leftHand, new Vector3(0, 0.049f, -0.046f),
            Quaternion.Euler(65, 0, 0), new Vector2(0.103f, 0.055f));
        leftHand.localPosition = new Vector3(-0.29f, -0.25f, 0.55f);
        leftHand.localRotation = Quaternion.Euler(4f, -10f, 0);
        rightHand.localPosition = new Vector3(0.29f, -0.25f, 0.55f);
        rightHand.localRotation = Quaternion.Euler(4f, 10f, 0);
        RefreshClocks(OpeningMinute - Mathf.CeilToInt(Mathf.Max(0f, preparationSeconds)));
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

    public static void MissedHelp(CustomerType type)
    {
        if (current == null || current.closed)
            return;

        if (type == CustomerType.NeedsHelpAtDoor)
        {
            current.ignoredWaitingCustomers++;
            AddReputation(-4, "Customer left");
        }
        else if (type == CustomerType.FollowsPlayer)
        {
            current.missedRequests++;
            AddReputation(-3, "Customer left");
        }
    }

    public static void ThiefResult(bool recovered)
    {
        if (current == null || current.closed)
            return;

        if (recovered)
        {
            current.caught++;
            current.ShowScore("Parcel recovered", 1, "Luck");
        }
        else
        {
            current.escaped++;
            current.ShowScore("Thief escaped with parcel", -1, "Luck");
            AddReputation(-10, "Theft");
        }
    }

    private void Update()
    {
        if (!started || closed)
            return;

        float elapsed = Time.time - startedAt;
        if (elapsed >= preparation + service)
        {
            RefreshClocks(ClosingMinute);
            CloseShift();
            return;
        }

        int minute = elapsed < preparation
            ? OpeningMinute - Mathf.CeilToInt(preparation - elapsed)
            : OpeningMinute + Mathf.FloorToInt((ClosingMinute - OpeningMinute) * (elapsed - preparation) / service);
        RefreshClocks(Mathf.Min(ClosingMinute - 1, minute));
    }

    private void RefreshClocks(int minute)
    {
        if (minute == lastMinute)
            return;

        lastMinute = minute;
        const int minutesPerDay = 24 * 60;
        minute = (minute % minutesPerDay + minutesPerDay) % minutesPerDay;
        string clock = $"{minute / 60:00}:{minute % 60:00}";
        if (wallClock != null)
            wallClock.text = clock;
        if (watchClock != null)
            watchClock.text = clock;
    }

    private bool usingResultScreen;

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
            else if ((package.gameObject.activeInHierarchy || package.holder is PlayerController) && !shelved.Contains(package))
            {
                unstocked++;
            }
        }

        int finalReputation = Reputation;
        closed = true;
        usingResultScreen = DepotUI.StationGuide.ShowResult(finalReputation,
            $"Luck {caught - escaped:+0;-0;0} (caught {caught}, escaped {escaped})   |   Checked out {checkedOut}\n" +
            $"Unstocked {unstocked}   |   Missed help {missedRequests + ignoredWaitingCustomers}   |   Net reputation {reputationEvents:+0;-0;0}");
        CustomerHelpUI.Dismiss();
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        StationAudio.Play("celebration", 0.65f);
    }

    private void OnGUI()
    {
        if (!closed)
        {
            while (recentScores.Count > 0 && recentScores.Peek().expires <= Time.unscaledTime)
                recentScores.Dequeue();

            var scoreStyle = new GUIStyle(GUI.skin.box) { fontSize = 25, alignment = TextAnchor.MiddleCenter };
            GUI.Box(new Rect(16f, 14f, 216f, 51f), $"Reputation: {Reputation}", scoreStyle);
            GUILayout.BeginArea(new Rect(16f, 73f, 280f, 96f));
            var eventStyle = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            Color originalColor = GUI.contentColor;
            foreach (var entry in recentScores)
            {
                GUI.contentColor = entry.delta == 0 ? originalColor : (entry.delta > 0 ? new Color(0.57f, 1f, 0.68f) : new Color(1f, 0.64f, 0.6f));
                GUILayout.Label(entry.message, eventStyle);
            }
            GUI.contentColor = originalColor;
            GUILayout.EndArea();
            return;
        }

        if (usingResultScreen) return;
        float width = Mathf.Min(450f, Screen.width - 32f);
        var area = new Rect((Screen.width - width) / 2f, (Screen.height - 300f) / 2f, width, 300f);
        GUILayout.BeginArea(area, GUI.skin.box);
        GUILayout.Space(12);
        GUILayout.Label("20:00  |  SHIFT COMPLETE");
        GUILayout.Space(10);
        int stars = DepotUI.ResultScreen.GetStarRating(Reputation);
        GUILayout.Label($"Reputation  {Reputation} / 100  |  {stars} / 3 stars");
        GUILayout.Label($"Luck  {caught - escaped:+0;-0;0}   (caught {caught}, escaped {escaped})");
        GUILayout.Space(10);
        GUILayout.Label($"Checked-out parcels  {checkedOut}");
        GUILayout.Label($"Unstocked parcels  {unstocked}");
        GUILayout.Label($"Missed help  {missedRequests + ignoredWaitingCustomers}   (-{missedRequests * 3 + ignoredWaitingCustomers * 4})");
        GUILayout.Label($"Net reputation change  {reputationEvents:+0;-0;0}");
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Play again", GUILayout.Height(32)))
            SceneManager.LoadScene(gameObject.scene.name);
        GUILayout.Space(8);
        GUILayout.EndArea();
    }

    public static void AnimateParcelPlacement()
    {
        if (current == null || current.leftHand == null || current.rightHand == null)
            return;

        current.placeAnimationStart = Time.time;
        current.releaseLeft = current.leftHand.localPosition;
        current.releaseRight = current.rightHand.localPosition;
    }

    private void LateUpdate()
    {
        if (leftHand == null || rightHand == null || player == null)
            return;

        Vector3 left = RestLeft, right = RestRight;
        Package package = player.GetHeldPackage();
        if (package != null && package.TryGetComponent(out BoxCollider box))
        {
            Vector3 half = box.size * 0.5f;
            Transform view = leftHand.parent;
            Vector3 grip = box.center + new Vector3(0, -half.y * 0.68f, -half.z * 0.46f);
            left = view.InverseTransformPoint(box.transform.TransformPoint(grip - Vector3.right * half.x));
            right = view.InverseTransformPoint(box.transform.TransformPoint(grip + Vector3.right * half.x));
            left += new Vector3(-0.036f, -0.01f, -0.035f);
            right += new Vector3(0.036f, -0.01f, -0.035f);
        }
        else
        {
            float t = (Time.time - placeAnimationStart) / 0.32f;
            if (t >= 0f && t < 1f)
            {
                Vector3 lowering = new Vector3(0, -0.10f, 0.08f) * Mathf.Sin(Mathf.PI * t);
                float blend = Mathf.SmoothStep(0f, 1f, t);
                left = Vector3.Lerp(releaseLeft, RestLeft, blend) + lowering;
                right = Vector3.Lerp(releaseRight, RestRight, blend) + lowering;
            }
        }

        Transform viewTransform = leftHand.parent;
        if (player.LiftedCustomer != null)
        {
            Vector3 body = player.LiftedCustomer.transform.position;
            left = viewTransform.InverseTransformPoint(body) + new Vector3(-0.19f, -0.12f, -0.06f);
            right = viewTransform.InverseTransformPoint(body) + new Vector3(0.19f, -0.12f, -0.06f);
        }
        else if (player.CartGrip != null)
        {
            Transform grip = player.CartGrip;
            left = viewTransform.InverseTransformPoint(grip.position - grip.right * 0.23f);
            right = viewTransform.InverseTransformPoint(grip.position + grip.right * 0.23f);
        }
        float strike = (Time.time - attackAt) / 0.23f;
        if (strike >= 0f && strike < 1f)
            right += new Vector3(-0.09f, 0.14f, 0.42f) * Mathf.Sin(strike * Mathf.PI);

        float follow = 1f - Mathf.Exp(-24f * Time.deltaTime);
        leftHand.localPosition = Vector3.Lerp(leftHand.localPosition, left, follow);
        rightHand.localPosition = Vector3.Lerp(rightHand.localPosition, right, follow);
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
