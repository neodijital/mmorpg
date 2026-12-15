// Hazinedar penceresi: şehrin ortasındaki Hazinedar'a (eski Pazarcı'nın yeri) dokununca açılır.
// Çantadaki kutular (bronz/gümüş/altın kutu, ödül sandıkları, hazineler) burada listelenir ve "Aç" ile
// açılır. Açma isteği çantadaki "Aç" ile aynıdır (UseItemRequest); kutunun içinden ne çıkacağına sunucu
// karar verir (server/data/kutular.yaml) ve sonucu sohbete/ekrana yazar.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class TreasuryWindow : GameWindow
{
    /// Hazinedar'da açılan eşya türleri (server/data/esyalar.yaml → tur).
    public static readonly HashSet<string> BoxTypes = new HashSet<string> { "kutu", "sandik", "hazine", "odul" };

    public static bool IsBox(ItemDef it) => it != null && BoxTypes.Contains(it.Type ?? "");

    VBoxContainer _list;
    Label _info;

    public TreasuryWindow() : base("Hazine · Kutu Açma", new Vector2(1200, 860))
    {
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
        var inv = Client.Inventory;
        int n = 0;
        if (inv != null)
            foreach (var st in inv.Items)
            {
                var it = GameDB.Item(st.ItemId);
                if (!IsBox(it)) continue;
                n++;
                var row = Row(_list, st.ItemId, st.Count, it.Description ?? "", st.Plus);
                int slot = st.Slot;
                SmallButton(row, "Aç", () => Client.UseItem(slot), UiTheme.AccentDark);
            }
        _info.Text = n > 0
            ? "Kutularını, ödül sandıklarını ve hazinelerini burada aç. İçinden ne çıkarsa çantana konur; çok nadir bir şey çıkarsa bütün şehir duyar!"
            : "Çantanda açılacak kutu yok. Canavarlardan, görevlerden ve giriş ödüllerinden kutu kazanırsın; kazandıklarını bana getir, birlikte açalım.";
    }
}
