using UnityEngine;

/// <summary>Soft chase camera with stable damping to reduce motion judder.</summary>
public class ArenaCamera : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(0f, 29f, -21f);
    [Range(2f, 18f)] public float positionSharpness = 8.5f;
    [Range(2f, 18f)] public float rotationSharpness = 9f;
    Vector3 velocity;

    void LateUpdate()
    {
        if (target == null) return;
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 desired = target.position + target.TransformDirection(offset);
        transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, 1f / positionSharpness, Mathf.Infinity, dt);
        Vector3 lookPoint = target.position + Vector3.up * 1.25f + target.forward * 2.0f;
        Quaternion desiredRotation = Quaternion.LookRotation(lookPoint - transform.position, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, desiredRotation, 1f - Mathf.Exp(-rotationSharpness * dt));
    }
}
