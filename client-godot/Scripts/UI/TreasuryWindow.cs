// Hazinedar penceresi: şehrin ortasındaki Hazinedar'a (eski Pazarcı'nın yeri) dokununca açılır.
// Çantadaki kutular (bronz/gümüş/altın kutu, ödül sandıkları, hazineler) burada listelenir ve "Aç" ile
// açılır. Kutular yalnız burada açılır (çantada "Aç" yok; sunucu da Hazinedar'dan uzakta açmaz).
// Açınca sonuç hemen çıkmaz: RevealFx kutuyu ~1,6 sn titretip ışık toplatır, sonra içinden çıkanları gösterir.
// Kutunun içinden ne çıkacağına sunucu karar verir (server/data/kutular.yaml).

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class TreasuryWindow : GameWindow
{
    /// Hazinedar'da açılan eşya türleri (server/data/esyalar.yaml → tur).
    public static readonly HashSet<string> BoxTypes = new HashSet<string> { "kutu", "sandik", "hazine", "odul" };

    public static bool IsBox(ItemDef it) => it != null && BoxTypes.Contains(it.Type ?? "");

    VBoxContainer _list;
    GridContainer _kartlar;
    Label _info;

    public TreasuryWindow() : base("Hazine · Kutu Açma", new Vector2(1500, 900))
    {
        Kisi("hazinedar");
        _info = UiKit.Label(Body, "", UiTheme.FontSmall, UiTheme.TextDim);
        _info.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _list = Scroll(Body);
    }

    public override void Refresh()
    {
        if (!Visible) return;
        if (!(PlayerCombat.Instance?.NearNpc("hazinedar") ?? true))
        {
            Close();
            return;
        }
        ClearChildren(_list);
        _kartlar = UiKit.Add(_list, new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass });
        _kartlar.AddThemeConstantOverride("h_separation", 16);
        _kartlar.AddThemeConstantOverride("v_separation", 16);
        var inv = Client.Inventory;
        int n = 0;
        if (inv != null)
            foreach (var st in inv.Items)
            {
                var it = GameDB.Item(st.ItemId);
                if (!IsBox(it)) continue;
                n++;
                int slot = st.Slot;
                string id = st.ItemId;
                // Jungle taşları "kırılır" (sunucuda kutu gibi açılır).
                Kart(it, st.Count, id.StartsWith("jungle_tasi") ? "Kır" : "Aç", () => OpenBox(slot, id));
            }
        _info.Text = n > 0 ? "Aç: içinden ne çıkarsa çantana konur. Çok nadir bir şey çıkarsa bütün şehir duyar!" : "";
        if (n == 0) UiKit.BosDurum(_list, "kutu", "Açılacak kutun yok", "Canavarlardan, görevlerden ve giriş ödüllerinden kutu kazanırsın.");
    }

    /// Kutu kartı: arkasında derecesinin ışığı, büyük resmi, adı, içinden ne çıktığı ve altta düğmesi.
    void Kart(ItemDef it, int adet, string dugme, System.Action ac)
    {
        var kart = UiKit.Add(_kartlar, new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass });
        kart.AddThemeStyleboxOverride("panel", UiDoku.Kart(18));
        var v = UiKit.Add(kart, new VBoxContainer { MouseFilter = MouseFilterEnum.Pass });
        v.AddThemeConstantOverride("separation", 6);
        var renk = GameDB.NameColor(it);
        var resim = UiKit.Add(v, new Control { CustomMinimumSize = new Vector2(0, 230), MouseFilter = MouseFilterEnum.Pass, TextureFilter = TextureFilterEnum.LinearWithMipmaps });
        var ikon = GameDB.ItemIcon(it.Id);
        resim.Draw += () =>
        {
            var c = resim.Size / 2;
            HudArt.Daire(resim, "daire_isik", c, 125, new Color(renk, 0.55f));
            if (ikon != null) resim.DrawTextureRect(ikon, new Rect2(c - new Vector2(100, 100), new Vector2(200, 200)), false);
            if (adet > 1) HudArt.Text(resim, "x" + adet, new Vector2(resim.Size.X - 40, 24), 36, HudArt.Gold);
        };
        UiKit.Label(v, it.Name, UiTheme.FontNormal, renk, HorizontalAlignment.Center);
        var bilgi = UiKit.Label(v, it.Description ?? "", UiTheme.FontSmall - 4, UiTheme.TextDim, HorizontalAlignment.Center);
        bilgi.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        bilgi.SizeFlagsVertical = SizeFlags.ExpandFill;
        UiKit.Button(v, dugme, ac, UiTheme.AccentDark, UiTheme.FontNormal, 88);
    }

    void OpenBox(int slot, string id)
    {
        var fx = RevealFx.Instance;
        if (fx != null)
        {
            if (fx.Busy) return;
            fx.PlayBox(id);
        }
        Client.UseItem(slot);
    }
}
