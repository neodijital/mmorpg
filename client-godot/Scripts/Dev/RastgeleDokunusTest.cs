// Rastgele dokunuş denemesi (DevAutomation): --oto-test --rastgele-dokunus [--sure=60] [--tohum=1] [--isim=Yavuz]
// Ekranda görünen düğmelere, boş yerlere, metin kutularına rastgele basar ve sürükler; açılan her pencerede sürer.
// Amaç: kimsenin denemediği sırayla basılınca çıkan istemci hatalarını bulmak. Hatalar günlüğe Godot'un "ERROR:"
// satırı olarak düşer; hemen üstündeki "dokunuş" satırı neye basıldığını yazar. Aynı tohum aynı sırayı dener.
// --arayuz --dokun: aynısı, bütün pencereler sırayla açılıp her birinde 15 dokunuşla (ArayuzTuru.cs).
// --isim=Yavuz (GM) ile çanta ve Gold dolu başlar: demirci, pazar, kostüm pencereleri de iş yapar.
// Ayarlar penceresine de basar (grafik, ses, pil): öteki denemeleri etkilemesin diye ayrı XDG_DATA_HOME ile çalıştır.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class DevAutomation
{
    async Task RastgeleDokunusTest(GameUI ui, GameClient client)
    {
        int sure = 60, tohum = 1;
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--sure=")) sure = int.Parse(a[7..]);
            else if (a.StartsWith("--tohum=")) tohum = int.Parse(a[8..]);
        }
        for (int i = 0; i < 900 && (client.Rewards == null || WorldBuilder.YuklemeEkraniAcik); i++) await Wait(0.1);
        if (_myName == "Yavuz")
            foreach (var k in new[] { "/gold 5000000", "/ver zirh", "/ver silah", "/ver kask", "/ver kolye", "/ver yuzuk", "/ver warie_zirhi_7", "/sandik" })
            {
                client.SendChat(ChatChannel.ChatLocal, k);
                await Wait(1.2);
            }

        var r = new Random(tohum);
        double bas = Time.GetTicksMsec() / 1000.0, disarda = 0;
        int adet = 0;
        var basilan = new SortedDictionary<string, int>();
        for (; ; )
        {
            double t = Time.GetTicksMsec() / 1000.0 - bas;
            if (t > sure) break;
            await RastgeleDokun(r, basilan);
            adet++;
            await Wait(0.05 + r.NextDouble() * 0.25);
            if (client.Me?.Dead ?? false) client.Revive();
            disarda = client.State == ClientState.InWorld ? 0 : disarda + 0.3;
            if (disarda > 30) throw new Exception("oyundan düşüldü: " + client.State);
        }
        foreach (var (ad, n) in basilan) GD.Print($"[OTO-TEST] basıldı: {n,3} {ad}");
        GD.Print($"[OTO-TEST] {adet} dokunuş, {basilan.Count} ayrı düğme, durum {client.State}");
        GetTree().Quit();
    }

    /// Bir dokunuş: çoğunlukla görünen bir düğme; arada boş yer, sürükleme, yazı ya da telefonun geri tuşu.
    async Task RastgeleDokun(Random r, SortedDictionary<string, int> basilan)
    {
        var ekran = GetViewport().GetVisibleRect().Size;
        Vector2 Yer() => new((float)r.NextDouble() * ekran.X, (float)r.NextDouble() * ekran.Y);
        double z = r.NextDouble();
        if (z < 0.72 && RastgeleDugme(r, ekran) is { } b)
        {
            string ad = b.Text != "" ? b.Text : b.Name.ToString();
            if (ad.StartsWith('@')) ad = b.GetParent().Name + "/" + b.GetType().Name;
            basilan[ad] = basilan.GetValueOrDefault(ad) + 1;
            GD.Print($"[OTO-TEST] {Time.GetTicksMsec() / 1000.0:0.0} dokunuş: {ad}");
            await Tap(b.GetGlobalRect().GetCenter());
        }
        else if (z < 0.82)
        {
            var y = Yer();
            GD.Print($"[OTO-TEST] {Time.GetTicksMsec() / 1000.0:0.0} dokunuş: boş yer {y:0}");
            await Tap(y);
        }
        else if (z < 0.95)
        {
            var (a, c) = (Yer(), Yer());
            GD.Print($"[OTO-TEST] {Time.GetTicksMsec() / 1000.0:0.0} dokunuş: sürükleme {a:0} → {c:0}");
            await Surukle(a, c);
        }
        else if (GetViewport().GuiGetFocusOwner() is LineEdit le)
        {
            le.Text = r.Next(3) switch { 0 => "", 1 => "99999999999", _ => "çğş [b]x" };
            le.EmitSignal(LineEdit.SignalName.TextChanged, le.Text);
            GD.Print($"[OTO-TEST] {Time.GetTicksMsec() / 1000.0:0.0} dokunuş: yazı {le.Text}");
            if (r.Next(2) == 0) le.EmitSignal(LineEdit.SignalName.TextSubmitted, le.Text);
        }
        else
        {
            GD.Print($"[OTO-TEST] {Time.GetTicksMsec() / 1000.0:0.0} dokunuş: telefonun geri tuşu");
            GetTree().Root.PropagateNotification((int)NotificationWMGoBackRequest);
        }
    }

    /// Görünen ve basılabilen düğmelerden biri; hesaptan ya da karakterden çıkaranlar dışında. Açık pencere varsa çoğunlukla en üstteki düğmeler.
    Button RastgeleDugme(Random r, Vector2 ekran)
    {
        var liste = new List<Button>();
        foreach (var n in GetTree().Root.FindChildren("*", "Button", true, false))
        {
            if (n is not Button b || b.Disabled || !b.IsVisibleInTree() || b.IsQueuedForDeletion()) continue;
            if (b.Text.Contains("Çıkış") || b.Name.ToString().Contains("cikis") || b.Text == "Tarayıcı") continue;
            bool cikis = false;
            foreach (var l in b.FindChildren("*", "Label", true, false)) cikis |= ((Label)l).Text is var y && (y.Contains("Çıkış") || y.Contains("Değiştir"));
            if (cikis || !new Rect2(Vector2.Zero, ekran).HasPoint(b.GetGlobalRect().GetCenter())) continue;
            liste.Add(b);
        }
        if (liste.Count == 0) return null;
        // Sonradan eklenen ağaçta sonda durur: açık pencerenin düğmeleri.
        return r.Next(4) == 0 ? liste[r.Next(liste.Count)] : liste[r.Next(liste.Count / 2, liste.Count)];
    }

    async Task Surukle(Vector2 a, Vector2 b)
    {
        var oran = (Vector2)DisplayServer.WindowGetSize() / GetViewport().GetVisibleRect().Size;
        (a, b) = (a * oran, b * oran);
        Touch(0, a, true);
        await Wait(0.05);
        for (int i = 1; i <= 6; i++)
        {
            Input.ParseInputEvent(new InputEventScreenDrag { Index = 0, Position = a.Lerp(b, i / 6f), Relative = (b - a) / 6 });
            await Wait(0.03);
        }
        Touch(0, b, false);
    }
}
