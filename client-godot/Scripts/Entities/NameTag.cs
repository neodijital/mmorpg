// Karakterin başının üstündeki isim etiketi ve konuşma balonu (ekran çözünürlüğünde
// çizilir: EkranYazisi.cs).
// Oyuncularda adın solunda küçük sınıf simgesi; adın üstünde kontrol etkileri (sersem, don, kafes, kör, susturma,
// yavaş) simge ve kalan süreyle (Okunurluk.cs), diğer etkiler yazıyla.
// Öbür ırktan oyuncuda en üstte küçük kırmızı üçgen (Yavuz 17.12.2026): adlar görünmeyecek kadar uzaktan da
// tıklamadan düşman olduğu anlaşılsın.

using Godot;

public partial class NameTag : Node3D
{
    // Ölçüler etiket pikseli (48 = oyuncu adının puntosu); ekrandaki boy uzaklıktan bağımsız.
    static readonly Color Cizgi = new(0, 0, 0, 0.85f);

    EkranYazisi _ad, _etki, _ust, _balon;   // ad+unvan+klan · yazılı etkiler · kontrol simgeleri ve düşman üçgeni · konuşma
    string _isim = "", _unvan = "", _klan = "", _etkiYazi = "", _soz = "";
    Color _renk = Colors.White, _cizgi = Cizgi, _simgeRenk = Colors.White;
    int _punto = 48;
    Texture2D _simge;
    bool _dusman;
    static ImageTexture _enemyTex;
    readonly System.Collections.Generic.List<(string kod, string sure)> _cc = new();
    EtkiSureleri _sure;
    double _ccTick;
    double _bubbleUntil;

    public override void _Ready()
    {
        // Her varlıkta bir etiket var: kare güncellemesi yalnız konuşma balonu ya da süreli etki varken açık
        // (ShowChat / SetEffects açar, _Process işi bitince kapatır).
        SetProcess(false);
        _ad = EkranYazilari.Ekle(new EkranYazisi { Sahip = this, Boya = AdCiz, Dolu = _isim != "", AdBoyu = AdBoyu, Oncelikli = _oncelikli });
        // Üçgen adlardan (45 m) uzağa da görünür; duvar arkasında da (eskiden de öyleydi).
        _ust = EkranYazilari.Ekle(new EkranYazisi { Sahip = this, Boya = UstCiz, Menzil = 90f, Engelli = false });
    }

    /// Adın yazı boyu: oyuncu/NPC 48 (varsayılan), canavar daha küçük (Yavuz, 20.12.2026).
    public const int KucukAd = 36;
    public void SetFontSize(int size)
    {
        _punto = size;
        AdYenile();
    }

    public void Set(string displayName, Color color)
    {
        displayName ??= "";
        if (displayName == _isim && color == _renk) return;
        _isim = displayName;
        _renk = color;
        AdYenile();
    }

    /// Ad satırı gizlenir, konuşma balonu ve etkiler kalır (NpcPrompt: oyuncunun adı konuştuğu NPC'nin adını örtmesin).
    public bool AdGizli
    {
        get => _adGizli;
        set
        {
            if (_adGizli == value) return;
            _adGizli = value;
            AdYenile();
        }
    }
    bool _adGizli;

    /// Seçili hedef ve oyuncunun kendisi: kalabalıkta adı başka adların altında kalsa da gizlenmez.
    public bool Oncelikli
    {
        get => _oncelikli;
        set { _oncelikli = value; if (_ad != null) _ad.Oncelikli = value; }
    }
    bool _oncelikli;

    /// Ad satırının boyu (etiket pikseli). Unvan ve klan satırı sayılmaz; ölçü ad ya da punto değişince alınır.
    Vector2 AdBoyu()
    {
        if (_olculen != _isim || _olcuPunto != _punto)
        {
            (_olculen, _olcuPunto) = (_isim, _punto);
            _boy = UiYazi.Kalin.GetStringSize(_isim, HorizontalAlignment.Left, -1, _punto);
            _boy.Y = _punto;
        }
        return _simge == null ? _boy : _boy + new Vector2(90f, 0);   // solundaki sınıf simgesi (ortalı ölçü, iki yana)
    }
    string _olculen;
    int _olcuPunto;
    Vector2 _boy;

    void AdYenile() => _ad?.Yenile(!_adGizli && (_isim != "" || _unvan != "" || _klan != "" || _simge != null));

