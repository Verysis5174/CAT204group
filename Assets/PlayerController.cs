using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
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

    private CharacterController controller;
    private Camera cam;
    private Transform holdPoint;
    private Vector3 verticalVelocity;
    private float xRotation = 0f;

    private GameObject heldObject;
    private Rigidbody heldRb;
    private string rayDebug = "";

    void Start()
    {
        controller = GetComponent<CharacterController>();
        cam = GetComponentInChildren<Camera>();
        if (cam == null) cam = Camera.main;

        if (cameraHolder == null && cam != null)
            cameraHolder = cam.transform.parent;

        GameObject hp = new GameObject("HoldPoint");
        hp.transform.SetParent(cam.transform);
        hp.transform.localPosition = new Vector3(0, 0, 1.2f);
        holdPoint = hp.transform;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        Look();
        Move();
        HandleInteraction();
    }

    void Look()
    {
        if (holdToLook && !Input.GetMouseButton(0)) return;
        float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity;
        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;
        transform.Rotate(Vector3.up * mouseX);

        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -maxLookAngle, maxLookAngle);
        if (cameraHolder != null)
            cameraHolder.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
    }

    void Move()
    {
        bool grounded = controller.isGrounded;
        if (grounded && verticalVelocity.y < 0f) verticalVelocity.y = -2f;

        float h = Input.GetAxis("Horizontal");
        float v = Input.GetAxis("Vertical");
        Vector3 move = transform.right * h + transform.forward * v;
        if (move.magnitude > 1f) move.Normalize();

        float speed = Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed;
        controller.Move(move * speed * Time.deltaTime);

        if (Input.GetButtonDown("Jump") && grounded)
            verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);

        verticalVelocity.y += gravity * Time.deltaTime;
        controller.Move(verticalVelocity * Time.deltaTime);
    }

    void HandleInteraction()
    {
        if (cam == null) return;
        if (heldObject == null)
            HandlePickup();
        else
            HandleHoldState();
    }

    void HandlePickup()
    {
        GameObject target = FindPackageUnderAim();
        if (target != null)
        {
            rayDebug = "瞄准：" + target.name + "  ← 按 E 拾取";
            if (Input.GetKeyDown(KeyCode.E))
                Pickup(target);
        }
        else
        {
            rayDebug = "准星附近没有包裹";
        }
    }

    void HandleHoldState()
    {
        rayDebug = "手持中：" + heldObject.name + "  ← 按 E 放置 | 按 Q 投掷";

        if (Input.GetKeyDown(KeyCode.E))
        {
            GameObject obj = heldObject;

            // 1. 解除父子关系
            obj.transform.SetParent(null, true);

            if (heldRb != null)
            {
                // 2. 开启物理，不要完全松手，给一个向前的微小推力，把它“递”出去！
                heldRb.isKinematic = false;

                // 清空跟随相机的惯性速度
                heldRb.velocity = Vector3.zero;
                heldRb.angularVelocity = Vector3.zero;

                // 👇 核心：用 AddForce 给一个向前的推力（像轻轻推一下）
                // 力量大小可以根据你的包裹重量和距离调整，默认 2f 差不多
                heldRb.AddForce(cam.transform.forward * 2f, ForceMode.Impulse);
            }

            heldObject = null;
            heldRb = null;
            Debug.Log("包裹已递出！");
        }
        else if (Input.GetKeyDown(KeyCode.Q))
        {
            Throw();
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

        RaycastHit[] hits = Physics.SphereCastAll(ray, aimRadius, interactDistance);
        GameObject nearest = null;
        float nearestDist = float.MaxValue;

        foreach (var h in hits)
        {
            if (h.collider.CompareTag("Package"))
            {
                if (h.distance < nearestDist)
                {
                    nearestDist = h.distance;
                    nearest = h.collider.gameObject;
                }
            }
        }
        return nearest;
    }

    ShelfSlot FindSlotUnderAim()
    {
        Ray ray = new Ray(cam.transform.position, cam.transform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance))
        {
            ShelfSlot slot = hit.collider.GetComponentInParent<ShelfSlot>();

            // 👇 打印射线究竟抓到了什么
            if (slot != null)
            {
                Debug.Log($"【射线侦测】打中物体: {hit.collider.gameObject.name} | 抓到脚本在: {slot.gameObject.name} | 它的 ID 填的是: '{slot.slotID}'");
            }
            else
            {
                Debug.Log($"【射线侦测】打中物体: {hit.collider.gameObject.name} | 往上找不到 ShelfSlot 脚本！");
            }

            if (slot != null && !slot.isOccupied)
                return slot;
        }

        // 如果射线没中，再用球形射线（SphereCast）找附近的
        RaycastHit[] hits = Physics.SphereCastAll(ray, aimRadius, interactDistance);
        ShelfSlot nearest = null;
        float nearestDist = float.MaxValue;

        foreach (var h in hits)
        {
            ShelfSlot slot = h.collider.GetComponentInParent<ShelfSlot>();
            if (slot != null && !slot.isOccupied)
            {
                if (h.distance < nearestDist)
                {
                    nearestDist = h.distance;
                    nearest = slot;
                }
            }
        }
        return nearest;
    }

    void PlaceOnSlot(ShelfSlot slot)
    {
        GameObject obj = heldObject;
        Package pkg = obj.GetComponent<Package>();

        if (pkg == null) return;

        // 👇 加上这句！看看真实的 ID 到底是什么
        Debug.Log($"【查ID】手里包裹要去: '{pkg.targetSlotID}' | 射线打到的货架是: '{slot.slotID}'");

        if (pkg.targetSlotID == slot.slotID)
        {
            // 1. 解除和相机的父子关系，让它回归世界
            obj.transform.SetParent(null, true);

            if (heldRb != null)
            {
                // 2. 开启物理重力，让包裹自由落下
                heldRb.isKinematic = false;

                // 3. 清空之前的跟随速度，防止它带有玩家走动的惯性飞出去
                heldRb.velocity = Vector3.zero;
                heldRb.angularVelocity = Vector3.zero;
            }

            heldObject = null;
            heldRb = null;

            Debug.Log("包裹已投下，等待触发区接住...");
        }
        else
        {
            Drop();
            Debug.LogWarning("❌ 放错货架了！");
        }
    }

    void Pickup(GameObject obj)
    {
        heldObject = obj;
        heldRb = obj.GetComponent<Rigidbody>();

        if (heldRb != null)
            heldRb.isKinematic = true;

        // 使用 true：拿在手里完美保持世界大小
        obj.transform.SetParent(holdPoint, true);
        obj.transform.localPosition = Vector3.zero;
        obj.transform.localRotation = Quaternion.identity;
    }

    void Drop()
    {
        heldObject.transform.SetParent(null);
        if (heldRb != null) heldRb.isKinematic = false;
        heldObject = null;
        heldRb = null;
    }

    void Throw()
    {
        GameObject obj = heldObject;
        Rigidbody rb = heldRb;

        obj.transform.SetParent(null);

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.AddForce(cam.transform.forward * throwForce, ForceMode.Impulse);
        }

        heldObject = null;
        heldRb = null;
    }

    void OnGUI()
    {
        GUI.color = Color.yellow;
        GUI.Label(new Rect(20, 20, 900, 40), rayDebug);
    }
}