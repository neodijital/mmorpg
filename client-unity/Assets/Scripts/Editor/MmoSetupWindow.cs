// Unity menüsünde "MMO → Kurulum" penceresi. Elle sahne/arayüz kurmaya gerek bırakmaz:
//   1) Sahneyi Kur        : zemin, ağaçlar, oyuncu, kamera, ağ ve arayüz nesneleriyle Assets/Scenes/Oyun.unity
//   2) Android Ayarları   : yatay ekran, internet izni, IL2CPP + ARM64 (Google Play şartı)
//   3) Model Kütüphanesi  : karakter modellerini sürükleyip bırakacağın dosya + hazır Animator Controller
// Proje ilk açıldığında pencere kendiliğinden açılır.

using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class MmoSetupWindow : EditorWindow
{
    const string ScenePath = "Assets/Scenes/Oyun.unity";
    const string LibraryPath = "Assets/Resources/CharacterModelLibrary.asset";
    const string AnimatorPath = "Assets/Animations/KarakterAnimator.controller";
    const string MaterialDir = "Assets/Materials";
    const string HostPrefKey = "mmo_setup_host";
    const string DefaultHost = "185.210.93.176";

    string _host;
    Vector2 _scroll;

    [MenuItem("MMO/Kurulum Penceresi", priority = 0)]
    public static void Open()
    {
        var w = GetWindow<MmoSetupWindow>(true, "MMO Kurulum");
        w.minSize = new Vector2(460, 520);
        w.Show();
    }

    [InitializeOnLoadMethod]
    static void OpenOnFirstLaunch()
    {
        // Her proje için bir kez otomatik aç.
        string key = "mmo_setup_shown_" + Application.dataPath;
        if (EditorPrefs.GetBool(key, false)) return;
        EditorPrefs.SetBool(key, true);
        EditorApplication.delayCall += Open;
    }

    void OnEnable() => _host = EditorPrefs.GetString(HostPrefKey, DefaultHost);

    void OnGUI()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        var title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 16 };
        GUILayout.Label("MMO Kurulum", title);
        EditorGUILayout.HelpBox("Butonlara sırayla bas. Her biri tekrar basılabilir; sahneyi yeniden kurmak eski sahnenin üstüne yazar.", MessageType.Info);

        GUILayout.Space(8);
        GUILayout.Label("Login sunucusu adresi", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        _host = EditorGUILayout.TextField("IP / alan adı", _host);
        if (EditorGUI.EndChangeCheck()) EditorPrefs.SetString(HostPrefKey, _host);
        EditorGUILayout.LabelField("Sunucu bu bilgisayardaysa: 127.0.0.1", EditorStyles.miniLabel);

        GUILayout.Space(10);
        if (GUILayout.Button("1) Sahneyi Kur", GUILayout.Height(36))) BuildScene();
        if (GUILayout.Button("2) Android Ayarlarını Yap", GUILayout.Height(36))) AndroidSettings();
        if (GUILayout.Button("3) Model Kütüphanesini Aç", GUILayout.Height(36))) OpenLibrary();

        GUILayout.Space(10);
        GUILayout.Label("Kısayollar", EditorStyles.boldLabel);
        if (GUILayout.Button("Sunucu adresini açık sahneye uygula")) ApplyHostToScene(true);
        if (GUILayout.Button("Oyun sahnesini aç ve Play'e bas"))
        {
            if (!File.Exists(ScenePath)) BuildScene();
            else if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.isPlaying = true;
        }
        if (GUILayout.Button("Kayıtlı giriş bilgilerini sil (PlayerPrefs)"))
        {
            PlayerPrefs.DeleteKey("server_host");
            PlayerPrefs.DeleteKey("last_user");
            Debug.Log("[MMO] Kayıtlı sunucu adresi ve kullanıcı adı silindi.");
        }
        EditorGUILayout.EndScrollView();
    }

    // ---------------- 1) Sahne ----------------

    void BuildScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (File.Exists(ScenePath) &&
            !EditorUtility.DisplayDialog("Sahne zaten var", ScenePath + " yeniden kurulsun mu? (Sahnede elle yaptığın değişiklikler gider.)", "Evet, yeniden kur", "Vazgeç"))
            return;

        EnsureFolder("Assets/Scenes");
        EnsureFolder(MaterialDir);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // Ağ
        var net = new GameObject("Network").AddComponent<NetworkManager>();
        net.loginHost = string.IsNullOrWhiteSpace(_host) ? "127.0.0.1" : _host.Trim();

        // Dünya
        new GameObject("World").AddComponent<WorldView>();
        BuildGround();
        BuildDecor();

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.62f, 0.72f, 0.80f);
        RenderSettings.fogStartDistance = 70f;
        RenderSettings.fogEndDistance = 220f;

        // Oyuncu (RequireComponent: CharacterView + NameTag da eklenir)
        var player = new GameObject("Oyuncu");
        player.AddComponent<LocalPlayer>();
        player.transform.position = new Vector3(500, 0, 500);

        // Kamera
        var cam = Camera.main;
        if (cam == null)
        {
            cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            cam.tag = "MainCamera";
        }
        cam.farClipPlane = 400f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = RenderSettings.fogColor;
        var follow = cam.gameObject.AddComponent<CameraFollow>();
        follow.target = player.transform;
        cam.transform.position = new Vector3(500, 12, 488);
        cam.transform.LookAt(new Vector3(500, 1.5f, 500));

        // Arayüz
        var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
        new GameObject("Arayuz").AddComponent<GameUI>();

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("[MMO] Sahne kuruldu: " + ScenePath + "  (sunucu: " + net.loginHost + ")");
        EditorUtility.DisplayDialog("Tamam", "Sahne kuruldu ve derleme listesine eklendi.\n\nPlay'e basıp deneyebilirsin.", "Tamam");
    }

    static void BuildGround()
    {
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Zemin";
        // Plane 10x10 m; harita 0..1024. Biraz taşsın.
        ground.transform.position = new Vector3(512, 0, 512);
        ground.transform.localScale = new Vector3(103, 1, 103);

        var tex = LoadOrCreate(MaterialDir + "/ZeminDoku.asset", () =>
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "ZeminDoku", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var rnd = new System.Random(7);
            var a = new Color(0.34f, 0.50f, 0.27f);
            var b = new Color(0.31f, 0.46f, 0.25f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var c = ((x / 32) + (y / 32)) % 2 == 0 ? a : b;
                float noise = (float)rnd.NextDouble() * 0.05f - 0.025f;
                t.SetPixel(x, y, new Color(c.r + noise, c.g + noise, c.b + noise));
            }
            t.Apply(true);
            return t;
        });
        var mat = LoadOrCreate(MaterialDir + "/Zemin.mat", () => NewMaterial(Color.white));
        mat.mainTexture = tex;
        mat.mainTextureScale = new Vector2(128, 128); // bir kare ≈ 4 m: yürürken hareket belli olsun
        ground.GetComponent<Renderer>().sharedMaterial = mat;
        EditorUtility.SetDirty(mat);
    }

    static void BuildDecor()
    {
        // Yer tutucu ağaç ve kayalar: yön bulmak ve hareketi hissetmek için. Gerçek harita gelince silinir.
        var root = new GameObject("Dekor");
        var trunk = LoadOrCreate(MaterialDir + "/Govde.mat", () => NewMaterial(new Color(0.40f, 0.28f, 0.18f)));
        var leaf = LoadOrCreate(MaterialDir + "/Yaprak.mat", () => NewMaterial(new Color(0.20f, 0.45f, 0.20f)));
        var rock = LoadOrCreate(MaterialDir + "/Kaya.mat", () => NewMaterial(new Color(0.50f, 0.50f, 0.52f)));
        var rnd = new System.Random(42);
        for (int i = 0; i < 450; i++)
        {
            // Yarısı doğma noktası (500,500) çevresinde, kalanı haritaya yayılır.
            float x, z;
            if (i < 225)
            {
                x = 500 + (float)(rnd.NextDouble() * 240 - 120);
                z = 500 + (float)(rnd.NextDouble() * 240 - 120);
            }
            else
            {
                x = (float)(rnd.NextDouble() * 1000 + 12);
                z = (float)(rnd.NextDouble() * 1000 + 12);
            }
            if (Mathf.Abs(x - 500) < 8 && Mathf.Abs(z - 500) < 8) continue; // doğma noktasını boş bırak
            float s = 0.7f + (float)rnd.NextDouble() * 0.8f;
            if (rnd.NextDouble() < 0.7) MakeTree(root.transform, new Vector3(x, 0, z), s, trunk, leaf);
            else MakeRock(root.transform, new Vector3(x, 0, z), s, (float)rnd.NextDouble() * 360f, rock);
        }
        foreach (var t in root.GetComponentsInChildren<Transform>())
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
    }

    static void MakeTree(Transform parent, Vector3 pos, float s, Material trunk, Material leaf)
    {
        var tree = new GameObject("Agac");
        tree.transform.SetParent(parent, false);
        tree.transform.position = pos;
        var t = Prim(PrimitiveType.Cylinder, tree.transform, new Vector3(0, 1.5f * s, 0), new Vector3(0.4f * s, 1.5f * s, 0.4f * s), trunk);
        t.name = "Govde";
        var c = Prim(PrimitiveType.Sphere, tree.transform, new Vector3(0, 3.6f * s, 0), new Vector3(2.6f * s, 2.6f * s, 2.6f * s), leaf);
        c.name = "Yapraklar";
    }

    static void MakeRock(Transform parent, Vector3 pos, float s, float yaw, Material mat)
    {
        var r = Prim(PrimitiveType.Cube, parent, pos + new Vector3(0, 0.4f * s, 0), new Vector3(1.6f * s, 0.9f * s, 1.2f * s), mat);
        r.name = "Kaya";
        r.transform.rotation = Quaternion.Euler(8, yaw, 5);
    }

    static GameObject Prim(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        // Sunucuda çarpışma yok; istemcide de olmasın (oyuncular ağaçların tepesine çıkmasın).
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    static Material NewMaterial(Color color)
    {
        // URP projesinde URP/Lit, değilse Standard.
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        return new Material(shader) { color = color };
    }

    static T LoadOrCreate<T>(string path, System.Func<T> create) where T : Object
    {
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null) return existing;
        var obj = create();
        AssetDatabase.CreateAsset(obj, path);
        return obj;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    void ApplyHostToScene(bool verbose)
    {
        var net = Object.FindAnyObjectByType<NetworkManager>();
        if (net == null)
        {
            if (verbose) EditorUtility.DisplayDialog("Bulunamadı", "Açık sahnede NetworkManager yok. Önce \"Sahneyi Kur\"a bas.", "Tamam");
            return;
        }
        Undo.RecordObject(net, "Sunucu adresi");
        net.loginHost = _host.Trim();
        EditorUtility.SetDirty(net);
        EditorSceneManager.MarkSceneDirty(net.gameObject.scene);
        EditorSceneManager.SaveScene(net.gameObject.scene);
        PlayerPrefs.DeleteKey("server_host"); // eski elle girilmiş adres bunu ezmesin
        if (verbose) Debug.Log("[MMO] Sunucu adresi: " + net.loginHost);
    }

    // ---------------- 2) Android ----------------

    static void AndroidSettings()
    {
        var android = NamedBuildTarget.Android;
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.forceInternetPermission = true;

        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.runInBackground = true;

        string id = PlayerSettings.GetApplicationIdentifier(android);
        if (string.IsNullOrEmpty(id) || id.Contains("DefaultCompany"))
            PlayerSettings.SetApplicationIdentifier(android, "com.neodijital.mmorpg");

        AssetDatabase.SaveAssets();
        string msg = "Yatay ekran, internet izni, IL2CPP + ARM64 ayarlandı.\nUygulama kimliği: " + PlayerSettings.GetApplicationIdentifier(android);
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            if (EditorUtility.DisplayDialog("Android", msg + "\n\nŞu an hedef platform Android değil. Şimdi Android'e geçilsin mi? (Birkaç dakika sürebilir.)", "Geç", "Sonra"))
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        }
        else
        {
            EditorUtility.DisplayDialog("Android", msg, "Tamam");
        }
    }

    // ---------------- 3) Model kütüphanesi ----------------

    static void OpenLibrary()
    {
        EnsureFolder("Assets/Resources");
        var lib = AssetDatabase.LoadAssetAtPath<CharacterModelLibrary>(LibraryPath);
        if (lib == null)
        {
            lib = CreateInstance<CharacterModelLibrary>();
            AssetDatabase.CreateAsset(lib, LibraryPath);
        }
        if (lib.defaultAnimator == null)
        {
            lib.defaultAnimator = LoadOrCreateAnimator();
            EditorUtility.SetDirty(lib);
        }
        AssetDatabase.SaveAssets();
        Selection.activeObject = lib;
        EditorGUIUtility.PingObject(lib);
        EditorUtility.DisplayDialog("Model kütüphanesi",
            "Inspector'da açılan dosyada her sınıfa bir model (prefab/FBX) sürükle.\n\n" +
            "Animasyonlar için " + AnimatorPath + " dosyasını aç: 'Hareket' karışımındaki 3 boş yuvaya " +
            "Idle (0), Walk (1) ve Run (2) animasyonlarını sürükle.", "Tamam");
    }

    static RuntimeAnimatorController LoadOrCreateAnimator()
    {
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(AnimatorPath);
        if (existing != null) return existing;
        EnsureFolder("Assets/Animations");
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(AnimatorPath);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Moving", AnimatorControllerParameterType.Bool);
        ctrl.CreateBlendTreeInController("Hareket", out var tree, 0);
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(null, 0f); // Idle
        tree.AddChild(null, 1f); // Walk
        tree.AddChild(null, 2f); // Run
        AssetDatabase.SaveAssets();
        return ctrl;
    }
}
