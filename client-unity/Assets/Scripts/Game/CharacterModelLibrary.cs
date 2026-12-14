// Karakter modellerinin tek listesi. Asset Store / Mixamo'dan model gelince
// sadece bu dosyadaki alanlara sürükle-bırak yapılır; kod değişmez.
//
// Dosyanın kendisi: Assets/Resources/CharacterModelLibrary.asset
// (MMO → Kurulum penceresindeki "Model kütüphanesini aç" butonu oluşturur ve seçer.)
//
// Model hazırlama kuralları:
//  - Modelin pivotu ayak tabanında olsun, yüzü +Z'ye (ileri) baksın (Mixamo modelleri böyledir).
//  - Animator Controller'da "Speed" adlı float parametre olsun: 0 = dur, 1 = yürü, 2+ = koş.
//    İsteğe bağlı "Moving" adlı bool parametre de doldurulur.
//  - Modelde Animator yoksa veya controller'ı boşsa aşağıdaki defaultAnimator atanır.

using Mmo.Net.Proto;
using UnityEngine;

[CreateAssetMenu(fileName = "CharacterModelLibrary", menuName = "MMO/Karakter Model Kütüphanesi")]
public class CharacterModelLibrary : ScriptableObject
{
    [Header("Sınıf başına model (boş bırakılan sınıf için yer tutucu kapsül kullanılır)")]
    public GameObject warrior;
    public GameObject rogue;
    public GameObject mage;
    public GameObject priest;

    [Header("Ortak ayarlar")]
    [Tooltip("Modelde controller yoksa bu atanır (Idle/Walk/Run, 'Speed' parametreli)")]
    public RuntimeAnimatorController defaultAnimator;

    [Tooltip("Model çok büyük/küçük gelirse buradan ölçekle")]
    public float modelScale = 1f;

    [Tooltip("İsim etiketinin yerden yüksekliği (metre)")]
    public float nameTagHeight = 2.3f;

    [Tooltip("Animasyondaki yürüme hızı (m/sn). Speed parametresi = gerçek hız / bu değer")]
    public float animWalkSpeed = 3f;

    static CharacterModelLibrary _instance;
    static bool _loaded;

    /// Resources klasöründeki kütüphane (yoksa null; o zaman herkes kapsül olur).
    public static CharacterModelLibrary Instance
    {
        get
        {
            if (!_loaded)
            {
                _instance = Resources.Load<CharacterModelLibrary>("CharacterModelLibrary");
                _loaded = true;
            }
            return _instance;
        }
    }

    public GameObject Get(CharacterClass c)
    {
        switch (c)
        {
            case CharacterClass.ClassWarrior: return warrior;
            case CharacterClass.ClassRogue: return rogue;
            case CharacterClass.ClassMage: return mage;
            case CharacterClass.ClassPriest: return priest;
            default: return null;
        }
    }
}
