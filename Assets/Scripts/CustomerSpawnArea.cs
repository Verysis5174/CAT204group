using UnityEngine;

public class CustomerSpawnArea : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        CustomerAI customer = other.GetComponentInParent<CustomerAI>();
        if (customer != null && customer.currentState == CustomerAI.AIState.Thrown)
        {
            // 如果是小偷被扔进这里，直接销毁（抛掉）
            if (customer.customerType == CustomerType.Thief)
            {
                Destroy(customer.gameObject);
            }
            else
            {
                // 如果是普通顾客被扔进这里，没事，自己爬起来继续走
                customer.StopBeingThrown();
            }
        }
    }
}