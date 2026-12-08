using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public Transform playerHoldPoint;
    public Package heldPackage;
    public GameObject scannerView;
    public FlyerPageController flyerPageController;

    private bool hasScanner = false;
    private Quaternion flyerOriginalRotation;

    public bool HasScanner
    {
        get { return hasScanner; }
    }

    [Header("移动")]
    public float walkSpeed = 5f;
    public float runSpeed = 8f;
    public float jumpHeight = 1.2f;
    public float gravity = -20f;

    [Header("视角")]
    public Transform cameraHolder;
    public float mouseSensitivity = 2f;
    public float maxLookAngle = 85f;
    public bool holdToLook = false;

    [Header("交互")]
    public float interactDistance = 4f;
    public float aimRadius = 0.5f;

    [Header("投掷")]
    public float throwForce = 8f;

    [Header("下蹲")]
    public float crouchSpeed = 2.5f;
    public float standHeight = 2f;
    public float crouchHeight = 1f;
    public float crouchCamY = 0.8f;
    private float standCamY;

    [Header("攻击/推搡")]
    public float attackRange = 2.5f;
    public float attackRadius = 1.5f;
    public float attackCooldown = 0.5f;
    private float nextAttackTime = 0f;

    private CharacterController controller;
    [SerializeField] private Camera cam;
    public Camera ViewCamera => cam;
    private Transform holdPoint;
    private Vector3 verticalVelocity;
    private float xRotation = 0f;

    private readonly GameObject[] backpack = new GameObject[3];
    private readonly Quaternion[] backpackDropRotations = new Quaternion[3];
    private int backpackSlot;
    private GameObject heldObject;
    private Rigidbody heldRb;
    private ScannerPickup highlightedScannerPickup;
    private FlyerHighlight highlightedFlyer;
    private string rayDebug = "";

    private float pickupCooldown = 0f;
    private CustomerAI carriedCustomer;

    public bool IsCarryingCustomer
    {
        get { return carriedCustomer != null; }
    }

    private int selectedSlot = 0; // 0：空手，1：扫描枪

    public int SelectedSlot
    {
        get { return selectedSlot; }
    }

    public bool IsScannerSelected
    {
        get { return selectedSlot == 1; }
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        pushCart = GetComponent<CartGrab>();
        if (cam == null && cameraHolder != null)
            cam = cameraHolder.GetComponentInChildren<Camera>();
        if (cam == null)
            cam = Camera.main;

        if (cam == null)
            return;

        if (cameraHolder == null || !cameraHolder.IsChildOf(transform))
        {
            cameraHolder = new GameObject("CameraHolder").transform;
            cameraHolder.SetParent(transform, false);
            cameraHolder.localPosition = Vector3.up * 1.72f;
        }

        if (cam.transform.parent != cameraHolder)
        {
            cam.transform.SetParent(cameraHolder, false);
            cam.transform.SetLocalPositionAndRotation(new Vector3(0f, -0.21f, -0.05f), Quaternion.identity);
        }

        cam.enabled = true;
        cam.targetTexture = null;
        cam.targetDisplay = 0;
    }

    void Start()
    {
        if (cam == null)
        {
            Debug.LogError("Player view camera is missing.", this);
            enabled = false;
            return;
        }

        GameObject hp = new GameObject("HoldPoint");
        hp.transform.SetParent(cam.transform);
        hp.transform.localPosition = new Vector3(0, 0, 1.2f);

        holdPoint = hp.transform;
        playerHoldPoint = holdPoint;

        if (scannerView != null)
            scannerView.SetActive(IsScannerSelected);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (cameraHolder != null)
            standCamY = cameraHolder.localPosition.y;
    }

    private CustomerSpawner stationSpawner;
    private CartGrab pushCart;

    public bool IsTurningToCustomer { get; set; }
    public bool CanStartHelpDialogue => !IsTurningToCustomer && !CustomerHelpUI.IsOpen &&
        (flyerPageController == null || !flyerPageController.IsOpen) && carriedCustomer == null;

    public void FinishCustomerTurn()
    {
        IsTurningToCustomer = false;
        if (cameraHolder != null)
            xRotation = Mathf.DeltaAngle(0f, cameraHolder.localEulerAngles.x);
    }

    void Update()
    {
        if (StationShift.IsClosed)
            return;

        if (pickupCooldown > 0)
            pickupCooldown -= Time.deltaTime;

        if (flyerPageController != null && flyerPageController.IsOpen)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        if (IsTurningToCustomer || CustomerHelpUI.IsOpen)
            return;

        if (Input.GetKeyDown(KeyCode.E) && pushCart != null && pushCart.IsHoldingCart &&
            pushCart.TryTogglePush(cam))
            return;

        if (heldObject == null && CanStartHelpDialogue && Input.GetKeyDown(KeyCode.E) &&
            CustomerAI.TryTalkToWaitingCustomer(this))
            return;

        if (Input.GetKeyDown(KeyCode.E) && cam != null)
        {
            if (stationSpawner == null)
                stationSpawner = FindObjectOfType<CustomerSpawner>();
            if (stationSpawner != null && stationSpawner.TryUseWarehouseDoor(cam.transform))
                return;

            if (heldObject == null && carriedCustomer == null && !IsScannerSelected &&
                pushCart != null && pushCart.TryTogglePush(cam))
                return;
        }

        HandleInventoryInput();

        Look();
        Move();
        HandleInteraction();

        if (Input.GetMouseButtonDown(0) &&
            Time.time >= nextAttackTime &&
            carriedCustomer == null)
        {
            Attack();
        }
    }

    void HandleInventoryInput()
    {
        CartGrab cartGrab = GetComponent<CartGrab>();

        if (carriedCustomer != null ||
            (cartGrab != null && cartGrab.IsHoldingCart))
        {
            return;
        }

        if (!Input.GetKey(KeyCode.Tab))
        {
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
                SelectBackpackSlot(0);
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
                SelectBackpackSlot(1);
            else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
                SelectBackpackSlot(2);
            return;
        }

        if (heldObject != null)
            return;

        int targetSlot = selectedSlot;

        if (Input.GetKey(KeyCode.Tab))
        {
            if (Input.GetKeyDown(KeyCode.Alpha1) ||
                Input.GetKeyDown(KeyCode.Keypad1))
            {
                targetSlot = 0;
            }
            else if (hasScanner &&
                     (Input.GetKeyDown(KeyCode.Alpha2) ||
                      Input.GetKeyDown(KeyCode.Keypad2)))
            {
                targetSlot = 1;
            }

            float scroll = Input.GetAxis("Mouse ScrollWheel");

            if (hasScanner && scroll != 0f)
                targetSlot = selectedSlot == 0 ? 1 : 0;
        }

        if (targetSlot != selectedSlot)
        {
            selectedSlot = targetSlot;
            StationAudio.Play("button", 0.22f);

            if (scannerView != null)
                scannerView.SetActive(IsScannerSelected);

            Debug.Log(selectedSlot == 0 ? "当前选择：空手" : "当前选择：扫描枪");
        }
    }

    private void SelectBackpackSlot(int index)
    {
        if (backpackSlot == index && !IsScannerSelected)
            return;

        if (heldObject != null)
            heldObject.SetActive(false);

        selectedSlot = 0;
        if (scannerView != null)
            scannerView.SetActive(false);

        backpackSlot = index;
        heldObject = backpack[index];
        heldRb = heldObject != null ? heldObject.GetComponent<Rigidbody>() : null;
        flyerOriginalRotation = backpackDropRotations[index];

        if (heldObject != null)
            heldObject.SetActive(true);

        StationAudio.Play("button", 0.22f);
    }

    private void ClearSelectedBackpackSlot()
    {
        backpack[backpackSlot] = null;
        heldObject = null;
        heldRb = null;
    }

    void Look()
    {
        if (holdToLook && !Input.GetMouseButton(0))
            return;

        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;

        transform.Rotate(Vector3.up * mouseX);

        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -maxLookAngle, maxLookAngle);

        if (cameraHolder != null)
            cameraHolder.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }

    private float stepDistance;

    void Move()
    {
        bool isCrouching = Input.GetKey(KeyCode.LeftControl);

        float targetHeight = isCrouching ? crouchHeight : standHeight;
        controller.height = Mathf.Lerp(
            controller.height,
            targetHeight,
            Time.deltaTime * 10f);

        controller.center = new Vector3(0, controller.height / 2f, 0);

        if (cameraHolder != null)
        {
            float targetCamY = isCrouching ? crouchCamY : standCamY;
            Vector3 camLocalPos = cameraHolder.localPosition;
            camLocalPos.y = Mathf.Lerp(
                camLocalPos.y,
                targetCamY,
                Time.deltaTime * 10f);
            cameraHolder.localPosition = camLocalPos;
        }

        bool grounded = controller.isGrounded;
        Vector3 movementStart = transform.position;

        if (grounded && verticalVelocity.y < 0f)
            verticalVelocity.y = -2f;

        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");

        Vector3 move = transform.right * h + transform.forward * v;

        if (move.magnitude > 1f)
            move.Normalize();

        float currentSpeed = isCrouching
            ? crouchSpeed
            : (Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed);

        if (carriedCustomer != null)
            currentSpeed *= 0.25f;

        controller.Move(move * currentSpeed * Time.deltaTime);
        if (grounded)
        {
            stepDistance += Vector3.ProjectOnPlane(transform.position - movementStart, Vector3.up).magnitude;
            if (stepDistance >= (isCrouching ? 0.93f : 1.35f))
            {
                stepDistance = 0f;
                StationAudio.Play("step", isCrouching ? 0.12f : 0.24f);
            }
        }

        if (Input.GetButtonDown("Jump") &&
            grounded &&
            !isCrouching &&
            carriedCustomer == null)
        {
            StationAudio.Play("jump", 0.23f);
            verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        verticalVelocity.y += gravity * Time.deltaTime;
        controller.Move(verticalVelocity * Time.deltaTime);
        if (!grounded && controller.isGrounded && verticalVelocity.y < 0f)
            StationAudio.Play("land", 0.29f);
    }

    void HandleInteraction()
    {
        if (cam == null)
            return;

        if (carriedCustomer != null)
        {
            SetScannerPickupHighlight(null);
            SetFlyerHighlight(null);

            rayDebug = "举着顾客！← 按 E 放下 | 按 Q 扔出";

            if (Input.GetKeyDown(KeyCode.E))
            {
                carriedCustomer.StopBeingCarried();
                StationAudio.Play("drop");
                carriedCustomer = null;
            }
            else if (Input.GetKeyDown(KeyCode.Q))
            {
                StationAudio.Play("throw");
                carriedCustomer.BeThrown(
                    cam.transform.forward * 4.5f + Vector3.up * 1f);

                carriedCustomer = null;
            }

            return;
        }

        if (IsScannerSelected)
        {
            SetScannerPickupHighlight(null);
            SetFlyerHighlight(null);

            rayDebug = "当前选择：扫描枪";
            return;
        }

        if (heldObject == null)
            HandlePickup();
        else
            HandleHoldState();
    }

    void HandlePickup()
    {
        ScannerPickup aimedScannerPickup = null;

        if (!hasScanner &&
            Physics.Raycast(
                cam.transform.position,
                cam.transform.forward,
                out RaycastHit scannerHit,
                interactDistance))
        {
            aimedScannerPickup =
                scannerHit.collider.GetComponentInParent<ScannerPickup>();
        }

        SetScannerPickupHighlight(aimedScannerPickup);

        if (aimedScannerPickup != null)
        {
            SetFlyerHighlight(null);
            rayDebug = "扫描枪 - 按 E 拾取";

            if (Input.GetKeyDown(KeyCode.E))
            {
                hasScanner = true;
                StationAudio.Play("pickup");
                aimedScannerPickup.gameObject.SetActive(false);
                rayDebug = "扫描枪已加入物品栏";
            }

            return;
        }

        FlyerHighlight aimedFlyer = null;

        if (Physics.Raycast(
                cam.transform.position,
                cam.transform.forward,
                out RaycastHit flyerHit,
                interactDistance))
        {
            aimedFlyer =
                flyerHit.collider.GetComponentInParent<FlyerHighlight>();
        }

        SetFlyerHighlight(aimedFlyer);

        if (aimedFlyer != null)
        {
            rayDebug = "传单 - 按 E 拿起并查看";

            if (Input.GetKeyDown(KeyCode.E))
            {
                SetFlyerHighlight(null);
                Pickup(aimedFlyer.gameObject);

                if (flyerPageController != null)
                    flyerPageController.OpenFlyer();
                else
                    Debug.LogError(
                        "PlayerController 没有设置 Flyer Page Controller。");
            }

            return;
        }

        GameObject target = FindPackageUnderAim();

        if (target != null)
        {
            rayDebug = "瞄准：" + target.name + "  ← 按 E 拾取";

            if (Input.GetKeyDown(KeyCode.E))
                Pickup(target);

            return;
        }

        RaycastHit[] hits = Physics.SphereCastAll(
            cam.transform.position,
            1f,
            cam.transform.forward,
            2.5f);

        foreach (var hit in hits)
        {
            CustomerAI ai = hit.transform.GetComponentInParent<CustomerAI>();

            if (ai == null ||
                ai.currentState == CustomerAI.AIState.Carried ||
                ai.currentState == CustomerAI.AIState.Thrown)
            {
                continue;
            }

            Package customerPackage = ai.GetPackageHeldByCustomer();

            if (customerPackage != null)
            {
                rayDebug = "顾客手里有包裹 - 按 E 抢走";

                if (Input.GetKeyDown(KeyCode.E))
                    Pickup(customerPackage.gameObject);

                return;
            }

            rayDebug = "瞄准顾客：" + ai.name + "  ← 按 E 举起";

            if (Input.GetKeyDown(KeyCode.E))
            {
                carriedCustomer = ai;
                ai.StartBeingCarried(playerHoldPoint);
                StationAudio.Play("pickup");
            }

            return;
        }

        rayDebug = "准星附近空无一物";
    }

    private void SetScannerPickupHighlight(ScannerPickup target)
    {
        if (highlightedScannerPickup == target)
            return;

        if (highlightedScannerPickup != null)
            highlightedScannerPickup.SetHighlighted(false);

        highlightedScannerPickup = target;

        if (highlightedScannerPickup != null)
            highlightedScannerPickup.SetHighlighted(true);
    }

    private void SetFlyerHighlight(FlyerHighlight target)
    {
        if (highlightedFlyer == target)
            return;

        if (highlightedFlyer != null)
            highlightedFlyer.SetHighlighted(false);

        highlightedFlyer = target;

        if (highlightedFlyer != null)
            highlightedFlyer.SetHighlighted(true);
    }

    void HandleHoldState()
    {
        rayDebug = "手持中：" + heldObject.name + "  ← 按 E 放置/递交 | 按 Q 投掷";

        if (Input.GetKeyDown(KeyCode.E))
        {
            Collider[] hits = Physics.OverlapSphere(transform.position, 3f);

            foreach (var hit in hits)
            {
                CustomerAI ai = hit.transform.GetComponentInParent<CustomerAI>();

                if (ai != null && ai.TryReceiveFromPlayer(this))
                    return;
            }

            GameObject obj = heldObject;
            Package pkg = obj.GetComponent<Package>();
            bool isFlyerItem = obj.GetComponent<FlyerHighlight>() != null;

            obj.transform.SetParent(null, true);

            if (isFlyerItem)
                obj.transform.rotation = flyerOriginalRotation;

            if (pkg != null)
            {
                pkg.isPlaced = false;
                pkg.holder = null;
            }

            obj.transform.position -= cam.transform.forward * 0.05f;

            if (heldRb != null)
            {
                heldRb.isKinematic = false;
                heldRb.velocity = Vector3.zero;
                heldRb.angularVelocity = Vector3.zero;
                heldRb.AddForce(cam.transform.forward * 1.5f, ForceMode.Impulse);
            }

            ClearSelectedBackpackSlot();

            StationAudio.Play("drop");
            Debug.Log("包裹已放置（地面/货架）。");
        }
        else if (Input.GetKeyDown(KeyCode.Q))
        {
            Throw();
        }
    }

    void Attack()
    {
        nextAttackTime = Time.time + attackCooldown;

        Ray ray = new Ray(cam.transform.position, cam.transform.forward);

        if (Physics.SphereCast(ray, 0.5f, out RaycastHit hit, attackRange))
        {
            CustomerAI ai = hit.transform.GetComponentInParent<CustomerAI>();

            if (ai != null)
            {
                Vector3 pushDir = ai.transform.position - transform.position;
                pushDir.y = 0;
                pushDir.Normalize();

                ai.OnHit(pushDir, 0.6f);
                StationAudio.Play("bump");
                rayDebug = "推搡了顾客！";
            }
        }
    }

    GameObject FindPackageUnderAim()
    {
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance))
        {
            if (hit.collider.CompareTag("Package"))
                return hit.collider.gameObject;
        }

        RaycastHit[] hits = Physics.SphereCastAll(
            ray,
            aimRadius,
            interactDistance);

        GameObject nearest = null;
        float nearestDist = float.MaxValue;

        foreach (var hitInfo in hits)
        {
            if (hitInfo.collider.CompareTag("Package") &&
                hitInfo.distance < nearestDist)
            {
                nearestDist = hitInfo.distance;
                nearest = hitInfo.collider.gameObject;
            }
        }

        return nearest;
    }

    void Pickup(GameObject obj)
    {
        StationAudio.Play(obj.GetComponent<FlyerHighlight>() != null ? "page" : "pickup");
        heldObject = obj;
        heldRb = obj.GetComponent<Rigidbody>();

        bool isFlyerItem = obj.GetComponent<FlyerHighlight>() != null;

        if (isFlyerItem)
            flyerOriginalRotation = obj.transform.rotation;

        backpack[backpackSlot] = obj;
        backpackDropRotations[backpackSlot] = flyerOriginalRotation;
        ShelfSlot[] allSlots = FindObjectsOfType<ShelfSlot>();

        foreach (var slot in allSlots)
        {
            if (slot.currentPackage == obj)
            {
                slot.isOccupied = false;
                slot.currentPackage = null;
                break;
            }
        }

        Package pkg = obj.GetComponent<Package>();
        CustomerAI robbedCustomer =
            pkg != null ? pkg.holder as CustomerAI : null;

        if (pkg != null)
            pkg.OnPickedUp();

        if (heldRb != null)
            heldRb.isKinematic = true;

        obj.transform.SetParent(holdPoint, true);
        obj.transform.localPosition = Vector3.zero;

        if (isFlyerItem)
        {
            Canvas flyerFaceCanvas = obj.GetComponentInChildren<Canvas>();

            if (flyerFaceCanvas != null)
            {
                Quaternion faceOffset =
                    Quaternion.Inverse(obj.transform.rotation) *
                    flyerFaceCanvas.transform.rotation;

                Quaternion facePlayer =
                    Quaternion.LookRotation(
                        -cam.transform.forward,
                        cam.transform.up);

                obj.transform.rotation =
                    facePlayer * Quaternion.Inverse(faceOffset);
            }
            else
            {
                obj.transform.localRotation = Quaternion.identity;
            }
        }
        else
        {
            obj.transform.localRotation = Quaternion.identity;
        }

        if (pkg != null)
            pkg.HandOverTo(this, holdPoint);

        if (robbedCustomer != null)
            robbedCustomer.OnPackageStolen(pkg);

        pickupCooldown = 0.5f;
    }

    public Package GetHeldPackage()
    {
        if (heldObject == null)
            return null;

        return heldObject.GetComponent<Package>();
    }

    public Package GivePackageToCustomer()
    {
        if (heldObject == null)
            return null;

        Package pkg = heldObject.GetComponent<Package>();
        heldObject.transform.SetParent(null, true);

        if (pkg != null)
            pkg.holder = null;

        ClearSelectedBackpackSlot();

        return pkg;
    }

    public bool CanGiveToCustomer()
    {
        return pickupCooldown <= 0f;
    }

    void Throw()
    {
        StationAudio.Play("throw");
        GameObject obj = heldObject;
        Rigidbody rb = heldRb;
        bool isFlyerItem = obj.GetComponent<FlyerHighlight>() != null;

        obj.transform.SetParent(null, true);

        if (isFlyerItem)
            obj.transform.rotation = flyerOriginalRotation;

        Package pkg = obj.GetComponent<Package>();

        if (pkg != null)
            pkg.holder = null;

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.AddForce(cam.transform.forward * throwForce, ForceMode.Impulse);
        }

        ClearSelectedBackpackSlot();
    }

    void OnGUI()
    {
        GUI.color = Color.yellow;
        GUI.Label(new Rect(20, 20, 900, 40), rayDebug);

        GUI.color = Color.white;
        float cellWidth = Mathf.Clamp((Screen.width - 40f) / 3f, 80f, 134f);
        for (int i = 0; i < backpack.Length; i++)
        {
            GameObject item = backpack[i];
            string itemName = "Empty";
            if (item != null)
            {
                Package package = item.GetComponent<Package>();
                itemName = package != null ? package.DisplayPickupCode :
                    (item.GetComponent<FlyerHighlight>() != null ? "Flyer" : item.name);
            }

            Color color = i == backpackSlot && !IsScannerSelected
                ? new Color(0.96f, 0.79f, 0.34f) : new Color(0.65f, 0.68f, 0.72f);
            GUI.backgroundColor = color;
            GUI.Box(new Rect(16f + i * (cellWidth + 5f), Screen.height - 63f, cellWidth, 47f),
                $"{i + 1}\n{itemName}");
        }

        GUI.backgroundColor = Color.white;
    }

    public bool HasPackage()
    {
        return heldObject != null;
    }

    public void PickUpPackage(Package pkg)
    {
        if (pkg == null || HasPackage())
            return;

        heldPackage = pkg;
        pkg.HandOverTo(this, playerHoldPoint);
    }

    public void ClearHand()
    {
        heldPackage = null;
    }
}