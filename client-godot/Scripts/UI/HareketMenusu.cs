// Hareket menüsü: sohbet satırındaki gülen yüze dokununca sohbetin üstünde açılır. Üstte karakter hareketleri (selam,
// dans, otur...), altta tek dokunuşla sohbete giden hazır sözler: telefonda klavye açmadan konuşmak için. Söz, sohbette
// seçili kanala gider. Dışarıya dokununca kapanır, dokunuş yutulmaz.

using System;
using Godot;

public partial class HareketMenusu : PanelContainer
{
    public static readonly string[] Sozler =
    {
        "Merhaba!", "Teşekkürler!", "Tebrikler!", "Parti arıyorum", "Yardım lazım!", "Buraya gelin", "Can kalmadı!", "İyi oyunlar!",
    };

    /// Söz seçildi (ChatPanel gönderir).
    public Action<string> Soyle;
    readonly GridContainer _hareketler;
    readonly Control _dugme;
    /// Üstünde açılacağı kutu (sohbet).
    public Control Kutu;
    double _kapali = -1;

    public HareketMenusu(Control dugme)
    {
        _dugme = dugme;
        AddThemeStyleboxOverride("panel", HudArt.PanelBox(14, 0.94f));
        var v = UiKit.Add(this, new VBoxContainer());
        v.AddThemeConstantOverride("separation", 10);
        _hareketler = Izgara(v, 4);
        UiKit.Add(v, new HSeparator());
        var sozler = Izgara(v, 4);
        foreach (string s in Sozler) Dugme(sozler, s, UiTheme.Button, () => Soyle?.Invoke(s));
        Visible = false;
        TopLevel = true;   // sohbet kutusunun yerleşimine girmez, üstünde durur
    }

    static GridContainer Izgara(Node v, int sutun)
    {
        var g = UiKit.Add(v, new GridContainer { Columns = sutun });
        g.AddThemeConstantOverride("h_separation", 8);
        g.AddThemeConstantOverride("v_separation", 8);
        return g;
    }

    void Dugme(Node yer, string yazi, Color renk, Action yap)
    {
        var b = UiKit.Button(yer, yazi, () => { Visible = false; yap(); }, renk, ChatPanel.ChatFont, 68);
        b.CustomMinimumSize = new Vector2(148, 68);
        b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        b.FocusMode = FocusModeEnum.None;
    }

    public void AcKapat()
    {
        // Düğmeye basmak menüyü _Input'ta zaten kapattıysa yeniden açma.
        if (Visible || Time.GetTicksMsec() / 1000.0 - _kapali < 0.3) { Visible = false; return; }
        if (_hareketler.GetChildCount() == 0)
            foreach (var h in GameDB.Hareketler)
                Dugme(_hareketler, h.Name, UiTheme.AccentDark, () => NetworkManager.Instance.Client.Emote(h.Id));
        _hareketler.Visible = _hareketler.GetChildCount() > 0;   // eski sunucu
        Visible = true;
        Size = GetCombinedMinimumSize();
        var k = Kutu.GetGlobalRect();
        var alan = GetViewportRect().Size;
        GlobalPosition = new Vector2(Mathf.Clamp(k.Position.X, 8, Mathf.Max(8, alan.X - Size.X - 8)), Mathf.Max(8, _dugme.GetGlobalRect().Position.Y - Size.Y - 10));
    }

    public override void _Input(InputEvent e)
    {
        if (!Visible || e is not (InputEventScreenTouch { Pressed: true } or InputEventMouseButton { Pressed: true })) return;
        var p = e is InputEventScreenTouch t ? t.Position : ((InputEventMouseButton)e).Position;
        if (GetGlobalRect().HasPoint(p)) return;
        Visible = false;
        if (_dugme.GetGlobalRect().HasPoint(p)) _kapali = Time.GetTicksMsec() / 1000.0;
    }
}

/// Sohbet satırındaki gülen yüz.
public partial class HareketDugmesi : Button
{
    public override void _Draw()
    {
        var c = Size / 2;
        float r = Mathf.Min(Size.X, Size.Y) * 0.27f;
        var renk = HudArt.Gold;
        DrawArc(c, r, 0, Mathf.Tau, 28, renk, 3.5f, true);
        DrawCircle(c + new Vector2(-r * 0.38f, -r * 0.24f), 2.8f, renk);
        DrawCircle(c + new Vector2(r * 0.38f, -r * 0.24f), 2.8f, renk);
        DrawArc(c + new Vector2(0, r * 0.05f), r * 0.52f, 0.35f, Mathf.Pi - 0.35f, 14, renk, 3.5f, true);
    }
}
