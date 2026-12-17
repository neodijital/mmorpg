// Karakter penceresinin solundaki ekipman bölümü: ortada kendi karakterimizin 3B modeli (giydiği eşyalarla, parmakla
// sağa sola çevrilir), etrafında takılı eşya yuvaları vücuttaki yerlerine göre dizili:
//
//                 [Kask]
//   [Küpe 1]                [Küpe 2]      baş hizası
//   [Kolye]      karakter   [Zırh]        boyun / göğüs
//   [Silah]                 [Kemer]       el / bel
//   [Yüzük 1]               [Yüzük 2]     parmaklar
//   [Eldiven]               [Çizme]
//
// Karakter bize baktığı için sağ eli ekranın solunda: 1 numaralı küpe/yüzük sol sütunda ve karakterin sağ kulağında /
// sağ elinde görünür (CharacterGear.cs). Yuvaya dokununca eşyanın bilgisi ve "Çıkar"; çantadan sürüklenen eşya
// buraya bırakılınca takılır (Group = "takili", InventoryWindow.Dropped).

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class EquipDoll : PanelContainer
{
    public const float Width = 500;
    const float SlotSize = 100;

    /// Yuva ve panel içindeki yeri (yuvanın ortası, genişlik/yükseklik oranı).
    static readonly (EquipSlot slot, float x, float y)[] Layout =
    {
        (EquipSlot.EquipHelmet, 0.5f, 0.085f),
        (EquipSlot.EquipEarring1, 0.11f, 0.12f), (EquipSlot.EquipEarring2, 0.89f, 0.12f),
        (EquipSlot.EquipNecklace, 0.11f, 0.31f), (EquipSlot.EquipArmor, 0.89f, 0.31f),
        (EquipSlot.EquipWeapon, 0.11f, 0.50f), (EquipSlot.EquipBelt, 0.89f, 0.50f),
        (EquipSlot.EquipRing1, 0.11f, 0.69f), (EquipSlot.EquipRing2, 0.89f, 0.69f),
        (EquipSlot.EquipGloves, 0.11f, 0.88f), (EquipSlot.EquipBoots, 0.89f, 0.88f),
    };

    readonly Dictionary<EquipSlot, ItemSlot> _slots = new Dictionary<EquipSlot, ItemSlot>();
    readonly Control _area;
    readonly SubViewportContainer _viewBox;
    readonly SubViewport _vp;
    readonly CharacterView _view;
    readonly Label _hint;
    float _yaw;
    bool _dragging;

    GameClient Client => NetworkManager.Instance.Client;

    public EquipDoll()
    {
        CustomMinimumSize = new Vector2(Width, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;
        var sb = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.22f) };
        sb.SetCornerRadiusAll(14);
        sb.SetContentMarginAll(10);
        AddThemeStyleboxOverride("panel", sb);

        _area = new Control { ClipContents = true, MouseFilter = MouseFilterEnum.Pass };
        AddChild(_area);

        // Ortada karakter: kendi dünyası olan küçük bir 3B sahne (oyun dünyasından bağımsız ışık ve kamera).
        _viewBox = new SubViewportContainer { Stretch = true, MouseFilter = MouseFilterEnum.Stop };
        _area.AddChild(_viewBox);
        _vp = new SubViewport
        {
            OwnWorld3D = true, TransparentBg = true, Msaa3D = Viewport.Msaa.Msaa4X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.WhenParentVisible,
        };
        _viewBox.AddChild(_vp);
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.ClearColor,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.78f, 0.8f, 0.86f), AmbientLightEnergy = 0.9f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
        };
        _vp.AddChild(new WorldEnvironment { Environment = env });
        var sun = new DirectionalLight3D { LightEnergy = 1.25f, ShadowEnabled = false };
        _vp.AddChild(sun);
        sun.RotationDegrees = new Vector3(-35, 25, 0);
        var rim = new DirectionalLight3D { LightEnergy = 0.55f, LightColor = new Color(0.75f, 0.85f, 1f), ShadowEnabled = false };
        _vp.AddChild(rim);
        rim.RotationDegrees = new Vector3(-20, 200, 0);
        _view = new CharacterView { Name = "Vitrin" };
        _vp.AddChild(_view);
        var cam = new Camera3D { Fov = 30, Current = true };
        _vp.AddChild(cam);
        cam.Transform = new Transform3D(Basis.Identity, new Vector3(0, 1.05f, 4.6f)).LookingAt(new Vector3(0, 0.98f, 0), Vector3.Up);
        _viewBox.GuiInput += ViewInput;

        foreach (var (slot, _, _) in Layout)
        {
            var s = new ItemSlot(SlotSize) { EmptyText = GameDB.SlotName(slot), Group = "takili", Index = (int)slot };
            var es = slot;
            s.Tapped += () => SlotPressed(es);
            _area.AddChild(s);
            _slots[slot] = s;
        }
        _hint = UiKit.Label(_area, "çevirmek için kaydır", UiTheme.FontSmall - 10, new Color(UiTheme.TextDim, 0.7f));
        _hint.HorizontalAlignment = HorizontalAlignment.Center;
        _area.Resized += Arrange;
    }

    /// Yuvaları ve karakter alanını panelin boyuna göre yerleştirir.
    void Arrange()
    {
        var size = _area.Size;
        foreach (var (slot, x, y) in Layout)
        {
            var s = _slots[slot];
            s.Size = new Vector2(SlotSize, SlotSize);
            s.Position = new Vector2(x * size.X, y * size.Y) - s.Size / 2;
        }
        // Karakter iki sütunun arasında, kaskın altından çizmelerin hizasına kadar.
        float side = SlotSize + 18;
        _viewBox.Position = new Vector2(side, SlotSize * 0.75f);
        _viewBox.Size = new Vector2(Mathf.Max(10, size.X - side * 2), Mathf.Max(10, size.Y - SlotSize * 0.75f - 26));
        _hint.Position = new Vector2(0, size.Y - 30);
        _hint.Size = new Vector2(size.X, 28);
    }

    void ViewInput(InputEvent e)
    {
        switch (e)
        {
            case InputEventMouseButton mb when mb.ButtonIndex == MouseButton.Left:
                _dragging = mb.Pressed;
                break;
            case InputEventScreenTouch st:
                _dragging = st.Pressed;
                break;
            case InputEventMouseMotion mm when _dragging:
                Turn(mm.Relative.X);
                break;
            case InputEventScreenDrag sd:
                Turn(sd.Relative.X);
                break;
        }
    }

    void Turn(float dx)
    {
        _yaw += dx * 0.6f;
        _view.RotationDegrees = new Vector3(0, _yaw, 0);
        _viewBox.AcceptEvent();
    }

    public void Refresh()
    {
        var inv = Client.Inventory;
        var c = Client.World?.Character;
        foreach (var s in _slots.Values) s.Set(null, 0);
        string wpn = "";
        int wplus = 0;
        if (inv != null)
            foreach (var eq in inv.Equipped)
            {
                if (_slots.TryGetValue(eq.Slot, out var s)) s.Set(eq.ItemId, 1, eq.Plus);
                if (eq.Slot == EquipSlot.EquipWeapon) (wpn, wplus) = (eq.ItemId, eq.Plus);
            }
        if (c != null) _view.Setup(c.Class, c.Faction);
        _view.SetWeapon(wpn, wplus);
        _view.SetGear(inv?.Equipped);
        _view.SetDead(false);
    }

    void SlotPressed(EquipSlot slot)
    {
        var s = _slots[slot];
        if (string.IsNullOrEmpty(s.ItemId)) return;
        GameUI.Instance?.Hud.Popup.Show(s.ItemId, 1, new[] { ("Çıkar", (Action)(() => Client.Unequip(slot))) }, s.Plus, compare: false);
    }
}
