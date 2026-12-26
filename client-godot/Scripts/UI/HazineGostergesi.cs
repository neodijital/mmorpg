// Hazine Haritası göstergesi (sunucu: internal/game/hazine.go). Üstünde harita varken sol üstte görev takipçisinin yerine
// geçer: ipucu, arama bölgesine "Git", bölgedeyken ısınan pusula. Yanındaki düğme görevle hazine arasında değiştirir.
// Hazinenin üstüne gelince karakterin üstünde "KAZ" düğmesi çıkar.

using System;
using System.Linq;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class HazineGostergesi : Control
{
    public const float Boy = 138;
    const string GitId = "hazine";

    /// Görev takipçisi gizlensin mi.
    public Action<bool> OnYer;
    public Func<bool> PencereAcik;
    /// Karta dokunuldu: haritada göster.
    public Action OnHarita;

    TreasureState _st;
    ulong _geldi;
    bool _kapali;            // oyuncu görev takipçisine döndü
    double _bak;
    float _isi;              // pusulanın yumuşak değeri
    readonly PanelContainer _kart;
    readonly Label _bas, _yer, _yol;
    readonly Control _pusula;
    readonly Button _git;
    public Button Degistir { get; }
    public Button Kaz { get; }

    static GameClient Client => NetworkManager.Instance.Client;
    public TreasureState Durum => _st;
    public Control Kart => _kart;
    /// Kart görev takipçisinin yerinde duruyor mu (oyuncu göreve geçmediyse).
    public bool Izleniyor => Visible && !_kapali;
    public Button GitDugmesi => _git;

    static readonly string[] IsiAdi = { "", "Soğuk", "Ilık", "Sıcak!", "Burada!" };
    static readonly Color[] IsiRengi = { UiTheme.TextDim, new(0.45f, 0.75f, 1f), new(1f, 0.85f, 0.4f), new(1f, 0.55f, 0.2f), new(1f, 0.32f, 0.2f) };
    public static readonly Color Parsomen = new(0.93f, 0.80f, 0.55f), Kadim = new(1f, 0.6f, 0.25f);

    public HazineGostergesi(float en)
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _kart = new PanelContainer { Name = "HazineKarti", CustomMinimumSize = new Vector2(en, Boy), Size = new Vector2(en, Boy), MouseFilter = MouseFilterEnum.Stop };
        var sb = UiTheme.Box(new Color(0.15f, 0.10f, 0.045f, 0.86f), 10);
        sb.BorderColor = new Color(Parsomen, 0.7f);
        sb.SetBorderWidthAll(2);
        sb.SetCornerRadiusAll(12);
        _kart.AddThemeStyleboxOverride("panel", sb);
        _kart.GuiInput += e =>
        {
            if ((e is InputEventScreenTouch t && !t.Pressed) || (e is InputEventMouseButton m && !m.Pressed && m.ButtonIndex == MouseButton.Left)) { OnHarita?.Invoke(); _kart.AcceptEvent(); }
        };
        AddChild(_kart);
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", 10);
        _kart.AddChild(h);
        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        v.AddThemeConstantOverride("separation", 1);
        h.AddChild(v);
        _bas = UiKit.Label(v, "", UiTheme.FontSmall - 6, Parsomen);
        _yer = UiKit.Label(v, "", UiTheme.FontSmall - 1, UiTheme.Text);
        _yol = UiKit.Label(v, "", UiTheme.FontSmall - 6, new Color(0.88f, 0.84f, 0.76f));
        foreach (var l in new[] { _bas, _yer, _yol })
        {
            l.AutowrapMode = TextServer.AutowrapMode.Off;
            l.ClipText = true;
            l.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        }
        _pusula = new Control { CustomMinimumSize = new Vector2(0, 12), MouseFilter = MouseFilterEnum.Ignore };
        _pusula.Draw += PusulaCiz;
        v.AddChild(_pusula);
        _git = UiKit.Button(h, "Git", Git, UiTheme.AccentDark, UiTheme.FontNormal, 80);
        _git.CustomMinimumSize = new Vector2(116, 80);
        _git.SizeFlagsVertical = SizeFlags.ShrinkCenter;

        // Kartın sağında: hazine / görev.
        Degistir = UiKit.Button(this, "", () => { _kapali = !_kapali; Yenile(); }, new Color(0.30f, 0.20f, 0.09f), UiTheme.FontSmall, 72);
        Degistir.Position = new Vector2(en + 8, 0);
        Degistir.Size = Degistir.CustomMinimumSize = new Vector2(72, 72);
        Degistir.Draw += () =>
        {
            var t = GD.Load<Texture2D>("res://Simgeler/arayuz/" + (_kapali ? "harita" : "gorev") + ".svg");
            Degistir.DrawTextureRect(t, new Rect2(16, 16, 40, 40), false, _st?.Ancient ?? false ? Kadim : Parsomen);
        };

        Kaz = new Button { Name = "Kaz", Text = "KAZ", FocusMode = FocusModeEnum.None, Visible = false, CustomMinimumSize = new Vector2(300, 104) };
        Kaz.AddThemeFontSizeOverride("font_size", UiTheme.FontLarge + 6);
        foreach (string r in new[] { "font_color", "font_pressed_color", "font_hover_color" }) Kaz.AddThemeColorOverride(r, new Color(0.12f, 0.08f, 0.02f));
        UiKit.SetButtonColor(Kaz, UiTheme.Accent);
        Kaz.Pressed += () => { OtoYuruyus.Instance?.Birak(); Client.TreasureDig(); };
        Visible = false;
    }

    public HazineGostergesi() : this(520) { }

    /// Sunucudan yeni durum (null ya da active = false: harita yok).
    public void Set(TreasureState st)
    {
        bool vardi = _st != null;
        _st = st is { Active: true } ? st : null;
        _geldi = Time.GetTicksMsec();
        if (_st != null && (_st.FoundNow || !vardi || _st.Phase != 0)) _kapali = false;
        Yenile();
    }

    void Yenile()
    {
        Visible = _st != null && !Client.InDuel && !Client.InCastle && !Client.InTower;
        _kart.Visible = !_kapali;
        Degistir.QueueRedraw();
        OnYer?.Invoke(Visible && !_kapali);
        Kaz.Visible = Visible && _st.Heat == 4 && _st.Phase == 0 && !(Client.Me?.Dead ?? true) && !(PencereAcik?.Invoke() ?? false);
        if (!Visible) return;
        string harita = GameDB.Maps.FirstOrDefault(m => m.Id == _st.MapId)?.Name ?? "";
        _bas.Text = (_st.Step > 1 ? $"{_st.Name} · {_st.Step}. durak" : _st.Name) + (_st.Heat == 0 ? " · " + harita : "");
        _bas.AddThemeColorOverride("font_color", _st.Ancient ? Kadim : Parsomen);
        var y = OtoYuruyus.Instance;
        bool yuruyor = y is { Aktif: true } && y.GorevId == GitId;
        int sn = Mathf.CeilToInt(Mathf.Max(0, _st.LeftMs / 1000f - (Time.GetTicksMsec() - _geldi) / 1000f));
        (_yer.Text, _yol.Text) = _st.Phase switch
        {
            1 => ("Kazıyorsun…", "Kıpırdarsan kazı yarıda kalır"),
            2 => ($"Nöbetçiler: {_st.Total - _st.Alive}/{_st.Total}", $"Hazine açılsın diye hepsini yen · {sn / 60}:{sn % 60:00}"),
            _ => (_st.CluePlace, _st.ClueWay),
        };
        _git.Visible = _st.Phase == 0 && _st.Heat < 2;
        _git.Text = yuruyor ? "Dur" : "Git";
        _pusula.Visible = _st.Phase == 0 && _st.Heat > 0;
        _pusula.QueueRedraw();
    }

    void Git()
    {
        var y = OtoYuruyus.Instance;
        if (_st?.Center == null || y == null) return;
        if (y.Aktif && y.GorevId == GitId) y.Birak();
        else y.YereGit(_st.MapId, new Vector2(_st.Center.X, _st.Center.Z), 4f, GitId);
        _bak = 0;
        Yenile();
    }

    /// Dört bölmeli pusula ve sağında adı.
    void PusulaCiz()
    {
        if (_st == null) return;
        float en = _pusula.Size.X, yaziEn = 118, w = (en - yaziEn - 3 * 5) / 4;
        for (int i = 0; i < 4; i++)
        {
            var r = new Rect2(i * (w + 5), 1, w, 10);
            _pusula.DrawRect(r, new Color(0, 0, 0, 0.55f));
            float dolu = Mathf.Clamp(_isi - i, 0, 1);
            if (dolu > 0) _pusula.DrawRect(new Rect2(r.Position, new Vector2(w * dolu, 10)), IsiRengi[i + 1]);
        }
        int h = Mathf.Clamp(_st.Heat, 0, 4);
        var f = UiYazi.Kalin;
        int boy = UiTheme.FontSmall - 6;
        float yw = f.GetStringSize(IsiAdi[h], HorizontalAlignment.Left, -1, boy).X;
        _pusula.DrawStringOutline(f, new Vector2(en - yw, 13), IsiAdi[h], HorizontalAlignment.Left, -1, boy, 5, new Color(0, 0, 0, 0.8f));
        _pusula.DrawString(f, new Vector2(en - yw, 13), IsiAdi[h], HorizontalAlignment.Left, -1, boy, IsiRengi[h]);
    }

    public override void _Process(double delta)
    {
        if (_st == null) return;
        if (_isi != _st.Heat)
        {
            _isi = Mathf.MoveToward(_isi, _st.Heat, (float)delta * 5);
            _pusula.QueueRedraw();
        }
        if (Kaz.Visible) Kaz.Scale = Vector2.One * (1 + 0.03f * Mathf.Sin(Time.GetTicksMsec() / 160f));
        if ((_bak -= delta) > 0) return;
        _bak = 0.3;
        Yenile();
    }
}
