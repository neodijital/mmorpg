// İsim etiketlerinin çizildiği arayüz katmanı (bkz. NameTag).

using UnityEngine;

public class NameTagLayer : MonoBehaviour
{
    public static NameTagLayer Instance { get; private set; }

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
