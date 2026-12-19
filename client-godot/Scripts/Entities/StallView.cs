// Pazar meydanındaki oyuncu tezgâhı (pazar karakteri). Sunucu, pazarda ilanı olan her oyuncu için
// meydanda bir tezgâh kurar; oyuncu oyundan çıksa da tezgâh durur (server/internal/game/stalls.go).
// Görünüş (0.62.0): satıcının kendi sınıfındaki karakteri, malların dizili olduğu küçük bir satıcı masasının
// (res://NPC/tezgah.glb, Tripo modeli, tools/meshy/tezgah_hazirla.py) arkasında durur. Üstünde yazı yok:
// tabelası Pazar sohbetinde, koordinatıyla birlikte belli aralıklarla duyurulur (sunucu, stalls.go → stallAds).
// Tezgâha dokununca o satıcının malları açılır (HudScreen.OpenStall).
// Vitrin: oyuncu tezgâha yaklaşınca tezgâhın üstünde satılan ilk 4 malın ikonları belirir (StallShowcase).

using Godot;
using Mmo.Net.Proto;

public partial class StallView : Node3D
{
    const string ModelPath = "res://NPC/tezgah.glb";
    static PackedScene _model;

    public float Height => 2.0f;
    public CharacterView Seller { get; private set; }

    Node3D _props;
    string _key;
    StallShowcase _showcase;

    /// Tezgâhın üstündeki vitrini (satılan ilk 4 mal) günceller. Boşsa vitrin gizlenir.
    public void SetWares(System.Collections.Generic.IList<StallWare> wares, string seller, string title)
    {
        if (_showcase == null)
        {
            _showcase = new StallShowcase { Name = "Vitrin", Position = new Vector3(0, Height + 0.6f, 0.3f) };
            AddChild(_showcase);
        }
        _showcase.Seller = seller;
        _showcase.Title = title;
        _showcase.Set(wares);
    }

    public void Setup(string sellerName, CharacterClass cls, string title, int listings, Faction race = Faction.First)
    {
        string key = $"{sellerName}|{cls}|{race}";
        if (key == _key) return;
        _key = key;
        if (_props == null)
        {
            // Masa önde (+Z, müşterinin tarafı); modelin taburesi arkada, satıcının tarafında.
            _model ??= ResourceLoader.Exists(ModelPath) ? ResourceLoader.Load<PackedScene>(ModelPath) : null;
            if (_model != null)
            {
                _props = _model.Instantiate<Node3D>();
                _props.Name = "Tezgah";
                _props.Position = new Vector3(0, 0, 0.55f);
                AddChild(_props);
            }
            else
            {
                _props = new Node3D { Name = "Tezgah" };
                AddChild(_props);
                Mat.Part(_props, new BoxMesh { Size = new Vector3(2.2f, 0.75f, 0.9f) }, Mat.Solid(new Color(0.4f, 0.27f, 0.16f)),
                    new Vector3(0, 0.375f, 0.55f));
            }
        }

        // Satıcı: masanın arkasında, kendi sınıfının karakteri.
        if (Seller == null)
        {
            Seller = new CharacterView { Name = "Satici", Position = new Vector3(0, 0, -0.45f) };
            AddChild(Seller);
        }
        Seller.Setup(cls, race);
    }
}

/// Tezgâhın üstünde (ad etiketinin üstünde), oyuncu yaklaşınca beliren vitrin: satılan ilk 4 malın ikonu (çanta karesi görünüşünde,
/// artı sol üstte, adet sağ altta). İkonlar bir kez SubViewport'a çizilir, sonra kameraya dönük tek bir resim olarak durur.
/// Bir ikona dokununca pazar açılmadan o eşyanın özellikleri ve fiyatı çıkar (PlayerCombat.TapAt → HitWare).
public partial class StallShowcase : Node3D
{
    const int Cell = 128, Pad = 12, Gap = 8;
    /// Ekranda boyu (FixedSize): bir doku pikseli = PixelSize. 0.60.0'da yarıdan fazla küçültüldü (0.0011 → 0.0005).
    const float Px = 0.0005f;
    /// Bu kadar metreden yakına gelince görünür (tezgâhın önüne gelince); dışında hızla kaybolur.
    const float Near = 7f, Fade = 1.5f;

    /// Görünen vitrinler (dokunmayı yakalamak için).
    public static readonly System.Collections.Generic.List<StallShowcase> Shown = new();

    public string Seller = "", Title = "";
    readonly System.Collections.Generic.List<StallWare> _wares = new();

    SubViewport _vp;
    HBoxContainer _row;
    Sprite3D _sprite;
    string _key;
    int _renderFrames;
    float _alpha;

