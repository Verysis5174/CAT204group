using UnityEngine;

public class PushCart : MonoBehaviour
{
    [SerializeField] private Rigidbody cart;
    [SerializeField] private float pushForce = 200f;
    [SerializeField] private float maxPushSpeed = 3f;

    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (cart == null || cart.isKinematic || hit.collider.attachedRigidbody != cart)
            return;

        Vector3 direction = Vector3.ProjectOnPlane(hit.moveDirection, Vector3.up);
        if (direction.sqrMagnitude < 0.01f)
            return;

        direction.Normalize();

        // 玩家朝车身走时才推。
        if (Vector3.Dot(direction, hit.normal) > -0.2f)
            return;

        if (Vector3.Dot(cart.velocity, direction) < maxPushSpeed)
            cart.AddForce(direction * pushForce, ForceMode.Force);
    }
}