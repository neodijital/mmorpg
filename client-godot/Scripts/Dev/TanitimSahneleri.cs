// Tanıtım videolarının çekim listesi (TanitimCekimi.cs oynatır). Koordinatlar haritanın kendi koordinatı.

using System;
using Godot;
using Mmo.Net.Proto;
using S = TanitimSahnesi;

public static class TanitimSahneleri
{
    public sealed record Cekim(string Ad, int Harita, float Sure, Action<S> Kur, Func<BolgePaleti, BolgePaleti> Palet = null);

    const CharacterClass Sav = CharacterClass.ClassWarrior, Cev = CharacterClass.ClassRogue, Buy = CharacterClass.ClassMage, Sag = CharacterClass.ClassPriest;
    const Faction Insan = Faction.First, Elf = Faction.Second;

    static Color R(string h) => new Color(h).SrgbToLinear();

    /// Alçak, sıcak güneş (altın saat).
    static Func<BolgePaleti, BolgePaleti> Altin(float yon, float yukseklik = 14f, float guc = 1.1f) => p =>
    {
        p.Gunes = R("#ffb46a"); p.GunesGuc *= guc; p.GunesYukseklik = yukseklik; p.GunesYon = yon;
        p.Ufuk = R("#f0b988"); p.Sis = R("#d9b094"); p.GokRenk = R("#ffe2c8"); p.SisGunes = 0.08f; p.OrtamGuc *= 0.95f;
        return p;
    };

    static Func<BolgePaleti, BolgePaleti> Gunes(float yon, float yukseklik, float guc = 1f, float ortam = 1f) => p =>
    {
        p.GunesYon = yon; p.GunesYukseklik = yukseklik; p.GunesGuc *= guc; p.OrtamGuc *= ortam; p.SisGunes = 0.05f;
        return p;
    };

    /// Kül Dağları: koyu kızıl gök, konuya yandan vuran sıcak güneş.
    static Func<BolgePaleti, BolgePaleti> Kizil(float yon, float yukseklik = 28f, float guc = 1.2f) => p =>
    {
        p.GokRenk = R("#a8807a"); p.GokGuc = 0.42f; p.GokDoygunluk = 0.6f; p.Ufuk = R("#a05236"); p.GokPus = 0.45f;
        p.Sis = R("#5e3a30"); p.SisYogunluk = 0.0065f; p.SisGunes = 0.03f; p.SisYukseklikYogunluk *= 0.5f;
        p.Gunes = R("#ffc79a"); p.GunesGuc *= guc; p.GunesYon = yon; p.GunesYukseklik = yukseklik;
        p.Ortam = R("#a87c78"); p.OrtamGuc *= 1.15f; p.OrtamGok = 0.15f;
        return p;
    };

    /// Dörtnala giden bineğin ardında toz.
    static void Nal(S s, Node3D v, Color renk)
    {
        float son = -9f;
        s.HerKare(() =>
        {
            if (s.S - son < 0.16f) return;
            son = s.S;
            ElementFx.Toz(s.Kok, v.GlobalPosition, 0.5f, renk, 5, 0.9f, 0.16f);
        });
    }

