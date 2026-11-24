using UnityEngine;

public class CustomerSpawnArea : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        CustomerAI customer = other.GetComponentInParent<CustomerAI>();
        if (customer == null)
            return;

        // 小偷逃跑或被扔进 Spawn Area 时消失
        if (customer.IsEscapingThief)
            Destroy(customer.gameObject);
    }
}