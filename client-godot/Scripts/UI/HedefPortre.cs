// Hedef kutusunun sol ucundaki yuvarlak resim: canavarda Yaratık Defteri'nin resmi, NPC'de konuşma kutusunun portresi,
// oyuncuda sınıf simgesi; resmi olmayan hedefte kılıç. Sağ altında seviyesi (rengi: bana göre zorluğu).

using Godot;
using Mmo.Net.Proto;

public partial class HedefPortre : Control
{
    /// Resmin yarıçapı ve kutunun yazılarının soldan bırakacağı yer.
    const float R = 54;
    public const int Pay = 78;

    Texture2D _resim;
    CharacterClass _sinif;
    int _seviye;
    Color _renk;
    bool _boss;

    public HedefPortre() => MouseFilter = MouseFilterEnum.Ignore;

    public void Goster(RemoteEntity t, Color renk, bool boss)
    {
        string ad = t.TypeId ?? "";
        string yol = t.Kind == EntityKind.Monster ? $"res://Arayuz/yaratiklar/{ad}.jpg" : $"res://Arayuz/kisiler/{ad}.png";
        _resim = ad != "" && t.Kind != EntityKind.Player && ResourceLoader.Exists(yol) ? GD.Load<Texture2D>(yol) : null;
        _sinif = t.Kind == EntityKind.Player ? t.Class : CharacterClass.ClassNone;
        (_seviye, _renk, _boss) = (t.Level, renk, boss);
        QueueRedraw();
    }

    public override void _Draw()
    {
        float r = _boss ? R + 8 : R;
        var c = new Vector2(-Pay + 24, Size.Y / 2);
        DrawCircle(c + new Vector2(0, 4), r + 2, new Color(0, 0, 0, 0.45f));
        var zemin = _sinif != CharacterClass.ClassNone ? GameTexts.ClassColor(_sinif) : new Color(0.32f, 0.27f, 0.24f);
        HudArt.Orb(this, c, r * 0.95f, zemin.Darkened(0.75f), zemin.Darkened(0.15f));
        if (_resim != null) HudArt.DaireResim(this, _resim, c, r * 0.95f);
        else HudArt.Icon(this, HudArt.ClassIcon(_sinif), c, r * 1.1f, new Color(1f, 0.97f, 0.9f), shadow: true);
        HudArt.GoldRing(this, c, r + 2, kalin: _boss);
        HudArt.SeviyeRozeti(this, c, r, _seviye, _renk);
    }
}
