// Kâhya penceresi: 7 günlük giriş ödülü, günlük görevler ve Gold karşılığı puan sıfırlama (stat kuralı, kurgu 2).
// Bir günün kartına dokununca altında o günün ödülleri yazar; süreli binek/peri varsa ne kadar kullanılacağı ve
// sende olanın son aktif tarih ve saati de.
// Ödüller ve görevler sunucudaki gorevler.yaml'dan gelir; burada yalnızca gösterilir ve "al / teslim et" istenir.

using System;
using Godot;
using Mmo.Net.Proto;

public partial class KahyaWindow : GameWindow
{
    const int DragSlack = 16; // parmak bundan çok kayarsa dokunma değil kaydırma

    HBoxContainer _days;
    RichTextLabel _dayInfo;
    int _picked; // dokunulan günün kartı (0: bugünün)
    Button _claim;
    VBoxContainer _quests;
    Label _reset;
    Button _statReset;

    public KahyaWindow() : base("Ödüller ve Görevler", new Vector2(1600, 940))
    {
        // Sayfanın tamamı tek parça kayar: kartların ve butonların üstünden de sürüklenebilir. Önce yalnız görev listesi
        // kendi küçük kutusunda kayıyordu; süreli ödül yazısı uzayınca pencere ekrandan taşıp alttaki buton görünmüyordu.
        var page = Scroll(Body);
        page.AddThemeConstantOverride("separation", 12);
        page.GetParent<ScrollContainer>().ScrollDeadzone = DragSlack;

        UiKit.Label(page, "Giriş Ödülü: her gün gel, ödülünü al. Bir gün kaçırırsan 1. güne dönersin.", UiTheme.FontSmall, UiTheme.TextDim);
        _days = new HBoxContainer();
        _days.AddThemeConstantOverride("separation", 10);
        page.AddChild(_days);
        _dayInfo = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore };
        _dayInfo.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall - 2);
        page.AddChild(_dayInfo);
        _claim = UiKit.Button(page, "Bugünün ödülünü al", () => Client.ClaimLoginReward(), UiTheme.AccentDark, UiTheme.FontNormal, 80);
        _claim.MouseFilter = MouseFilterEnum.Pass;

        UiKit.Label(page, "Günlük Görevler", UiTheme.FontNormal, UiTheme.Accent);
        _quests = new VBoxContainer();
        _quests.AddThemeConstantOverride("separation", 8);
        page.AddChild(_quests);
        _reset = UiKit.Label(page, "", UiTheme.FontSmall, UiTheme.TextDim);

        // Puan sıfırlama: dağıtılmış bütün puanlar geri gelir, fiyat seviyeyle artar (genel.yaml → stat).
        _statReset = UiKit.Button(page, "Puanları sıfırla", () =>
        {
            long price = Client.Me?.StatResetPrice ?? 0;
            GameUI.Instance?.ShowConfirm("Puanları Sıfırla",
                $"Dağıttığın bütün özellik puanları geri gelir, sonra yeniden dağıtabilirsin.\nFiyatı: {UiKit.Sayi(price)} Gold", "Sıfırla",
                () => Client.ResetStats());
        }, UiTheme.AccentDark, UiTheme.FontSmall, 64);
        _statReset.MouseFilter = MouseFilterEnum.Pass;
        Action<MountState> h = _ => Refresh(); // süreli binek/peri gelince son aktif an yazılsın
        Listen(c => c.OnMountState += h, c => c.OnMountState -= h);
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
        ShowDayInfo(st);
        _claim.Disabled = st.LoginClaimed;
        _claim.Text = st.LoginClaimed ? "Bugünün ödülü alındı · yarın tekrar gel" : $"{st.LoginDay}. günün ödülünü al";

        if (st.Quests.Count == 0)
            UiKit.Label(_quests, "Bugün seviyene uygun görev yok.", UiTheme.FontSmall, UiTheme.TextDim);
        foreach (var q in st.Quests) QuestRow(q);

        var reset = DateTimeOffset.FromUnixTimeMilliseconds(st.NextResetMs).ToLocalTime();
        _reset.Text = $"Görevler ve günlük ödül {reset:HH:mm}'de yenilenir.";
        var me = Client.Me;
        long price = me?.StatResetPrice ?? 0;
        _statReset.Text = $"Özellik puanlarını sıfırla ({UiKit.Sayi(price)} Gold)";
        _statReset.Disabled = me == null || Client.InDuel || me.Gold < price;
    }

    Control DayCard(LoginRewardDay d, RewardState st)
    {
        bool done = d.Day < st.LoginDay || (d.Day == st.LoginDay && st.LoginClaimed);
        bool today = d.Day == st.LoginDay && !st.LoginClaimed;
        bool picked = d.Day == (_picked > 0 ? _picked : st.LoginDay);
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 250), MouseFilter = MouseFilterEnum.Pass };
        var sb = UiTheme.Box(today ? new Color(0.32f, 0.24f, 0.08f, 0.97f) : UiTheme.PanelLight, 12);
        sb.BorderColor = picked ? new Color(0.62f, 0.9f, 1f) : today ? UiTheme.Accent : done ? new Color(0.35f, 0.6f, 0.35f) : new Color(0.3f, 0.32f, 0.38f);
        sb.SetBorderWidthAll(today || picked ? 4 : 2);
        int day = d.Day;
        var down = Vector2.Zero;
        card.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mb) return;
            if (mb.Pressed) down = mb.GlobalPosition;
            else if (mb.GlobalPosition.DistanceTo(down) <= DragSlack)
            {
                _picked = day;
                Refresh();
            }
        };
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
        // Süreli binek ve peri: küçük rozet (kum saatli).
        foreach (var t in d.Timed)
        {
            bool comp = t.Kind == "yardimci";
            string color = comp ? GameDB.Companion(t.Id)?.Color : GameDB.Mount(t.Id)?.Color;
            icons.AddChild(new MountBadge
            {
                Color = GameDB.ParseColor(color, HudArt.Gold), Owned = true, Timed = true, Icon = comp ? "peri" : HudArt.BinekIkonu(GameDB.Mount(t.Id)),
                CustomMinimumSize = new Vector2(60, 60),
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
        foreach (var t in d.Timed)
            s += (s != "" ? "\n" : "") + $"[color=#9fe8ff]{TimedName(t)}[/color] [color=#ffd27a]· {t.Days} gün[/color]";
        txt.Text = s;
        v.AddChild(txt);
        if (done) UiKit.Label(v, "✓ Alındı", UiTheme.FontSmall - 4, new Color(0.55f, 0.85f, 0.55f), HorizontalAlignment.Center);
        return card;
    }

    static string TimedName(TimedReward t) =>
        t.Kind == "yardimci" ? GameDB.Companion(t.Id)?.Name ?? t.Id : GameDB.Mount(t.Id)?.Name ?? t.Id;

    /// Dokunulan (yoksa bugünün) günün ödülleri; süreli binek/peri için süre ve sendekinin son aktif anı.
    void ShowDayInfo(RewardState st)
    {
        int n = _picked > 0 ? _picked : st.LoginDay;
        LoginRewardDay d = null;
        foreach (var x in st.LoginDays) if (x.Day == n) d = x;
        if (d == null)
        {
            _dayInfo.Text = "";
            return;
        }
        var parts = new System.Collections.Generic.List<string>();
        if (d.Gold > 0) parts.Add($"{d.Gold} Gold");
        foreach (var it in d.Items) parts.Add(GameDB.ColoredName(it.ItemId) + (it.Count > 1 ? $" x{it.Count}" : ""));
        foreach (var t in d.Timed) parts.Add($"{t.Days} günlük {TimedName(t)}");
        string s = $"[color=#ffe3a0]{d.Day}. gün:[/color] {string.Join(", ", parts)}";
        foreach (var t in d.Timed)
        {
            string name = TimedName(t);
            string what = t.Kind == "yardimci" ? "Binek gibi çağrılır, yanında uçar ve sandıklarını kendisi toplar." : "Menü → Binek'ten binilir.";
            var until = GameDB.TimedUntil(Client.Mounts, t.Kind, t.Id);
            bool permanent = t.Kind == "yardimci" ? Client.Mounts?.Companions.Contains(t.Id) == true && until == null
                                                    : Client.Mounts?.Owned.Contains(t.Id) == true && until == null;
            string state = until != null ? $"[color=#8fe388]Sende, son aktif: {GameDB.UntilText(until.Value)}[/color]"
                : permanent ? "[color=#8fe388]Sende kalıcı olarak var.[/color]"
                : $"[color=#a0a4ad]Alınca {t.Days} gün denersin (bir kez).[/color]";
            s += $"\n[color=#9fe8ff]{name}[/color] ({t.Days} gün): {what} {state}";
        }
        if (_picked == 0 && d.Timed.Count == 0) s += "  [color=#8a8d96](Bir güne dokun: o günün ödülleri yazar.)[/color]";
        _dayInfo.Text = s;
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
        if (q.Claimed)
        {
            // Satır kaydırma kapalı olmalı: genişliği olmayan yazı harf harf alt alta iner, satır uzar ve listede boşluk açılır.
            var done = UiKit.Label(row, "✓ Teslim edildi", UiTheme.FontSmall, new Color(0.55f, 0.85f, 0.55f));
            done.AutowrapMode = TextServer.AutowrapMode.Off;
            done.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }
        else
        {
            string id = q.Id;
            var b = SmallButton(row, "Teslim Et", () => Client.ClaimQuest(id), ready ? UiTheme.AccentDark : (Color?)null);
            b.Disabled = !ready;
            b.CustomMinimumSize = new Vector2(200, 70);
            b.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            b.MouseFilter = MouseFilterEnum.Pass;
        }
    }
}
