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
    public bool holdToLook = true;   // true: 按住左键才转视角；false: 始终跟随鼠标

    [Header("交互")]
    public float interactDistance = 4f;
    public float aimRadius = 0.5f;

    private CharacterController controller;
    private Camera cam;
    private Transform holdPoint;
    private Vector3 verticalVelocity;
    private float xRotation = 0f;

    private GameObject heldObject;
    private Rigidbody heldRb;
    private string rayDebug = "射线无命中";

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
        // 按住左键才转视角（holdToLook 为 true 时）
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
            HandlePlaceOrDrop();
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

    void HandlePlaceOrDrop()
    {
        ShelfSlot slot = FindSlotUnderAim();

        if (slot != null)
            rayDebug = "手持中：" + heldObject.name + "  ← 按 Q 放到货架";
        else
            rayDebug = "手持中：" + heldObject.name + "  ← 按 Q 放下";

        if (Input.GetKeyDown(KeyCode.Q))
        {
            if (slot != null)
                PlaceOnSlot(slot);
            else
                Drop();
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
            if (slot != null && !slot.isOccupied)
                return slot;
        }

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

        obj.transform.SetParent(slot.transform);
        obj.transform.position = slot.transform.position;
        obj.transform.rotation = slot.transform.rotation;

        if (heldRb != null)
        {
            heldRb.isKinematic = true;
            heldRb.velocity = Vector3.zero;
            heldRb.angularVelocity = Vector3.zero;
        }

        slot.isOccupied = true;
        heldObject = null;
        heldRb = null;

        Debug.Log("吸附到：" + slot.name);
    }

    void Pickup(GameObject obj)
    {
        heldObject = obj;
        heldRb = obj.GetComponent<Rigidbody>();

        if (heldRb != null)
        {
            heldRb.isKinematic = true;
            heldRb.velocity = Vector3.zero;
            heldRb.angularVelocity = Vector3.zero;
        }

        obj.transform.SetParent(holdPoint);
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

    void OnGUI()
    {
        GUI.color = Color.yellow;
        GUI.Label(new Rect(20, 20, 900, 40), rayDebug);
    }
}