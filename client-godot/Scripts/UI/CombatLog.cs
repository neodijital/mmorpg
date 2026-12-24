// Bilgi kutusu / dövüş kaydı (sol alt, sohbetin sağında): kullandığın skill'ler ve harcadığın MP, verdiğin ve aldığın
// hasar, iyileştirmeler; ayrıca alınan Gold, eşya, XP ve hatalar gibi bilgi satırları (AddInfo).
// Sadece senin vuruşların ve sana gelen vuruşlar yazılır; başkalarının dövüşü kaydı doldurmaz.
// Dokunmaları geçirir (altındaki joystick / kamera çalışır). Yeni satır gelmeyince kutu kendiliğinden kaybolur, ilk
// satırda geri gelir: boşken ekranı kaplamaz.

using Godot;
using Mmo.Net.Proto;

public partial class CombatLog : PanelContainer
{
    public int MaxLines = 40;
    public const int Font = 24;

    static readonly Color UseColor = new Color(0.6f, 0.82f, 1f);
    static readonly Color DealColor = new Color(0.95f, 0.95f, 0.9f);
    static readonly Color CritColor = new Color(1f, 0.85f, 0.3f);
    static readonly Color TakeColor = new Color(1f, 0.5f, 0.45f);
    static readonly Color HealColor = new Color(0.5f, 1f, 0.55f);
    static readonly Color MissColor = new Color(0.7f, 0.7f, 0.7f);
    static readonly Color InfoColor = new Color(0.72f, 0.96f, 0.72f);

    RichTextLabel _log;
    int _lines;
    WorldView _world;
    // Aynı skill bir anda birden çok hedefe vurunca "kullandın" satırı bir kez yazılsın.
    string _lastUse = "";
    double _lastUseAt;
    /// Son satırdan bu kadar sonra kutu sönmeye başlar (sn).
    const double Bekle = 8, Sonme = 0.8;
    double _bos = Bekle + Sonme;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(0, 0, 0, 0.55f), 8));
        _log = new RichTextLabel
        {
            BbcodeEnabled = true,
            ScrollFollowing = true,
            SelectionEnabled = false,
            FocusMode = FocusModeEnum.None,
            MouseFilter = MouseFilterEnum.Ignore,
            ScrollActive = false,
        };
        _log.AddThemeFontSizeOverride("normal_font_size", Font);
        _log.AddThemeConstantOverride("outline_size", 4);
        _log.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.85f));
        AddChild(_log);
        Modulate = new Color(1, 1, 1, 0);
    }

    public override void _ExitTree()
    {
        if (_world != null && IsInstanceValid(_world)) _world.OnCombat -= OnCombat;
    }

    public override void _Process(double delta)
    {
        if (_bos < Bekle + Sonme)
        {
            _bos += delta;
            float a = (float)Mathf.Clamp(1 - (_bos - Bekle) / Sonme, 0, 1);
            if (Modulate.A != a) Modulate = new Color(1, 1, 1, a);
        }
        // Dünya HUD'dan sonra kurulur (ve karakter değişince yeniden): bağlantıyı burada tut.
        var w = WorldView.Instance;
        if (w == _world) return;
        if (_world != null && IsInstanceValid(_world)) _world.OnCombat -= OnCombat;
        _world = w;
        if (_world != null) _world.OnCombat += OnCombat;
    }

    public void Clear()
    {
        _log?.Clear();
        _lines = 0;
    }

    void OnCombat(CombatEvent c)
    {
        uint me = NetworkManager.Instance?.Client?.MyEntityId ?? 0;
        bool mine = c.AttackerId == me;
        bool onMe = c.TargetId == me;
        if (!mine && !onMe) return;
        var sk = string.IsNullOrEmpty(c.SkillId) ? null : GameDB.Skill(c.SkillId);
        string skill = sk != null ? UiKit.EscapeBb(sk.Name) : "Saldırı";

        if (mine && sk != null)
        {
            double now = Time.GetTicksMsec() / 1000.0;
            if (_lastUse != sk.Id || now - _lastUseAt > 0.4)
                Add($"{skill} kullandın" + (sk.Mp > 0 ? $" · {GameDB.SkillMp(sk)} MP" : ""), UseColor);
            _lastUse = sk.Id;
            _lastUseAt = now;
        }

        string target = onMe && mine ? "kendine" : NameOf(c.TargetId);
        string attacker = NameOf(c.AttackerId);
        switch (c.Kind)
        {
            case CombatKind.Heal:
                if (mine) Add(onMe ? $"{skill}: +{c.Amount} can" : $"{skill}: {target} +{c.Amount} can", HealColor);
                else Add($"{attacker} seni iyileştirdi: +{c.Amount} can", HealColor);
                break;
            case CombatKind.Miss:
                Add(mine ? $"{skill}: {target} ıska" : $"{attacker} ({skill}) ıska geçti", MissColor);
                break;
            default:
                string crit = c.Kind == CombatKind.Crit ? " kritik" : "";
                if (mine) Add($"{skill}: {target} {c.Amount}{crit} hasar", c.Kind == CombatKind.Crit ? CritColor : DealColor);
                else Add($"{attacker} ({skill}): sana {c.Amount}{crit} hasar", TakeColor);
                break;
        }
    }

    /// Bilgi satırı (alınan Gold, eşya, hata...): sohbet yerine buraya gelir.
    public void AddInfo(string text) => AddInfo(text, InfoColor);
    public void AddInfo(string text, Color color) => Add("• " + UiKit.EscapeBb(text), color);

    static string NameOf(uint id)
    {
        if (WorldView.Instance != null && WorldView.Instance.TryGet(id, out var e) && !string.IsNullOrEmpty(e.DisplayName))
            return UiKit.EscapeBb(e.DisplayName);
        return "?";
    }

    void Add(string bb, Color color)
    {
        if (_log == null) return;
        if (_bos >= Bekle + Sonme) Clear();   // kutu kaybolmuştu: eski satırlar yenisiyle geri gelmesin
        _bos = 0;
        if (_lines >= MaxLines)
        {
            _log.RemoveParagraph(0);
            _lines--;
        }
        _log.AppendText((_lines > 0 ? "\n" : "") + $"[color=#{UiKit.Hex(color)}]{bb}[/color]");
        _lines++;
    }
}
