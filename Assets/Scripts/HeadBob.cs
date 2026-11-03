using UnityEngine;

public class HeadBob : MonoBehaviour
{
    [Header("幅度（越小越不晕）")]
    public float verticalAmplitude = 0.04f;    // 上下起伏幅度，推荐 0.03~0.05
    public float horizontalAmplitude = 0.015f; // 左右摆动幅度，晕就设 0

    [Header("节奏")]
    public float bobFrequency = 1.8f;   // 步频（走路的快慢感）
    public float runBoost = 1.4f;       // 跑步时幅度和频率的倍率
    public float smoothTime = 0.1f;     // 平滑过渡时间，越小越硬，越大越软

    [Header("参考速度（与PlayerController对应）")]
    public float walkReferenceSpeed = 5f;
    public float runReferenceSpeed = 8f;

    private Vector3 basePos;       // 记录相机初始的本地位置（即眼睛高度）
    private Vector3 offset;        // 当前晃动的偏移量
    private Vector3 offsetVel;     // SmoothDamp 的参考速度
    private Vector3 lastRootPos;   // 上一帧玩家根节点的位置
    private float cycle;           // 步态相位（0~2π）
    private CharacterController cc;

    void Start()
    {
        cc = GetComponentInParent<CharacterController>();
        // 千万记住：一定要记录相机本来在哪，否则它会掉到脚底下！
        basePos = transform.localPosition;
        lastRootPos = transform.root.position;
    }

    void LateUpdate()
    {
        if (cc == null) return;

        // 1. 通过根节点（Player）的位移反推真实水平速度
        Vector3 currentRootPos = transform.root.position;
        Vector3 deltaMove = currentRootPos - lastRootPos;
        deltaMove.y = 0f; // 只算水平移动
        lastRootPos = currentRootPos;

        float currentSpeed = deltaMove.magnitude / Mathf.Max(Time.deltaTime, 0.001f);

        // 2. 只有在落地且有一定速度时才晃动
        bool isMoving = cc.isGrounded && currentSpeed > 0.2f;

        Vector3 targetOffset = Vector3.zero;

        if (isMoving)
        {
            // 根据当前速度计算倍率（慢走慢晃，快跑快晃）
            float refSpeed = Input.GetKey(KeyCode.LeftShift) ? runReferenceSpeed : walkReferenceSpeed;
            float speedFactor = Mathf.Clamp(currentSpeed / refSpeed, 0.5f, runBoost);

            // 推进步态相位
            cycle += Time.deltaTime * bobFrequency * speedFactor * Mathf.PI * 2f;
            if (cycle > Mathf.PI * 2f) cycle -= Mathf.PI * 2f;

            // 计算目标偏移
            // Y轴：sin(2t) 一个完整步子起伏两次，加负号让它起步先往下沉
            targetOffset.y = -Mathf.Sin(cycle * 2f) * verticalAmplitude * speedFactor;
            // X轴：sin(t) 一个完整步子左右各一次
            targetOffset.x = Mathf.Sin(cycle) * horizontalAmplitude * speedFactor;
        }

        // 3. 使用 SmoothDamp 平滑逼近目标，避免急停急起
        offset = Vector3.SmoothDamp(offset, targetOffset, ref offsetVel, smoothTime);

        // 4. 应用到相机本地坐标（绝对不要改 rotation！）
        transform.localPosition = basePos + offset;
    }
}