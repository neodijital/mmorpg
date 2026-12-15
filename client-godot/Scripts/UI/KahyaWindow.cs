// Kâhya penceresi: 7 günlük giriş ödülü ve günlük görevler.
// Ödüller ve görevler sunucudaki gorevler.yaml'dan gelir; burada yalnızca gösterilir ve "al / teslim et" istenir.

using System;
using Godot;
using Mmo.Net.Proto;

public partial class KahyaWindow : GameWindow
{
    HBoxContainer _days;
    Button _claim;
    VBoxContainer _quests;
    Label _reset;

    public KahyaWindow() : base("Kâhya · Ödüller ve Görevler", new Vector2(1600, 940))
    {
        UiKit.Label(Body, "Giriş Ödülü: her gün gel, ödülünü al. Bir gün kaçırırsan 1. güne dönersin.", UiTheme.FontSmall, UiTheme.TextDim);
        _days = new HBoxContainer();
        _days.AddThemeConstantOverride("separation", 10);
        Body.AddChild(_days);
        _claim = UiKit.Button(Body, "Bugünün ödülünü al", () => Client.ClaimLoginReward(), UiTheme.AccentDark, UiTheme.FontNormal, 80);

        UiKit.Label(Body, "Günlük Görevler", UiTheme.FontNormal, UiTheme.Accent);
        _quests = Scroll(Body, 260);
        _reset = UiKit.Label(Body, "", UiTheme.FontSmall, UiTheme.TextDim);
    }

    public override void Refresh()
    {
        if (!Visible) return;
        if (!(PlayerCombat.Instance?.NearNpc("kahya") ?? true))
        {
            Close();
            return;
        }
        var st = Client.Rewards;
        ClearChildren(_days);
        ClearChildren(_quests);
        if (st == null)
        {
            _claim.Disabled = true;
            UiKit.Label(_quests, "Yükleniyor...", UiTheme.FontSmall, UiTheme.TextDim);
            return;
        }

        foreach (var d in st.LoginDays) _days.AddChild(DayCard(d, st));
        _claim.Disabled = st.LoginClaimed;
        _claim.Text = st.LoginClaimed ? "Bugünün ödülü alındı · yarın tekrar gel" : $"{st.LoginDay}. günün ödülünü al";

        if (st.Quests.Count == 0)
            UiKit.Label(_quests, "Bugün seviyene uygun görev yok.", UiTheme.FontSmall, UiTheme.TextDim);
        foreach (var q in st.Quests) QuestRow(q);

        var reset = DateTimeOffset.FromUnixTimeMilliseconds(st.NextResetMs).ToLocalTime();
        _reset.Text = $"Görevler ve günlük ödül {reset:HH:mm}'de yenilenir.";
    }

    Control DayCard(LoginRewardDay d, RewardState st)
    {
        bool done = d.Day < st.LoginDay || (d.Day == st.LoginDay && st.LoginClaimed);
        bool today = d.Day == st.LoginDay && !st.LoginClaimed;
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 250) };
        var sb = UiTheme.Box(today ? new Color(0.32f, 0.24f, 0.08f, 0.97f) : UiTheme.PanelLight, 12);
        sb.BorderColor = today ? UiTheme.Accent : done ? new Color(0.35f, 0.6f, 0.35f) : new Color(0.3f, 0.32f, 0.38f);
        sb.SetBorderWidthAll(today ? 4 : 2);
        sb.SetCornerRadiusAll(10);
        card.AddThemeStyleboxOverride("panel", sb);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 6);
        card.AddChild(v);
        UiKit.Label(v, $"{d.Day}. Gün", UiTheme.FontSmall, today ? UiTheme.Accent : UiTheme.Text, HorizontalAlignment.Center);
        var icons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        v.AddChild(icons);
        foreach (var it in d.Items)
        {
            var tex = GameDB.ItemIcon(it.ItemId);
            if (tex == null) continue;
            icons.AddChild(new TextureRect
            {
                Texture = tex, CustomMinimumSize = new Vector2(64, 64), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
            });
        }
        var txt = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        txt.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall - 6);
        var s = d.Gold > 0 ? $"[color=#e0a838]{d.Gold} Gold[/color]" : "";
        foreach (var it in d.Items)
            s += (s != "" ? "\n" : "") + GameDB.ColoredName(it.ItemId) + (it.Count > 1 ? $" x{it.Count}" : "");
        txt.Text = s;
        v.AddChild(txt);
        if (done) UiKit.Label(v, "✓ Alındı", UiTheme.FontSmall - 4, new Color(0.55f, 0.85f, 0.55f), HorizontalAlignment.Center);
        return card;
    }

    void QuestRow(QuestInfo q)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        _quests.AddChild(row);
        var txt = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        txt.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall + 2);
        string monster = GameDB.Monster(q.MonsterId)?.Name ?? q.MonsterId;
        bool ready = q.Have >= q.Need;
        string pc = ready ? "8fd18f" : "e8e6df";
        string reward = "";
        if (q.RewardGold > 0) reward += $"{q.RewardGold} Gold";
        if (q.RewardXp > 0) reward += (reward != "" ? " · " : "") + $"{q.RewardXp} XP";
        foreach (var it in q.RewardItems)
            reward += (reward != "" ? " · " : "") + GameDB.ColoredName(it.ItemId) + (it.Count > 1 ? $" x{it.Count}" : "");
        txt.Text = $"[b]{q.Name}[/b]   [color=#{pc}]{monster} {q.Have}/{q.Need}[/color]\n[color=#a0a4ad]Ödül:[/color] {reward}";
        row.AddChild(txt);
        if (q.Claimed) UiKit.Label(row, "✓ Teslim edildi", UiTheme.FontSmall, new Color(0.55f, 0.85f, 0.55f));
        else
        {
            string id = q.Id;
            var b = SmallButton(row, "Teslim Et", () => Client.ClaimQuest(id), ready ? UiTheme.AccentDark : (Color?)null);
            b.Disabled = !ready;
            b.CustomMinimumSize = new Vector2(200, 70);
        }
    }
}