    public StallShowcase()
    {
        _vp = new SubViewport
        {
            TransparentBg = true, Disable3D = true, GuiDisableInput = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
        };
        AddChild(_vp);
        var panel = new PanelContainer();
        var box = UiTheme.Box(new Color(0.06f, 0.05f, 0.07f, 0.86f), Pad);
        box.BorderColor = new Color(0.85f, 0.68f, 0.32f, 0.9f);
        box.SetBorderWidthAll(3);
        panel.AddThemeStyleboxOverride("panel", box);
        _vp.AddChild(panel);
        _row = new HBoxContainer();
        _row.AddThemeConstantOverride("separation", Gap);
        panel.AddChild(_row);

        _sprite = new Sprite3D
        {
            Texture = _vp.GetTexture(),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            Shaded = false,
            DoubleSided = false,
            FixedSize = true,      // ad etiketleri gibi: uzaklıktan bağımsız, ekranda hep aynı boyda
            PixelSize = Px,
            AlphaCut = SpriteBase3D.AlphaCutMode.Disabled,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(_sprite);
    }

    public void Set(System.Collections.Generic.IList<StallWare> wares)
    {
        var sb = new System.Text.StringBuilder();
        int n = 0;
        if (wares != null)
            foreach (var w in wares)
            {
                if (n == 4) break;
                sb.Append(w.ItemId).Append('|').Append(w.Count).Append('|').Append(w.Plus).Append(';');
                n++;
            }
        string key = sb.ToString();
        if (key == _key) return;
        _key = key;
        foreach (var c in _row.GetChildren()) { _row.RemoveChild(c); c.QueueFree(); }
        _wares.Clear();
        if (n == 0)
        {
            _sprite.Visible = false;
            return;
        }
        int i = 0;
        foreach (var w in wares)
        {
            if (i++ == 4) break;
            var slot = new ItemSlot(Cell) { MouseFilter = Control.MouseFilterEnum.Ignore };
            slot.Set(w.ItemId, w.Count, w.Plus);
            _row.AddChild(slot);
            _wares.Add(w);
        }
        _vp.Size = new Vector2I(n * Cell + (n - 1) * Gap + 2 * Pad, Cell + 2 * Pad);
        // Alt kenarı bu noktada dursun (altındaki ad etiketinin üstünde): resmi yarı boyu kadar yukarı kaydır.
        _sprite.Offset = new Vector2(0, _vp.Size.Y / 2f + 6);
        // Birkaç kare çiz (yerleşim bir karede oturur), sonra çizimi durdur: resim değişmez.
        _renderFrames = 3;
        _vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
    }

    public override void _Process(double delta)
    {
        if (_renderFrames > 0 && --_renderFrames == 0)
            _vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        if (string.IsNullOrEmpty(_key)) return;
        // Yakınlık: kendi karakterine göre (yoksa kameraya göre).
        Vector3? from = LocalPlayer.Instance != null && LocalPlayer.Instance.IsInsideTree() ? LocalPlayer.Instance.GlobalPosition
            : GetViewport().GetCamera3D()?.GlobalPosition;
        float target = 0;
        if (from is Vector3 f)
        {
            var d = new Vector2(f.X - GlobalPosition.X, f.Z - GlobalPosition.Z).Length();
            target = Mathf.Clamp((Near + Fade - d) / Fade, 0, 1);
        }
        _alpha = Mathf.MoveToward(_alpha, target, (float)delta * 4f);
        _sprite.Visible = _alpha > 0.01f;
        _sprite.Modulate = new Color(1, 1, 1, _alpha);
        bool shown = _alpha > 0.5f && IsVisibleInTree();
        if (shown && !Shown.Contains(this)) Shown.Add(this);
        else if (!shown) Shown.Remove(this);
    }

    public override void _ExitTree() => Shown.Remove(this);

    /// Ekrandaki nokta bir ikonun üstündeyse o malı döndürür. FixedSize resimde bir doku pikseli ekranda
    /// PixelSize·H / (2·tan(fov/2)) piksel tutar (uzaklıktan bağımsız).
    public StallWare HitWare(Camera3D cam, Vector2 screenPos)
    {
        if (_wares.Count == 0 || cam == null || cam.IsPositionBehind(_sprite.GlobalPosition)) return null;
        float h = GetViewport().GetVisibleRect().Size.Y;
        float k = Px * h / (2f * Mathf.Tan(Mathf.DegToRad(cam.Fov) / 2f));
        var size = new Vector2(_vp.Size.X, _vp.Size.Y) * k;
        var center = cam.UnprojectPosition(_sprite.GlobalPosition) - new Vector2(0, _sprite.Offset.Y * k);
        var local = screenPos - (center - size / 2f);
        if (local.X < 0 || local.Y < 0 || local.X > size.X || local.Y > size.Y) return null;
        // Kare küçük: kenar boşluğuna ve aralığa dokunan en yakın kareyi alsın.
        int i = Mathf.Clamp((int)((local.X / k - Pad + Gap / 2f) / (Cell + Gap)), 0, _wares.Count - 1);
        return _wares[i];
    }
}