    /// Ad satırı bağlantı noktasında ortalı; altında unvan ya da klan varsa noktanın üstüne çıkar.
    void AdCiz(CanvasItem ci, float k)
    {
        bool altYazi = _unvan != "" || _klan != "";
        var dikey = altYazi ? EkranYazisi.Dikey.Alt : EkranYazisi.Dikey.Orta;
        EkranYazisi.Yaz(ci, k, _isim, _punto, Mathf.RoundToInt(_punto * 14f / 48f), _renk, _cizgi, dikey);
        if (_simge != null)
        {
            // Sınıf simgesi adın sol kenarında, bağlantı noktasının hizasında.
            int fs = EkranYazisi.Punto(_punto, k);
            float w = UiYazi.Kalin.GetStringSize(_isim, HorizontalAlignment.Left, -1, fs).X / k;
            EkranYazisi.Simge(ci, k, _simge, 42f, _simgeRenk, -(w * 0.5f + 28f), 0);
        }
        // NPC unvanı ("‹Dükkân›") adın hemen altında; klan ("<Kurt Ordusu>", 0.87.0) unvan varsa onun da altında, yeşil.
        EkranYazisi.Yaz(ci, k, _unvan, 34, 10, new Color(0.95f, 0.9f, 0.75f, 0.9f), Cizgi, EkranYazisi.Dikey.Ust);
        EkranYazisi.Yaz(ci, k, _klan, 32, 10, new Color(0.6f, 1f, 0.6f, 0.95f), Cizgi, EkranYazisi.Dikey.Ust, 0, _unvan != "" ? -44 : 0);
    }

    const float EnemyPx = 40f;      // üçgenin ekrandaki boyu (etiket pikseli)
    const int EnemyTexPx = 64;

    /// Öbür ırktan oyuncu: başın en üstünde küçük kırmızı üçgen.
    public void SetEnemy(bool on)
    {
        if (on == _dusman) return;
        _dusman = on;
        UstYenile();
    }

    void UstYenile() => _ust?.Yenile(_dusman || _cc.Count > 0);

    /// Kontrol simgeleri ve kalan süreleri adın üstünde yan yana; üçgen onların da üstünde.
    void UstCiz(CanvasItem ci, float k)
    {
        const float adim = 62f;
        float x0 = -(_cc.Count - 1) * adim * 0.5f;
        for (int i = 0; i < _cc.Count; i++)
        {
            var (kod, sure) = _cc[i];
            EkranYazisi.Simge(ci, k, Simge.Kontrol(kod), 40f, Simge.KontrolRengi(kod), x0 + i * adim, 64f);
            EkranYazisi.Yaz(ci, k, sure, 28, 9, Colors.White, new Color(0, 0, 0, 0.9f), EkranYazisi.Dikey.Orta, x0 + i * adim, 34f);
        }
        if (_dusman) EkranYazisi.Simge(ci, k, DusmanUcgeni(), EnemyPx, Colors.White, 0, _cc.Count > 0 ? 124f : 62f);
    }

