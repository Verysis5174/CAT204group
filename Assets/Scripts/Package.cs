using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public enum PackageState
{
    InWarehouse,
    HeldByPlayer,
    OnShelf,
    HeldByCustomer,
    Delivered
}

public class Package : MonoBehaviour
{
    public MonoBehaviour holder;
    public Transform holdPoint;
    public string targetSlotID;
    public string pickupCode;
    public bool isPlaced = false;
    public float snapCenterRatio = 0f;
    public PackageState currentState = PackageState.InWarehouse;

    private Rigidbody rb;
    private Transform storedCartRoot;
    private Collider[] storedPackageColliders;
    private Collider[] storedCartColliders;
    private Canvas pickupCodeCanvas;
    private float? labelHeight;
    private TextMeshProUGUI pickupCodeText;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        CreatePickupCodeLabel();
    }

    public void SetLabelHeight(float height)
    {
        labelHeight = height;
        if (pickupCodeCanvas != null)
        {
            Vector3 position = pickupCodeCanvas.transform.localPosition;
            position.y = height;
            pickupCodeCanvas.transform.localPosition = position;
        }
    }

    private void CreatePickupCodeLabel()
    {
        GameObject canvasObject = new GameObject(
            "PickupCodeWorldCanvas",
            typeof(RectTransform),
            typeof(Canvas));

        canvasObject.transform.SetParent(transform, false);

        pickupCodeCanvas = canvasObject.GetComponent<Canvas>();
        pickupCodeCanvas.renderMode = RenderMode.WorldSpace;
        pickupCodeCanvas.worldCamera = Camera.main;

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(400f, 90f);
        canvasRect.localScale = Vector3.one * 0.002f;

        BoxCollider packageBox = GetComponent<BoxCollider>();

        if (packageBox != null)
        {
            canvasRect.localPosition = new Vector3(
                packageBox.center.x,
                labelHeight ?? packageBox.center.y,
                packageBox.center.z - packageBox.size.z * 0.5f - 0.005f);
        }
        else
        {
            canvasRect.localPosition = new Vector3(0f, 0f, -0.25f);
        }

        canvasRect.localRotation = Quaternion.Euler(0f, 180f, 0f);

        GameObject backgroundObject = new GameObject(
            "LabelBackground",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));

        backgroundObject.transform.SetParent(canvasObject.transform, false);

        RectTransform backgroundRect = backgroundObject.GetComponent<RectTransform>();
        StretchToParent(backgroundRect);

        Image backgroundImage = backgroundObject.GetComponent<Image>();
        backgroundImage.color = Color.white;
        backgroundImage.raycastTarget = false;

        GameObject textObject = new GameObject(
            "PickupCodeText",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));

        textObject.transform.SetParent(canvasObject.transform, false);

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        StretchToParent(textRect);
        textRect.localScale = new Vector3(-1f, 1f, 1f);

        pickupCodeText = textObject.GetComponent<TextMeshProUGUI>();
        pickupCodeText.alignment = TextAlignmentOptions.Center;
        pickupCodeText.fontSize = 42f;
        pickupCodeText.color = Color.black;
        pickupCodeText.enableWordWrapping = false;
        pickupCodeText.raycastTarget = false;
    }

    private void StretchToParent(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void LateUpdate()
    {
        if (pickupCodeText != null)
        {
            pickupCodeText.text = string.IsNullOrEmpty(pickupCode)
                ? "..."
                : DisplayPickupCode;
        }

        if (pickupCodeCanvas != null && pickupCodeCanvas.worldCamera == null)
            pickupCodeCanvas.worldCamera = Camera.main;
    }

    public string DisplayPickupCode => $"{pickupCode}  {ShelfSideLabel()}".TrimEnd();

    private string ShelfSideLabel()
    {
        if (string.IsNullOrEmpty(targetSlotID))
            return string.Empty;
        if (targetSlotID.EndsWith("-L"))
            return "L";
        return targetSlotID.EndsWith("-R") ? "R" : string.Empty;
    }

    private float nextImpactSound;

    private void OnCollisionEnter(Collision collision)
    {
        if (Time.time < nextImpactSound || holder != null ||
            currentState == PackageState.OnShelf || collision.relativeVelocity.sqrMagnitude < 6.25f)
            return;

        nextImpactSound = Time.time + 0.25f;
        StationAudio.PlayAt("bump", transform.position, 0.24f);
    }

    public void StoreInCart(Transform cartRoot, Transform packageParent)
    {
        if (cartRoot == null || packageParent == null || storedCartRoot == cartRoot)
            return;

        ReleaseFromCart();

        if (rb == null)
            rb = GetComponent<Rigidbody>();

        storedPackageColliders = GetComponentsInChildren<Collider>();

        Collider[] allCartColliders = cartRoot.GetComponentsInChildren<Collider>();
        List<Collider> cartColliderList = new List<Collider>();

        foreach (Collider cartCollider in allCartColliders)
        {
            if (cartCollider == null || !cartCollider.enabled || cartCollider.isTrigger)
                continue;

            // 跳过车篮里其他包裹的碰撞体。
            if (cartCollider.GetComponentInParent<Package>() != null)
                continue;

            cartColliderList.Add(cartCollider);
        }

        storedCartColliders = cartColliderList.ToArray();

        // 收纳时忽略包裹与购物车自身的碰撞，避免它们互相卡住。
        foreach (Collider packageCollider in storedPackageColliders)
        {
            if (packageCollider == null)
                continue;

            foreach (Collider cartCollider in storedCartColliders)
            {
                if (cartCollider != null)
                    Physics.IgnoreCollision(packageCollider, cartCollider, true);
            }
        }

        holder = null;
        holdPoint = null;
        isPlaced = false;
        currentState = PackageState.InWarehouse;

        transform.SetParent(packageParent, true);;

        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.useGravity = false;
            rb.isKinematic = true;
        }

        storedCartRoot = cartRoot;
    }

    private void ReleaseFromCart()
    {
        if (storedCartRoot == null)
            return;

        if (storedPackageColliders != null && storedCartColliders != null)
        {
            foreach (Collider packageCollider in storedPackageColliders)
            {
                if (packageCollider == null)
                    continue;

                foreach (Collider cartCollider in storedCartColliders)
                {
                    if (cartCollider != null)
                        Physics.IgnoreCollision(packageCollider, cartCollider, false);
                }
            }
        }

        if (rb == null)
            rb = GetComponent<Rigidbody>();

        if (rb != null)
            rb.useGravity = true;

        storedCartRoot = null;
        storedPackageColliders = null;
        storedCartColliders = null;
    }

    public void OnPickedUp()
    {
        ReleaseFromCart();

        isPlaced = false;
        currentState = PackageState.HeldByPlayer;

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }
    }

    public void FreezeOnShelf(Vector3 position, Quaternion rotation)
    {
        if (isPlaced)
            return;

        isPlaced = true;
        currentState = PackageState.OnShelf;

        if (rb == null)
            rb = GetComponent<Rigidbody>();

        if (rb != null)
        {
            if (!rb.isKinematic)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            rb.isKinematic = true;
            rb.position = position;
            rb.rotation = rotation;
        }

        transform.SetPositionAndRotation(position, rotation);
    }

    public void HandOverTo(MonoBehaviour newHolder, Transform newHoldPoint)
    {
        holder = newHolder;
        holdPoint = newHoldPoint;

        if (newHoldPoint == null) return;

        transform.SetParent(newHoldPoint, false);
        transform.localPosition = newHolder is PlayerController
    ? new Vector3(0f, -0.25f, 0f)
    : Vector3.zero;
        transform.localRotation = Quaternion.identity;
    }
}