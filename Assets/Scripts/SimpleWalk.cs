using UnityEngine;

public class SimpleWalker : MonoBehaviour
{
    public float speed = 2f;
    private Rigidbody rb;

    void Start() { rb = GetComponent<Rigidbody>(); }

    void FixedUpdate()
    {
        rb.velocity = transform.forward * speed;
        // стабилизация
        rb.AddTorque(-rb.angularVelocity * 2f, ForceMode.Acceleration);
    }
}