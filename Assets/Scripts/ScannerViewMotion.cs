using UnityEngine;

public class ScannerViewMotion : MonoBehaviour
{
    [SerializeField] private float maxLift = 0.06f;
    [SerializeField] private float startLookingDown = 0.12f;
    [SerializeField] private float fullLiftAt = 0.65f;

    private Transform viewCamera;
    private Vector3 baseLocalPosition;

    private void Start()
    {
        baseLocalPosition = transform.localPosition;
        viewCamera = transform.parent;
    }

    private void LateUpdate()
    {
        if (viewCamera == null)
            return;

        float lookDown = -viewCamera.forward.y;
        float liftAmount = Mathf.InverseLerp(
            startLookingDown,
            fullLiftAt,
            lookDown
        );

        transform.localPosition =
            baseLocalPosition + Vector3.up * (liftAmount * maxLift);
    }
}