// Açılışta yeni sürüm kontrolü: login sunucusuna (aynı port, HTTP) "/surum" sorulur.
// Sunucudaki APK'nın kodu Settings.AppVersionCode'dan büyükse "Güncelle" sorulur; basınca APK
// telefonun tarayıcısıyla indirilir, indirme bitince bildirimdeki dosyaya dokunup "Güncelle" denir.
// Sadece Android'de sorar (bilgisayarda APK kurulmaz). Denemek için: -- --guncelleme-test

using Godot;

public partial class UpdateChecker : Node
{
    HttpRequest _http;
    string _base;

    public override void _Ready()
    {
        bool test = System.Array.IndexOf(OS.GetCmdlineUserArgs(), "--guncelleme-test") >= 0;
        if (OS.GetName() != "Android" && !test) return;
        _http = new HttpRequest { Timeout = 8 };
        AddChild(_http);
        _http.RequestCompleted += OnDone;
        string testHost = null;
#if DEV_ARACLARI
        DevAutomation.Requested(out _, out testHost); // geliştirici testi: --sunucu=...
#endif
        _base = $"http://{(string.IsNullOrEmpty(testHost) ? Settings.ServerHost : testHost)}:{Settings.LoginPort}";
        var err = _http.Request(_base + "/surum");
        if (err != Error.Ok) GD.Print("[GÜNCELLEME] istek atılamadı: " + err);
    }

    void OnDone(long result, long code, string[] headers, byte[] body)
    {
        if (result != (long)HttpRequest.Result.Success || code != 200)
        {
            GD.Print($"[GÜNCELLEME] sürüm bilgisi alınamadı ({result}/{code})");
            return;
        }
        var json = Json.ParseString(body.GetStringFromUtf8());
        if (json.VariantType != Variant.Type.Dictionary) return;
        var d = json.AsGodotDictionary();
        int kod = d.ContainsKey("kod") ? d["kod"].AsInt32() : 0;
        string ad = d.ContainsKey("ad") ? d["ad"].AsString() : "";
        string dosya = d.ContainsKey("dosya") ? d["dosya"].AsString() : "";
        long boyut = d.ContainsKey("boyut") ? d["boyut"].AsInt64() : 0;
        GD.Print($"[GÜNCELLEME] sunucuda {ad} ({kod}), bu uygulama {Settings.AppVersionName} ({Settings.AppVersionCode})");
        if (kod <= Settings.AppVersionCode || dosya == "") return;
        string url = _base + dosya;
        string mb = boyut > 0 ? $" ({boyut / 1048576.0:0} MB)" : "";
        GameUI.Instance?.ShowConfirm("Yeni sürüm var",
            $"Diyarlar {ad} çıktı. Sende {Settings.AppVersionName} var.\n\n" +
            $"Güncelle'ye basınca dosya{mb} tarayıcıyla iner. İnince bildirimdeki dosyaya dokun ve Güncelle de.\n" +
            "Tarayıcı \"güvenli değil\" derse \"Yine de indir\"i seç.",
            "Güncelle", () => OS.ShellOpen(url));
    }
}
