// Skill barında ikona uzun basınca açılan küçük kutu (Yavuz isteği 17.12.2026): ad, tip, hasar çarpanı ya da tek
// cümlelik etkisi, bekleme süresi, mana. Parmak kalkınca kapanır. İkon Yetenekler penceresindekiyle aynı (SkillArt).

using Godot;
using Mmo.Net.Proto;

public partial class SkillTip : PanelContainer
{
    SkillIconView _icon;
    Label _name, _type, _effect, _cost;
    ActionButton _owner;

    public override void _Ready()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 50;
        CustomMinimumSize = new Vector2(520, 0);
        AddThemeStyleboxOverride("panel", HudArt.PanelBox(16, 0.94f, 18));
        var h = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        h.AddThemeConstantOverride("separation", 16);
        AddChild(h);
        _icon = new SkillIconView { CustomMinimumSize = new Vector2(88, 88), SizeFlagsVertical = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Ignore };
        h.AddChild(_icon);
        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 2);
        h.AddChild(v);
        _name = UiKit.Label(v, "", UiTheme.FontNormal - 2, HudArt.Gold);
        _type = UiKit.Label(v, "", UiTheme.FontSmall - 6, new Color(0.75f, 0.88f, 1f));
        _effect = UiKit.Label(v, "", UiTheme.FontSmall - 4, UiTheme.Text);
        _effect.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _effect.CustomMinimumSize = new Vector2(380, 0);
        _cost = UiKit.Label(v, "", UiTheme.FontSmall - 6, UiTheme.TextDim);
    }

    public void ShowFor(ActionButton b, SkillDef sk, bool locked)
    {
        _owner = b;
        _icon.Set(HudArt.SkillIcon(sk), locked, false);
        _name.Text = sk.Name;
        string type = SkillArt.TypeName(sk.IconType);
        string el = sk.Element switch { "alev" => "Alev büyüsü", "buz" => "Buz büyüsü", "yildirim" => "Yıldırım büyüsü", _ => "" };
        if (el != "") type += "  ·  " + el;
        if (sk.PowerTier > 0) type += $"  ·  Güç: {SkillArt.TierName(sk.PowerTier)} ({sk.PowerTier}/3)";
        _type.Text = type;
        _effect.Text = SkillArt.EffectLine(sk);
        string cost = sk.CooldownMs > 0 ? $"Bekleme {sk.CooldownMs / 1000f:0.#} sn" : "Bekleme yok";
        cost += sk.Mp > 0 ? $"  ·  {GameDB.SkillMp(sk)} MP" + (sk.MpPercent > 0 ? $" (azami MP'nin %{sk.MpPercent:0.#}'i)" : "") : "  ·  MP harcamaz";
        var (_, why) = GameDB.SkillLock(sk, NetworkManager.Instance?.Client?.Me?.Level ?? 1);
        if (locked && why != "") cost += $"  ·  {why}";
        _cost.Text = cost;
        Visible = true;
        Modulate = new Color(1, 1, 1, 0); // boyutu bir kare sonra belli olur: yerleşince görünsün
        ResetSize();
        CallDeferred(MethodName.Place);
    }

    void Place()
    {
        if (_owner == null || !Visible) return;
        var size = Size;
        var br = _owner.GetGlobalRect();
        var vp = GetViewportRect().Size;
        var pos = new Vector2(br.GetCenter().X - size.X / 2, br.Position.Y - size.Y - 14);
        pos.X = Mathf.Clamp(pos.X, 12, vp.X - size.X - 12);
        pos.Y = Mathf.Clamp(pos.Y, 12, vp.Y - size.Y - 12);
        GlobalPosition = pos;
        Modulate = Colors.White;
    }

    public void HideFor(ActionButton b)
    {
        if (_owner != b) return;
        _owner = null;
        Visible = false;
    }
}
