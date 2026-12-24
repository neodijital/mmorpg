// NPC'nin yanına gelince üstünde çıkan "Aç" düğmesi. NPC'nin kendisine dokunmak her zaman akla gelmiyor (küçük, kalabalıkta
// seçilmesi zor); oyuncu işlem mesafesine (genel.yaml → sehir.islem_mesafesi) girince en yakın NPC'nin başının üstünde
// büyük bir düğme belirir, ona basınca NPC'ye dokunmuş gibi penceresi açılır. Bir pencere açıkken, ölüyken ya da NPC
// ekranın dışındayken görünmez. Yalnız işi olan NPC'ler (Tüccar, Hazinedar, Demirci, Bankacı, Kahya, Tellal); geçit taşları
// ve pazar tezgâhları dahil değil.
using Godot;

public partial class NpcPrompt : Control
{
    /// Düğmede NPC'nin işi (Aç'ın altında küçük yazı).
    public static string Action(string typeId) => typeId switch
    {
        "tuccar" => "Dükkân",
        "hazinedar" => "Kutu Açma",
        "tellal" => "Pazar",
        "demirci" => "Eşya Yükseltme",
        "bankaci" => "Banka",
        "kahya" => "Ödüller · Görevler",
        "pvp_tuccar" => "PvP Tüccarı",
        _ => "",
    };

    /// HudScreen'in pencerelerinden biri açık mı (açıksa düğme gizlenir).
    public System.Func<bool> Hidden;
    /// Şu an düğmenin gösterdiği NPC (test ve otomasyon için).
    public RemoteEntity Npc { get; private set; }

    Button _btn;
    Label _what;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", 0);
        AddChild(box);
        _btn = new Button { Text = "Aç", CustomMinimumSize = new Vector2(190, 84), FocusMode = FocusModeEnum.None };
        _btn.AddThemeFontSizeOverride("font_size", UiTheme.FontLarge);
        _btn.AddThemeColorOverride("font_color", new Color(0.12f, 0.08f, 0.02f));
        _btn.AddThemeColorOverride("font_pressed_color", new Color(0.12f, 0.08f, 0.02f));
        _btn.AddThemeColorOverride("font_hover_color", new Color(0.12f, 0.08f, 0.02f));
        UiKit.SetButtonColor(_btn, UiTheme.Accent);
        _btn.Pressed += Open;
        box.AddChild(_btn);
        _what = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        _what.AddThemeFontSizeOverride("font_size", UiTheme.FontSmall);
        _what.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.9f));
        _what.AddThemeConstantOverride("outline_size", 8);
        box.AddChild(_what);
        Size = new Vector2(190, 84 + 40);
    }

    void Open()
    {
        if (Npc != null && IsInstanceValid(Npc)) PlayerCombat.Instance?.Select(Npc);
    }

    public override void _Process(double delta)
    {
        Npc = Find();
        var cam = GetViewport().GetCamera3D();
        if (LocalPlayer.Instance?.Tag is { } etiket) etiket.AdGizli = Npc != null && cam != null && AdlarBiniyor(cam, etiket);
        if (Npc == null || cam == null || (Hidden?.Invoke() ?? false))
        {
            Visible = false;
            return;
        }
        // Başın üstü: isim plakasının da üstü.
        var view = Npc.GetNodeOrNull<NpcView>("Npc");
        var top = Npc.GlobalPosition + new Vector3(0, (view?.Height ?? 2f) + 1.1f, 0);
        if (cam.IsPositionBehind(top)) { Visible = false; return; }
        var p = cam.UnprojectPosition(top);
        var vp = GetViewportRect().Size;
        // NPC selam veriyorsa sözü düğmenin altında kalsın.
        float balon = Hikaye.Instance?.SelamVeren == Npc.EntityId ? 70 : 0;
        var pos = new Vector2(p.X - Size.X / 2, p.Y - Size.Y - 28 - balon);
        // Ekranın dışına taşmasın; üstteki düğmelerin altında kalsın.
        pos.X = Mathf.Clamp(pos.X, 10, vp.X - Size.X - 10);
        pos.Y = Mathf.Clamp(pos.Y, 160, vp.Y - Size.Y - 60);
        GlobalPosition = pos;
        _what.Text = Action(Npc.TypeId);
        Visible = true;
    }

    /// Oyuncu NPC'nin önünde durunca iki ad ekranda üst üste gelir.
    bool AdlarBiniyor(Camera3D cam, NameTag benim)
    {
        if (Npc.Tag == null || cam.IsPositionBehind(Npc.Tag.GlobalPosition)) return false;
        var fark = (cam.UnprojectPosition(benim.GlobalPosition) - cam.UnprojectPosition(Npc.Tag.GlobalPosition)).Abs();
        return fark.X < 190 && fark.Y < 60;
    }

    /// İşlem mesafesindeki en yakın işi olan NPC.
    static RemoteEntity Find()
    {
        var me = LocalPlayer.Instance;
        var wv = WorldView.Instance;
        if (me == null || wv == null) return null;
        if (NetworkManager.Instance?.Client?.Me?.Dead ?? false) return null;
        RemoteEntity best = null;
        float bd = GameDB.ShopRange;
        foreach (var e in wv.Entities)
        {
            if (!IsInstanceValid(e) || e.Kind != EntityKind.Npc || Action(e.TypeId) == "") continue;
            var a = me.GlobalPosition; var b = e.GlobalPosition;
            a.Y = b.Y = 0;
            float d = a.DistanceTo(b);
            if (d <= bd) { bd = d; best = e; }
        }
        return best;
    }
}
