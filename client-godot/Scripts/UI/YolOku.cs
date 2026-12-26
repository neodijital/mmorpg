// Yol işareti: sıradaki görevin yerini oyun alanında gösterir. Yer ekrandaysa üstünde altın işaret ve uzaklığı durur; ekranda
// değilse ortadaki görünmez halkanın o yöndeki kenarında ok olur. "Git" ile yürürken yürünen yeri (camgöbeği) gösterir.
// Yer başka haritadaysa geçit taşını gösterir. Hazine kartı açıkken görevin değil arama çemberinin yönünü gösterir. Yakına gelince, dövüşürken, pencere açıkken ve etkinliklerde görünmez.
// Dokunmayı engellemez. Ayarlar → "Yol işareti" ile kapanır.

using Godot;
using Mmo.Net.Proto;

public partial class YolOku : Control
{
    /// Bu kadar yaklaşınca gizlenir (m).
    const float Yakin = 14f;
    const float Boy = 26f;
    const float AdBosluk = 100f;

    readonly HudScreen _hud;
    Vector2? _yer;          // gösterilen yer (dünya x, z)
    bool _gecit, _yuruyor;
    double _bak;
    float _alfa;
    // Son çizilen hâl.
    Vector2 _yon;
    bool _kenarda;
    int _metre = -1;

    public YolOku(HudScreen hud) => _hud = hud;
    public YolOku() { }