    /// Aşağı bakan kırmızı üçgen, koyu kenarlı (kodla çizilir, bir kez; 4x4 örnekle yumuşak kenar).
    static ImageTexture DusmanUcgeni()
    {
        if (_enemyTex != null) return _enemyTex;
        int n = EnemyTexPx;
        var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8);
        var a = new Vector2(4, 8); var b = new Vector2(n - 4, 8); var c = new Vector2(n * 0.5f, n - 6);
        float Kenar(Vector2 p) // üçgenin içinde kenara uzaklık (dışarıda negatif)
        {
            float d = float.MaxValue;
            foreach (var (u, v) in new[] { (a, b), (b, c), (c, a) })
            {
                var e = v - u; var nn = new Vector2(e.Y, -e.X).Normalized();
                d = Mathf.Min(d, (p - u).Dot(nn));
            }
            return d;
        }
        if (Kenar((a + b + c) / 3f) < 0) { (a, b) = (b, a); }   // kenar yönü içeriyi pozitif yapsın
        var dolgu = Irk.DusmanAdi; var ust = new Color(1f, 0.62f, 0.55f); var cizgi = new Color(0.08f, 0.02f, 0.02f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float ic = 0, kn = 0;
                for (int sy = 0; sy < 4; sy++)
                    for (int sx = 0; sx < 4; sx++)
                    {
                        float d = Kenar(new Vector2(x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f));
                        if (d >= 5f) ic += 1f / 16f; else if (d >= 0f) kn += 1f / 16f;
                    }
                float al = ic + kn;
                if (al <= 0) { img.SetPixel(x, y, new Color(0, 0, 0, 0)); continue; }
                var renk = dolgu.Lerp(ust, Mathf.Clamp(1f - (y - 8f) / (n * 0.6f), 0f, 1f) * 0.45f);
                var px = cizgi.Lerp(renk, ic / al);
                px.A = al;
                img.SetPixel(x, y, px);
            }
        return _enemyTex = ImageTexture.CreateFromImage(img);
    }

    /// Adın dış çizgisinin rengi (öbür ırkta altın / gümüş; Irk.AdCizgi).
    public void SetOutline(Color c)
    {
        _cizgi = c;
        AdYenile();
    }

    /// Adın solundaki küçük sınıf simgesi (game-icons.net). null: gizli.
    public void SetClassIcon(Texture2D tex, Color color)
    {
        _simge = tex;
        _simgeRenk = color;
        AdYenile();
    }

    /// Adın altındaki küçük unvan (NPC'ler için). Boşsa gizlenir; ad o zaman noktaya ortalanır.
    public void SetTitle(string title)
    {
        _unvan = string.IsNullOrEmpty(title) ? "" : "‹" + title + "›";
        AdYenile();
    }

    /// Adın altındaki klan adı ("<Klan>"). Boşsa gizlenir.
    public void SetClan(string clan)
    {
        _klan = string.IsNullOrEmpty(clan) ? "" : "<" + clan + ">";
        AdYenile();
    }

    /// Üstündeki etkiler (sunucudaki kodlar: sersem, yavas...). Kontrol etkileri simge + kalan süre (sure: bitiş
    /// zamanları; null ya da eski sunucuda süresiz), buff'lar hiç (buff çubuğunda), diğerleri yazıyla. Boşsa gizlenir.
    public void SetEffects(System.Collections.Generic.IEnumerable<string> codes, EtkiSureleri sure = null)
    {
        _sure = sure;
        var names = new System.Collections.Generic.List<string>();
        var cc = new System.Collections.Generic.List<string>();
        if (codes != null)
            foreach (var c in codes)
                if (Simge.KontrolMu(c) && Simge.Kontrol(c) != null) cc.Add(c);
                else if (HudArt.BuffIcon(c) == "") names.Add(GameTexts.EffectName(c));
                // Buff'lar (SC, Şifacı buff'ları, skill güçlendirmeleri) adın üstünde yazılmaz: buff çubuğunda
                // simgeleriyle görünüyor (Yavuz isteği 17.12.2026).
        cc.Sort((a, b) => System.Array.IndexOf(Simge.Kontroller, a).CompareTo(System.Array.IndexOf(Simge.Kontroller, b)));
        _etkiYazi = string.Join(" · ", names);
        if (_etkiYazi != "" || _etki != null)
        {
            // Adın 22 cm üstünde, küçük ve sarımsı (kurgu 4.1).
            _etki ??= EkranYazilari.Ekle(new EkranYazisi
            {
                Sahip = this, Yukari = 0.22f,
                Boya = (ci, k) => EkranYazisi.Yaz(ci, k, _etkiYazi, 32, 10, new Color(1f, 0.85f, 0.45f), Cizgi, EkranYazisi.Dikey.Alt),
            });
            _etki.Yenile(_etkiYazi != "");
        }
        // Simge satırı adın üstünde (ekran pikseliyle: uzaklıktan bağımsız); yazılı etkiler varsa onların da üstünde.
        if (_ust != null) _ust.Yukari = names.Count > 0 ? 0.22f : 0f;
        _cc.Clear();
        foreach (var c in cc) _cc.Add((c, EtkiSureleri.Yazi(_sure?.Kalan(c) ?? -1)));
        _ccTick = 0;
        if (cc.Count > 0) SetProcess(true);
        UstYenile();
    }

    public void SetHeight(float h) => Position = new Vector3(0, h, 0);

    /// Konuşma balonu birkaç saniye görünür.
    public void ShowChat(string text, double seconds = 6)
    {
        _soz = text ?? "";
        _balon ??= EkranYazilari.Ekle(new EkranYazisi
        {
            Sahip = this, Menzil = 30f,
            Boya = (ci, k) => EkranYazisi.Yaz(ci, k, _soz, 40, 12, new Color(1f, 1f, 0.85f), new Color(0, 0, 0, 0.9f),
                EkranYazisi.Dikey.Alt, 0, 0, 420),
        });
        // Adın hemen üstünde (ekran pikseliyle: yakında da uzakta da ada binmez); simge ve üçgen varsa onların da üstünde.
        _balon.Kaydir = 62f + (_cc.Count > 0 ? 50f : 0f) + (_dusman ? 34f : 0f) + (_etkiYazi != "" ? 44f : 0f);
        _balon.Yenile(_soz != "");
        SetProcess(true);
        _bubbleUntil = Time.GetTicksMsec() / 1000.0 + seconds;
    }

    public override void _Process(double delta)
    {
        bool soz = _balon != null && _balon.Dolu;
        if (soz && Time.GetTicksMsec() / 1000.0 > _bubbleUntil) { _balon.Yenile(false); soz = false; }
        if (!soz && _cc.Count == 0)
        {
            SetProcess(false);
            return;
        }
        if (_cc.Count > 0 && (_ccTick -= delta) <= 0)
        {
            _ccTick = 0.1;
            bool degisti = false;
            for (int i = 0; i < _cc.Count; i++)
            {
                string t = EtkiSureleri.Yazi(_sure?.Kalan(_cc[i].kod) ?? -1);
                if (t != _cc[i].sure) { _cc[i] = (_cc[i].kod, t); degisti = true; }
            }
            if (degisti) _ust?.Yenile(true);
        }
    }
}
