// Konuşma kutusu: ekranın altında, sohbetin üstünü örterek konuşanın resmi, adı ve sözü. Oyunu durdurmaz; yürüme alanı,
// skill'ler ve görev kutusu açıkta kalır. Sahneler dokunarak geçilir (dokunulmazsa okuma süresi sonunda kendiliğinden),
// kesme görevlerinin sözü birkaç saniye görünüp gider. Dövüşte, pencere açıkken, ölüyken ve yükleme ekranında bekler.
// Yeni sahne gelince eskisinin okunmamış sözleri düşer: oyuncu demircinin yanındayken Kâhya konuşmaya devam etmesin (hepsi
// Görevler → Hikâye'de okunur).

using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class HikayeKutusu : Control
{
    record Soz(StoryLine Satir, bool Sahne, double Geldi);

    const float Harf = 45;          // saniyede yazılan harf
    const float ResimBoy = 210;
    const double AyniAn = 3;        // sn

    readonly LinkedList<Soz> _sira = new();
    Soz _acik;
    PanelContainer _kutu;
    TextureRect _resim;
    Label _ad, _unvan, _yazi, _devam;
    Button _atla;
    float _t, _sure;
    double _sakin;
    int _can;

    /// Denemeler için: görünen söz (yoksa boş).
    public string Gorunen => _acik != null && Visible ? _yazi.Text : "";
    /// Denemeler için: kutuya sığmayan söz (yoksa null).
    public string Tasan => _yazi.GetLineCount() * _yazi.GetLineHeight() > _yazi.Size.Y + 1 ? _yazi.Text : null;
    public bool Dolu => _acik != null || _sira.Count > 0;
    /// Yavaş yavaş yazılan söz tamamlandı mı.
    bool Yazildi => _yazi.VisibleRatio >= 1;

    static GameClient Client => NetworkManager.Instance.Client;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        Visible = false;
        _kutu = UiKit.Fill(new PanelContainer { MouseFilter = MouseFilterEnum.Ignore });
        var sb = UiTheme.Box(new Color(0.045f, 0.05f, 0.075f, 0.97f), 20);
        sb.BorderColor = HudArt.Gold;
        sb.SetBorderWidthAll(3);
        sb.SetCornerRadiusAll(16);
        _kutu.AddThemeStyleboxOverride("panel", sb);
        AddChild(_kutu);

        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", 22);
        _kutu.AddChild(h);
        _resim = UiKit.Add(h, new TextureRect
        {
            CustomMinimumSize = new Vector2(ResimBoy, ResimBoy), SizeFlagsVertical = SizeFlags.ShrinkCenter,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore,
        });
        var v = UiKit.Add(h, new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        v.AddThemeConstantOverride("separation", 4);
        var bas = UiKit.Add(v, new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore });
        bas.AddThemeConstantOverride("separation", 16);
        _ad = UiKit.Baslik(UiKit.Label(bas, "", UiTheme.FontNormal + 2, HudArt.Gold));
        _unvan = UiKit.Label(bas, "", UiTheme.FontSmall - 6, UiTheme.TextDim);
        _ad.AutowrapMode = _unvan.AutowrapMode = TextServer.AutowrapMode.Off;
        _unvan.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _unvan.VerticalAlignment = VerticalAlignment.Center;
        _unvan.SizeFlagsVertical = SizeFlags.Fill;
        _atla = UiKit.Button(bas, "Atla", Atla, UiTheme.Button, UiTheme.FontSmall - 4, 56);
        _atla.CustomMinimumSize = new Vector2(110, 56);
        _yazi = UiKit.Label(v, "", UiTheme.FontSmall + 2, UiTheme.Text);
        _yazi.SizeFlagsVertical = SizeFlags.ExpandFill;
        _yazi.ClipText = true;   // boyu kutu verir: satır sayısı kutuyu büyütmesin
        _devam = UiKit.Label(v, "Devam ▸", UiTheme.FontSmall - 6, HudArt.Gold, HorizontalAlignment.Right);
        _devam.AutowrapMode = TextServer.AutowrapMode.Off;
    }

    /// Satırları sıraya ekler. sahne: dokunarak geçilir.
    public void Ekle(IEnumerable<StoryLine> satirlar, bool sahne)
    {
        double simdi = Time.GetTicksMsec() / 1000.0;
        // Aynı anda gelenler (görevin sonu ve sıradaki bölümün girişi) birlikte kalır.
        if (sahne)
        {
            for (var n = _sira.First; n != null;)
            {
                var sonra = n.Next;
                if (simdi - n.Value.Geldi > AyniAn) _sira.Remove(n);
                n = sonra;
            }
            if (_acik != null && simdi - _acik.Geldi > AyniAn) _sure = Mathf.Min(_sure, Mathf.Max(_t, _yazi.Text.Length / Harf) + 1.5f);
        }
        foreach (var s in satirlar) _sira.AddLast(new Soz(s, sahne, simdi));
    }

    public void Temizle()
    {
        _sira.Clear();
        Bitir();
    }

    void Bitir()
    {
        _acik = null;
        Visible = false;
    }

    /// Bu sahnenin kalanını geç; arkasından gelen başka söz (sıradaki bölümün girişi) de sahneyse onu da.
    void Atla()
    {
        while (_sira.First is { Value.Sahne: true }) _sira.RemoveFirst();
        Bitir();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) return;
        AcceptEvent();
        Ilerlet();
    }

    /// Dokunma: önce söz tamamlanır, ikinci dokunuş sıradakine geçer.
    public void Ilerlet()
    {
        if (_acik == null) return;
        if (!Yazildi) { _t = Mathf.Max(_t, _yazi.Text.Length / Harf); return; }
        UiKit.Tik();
        Sonraki();
    }

    void Sonraki()
    {
        if (_sira.First == null) { Bitir(); return; }
        _acik = _sira.First.Value;
        _sira.RemoveFirst();
        _t = 0;
        var kisi = GameDB.Kisi(_acik.Satir.Who);
        bool anlatici = string.IsNullOrEmpty(kisi?.Name);
        _ad.Text = kisi?.Name ?? "";
        _unvan.Text = kisi?.Title ?? "";
        _resim.Texture = Portre(kisi);
        _resim.Visible = _resim.Texture != null;
        _ad.Visible = _unvan.Visible = !anlatici;
        _atla.GetParent<Control>().Visible = !anlatici || _acik.Sahne;
        (_atla.GetParent() as BoxContainer).Alignment = anlatici ? BoxContainer.AlignmentMode.End : BoxContainer.AlignmentMode.Begin;
        _yazi.Text = Hikaye.Yaz(_acik.Satir.Text);
        _yazi.AddThemeColorOverride("font_color", anlatici ? new Color(0.86f, 0.82f, 0.7f) : UiTheme.Text);
        _yazi.VisibleRatio = 0;
        _atla.Visible = _acik.Sahne && _sira.First is { Value.Sahne: true };
        _devam.Text = _acik.Sahne ? (_atla.Visible ? "Devam ▸" : "Kapat ▸") : "";
        // Okuma süresi: dakikada ~170 sözcük, sahnede bol payla (oyuncu telefona bakmıyor olabilir).
        _sure = _yazi.Text.Length / (_acik.Sahne ? 11f : 16f) + (_acik.Sahne ? 4f : 2.5f);
        if (_sira.Count > 4) _sure *= 0.6f;   // oyuncu hızlı ilerliyor: sözler geride kalmasın
        Ses.Cal("bildirim", -14);
    }

    public static Texture2D Portre(StoryPerson k)
    {
        if (k == null || string.IsNullOrEmpty(k.Name)) return null;
        string yol = $"res://Arayuz/kisiler/{(k.Image == "" ? k.Id : k.Image)}.png";
        return ResourceLoader.Exists(yol) ? GD.Load<Texture2D>(yol) : null;
    }

    /// Kutuyu şimdi göstermenin sırası mı. Kısa sözler dövüşte de görünür: dokunma istemez, savaş düğmelerini örtmez.
    bool Uygun(HudScreen hud)
    {
        var ui = GameUI.Instance;
        return Client.Me is { Dead: false } && !WorldBuilder.YuklemeEkraniAcik && !hud.PencereAcik && !GameUI.IsTyping && !ui.ModalOpen &&
               !Client.InDuel && !Client.InCastle && !FotoModu.Acik;
    }

    public override void _Process(double delta)
    {
        if (!Dolu) return;
        var me = Client.Me;
        // Sahne sakin anı bekler: saldırı kapalı ve birkaç saniyedir can kaybı yok.
        int can = me?.Hp ?? 0;
        if (can < _can || PlayerCombat.Instance is { Attacking: true }) _sakin = 0;
        else _sakin += delta;
        _can = can;

        bool uygun = GetParent() is HudScreen hud && Uygun(hud);
        if (_acik == null)
        {
            if (!uygun || (_sira.First.Value.Sahne && _sakin < 1.5)) return;
            Sonraki();
        }
        Visible = uygun;
        if (!uygun) return;
        _t += Mathf.Min((float)delta, 0.1f);
        _yazi.VisibleRatio = _yazi.Text.Length == 0 ? 1 : Mathf.Min(1, _t * Harf / _yazi.Text.Length);
        _devam.Modulate = new Color(1, 1, 1, Yazildi ? 0.65f + 0.35f * Mathf.Sin(_t * 4) : 0);
        if (_t > _sure) Sonraki();
    }
}