    /// Denemeler için: gösterilen yer (gizliyse null) ve ekranın kenarında mı durduğu.
    public Vector2? Yer => Visible ? _yer : null;
    public bool Kenarda => _kenarda;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Size = new Vector2(2, 2);
        Visible = false;
    }

    /// Gösterilecek yer: yürünüyorsa yürünen yer, yoksa sıradaki harita görevinin yeri ya da ona giden geçit.
    void YerSec()
    {
        _yer = null;
        _gecit = false;
        var c = NetworkManager.Instance?.Client;
        var lp = LocalPlayer.Instance;
        if (c?.Me == null || c.Me.Dead || c.InCastle || c.InDuel || lp == null || !lp.Active || !Settings.YolIsareti) return;
        _yuruyor = OtoYuruyus.Instance is { Aktif: true };
        if (_yuruyor) { _yer = OtoYuruyus.Instance.Hedef; return; }
        var harita = GameDB.MapAt(lp.GlobalPosition.X, lp.GlobalPosition.Z);
        if (harita != null && _hud.Hazine is { Izleniyor: true, Durum: { } hz })   // çemberin içinde pusula konuşur, ok susar
        {
            if (hz.MapId == harita.Id && hz.Phase == 0 && new Vector2(lp.GlobalPosition.X - hz.Center.X, lp.GlobalPosition.Z - hz.Center.Z).Length() > hz.Radius)
                _yer = new Vector2(hz.Center.X, hz.Center.Z);
            return;
        }
        if (harita == null || QuestLogWindow.Current(c.Rewards, c.Me.Level, harita) is not { } q) return;
        _yer = OtoYuruyus.GorevYeri(q, harita);
        if (_yer != null || q.MapId == harita.Id) return;
        _gecit = true;
        var ben = new Vector2(lp.GlobalPosition.X, lp.GlobalPosition.Z);
        foreach (var g in harita.Gates)
        {
            var p = new Vector2(g.Pos.X, g.Pos.Z);
            if (_yer == null || ben.DistanceTo(p) < ben.DistanceTo(_yer.Value)) _yer = p;
        }
    }

    public override void _Process(double delta)
    {
        if ((_bak -= delta) <= 0) { _bak = 0.4; YerSec(); }
        var cam = GetViewport().GetCamera3D();
        var lp = LocalPlayer.Instance;
        bool goster = _yer != null && cam != null && lp != null && !_hud.PencereAcik && !WorldBuilder.YuklemeEkraniAcik &&
                      !(PlayerCombat.Instance?.Attacking ?? false) && PlayerCombat.Instance?.Aiming == null;
        float uzak = 0;
        if (goster)
        {
            uzak = new Vector2(lp.GlobalPosition.X, lp.GlobalPosition.Z).DistanceTo(_yer.Value);
            goster = uzak > Yakin;
        }
        _alfa = Mathf.MoveToward(_alfa, goster ? 1 : 0, (float)delta * 4);
        Visible = _alfa > 0 && _yer != null && cam != null;
        if (!Visible) return;
        Modulate = new Color(1, 1, 1, _alfa);
        if (!goster) return;

        var ekran = GetViewportRect().Size;
        var orta = new Vector2(ekran.X * 0.5f, ekran.Y * 0.44f);
        var yaricap = new Vector2(ekran.X * 0.17f, ekran.Y * 0.27f);   // düğmelerin ve panellerin arasındaki boş alan
        var dunya = new Vector3(_yer.Value.X, Terrain.Height(_yer.Value.X, _yer.Value.Y) + 2.5f, _yer.Value.Y);
        // Kameraya göre yön: arkadaki yerin izdüşümü ters çıkar, o yüzden kenar yönü kameranın eksenlerinden hesaplanır.
        var kam = cam.GlobalTransform.AffineInverse() * dunya;
        bool arkada = kam.Z > -0.5f;
        Vector2 nokta = arkada ? Vector2.Zero : cam.UnprojectPosition(dunya);
        var fark = (nokta - orta) / yaricap;
        bool kenarda = arkada || fark.Length() > 1;
        var yon = Vector2.Zero;
        if (kenarda)
        {
            yon = arkada ? new Vector2(kam.X, Mathf.Max(0.35f * Mathf.Abs(kam.X), kam.Z)).Normalized() : fark.Normalized();
            nokta = orta + yon * yaricap;
        }
        // Kendi adının üstüne binmesin: dümdüz ileride yürürken ad hep tam ortada durur.
        var bas = lp.GlobalPosition + new Vector3(0, 2.3f, 0);
        if (!cam.IsPositionBehind(bas))
        {
            var ad = cam.UnprojectPosition(bas);
            if (Mathf.Abs(nokta.X - ad.X) < 190 && nokta.Y > ad.Y - AdBosluk && nokta.Y < ad.Y + 60) nokta.Y = ad.Y - AdBosluk;
        }
        Position = nokta.Round();
        int metre = Mathf.RoundToInt(uzak);
        if (kenarda == _kenarda && metre == _metre && yon.DistanceTo(_yon) < 0.02f) return;
        (_kenarda, _metre, _yon) = (kenarda, metre, yon);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var renk = _yuruyor ? new Color(0.4f, 0.95f, 1f) : _gecit ? new Color(0.78f, 0.6f, 1f) : HudArt.Gold;
        var koyu = new Color(0.08f, 0.06f, 0.03f, 0.85f);
        if (_kenarda)
        {
            var yan = new Vector2(-_yon.Y, _yon.X);
            var uc = _yon * (Boy + 20);
            DrawColoredPolygon(new[] { uc + _yon * 5, _yon * (Boy + 1) + yan * 19, _yon * (Boy + 1) - yan * 19 }, koyu);
            DrawColoredPolygon(new[] { uc, _yon * (Boy + 4) + yan * 13, _yon * (Boy + 4) - yan * 13 }, renk);
        }
        else
            DrawColoredPolygon(new[] { new Vector2(0, Boy + 18), new Vector2(12, Boy - 4), new Vector2(-12, Boy - 4) }, renk);
        DrawCircle(Vector2.Zero, Boy, koyu, true, -1, true);
        DrawArc(Vector2.Zero, Boy, 0, Mathf.Tau, 40, renk, 3.5f, true);
        if (_gecit && !_yuruyor) HudArt.Icon(this, "harita", Vector2.Zero, 32, renk, mono: true);
        else HudArt.Text(this, _yuruyor ? "»" : "!", new Vector2(0, _yuruyor ? -3 : 0), 36, renk, 0);
        // Ok aşağı bakarken yazı üstte: üst üste binmesinler.
        bool ustte = _kenarda ? _yon.Y > 0.3f : true;
        HudArt.Text(this, $"{_metre} m", new Vector2(0, ustte ? -Boy - 18 : Boy + 20), 25, Colors.White, 7);
    }
}
