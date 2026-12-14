// Üçüncü şahıs kamera: hedefin etrafında döner (yaw), yakınlaşıp uzaklaşır (zoom).
// Telefonda: ekranın boş yerinde parmağı sürükle = döndür, iki parmakla sıkıştır = yakınlaş.
// Editörde: farenin sağ tuşuyla sürükle = döndür, tekerlek = yakınlaş. (Bkz. CameraTouchArea.)

using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public static CameraFollow Instance { get; private set; }

    public Transform target;
    [Tooltip("Hedefin neresine bakılsın (yerden yükseklik)")]
    public float lookHeight = 1.5f;
    public float distance = 15f;
    public float minDistance = 6f;
    public float maxDistance = 28f;
    [Tooltip("Yukarıdan bakış açısı (derece)")]
    public float pitch = 45f;
    public float minPitch = 20f;
    public float maxPitch = 70f;
    public float yaw;
    public float smooth = 10f;

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Rotate(float deltaYaw, float deltaPitch = 0f)
    {
        yaw = Mathf.Repeat(yaw + deltaYaw, 360f);
        pitch = Mathf.Clamp(pitch + deltaPitch, minPitch, maxPitch);
    }

    public void Zoom(float delta) => distance = Mathf.Clamp(distance + delta, minDistance, maxDistance);

    /// Işınlanma / sahneye ilk giriş: yumuşatmadan direkt yerine koy.
    public void Snap()
    {
        if (target == null) return;
        transform.position = Goal(out var look);
        transform.LookAt(look);
    }

    Vector3 Goal(out Vector3 look)
    {
        look = target.position + Vector3.up * lookHeight;
        var rot = Quaternion.Euler(pitch, yaw, 0);
        return look - rot * Vector3.forward * distance;
    }

    void LateUpdate()
    {
        if (target == null) return;
        var goal = Goal(out var look);
        if ((goal - transform.position).sqrMagnitude > 50f * 50f)
            transform.position = goal;
        else
            transform.position = Vector3.Lerp(transform.position, goal, 1f - Mathf.Exp(-smooth * Time.deltaTime));
        transform.LookAt(look);
    }
}
