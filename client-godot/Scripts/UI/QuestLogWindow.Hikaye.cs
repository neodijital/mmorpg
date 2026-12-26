// Görevler penceresinin üçüncü sekmesi: Hikâye. Üstte Güneş Mührü (toplanan parçalar parlar), altında bölümler: adı, özeti,
// ilerlemesi. "Oku" o bölümde şimdiye kadar konuşulanları kartın içinde açar; açılış ve son yeniden izlenebilir.
// Yazılar hikaye.yaml'dan (sunucu) gelir; henüz açılmamış bölümün özeti gösterilmez.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class QuestLogWindow
{
    string _okunan = "";   // sözleri açık olan bölüm

    /// Hikâye sekmesiyle aç.
    public void OpenStory()
    {
        _sekme = Sekme.Hikaye;
        Open();
    }

    /// Bir bölümün sözlerini açar (denemeler için).
    public void Oku(string bolum)
    {
        _okunan = bolum;
        Refresh();
    }

    void RefreshStory(RewardState st)
    {
        var h = GameDB.Hikaye;
        int level = Client.Me?.Level ?? 1;
        _summary.Visible = _reset.Visible = false;
        var parca = Hikaye.Parcalar();
        int var_ = parca.FindAll(p => p).Count;

        var ust = UiKit.Add(_list, new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass });
        var sb = UiTheme.Box(new Color(0.09f, 0.075f, 0.05f, 0.97f), 20);
        sb.BorderColor = HudArt.Gold;
        sb.SetBorderWidthAll(2);
        sb.SetCornerRadiusAll(12);
        ust.AddThemeStyleboxOverride("panel", sb);
        var row = UiKit.Add(ust, new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore });
        row.AddThemeConstantOverride("separation", 28);
        row.AddChild(new MuhurResmi(parca) { CustomMinimumSize = new Vector2(190, 190) });
        var v = UiKit.Add(row, new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore });
        v.AddThemeConstantOverride("separation", 6);
        UiKit.Baslik(UiKit.Label(v, $"Güneş Mührü: {var_}/{parca.Count} parça", UiTheme.FontNormal + 2, HudArt.Gold));
        UiKit.Label(v, var_ == parca.Count
            ? "Mühür tamam. Nöbet artık Elvoras'ın."
            : "Yüz yıl önce Kül Ejderi'ni dağın altına kapatan mühür kırıldı. Her bölge bekçisi bir parçasını saklıyor.", UiTheme.FontSmall - 2, UiTheme.TextDim);
        var izle = UiKit.Add(v, new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore });
        izle.AddThemeConstantOverride("separation", 12);
        Izle(izle, "Açılışı izle", h.Opening);
        if (var_ == parca.Count) Izle(izle, "Sonu izle", h.Ending);

        foreach (var b in h.Chapters) _list.AddChild(BolumKarti(st, b, level));
    }

    void Izle(Control yer, string yazi, IEnumerable<StorySlide> kareler)
    {
        var b = SmallButton(yer, yazi, () => { Close(); GameUI.Instance?.Anlatim.Ac(kareler); });
        b.CustomMinimumSize = new Vector2(240, 66);
        b.MouseFilter = MouseFilterEnum.Pass;
    }

    Control BolumKarti(RewardState st, StoryChapter b, int level)
    {
        MapQuestInfo q = null;
        foreach (var m in st.MapQuests) if (m.ChainId == b.ChainId) q = m;
        int biten = Hikaye.Biten(b);
        bool bitti = q?.Done ?? false, acik = q != null && (biten > 0 || IsOpen(q, level));

        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass };
        var sb = UiTheme.Box(UiTheme.PanelLight, 20);
        sb.BorderColor = bitti ? new Color(Done, 0.6f) : acik ? UiTheme.Accent : new Color(0.3f, 0.32f, 0.38f);
        sb.SetBorderWidthAll(2);
        sb.SetCornerRadiusAll(12);
        card.AddThemeStyleboxOverride("panel", sb);
        if (!acik) card.Modulate = new Color(1, 1, 1, 0.6f);
        var yan = UiKit.Add(card, new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore });
        yan.AddThemeConstantOverride("separation", 20);
        if (YuvarlakResim.Gorev("", q?.MapId ?? 0, 100) is { } resim)
        {
            resim.SizeFlagsVertical = SizeFlags.ShrinkBegin;   // sözler açılınca başlığın yanında kalsın
            yan.AddChild(resim);
        }
        var v = UiKit.Add(yan, new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
        v.AddThemeConstantOverride("separation", 8);

        var head = UiKit.Add(v, new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore });
        head.AddThemeConstantOverride("separation", 16);
        var ad = UiKit.Label(head, b.Title, UiTheme.FontNormal, bitti ? Done : UiTheme.Text);
        ad.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        ad.VerticalAlignment = VerticalAlignment.Center;
        string durum = bitti ? "✓ Bitti" : acik ? $"{biten}/{b.Quests.Count}" : q != null ? $"{q.MinLevel}. seviyede açılır" : "";
        var d = UiKit.Label(head, durum, UiTheme.FontSmall - 2, bitti ? Done : UiTheme.TextDim);
        d.AutowrapMode = TextServer.AutowrapMode.Off;
        d.VerticalAlignment = VerticalAlignment.Center;
        if (!acik) return card;

        bool okunuyor = _okunan == b.ChainId;
        if (biten > 0 || b.Intro.Count > 0)
        {
            var oku = SmallButton(head, okunuyor ? "Kapat" : "Oku", () => { _okunan = okunuyor ? "" : b.ChainId; Refresh(); }, okunuyor ? null : UiTheme.AccentDark);
            oku.MouseFilter = MouseFilterEnum.Pass;
        }
        UiKit.Label(v, b.Summary, UiTheme.FontSmall - 2, UiTheme.TextDim);
        if (!okunuyor) return card;

        Sozler(v, b.Intro);
        for (int i = 0; i < biten; i++)
        {
            UiKit.Label(v, "◆ " + b.Quests[i].Name, UiTheme.FontSmall - 2, HudArt.Gold);
            Sozler(v, b.Quests[i].Lines);
        }
        return card;
    }

    static void Sozler(Node v, IEnumerable<StoryLine> satirlar)
    {
        foreach (var s in satirlar)
        {
            string ad = GameDB.Kisi(s.Who)?.Name ?? "", yazi = Hikaye.Yaz(s.Text);
            UiKit.Label(v, ad == "" ? yazi : $"{ad}: {yazi}", UiTheme.FontSmall - 2, ad == "" ? new Color(0.86f, 0.82f, 0.7f) : UiTheme.Text);
        }
    }
}

