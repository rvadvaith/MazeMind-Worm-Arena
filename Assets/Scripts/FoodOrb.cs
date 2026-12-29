using UnityEngine;

/// <summary>Collectible frog sprite that stays upright and faces the active camera.</summary>
public class FoodOrb : MonoBehaviour
{
    public int value = 10;
    float phase;
    float baseY;

    void Start()
    {
        phase = Random.value * 6.28f;
        baseY = transform.position.y;
    }

    void LateUpdate()
    {
        phase += Time.deltaTime * 2.5f;
        Vector3 p = transform.position;
        p.y = baseY + Mathf.Sin(phase) * 0.10f;
        transform.position = p;

        // The quad remains vertical, but its face always points at the viewer/camera.
        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 toCamera = cam.transform.position - transform.position;
            toCamera.y = Mathf.Max(toCamera.y, 0.01f);
            if (toCamera.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(toCamera.normalized, Vector3.up);
        }
    }
}
