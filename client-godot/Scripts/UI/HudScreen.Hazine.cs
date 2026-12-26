// Hazine Haritası'nın HUD'a bağlanması: gösterge, kaz düğmesi, duyurular (HazineGostergesi.cs, Entities/HazineYeri.cs).

using System.Collections.Generic;
using System.Linq;
using Godot;
using Mmo.Net.Proto;

public partial class HudScreen
{
    public HazineGostergesi Hazine { get; private set; }

    void HazineKur()
    {
        Hazine = new HazineGostergesi(InfoW) { Name = "Hazine", PencereAcik = () => PencereAcik || (Kutlama?.Gorunen ?? "") != "" };   // duyurunun üstüne binmesin
        Hazine.OnHarita = () => { if (Hazine.Durum?.Center is { } c) { CloseWindows(); _worldMap.OpenYer(Hazine.Durum.MapId, new Vector2(c.X, c.Z)); } };
        _gOyuncu.AddChild(Hazine);
        UiKit.Corner(Hazine, 0f, 0f, new Vector2(20, 16 + InfoH + 10), new Vector2(InfoW, HazineGostergesi.Boy));
        float oneriY = Oneri.Position.Y;
        Hazine.OnYer = acik =>
        {
            _questTracker.Kapali = acik;
            UiKit.Corner(Oneri, 0f, 0f, new Vector2(20, 16 + InfoH + 10 + (acik ? HazineGostergesi.Boy : 106) + 10), new Vector2(InfoW, 0));
        };
        _touch.Blockers.Add(Hazine.Kart);
        _touch.Blockers.Add(Hazine.Degistir);
        AddChild(Hazine.Kaz);
        UiKit.Corner(Hazine.Kaz, 0.5f, 0f, new Vector2(0, 285), Hazine.Kaz.CustomMinimumSize);
        Hazine.Kaz.PivotOffset = Hazine.Kaz.CustomMinimumSize / 2;
        _touch.Blockers.Add(Hazine.Kaz);   // karakterin başının üstünde: dövüş kaydını ve skill'leri örtmez
    }

    void HazineDurumu(TreasureState st)
    {
        Hazine.Set(st);
        HazineYeri.Durum(st);
        if (st is not { FoundNow: true }) return;
        string harita = GameDB.Maps.FirstOrDefault(m => m.Id == st.MapId)?.Name ?? "";
        if (st.Step > 1) Kutlama.Duyur("Yol sürüyor!", $"Sandığın dibinden yeni bir harita çıktı: {harita}", HazineGostergesi.Kadim);
        else Kutlama.Duyur(st.Ancient ? "Kadim Hazine Haritası!" : "Hazine Haritası buldun!", $"Yeri: {harita}. İpucu sol üstte", st.Ancient ? HazineGostergesi.Kadim : HudArt.Gold);
        Ses.Cal("nadir");
    }

    void HazineBulundu(TreasureResult r)
    {
        HazineYeri.SandikCiksin(r);
        var p = new List<string> { $"{UiKit.Sayi(r.Gold)} Gold", $"{UiKit.Sayi(r.Xp)} XP" };
        foreach (string s in r.Items)
        {
            int i = s.LastIndexOf(" x");
            string ad = GameDB.Item(i > 0 ? s[..i] : s)?.Name ?? s;
            p.Add(i > 0 && s[(i + 2)..] != "1" ? $"{s[(i + 2)..]} {ad}" : ad);
        }
        Kutlama.Duyur(r.Ancient ? "KADİM HAZİNE!" : "HAZİNE!", string.Join("  ·  ", p), r.Ancient ? HazineGostergesi.Kadim : HudArt.Gold);
    }
}