/// Güneş Mührü: sekiz dilimli altın disk. Toplanan dilim parlak, toplanmayan koyu taş.
public partial class MuhurResmi : Control
{
    readonly List<bool> _parca;

    public MuhurResmi(List<bool> parca)
    {
        _parca = parca;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public MuhurResmi() : this(new List<bool>()) { }

    public override void _Draw()
    {
        int n = _parca.Count;
        if (n == 0) return;
        var c = Size / 2;
        float r = Mathf.Min(Size.X, Size.Y) / 2 - 4, ic = r * 0.34f;
        const int Dilim = 10;
        for (int i = 0; i < n; i++)
        {
            float pay = 0.035f, a0 = Mathf.Tau * i / n - Mathf.Pi / 2 + pay, a1 = Mathf.Tau * (i + 1) / n - Mathf.Pi / 2 - pay;
            var nokta = new Vector2[2 * (Dilim + 1)];
            for (int k = 0; k <= Dilim; k++)
            {
                float a = Mathf.Lerp(a0, a1, (float)k / Dilim);
                nokta[k] = c + Vector2.FromAngle(a) * r;
                nokta[2 * Dilim + 1 - k] = c + Vector2.FromAngle(a) * ic;
            }
            var renk = new Color[nokta.Length];
            for (int k = 0; k < nokta.Length; k++)
                renk[k] = _parca[i] ? (k <= Dilim ? new Color(0.78f, 0.52f, 0.16f) : new Color(1f, 0.86f, 0.45f))
                                    : (k <= Dilim ? new Color(0.13f, 0.12f, 0.12f) : new Color(0.2f, 0.18f, 0.17f));
            DrawPolygon(nokta, renk);
            var kapali = new Vector2[nokta.Length + 1];
            nokta.CopyTo(kapali, 0);
            kapali[^1] = nokta[0];
            DrawPolyline(kapali, _parca[i] ? new Color(1f, 0.92f, 0.62f) : new Color(0.36f, 0.31f, 0.24f), 2.5f, true);
            // Güneşin ışını.
            var y = Vector2.FromAngle((a0 + a1) / 2);
            DrawLine(c + y * r * 0.5f, c + y * r * 0.82f, _parca[i] ? new Color(1f, 0.97f, 0.8f) : new Color(0.3f, 0.27f, 0.23f), 5, true);
        }
        bool tam = !_parca.Contains(false);
        DrawCircle(c, ic * 0.82f, tam ? new Color(1f, 0.88f, 0.5f) : new Color(0.24f, 0.2f, 0.15f), true, -1, true);
        DrawArc(c, ic * 0.82f, 0, Mathf.Tau, 40, new Color(HudArt.Gold, tam ? 1 : 0.6f), 3, true);
    }
}
