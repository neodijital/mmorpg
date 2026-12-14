// Bekleme perdesindeki kutuyu hafifçe "nefes aldırır" (bir şeylerin olduğu belli olsun).

using UnityEngine;

public class Spinner : MonoBehaviour
{
    RectTransform _target;
    public void Init(RectTransform target) => _target = target;

    void Update()
    {
        if (_target == null) return;
        float s = 1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.015f;
        _target.localScale = new Vector3(s, s, 1);
    }
}