    public static Cekim[] Hepsi() => new[]
    {
        // ---------------- dünya ----------------
        new Cekim("kale", 1, 4.0f, s =>
        {
            // Atlılar kaleye dörtnala; kamera arkalarından yükselip kaleyi açar.
            var a = s.Kisi(Sav, Insan, 542, 640, 180); a.SetMount("at");
            var b = s.Kisi(Buy, Elf, 538.5f, 643, 180, "kahraman"); b.SetMount("at");
            var c = s.Kisi(Cev, Elf, 545.2f, 636, 180, "kahraman"); c.SetMount("kartal");
            foreach (var (v, x) in new[] { (a, 542f), (b, 538.5f), (c, 545.2f) }) { s.Git(v, -2f, x, 500, 9.6f); Nal(s, v, new Color(0.62f, 0.5f, 0.36f)); }
            s.Kam(0f, 538.6f, 629.5f, 0.9f, 542, 612, 2.0f, 46);
            s.Kam(2.0f, 539.2f, 612.5f, 2.4f, 542, 580, 4.6f, 48);
            s.Kam(4.0f, 540.4f, 597f, 4.6f, 542, 545, 8f, 52);
            s.Ses(0f, "nal", 0.8f);
        }, Altin(-125f, 20f, 1.15f)),

        new Cekim("orman", 2, 2.6f, s =>
        {
            // Kadim ağacın altında ağaç ruhları uyanır.
            var g = s.Yaratik("yasli_agac_ruhu", 606, 668, 200, 1.2f);
            s.Git(g, -1.5f, 603.5f, 652, 1.6f);
            var g2 = s.Yaratik("agac_ruhu", 614, 666, 200); s.Git(g2, -1.2f, 611, 650, 1.8f);
            var g3 = s.Yaratik("agac_ruhu", 598, 664, 180); s.Git(g3, -1.4f, 597, 650, 1.7f);
            s.An(-1.9f, () => ElementFx.Korlar(s.Kok, s.Y(604, 652, 3f), new Vector3(9, 3, 9), 70, 0.07f, new Color(1f, 0.95f, 0.5f)));
            s.Kam(0f, 602f, 653f, 0.6f, 606, 668, 6f, 56);
            s.Kam(2.6f, 602.6f, 650f, 1.0f, 605.5f, 668, 4.2f, 52);
            s.Sars(0.4f, 0.08f, 0.4f); s.Sars(1.6f, 0.1f, 0.4f); s.Ses(0.4f, "adim", 0.6f); s.Ses(1.6f, "adim", 0.7f); s.Ses(0.2f, "hirilti", 0.7f);
        }, Gunes(215f, 28f, 1.25f, 1.1f)),

        new Cekim("bataklik", 3, 2.6f, s =>
        {
            // Yılan Kraliçesi yıkık katedralin önünde.
            var q = s.Yaratik("sahmeran", 552, 834, 270);
            s.An(1.0f, () => q.PlayAttack());
            s.Kam(0f, 536.5f, 829, 0.8f, 553, 835, 3.6f, 48);
            s.Kam(2.6f, 540.5f, 831, 1.5f, 553, 835, 4.4f, 42);
            s.An(-1.9f, () => ElementFx.Korlar(s.Kok, s.Y(548, 833, 2.5f), new Vector3(7, 3, 7), 60, 0.07f, new Color(0.5f, 1f, 0.45f)));
            s.An(-1.9f, () => s.SabitIsik(s.Y(547, 838, 4f), new Color(0.45f, 1f, 0.5f), 4f, 14f));
            s.Ses(0.9f, "yilan", 1f);
        }, p => { p = Gunes(-60f, 16f, 1.2f, 0.9f)(p); p.SisYogunluk *= 0.7f; return p; }),

        new Cekim("kanyon", 4, 2.8f, s =>
        {
            // Kiklop kızıl kanyonda ağır ağır üstümüze yürür; her adımda yer sarsılır.
            var k = s.Yaratik("tepegoz", 512, 566, 180);
            s.Git(k, -2f, 512, 540, 3.2f);
            for (int i = 0; i < 4; i++)
            {
                float t = 0.25f + i * 0.72f;
                s.An(t, () => ElementFx.Toz(s.Kok, k.GlobalPosition, 1.8f, new Color(0.8f, 0.55f, 0.38f)));
                s.Sars(t, 0.12f, 0.35f); s.Ses(t, "adim", 0.9f);
            }
            s.Kam(0f, 508.6f, 545.5f, 0.6f, 512, 560, 3.9f, 52);
            s.Kam(2.8f, 509f, 541.5f, 0.8f, 512, 552, 4.4f, 50);
        }, Altin(130f, 18f, 1.1f)),

        new Cekim("lav", 6, 2.8f, s =>
        {
            // Lav Titanı lav gölünün kıyısında yumruğunu indirir.
            var t = s.Yaratik("lav_titani", 735, 577, 0);
            s.An(0.55f, () => t.PlayAttack());
            s.An(1.15f, () =>
            {
                var y = s.Y(734, 585);
                ElementFx.YerSarsintisi(s.Kok, y, 7f); ElementFx.BuyukPatlama(s.Kok, y, 3f);
                s.Isik(y + Vector3.Up * 2, new Color(1f, 0.45f, 0.12f), 14f, 22f, 0.9f); s.SarsSimdi(0.4f, 0.8f); s.SesSimdi("patlama", 0.9f);
            });
            s.An(-1.9f, () => { ElementFx.Korlar(s.Kok, s.Y(734, 596, 3f), new Vector3(10, 4, 10), 130, 0.07f); s.SabitIsik(s.Y(734, 592, 2f), new Color(1f, 0.42f, 0.12f), 6f, 20f); });
            s.Kam(0f, 730.5f, 590.5f, 1.1f, 735.2f, 578, 3.7f, 50);
            s.Kam(2.8f, 732f, 588.5f, 1.5f, 735.1f, 578, 3.9f, 50);
            s.Ses(0.3f, "kukreme", 0.9f);
        }, Kizil(-30f, 26f)),

        // ---------------- kahramanlar ----------------
        new Cekim("parti", 6, 3.0f, s =>
        {
            // Dört kahraman omuz omuza, ağır çekim, arkadan ışık.
            float z0 = 806, z1 = 780;
            s.Zaman(-1.99f, 0.6f);
            s.Git(s.Kisi(Sav, Insan, 511.0f, z0, 180), -2f, 511.0f, z1, 2.2f);
            s.Git(s.Kisi(Buy, Insan, 512.6f, z0 + 0.5f, 180), -2f, 512.6f, z1, 2.2f);
            s.Git(s.Kisi(Cev, Elf, 509.5f, z0 + 0.7f, 180, yay: false), -2f, 509.5f, z1, 2.2f);
            s.Git(s.Kisi(Sag, Elf, 514.1f, z0 + 1.1f, 180), -2f, 514.1f, z1, 2.2f);
            s.An(-1.9f, () => ElementFx.Korlar(s.Kok, s.Y(512, 800, 2f), new Vector3(9, 3, 9), 160, 0.045f));
            s.Kam(0f, 511.2f, 797.4f, 0.55f, 511.8f, 803, 1.4f, 42);
            s.Kam(3.0f, 512.0f, 795.4f, 0.7f, 511.8f, 800, 1.4f, 40);
        }, Kizil(215f, 22f, 1.3f)),

        new Cekim("savasci", 2, 2.8f, s =>
        {
            // Savaşçı goblinlerin arasına dalar: Yer Sarsıntısı hepsini devirir.
            const float X = 512, Z = 446;
            var v = s.Kisi(Sav, Insan, X, Z - 6, 0);
            var ol = new MonsterView[8];
            for (int i = 0; i < 8; i++)
            {
                float a = -2.0f + 1.15f + i * (Mathf.Tau - 2.3f) / 7f;   // kameranın yönü açık
                ol[i] = s.Yaratik(i == 2 ? "goblin_krali" : i % 3 == 1 ? "goblin_samani" : "orman_goblini", X + Mathf.Sin(a) * 9f, Z + Mathf.Cos(a) * 9f, 0, 1.15f);
                s.Git(ol[i], -0.6f, X + Mathf.Sin(a) * 2.7f, Z + Mathf.Cos(a) * 2.7f, 4.4f);
            }
            s.Git(v, -0.9f, X, Z, 6f);
            s.Kullan(0.1f, v, "guclu_darbe", ol[0]);
            s.An(0.85f, () => { v.PlaySkill("yer_sarsintisi"); double at = v.VurusAni("yer_sarsintisi"); s.SesSimdi("savurma"); s.Sonra(at > 0 ? (float)(at - CharacterView.Saat) : 0.4f, () =>
            {
                ElementFx.YerSarsintisi(s.Kok, v.GlobalPosition, 5f); ElementFx.Toz(s.Kok, v.GlobalPosition, 2.4f, new Color(0.5f, 0.42f, 0.3f), 40);
                ElementFx.Kivilcim(s.Kok, v.GlobalPosition + Vector3.Up * 0.3f, new Color(1f, 0.6f, 0.2f), 60, 9f);
                s.Isik(v.GlobalPosition + Vector3.Up * 1.2f, new Color(1f, 0.6f, 0.25f), 8f, 12f, 0.5f);
                s.SarsSimdi(0.3f, 0.6f); s.SesSimdi("patlama", 0.9f); s.SesSimdi("kilic");
                foreach (var m in ol) { m.PlayHit(m.GlobalPosition - v.GlobalPosition, 1f); m.SetDead(true); }
            }); });
            s.Zaman(1.0f, 0.6f); s.Zaman(1.8f, 1f);
            s.Kam(0f, X - 4.6f, Z - 3.6f, 1.3f, X + 0.4f, Z - 0.5f, 1.3f, 50);
            s.Kam(1.4f, X - 5.0f, Z - 1.2f, 1.2f, X + 0.3f, Z, 1.2f, 48);
            s.Kam(2.8f, X - 4.6f, Z + 1.4f, 1.6f, X + 0.2f, Z, 0.9f, 48);
        }, Gunes(-120f, 26f, 1.3f, 1.1f)),

        new Cekim("okcu", 4, 2.2f, s =>
        {
            // Elf okçu: yayı gerer, beş ok birden, ardından Nişancı Atışı.
            var v = s.Kisi(Cev, Elf, 512, 300, 0);
            var h = new MonsterView[5];
            for (int i = 0; i < 5; i++)
            {
                float x = 507.5f + i * 2.6f, z = 312.5f + (i * 2 % 3) * 1.2f;
                h[i] = s.Yaratik(i == 2 ? "ork_savas_beyi" : i % 2 == 0 ? "ork_savascisi" : "ork_buyucusu", x, z, 180);
                s.Git(h[i], -0.6f, x, 303.5f, 3.2f);
            }
            s.Kullan(0.2f, v, "besli_ok", h[2], true);
            s.An(0.95f, () => { h[1].SetDead(true); h[3].SetDead(true); });
            s.Kullan(1.2f, v, "nisanci_atisi", h[0], true);
            s.Kam(0f, 510.0f, 297.9f, 1.45f, 512.3f, 303.5f, 1.4f, 46);
            s.Kam(2.2f, 509.6f, 298.2f, 1.5f, 512.4f, 303.5f, 1.35f, 48);
        }, Altin(-130f, 22f, 1.1f)),

        new Cekim("buyucu", 4, 3.0f, s =>
        {
            // Büyücü meteorları ork sürüsünün üstüne indirir.
            var v = s.Kisi(Buy, Insan, 512, 330, 0);
            var ork = new MonsterView[10];
            for (int i = 0; i < 10; i++)
            {
                float x = 506.5f + (i % 5) * 2.9f, z = 344 + i / 5 * 3.2f + i % 2 * 1.1f;
                ork[i] = s.Yaratik(i == 7 ? "ork_savas_beyi" : i % 3 == 0 ? "ork_okcusu" : "ork_savascisi", x, z, 180, 1.1f);
                s.Git(ork[i], -1f, x, z - 7.5f, 3f);
            }
            s.An(0.05f, () => { v.PlaySkill("meteor"); var r = new Color(1f, 0.55f, 0.2f); ElementFx.Hazirlik(v.ElNoktasi(false), r, 0.8f); ElementFx.Hazirlik(v.ElNoktasi(true), r, 0.8f); s.SesSimdi("buyu"); });
            s.Meteor(0.55f, 512.5f, 340, 512, 330, 6f, ork);
            s.Meteor(0.95f, 506.5f, 342, 512, 330, 4f);
            s.Meteor(1.25f, 518f, 341, 512, 330, 4f);
            s.Meteor(1.75f, 512f, 346, 512, 330, 5f);
            s.Kam(0f, 510.2f, 328.0f, 0.8f, 512.5f, 335, 1.8f, 46);
            s.Kam(3.0f, 509.5f, 327.2f, 1.0f, 512.4f, 335, 1.9f, 50);
        }, Altin(-140f, 20f, 1f)),

        new Cekim("saglikci", 3, 2.4f, s =>
        {
            // Sağlıkçı: zombi sürüsünü Kutsal Işık'la durdurur.
            var v = s.Kisi(Sag, Elf, 512, 500, 0);
            var z = new MonsterView[6];
            for (int i = 0; i < 6; i++)
            {
                float x = 508.6f + (i % 3) * 3.1f + i / 3, d = 511 + i / 3 * 3f + i % 2;
                z[i] = s.Yaratik("curuk_zombi", x, d, 180); s.Git(z[i], -1.6f, x, d - 7f, 1.5f);
            }
            s.An(0.1f, () => { v.PlaySkill("toplu_sifa"); ElementFx.Hazirlik(v.ElNoktasi(false), ElementFx.KutsalRenk, 0.6f); ElementFx.Hazirlik(v.ElNoktasi(true), ElementFx.KutsalRenk, 0.6f); s.SesSimdi("buyu", 0.7f); });
            for (int i = 0; i < 6; i++)
            {
                int k = i;
                s.An(0.65f + i * 0.17f, () =>
                {
                    var m = z[(k * 5 + 1) % 6];
                    ElementFx.KutsalIsik(m, m.Height, false, true); m.SetDead(true);
                    s.Isik(m.GlobalPosition + Vector3.Up, ElementFx.KutsalRenk, 9f, 11f, 0.6f);
                    s.SesSimdi("kutsal", 0.8f); s.SarsSimdi(0.08f, 0.3f);
                });
            }
            s.Kam(0f, 513.9f, 497.2f, 1.0f, 511.4f, 505, 1.7f, 50);
            s.Kam(2.4f, 514.6f, 498.2f, 1.2f, 511.2f, 505, 1.6f, 50);
        }, p => { p = Gunes(150f, 20f, 1.4f, 1.25f)(p); p.SisYogunluk *= 0.6f; return p; }),

        // ---------------- büyük anlar ----------------
        new Cekim("suvari", 7, 3.0f, s =>
        {
            // Atlı birlik ovada yan yana dörtnala.
            CharacterView ilk = null;
            var sn = new[] { Sav, Buy, Cev, Sag, Sav, Cev, Buy };
            for (int i = 0; i < 7; i++)
            {
                float x = 440 + i * 2.2f % 7f - i * 1.1f, z = 600 + i * 2.4f;
                var v = s.Kisi(sn[i], i % 2 == 0 ? Insan : Elf, x, z, 270, i % 3 == 1 ? "kahraman" : "efsane");
                v.SetMount(i % 3 == 2 ? "kartal" : "at");
                s.Git(v, -2f, x - 90, z, 11f);
                ilk ??= v;
                Nal(s, v, new Color(0.55f, 0.45f, 0.3f));
            }
            s.Izle = ilk;
            s.Kam(0f, -6.0f, -3.2f, 0.9f, 1.5f, 4f, 1.6f, 50);
            s.Kam(3.0f, -8.5f, -0.5f, 1.2f, 0.5f, 4f, 1.7f, 48);
            s.Ses(0f, "nal", 1f);
        }, Altin(-140f, 18f, 1.1f)),

        new Cekim("pvp", 7, 4.4f, s =>
        {
            // İki ırk Savaş Ovası'nda çarpışır.
            float cx = 405, cz = 606;
            const int N = 13;
            var ins = new CharacterView[N]; var elf = new CharacterView[N];
            var sn = new[] { Sav, Sav, Sav, Sav, Sav, Sav, Sav, Buy, Cev, Sag, Buy, Cev, Sav };
            for (int i = 0; i < N; i++)
            {
                float z = cz - 6 + (i % 7) * 2.1f + i / 7 * 1f, geri = i / 7 * 4.5f + i % 2 * 0.8f;
                bool on = sn[i] == Sav;
                ins[i] = s.Kisi(sn[i], Insan, cx - 18 - geri, z, 90, "kahraman");
                elf[i] = s.Kisi(sn[i], Elf, cx + 18 + geri, z, 270, "efsane");
                float dur = on ? 0.9f : 6f;
                s.Git(ins[i], -0.9f, cx - dur, z, 6.2f);
                s.Git(elf[i], -0.9f, cx + dur, z, 6.2f);
            }
            for (int i = 0; i < N; i++)
            {
                float t = 1.8f + (i * 5 % N) * 0.07f;
                string a = sn[i] == Sav ? "yarma" : sn[i] == Cev ? "uclu_ok" : sn[i] == Buy ? "ates_topu" : "kutsal_isik";
                string b = sn[i] == Sav ? "guclu_darbe" : sn[i] == Cev ? "tekli_ok" : sn[i] == Buy ? "buz_mizragi" : "kutsal_isik";
                s.Kullan(t, ins[i], a, elf[i], false, 0.7f);
                s.Kullan(t + 0.12f, elf[i], b, ins[i], false, 0.7f);
                s.Kullan(t + 1.15f, ins[i], sn[i] == Buy ? "yildirim_carpmasi" : a, elf[i], i % 3 == 0, 0.7f);
                s.Kullan(t + 1.25f, elf[i], sn[i] == Buy ? "yildirim_carpmasi" : b, ins[i], i % 4 == 1, 0.7f);
            }
            s.Zaman(1.75f, 0.55f); s.Zaman(2.5f, 1f);
            s.Sars(2.1f, 0.2f, 0.6f);
            s.Ses(0f, "kosu", 1f); s.Ses(0.2f, "nara", 1f);
            s.Kam(0f, cx - 3, cz - 15, 1.3f, cx, cz, 1.5f, 56);
            s.Kam(1.9f, cx - 2, cz - 11, 1.3f, cx, cz - 2, 1.3f, 46);
            s.Kam(4.4f, cx + 3, cz - 10.5f, 1.9f, cx, cz - 2, 1.0f, 46);
        }, Altin(160f, 20f, 1.1f)),

        new Cekim("iblis", 6, 2.0f, s =>
        {
            // İblis ordusu lavın önünden yürüyor.
            var ad = new[] { "iblis_komutani", "kor_sovalyesi", "kanatli_iblis", "kor_generali", "karabasan", "kanatli_iblis", "kor_sovalyesi", "karabasan" };
            var yer = new[] { (0f, 0f), (-3.2f, 1.6f), (3.4f, 1.2f), (-6.2f, 4f), (6.4f, 4.2f), (-1.8f, 5f), (2.2f, 5.6f), (-4.6f, 7f) };
            for (int i = 0; i < ad.Length; i++)
            {
                float x = 735 + yer[i].Item1, z = 584 - yer[i].Item2;
                s.Git(s.Yaratik(ad[i], x, z, 0, 1.25f), -2f, x, z + 14, 1.7f);
            }
            s.An(-1.9f, () => { ElementFx.Korlar(s.Kok, s.Y(735, 592, 2.5f), new Vector3(8, 3, 6), 130, 0.05f); s.SabitIsik(s.Y(738, 594, 2.5f), new Color(1f, 0.45f, 0.15f), 5f, 16f); });
            s.Kam(0f, 732.0f, 596.2f, 0.6f, 735, 586, 1.9f, 46);
            s.Kam(2.0f, 732.4f, 598.6f, 0.8f, 735, 588, 2.0f, 46);
            s.Ses(0.1f, "hirilti", 0.9f); s.Ses(0.2f, "kosu", 0.6f);
        }, Kizil(-35f, 24f)),

        new Cekim("ejder", 6, 3.8f, s =>
        {
            // Kül Ejderi: pençeden başa yükselen kamera, sonra alev nefesi.
            var e = s.Yaratik("kul_ejderi", 512, 842, 180);
            s.An(1.6f, () => e.PlayAttack());
            s.An(1.95f, () =>
            {
                ElementFx.AtesNefesi(s.Kok, () => e.GlobalPosition + new Vector3(0, e.Height * 0.55f, -4.0f), () => new Vector3(0.15f, -0.22f, -1f), 1.5f);
                s.SarsSimdi(0.25f, 1.6f); s.SesSimdi("nefes", 1f);
            });
            s.An(-1.9f, () => ElementFx.Korlar(s.Kok, s.Y(511, 833, 3.5f), new Vector3(10, 4, 8), 150, 0.07f));
            s.Kam(0f, 507.5f, 829.5f, 0.5f, 511, 838, 0.9f, 42);
            s.Kam(1.5f, 507f, 827.5f, 1.6f, 511.8f, 840, 5.0f, 48);
            s.Kam(3.8f, 506f, 826.5f, 1.8f, 511.2f, 838, 4.2f, 52);
            s.Ses(1.2f, "kukreme", 1f);
        }, Kizil(220f, 26f, 1.3f)),

        new Cekim("ejder_savas", 6, 4.6f, s =>
        {
            // Parti Kül Ejderi'ne karşı: her sınıf bir vuruş.
            var e = s.Yaratik("kul_ejderi", 512, 842, 180);
            var a = s.Kisi(Sav, Insan, 510.6f, 834.4f, 0);
            var a2 = s.Kisi(Sav, Elf, 514.4f, 834.6f, 0, "kahraman");
            var o = s.Kisi(Cev, Elf, 517.0f, 828.5f, 340);
            var b = s.Kisi(Buy, Insan, 508.0f, 828.0f, 15);
            var p = s.Kisi(Sag, Elf, 512.6f, 826.6f, 0);
            for (int i = 0; i < 4; i++)
            {
                float t = 0.1f + i * 1.1f;
                s.Kullan(t, a, i % 2 == 0 ? "kahraman_vurusu" : "yarma", e, false, 0.8f);
                s.Kullan(t + 0.45f, a2, i % 2 == 0 ? "guclu_darbe" : "kahraman_vurusu", e, false, 0.8f);
                s.Kullan(t + 0.2f, o, i % 2 == 0 ? "besli_ok" : "uclu_ok", e, false, 0.7f);
                s.Kullan(t + 0.3f, b, i == 1 ? "yildirim_carpmasi" : i == 2 ? "buz_mizragi" : "ates_topu", e, false, 0.9f);
                if (i % 2 == 1) s.Kullan(t + 0.1f, p, "kutsal_isik", e, false, 0.8f);
            }
            s.An(0.25f, () => { ElementFx.Sifa(a, 1.9f, false); ElementFx.Sifa(a2, 1.9f, false); p.PlaySkill("toplu_sifa"); });
            s.An(1.0f, () => e.PlayAttack()); s.An(2.9f, () => e.PlayAttack());
            s.Meteor(2.6f, 513, 841, 507.5f, 825.5f, 6f);
            s.An(-1.9f, () => ElementFx.Korlar(s.Kok, s.Y(512, 832, 3f), new Vector3(12, 4, 10), 140, 0.06f));
            s.Kam(0f, 504.5f, 824.0f, 1.2f, 512, 837, 3.5f, 52);
            s.Kam(2.3f, 510.2f, 822.2f, 1.7f, 512, 837, 3.3f, 52);
            s.Kam(4.6f, 517.8f, 823.2f, 1.3f, 512, 837, 3.4f, 52);
            s.Ses(0.9f, "kukreme", 0.7f);
        }, Kizil(230f, 24f, 1.35f)),

        new Cekim("son", 6, 3.4f, s =>
        {
            // Son vuruş ve çöken ejder; savaşçı önde, sırtı kameraya dönük.
            var e = s.Yaratik("kul_ejderi", 512, 842, 180);
            var a = s.Kisi(Sav, Insan, 511f, 830.5f, 0);
            s.Zaman(-1f, 0.8f);
            s.Git(a, -0.4f, 511f, 834.6f, 6f);
            s.Kullan(0.55f, a, "kahraman_vurusu", e);
            s.Meteor(0.5f, 513, 842, 505, 826, 6f);
            s.An(1.35f, () => { e.SetDead(true); s.SesSimdi("kukreme", 0.8f); });
            s.An(1.95f, () =>
            {
                ElementFx.Toz(s.Kok, e.GlobalPosition, 6f, new Color(0.4f, 0.33f, 0.3f), 70, 2f);
                s.SarsSimdi(0.4f, 0.9f); s.SesSimdi("patlama", 0.8f);
            });
            s.Zaman(1.1f, 0.5f);
            s.An(-1.9f, () => ElementFx.Korlar(s.Kok, s.Y(512, 834, 3f), new Vector3(9, 4, 8), 150, 0.06f));
            s.Kam(0f, 508.5f, 826.5f, 0.6f, 512, 838, 3.0f, 48);
            s.Kam(3.4f, 508f, 827.5f, 0.9f, 511.6f, 838, 2.2f, 44);
        }, Kizil(235f, 20f, 1.35f)),
    };
}
