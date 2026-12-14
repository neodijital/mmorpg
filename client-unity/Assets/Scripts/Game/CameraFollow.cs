// Basit üçüncü şahıs kamera: hedefi yukarıdan ve arkadan izler.
using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(0, 12, -10);
    public float smooth = 8f;

    void LateUpdate()
    {
        if (target == null) return;
        var goal = target.position + offset;
        transform.position = Vector3.Lerp(transform.position, goal, 1f - Mathf.Exp(-smooth * Time.deltaTime));
        transform.LookAt(target.position + Vector3.up);
    }
}
