#!/usr/bin/env python3
"""İçerik planı (kurgu belgesi 13. bölüm) için canavar, eşya, havuz ve bölge satırlarını üretir.

Aşama 1: Bölge 1-4 (seviye 1-33). Aşama 2: Kül Dağları (seviye 34-60, kurgu belgesi 14. bölüm).
Kullanım (server klasöründe):
    python3 scripts/icerik_uret.py

Betik data/*.yaml dosyalarının sonuna "# >>> icerik_uret" ile "# <<< icerik_uret" arasına
bir blok yazar. Blok zaten varsa yerinde yeniden üretir (bloğun içine elle yazılanlar silinir!).
Üretildikten sonra asıl kaynak YAML dosyalarıdır; adları ve sayıları orada değiştirebilirsin.
"""
import math
import os
import re
import sys

DATA = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "data")
BEGIN, END = "# >>> icerik_uret (otomatik üretildi, scripts/icerik_uret.py)", "# <<< icerik_uret"

# ---------------------------------------------------------------- formüller
def mon_stats(L):
    """Seviye L canavarının taban değerleri (kurgu belgesi 13.1)."""
    gold = 0.1 * L * L + 1.5 * L + 3
    return dict(hp=round(2.5 * L * L + 10 * L + 40), saldiri=round(4.6 * L + 3), zirh=round(2.2 * L),
                xp=round(20 + 8 * L + 0.9 * L * L), gold=[max(1, math.floor(gold * .75)), math.ceil(gold * 1.25)])

ROLE = {  # elit ve bölge bekçisi çarpanları
    "normal": dict(hp=1, saldiri=1, zirh=1, xp=1, gold=1),
    # Gold: elit 5 kat, bekçi 20 kat (kurgu belgesi 13.7, Yavuz kararı 16.12.2026)
    "elit": dict(hp=4, saldiri=1.5, zirh=1.2, xp=4, gold=5),
    "bekci": dict(hp=6, saldiri=1.6, zirh=1.3, xp=6, gold=20),
}

# Dünya bosslarının Koruma Tılsımı şansı (kurgu belgesi 10.7, yüzde)
BOSS_TILSIM = 15

# Elit ve bölge bekçisi drop oranları (kurgu belgesi 13.7, yüzde).
ELIT_DROP = dict(nadir=3, kademe=10, parsomen=5, iksir=30)
BEKCI_DROP = dict(sonraki_kademe=25, tilsim=5, yuce=2)  # + kesin 1 nadir ve 1 parşömen

# Elit ve bekçi drop'unun kullandığı, canavarlar üretilirken eklenen havuzlar (kod → eşya listesi).
EXTRA_POOLS = {}


def level_scroll(L):
    """Seviyesine uygun Yükseltme Parşömeni (10.4'teki eşya sınıfları: 1-14 hafif, 15-44 orta, 45+ yüksek)."""
    return "hafif_parsomen" if L < 15 else "orta_parsomen" if L < 45 else "yuksek_parsomen"

TIERS = {15: ("sert", "Sertleştirilmiş", "#9aa0a8"), 20: ("gumus", "Gümüş", "#d0d4dc"),
         25: ("altin", "Altın Kakmalı", "#d4b04a"), 30: ("mithril", "Mithril", "#8fd0e0"),
         # Aşama 2 (Kül Dağları, kurgu belgesi 13.2 ve 14)
         35: ("obsidyen", "Obsidyen", "#6a5a7a"), 40: ("runlu", "Rünlü", "#6a8ae0"),
         45: ("ejderkemigi", "Ejderkemiği", "#e8dcc0"), 50: ("yildiz", "Yıldız Çeliği", "#b0c8ff"),
         55: ("kadim", "Kadim", "#c08a40"), 60: ("goksel", "Göksel", "#f0e890")}
SHOP_TIERS = {20, 30, 40}
# Zırh setleri (Yavuz kararı 21.12.2026: her seviyede yeni zırh aranmasın, statlar sabit, güç Demirci artısıyla büyür).
# Yalnız bu kademelerde zırh üretilir: kademe → (giyme seviyesi, stat ve fiyatın hesaplandığı tasarım seviyesi, dükkânda).
# Tasarım seviyesi, setin yerine geçtiği eski kademelerin o seviye aralığındaki ortalaması (Yavuz isteği 21.12.2026):
# Gümüş Sv1-24 ortalaması ~23 zırh, Altın Sv25-39 66, Mithril Sv40-60 ~106 (Savaşçı gövde).
# Kalkan kademelerin göçü: server/internal/gamedata/silah_gocu.go → ArmorMigration.
ARMOR_SETS = {20: (1, 11, True), 25: (25, 30, True), 30: (40, 48, False)}

# sınıf: (silah kodu, silah adı, silah çarpanı, zırh çarpanı, ana özellik,
#         [(tür, kod, ad, zırh katsayısı)])
CLASS_GEAR = {
    "savasci": ("kilic", "Kılıç", 1.0, 1.0, "guc", [
        ("zirh", "plaka_zirh", "Plaka Zırh", 2.2), ("kask", "migfer", "Miğfer", .8),
        ("eldiven", "plaka_eldiven", "Plaka Eldiven", .6), ("cizme", "plaka_cizme", "Plaka Çizme", .6)]),
    "cevik": ("hancer", "Hançer", .92, .75, "cev", [
        ("zirh", "deri_yelek", "Deri Yelek", 2.2), ("kask", "baslik", "Başlık", .8),
        ("eldiven", "deri_eldiven", "Deri Eldiven", .6), ("cizme", "deri_cizme", "Deri Çizme", .6)]),
    "buyucu": ("asa", "Asa", 1.0, .6, "zeka", [
        ("zirh", "cubbe", "Cübbe", 2.2), ("kask", "sapka", "Şapka", .8),
        ("eldiven", "kumas_eldiven", "Kumaş Eldiven", .6), ("cizme", "sandalet", "Sandalet", .6)]),
    "saglikci": ("topuz", "Topuz", .92, .8, "zeka", [
        ("zirh", "pullu_zirh", "Pullu Zırh", 2.2), ("kask", "pullu_kask", "Pullu Kask", .8),
        ("eldiven", "pullu_eldiven", "Pullu Eldiven", .6), ("cizme", "pullu_cizme", "Pullu Çizme", .6)]),
}
# zırh parçalarındaki ek özellik: (sınıf, tür) → (özellik, T'nin kaçta biri)
GEAR_BONUS = {("savasci", "kask"): ("day", 10), ("cevik", "zirh"): ("cev", 4), ("cevik", "eldiven"): ("cev", 10),
              ("buyucu", "zirh"): ("zeka", 3), ("buyucu", "kask"): ("zeka", 10),
              ("saglikci", "zirh"): ("zeka", 5), ("saglikci", "kask"): ("zeka", 10)}
PRICE = {"silah": 12, "zirh": 10, "kask": 5, "eldiven": 4, "cizme": 4, "yuzuk": 7, "kupe": 7, "kemer": 5, "kolye": 9}

GEMS = [("yakut", "Yakutlu", "guc", "#c0303a"), ("zumrut", "Zümrütlü", "cev", "#30a050"),
        ("safir", "Safirli", "zeka", "#3050c0"), ("kehribar", "Kehribarlı", "day", "#d08a20")]
METALS = {20: ("altin", "Altın", True), 30: ("platin", "Platin", False),
          40: ("mithril", "Mithril", False), 50: ("kadim", "Kadim", False), 60: ("goksel", "Göksel", False)}
# Takı dirençleri (kurgu belgesi 3.4 ve 13.3, Yavuz kararı 16.12.2026). Kademe sırası: Bakır(5), Gümüş(10),
# Altın(20), Platin(30), Mithril(40), Kadim(50), Göksel(60). Yüzük alev, küpe buz, kolye yıldırım (iki kat) direnci;
# kemer Kılıç ve Hançer Savunması (yüzde). Bakır ve Gümüş takılar esyalar.yaml'da elle yazılı.
RESIST_TIERS = [5, 10, 20, 30, 40, 50, 60]
RESIST = {"yuzuk": ("alev_direnci", [4, 8, 15, 22, 30, 38, 45]),
          "kupe": ("buz_direnci", [4, 8, 15, 22, 30, 38, 45]),
          "kolye": ("yildirim_direnci", [8, 16, 30, 44, 60, 76, 90])}
BELT_DEF = [2, 3, 5, 7, 9, 11, 13]


def acc_resist(tur, T):
    i = RESIST_TIERS.index(T)
    if tur == "kemer":
        return {"kilic_savunmasi": BELT_DEF[i], "hancer_savunmasi": BELT_DEF[i]}
    key, vals = RESIST[tur]
    return {key: vals[i]}


# Boss (unique) ve nadir takıların direnci (Yavuz kararı 16.12.2026): aynı seviyedeki kademe takısının
# ortalama değerinin çok az üstü (boss ×1,1), nadirlerde onun da biraz üstü (×1,2). Ara seviyeler doğrusal.
BOSS_RESIST, NADIR_RESIST = 1.1, 1.2


def acc_resist_at(tur, L, mul):
    """Seviye L'deki takının direnci: kademe tablosundan doğrusal ara değer × mul (kademe değerinden en az 1 fazla)."""
    if tur == "kemer":
        vals = BELT_DEF
    else:
        key, vals = RESIST[tur]
    xs = [0] + RESIST_TIERS
    ys = [0] + vals
    L = min(max(L, 0), xs[-1])
    for i in range(1, len(xs)):
        if L <= xs[i]:
            base = ys[i - 1] + (ys[i] - ys[i - 1]) * (L - xs[i - 1]) / (xs[i] - xs[i - 1])
            break
    v = max(round(base * mul), round(base) + 1)
    if tur == "kemer":
        return {"kilic_savunmasi": v, "hancer_savunmasi": v}
    return {key: v}


ACC = [("yuzuk", "Yüzük"), ("kupe", "Küpe"), ("kemer", "Kemer"), ("kolye", "Kolye")]


def weapon_atk(T, cls):
    return round(2.5 * T * CLASS_GEAR[cls][2])


def armor_val(T, cls, coef):
    return round(T * coef * CLASS_GEAR[cls][3])


def acc_stats(tur, T):
    return {"yuzuk": dict(saldiri=round(T / 5), stat=round(T / 7)),
            "kupe": dict(zirh=round(T / 10), stat=round(T / 7)),
            "kemer": dict(zirh=round(T / 6), stat=round(T / 10)),
            "kolye": dict(stat=round(T / 4))}[tur]


# ---------------------------------------------------------------- eşya satırları
# Elde görünen 3B silah modeli (client-godot/Silahlar/<model>.glb). Burada üretilen eşyalardan modeli olanlar;
# dosya yeniden üretilince model alanı kaybolmasın diye. Diğer eşyaların modeli esyalar.yaml'da elle yazılı.
SILAH_MODELI = {
    "mithril_hancer": "hancer_buz", "mithril_topuz": "topuz_buz", "celik_gurz": "topuz_buz", "runlu_kilic": "kilic_runlu",
    "cadi_asasi": "asa_yesil", "akrep_ignesi_hancer": "hancer_yesil", "usta_cekici_topuz": "cekic_safir",
    "efsane_akinci_silahi": "hancer_kor",
    # Yavuz'un Tripo yayları (20.12.2026) ve kalan 13 yay (Tripo, 22.12.2026); yeni yay eklenirse YAY_MODELI yer tutucu.
    "kahraman_akinci_yayi": "yay_titan", "efsane_akinci_yayi": "yay_dragonlord",
    "egitim_yayi": "yay_egitim", "avci_yayi": "yay_avci", "gumus_yay": "yay_gumus", "mithril_yay": "yay_mithril",
    "runlu_yay": "yay_runlu", "yildiz_yay": "yay_yildiz", "goksel_yay": "yay_goksel", "haydut_yayi": "yay_haydut",
    "gulyabani_yayi": "yay_gulyabani", "gece_yayi": "yay_gece", "akrep_yayi": "yay_akrep",
    "kara_cam_yayi": "yay_kara_cam", "cark_yayi": "yay_cark",
    "goksel_kilic": "kilic_pembe", "goksel_hancer": "hancer_pembe", "goksel_asa": "asa_pembe",
    "ork_kilici": "pala", "kara_cam_hanceri": "hancer_kizil", "alev_ozu_asasi": "asa_kizil",
    "kul_kesen_kilic": "kilic_kizil", "magma_topuzu": "topuz_kizil", "haydut_hanceri": "hancer_kukri", "sarmasik_asasi": "asa_ulu_agac",
    # Kalan 30 silah (Tripo silah sayfaları, 22.12.2026)
    "reis_kilici": "kilic_reis", "gumus_kilic": "kilic_gumus", "kertenkele_kilici": "kilic_kertenkele",
    "mithril_kilic": "kilic_mithril", "yildiz_kilic": "kilic_yildiz", "keskin_hancer": "hancer_keskin",
    "gulyabani_pencesi": "hancer_gulyabani", "gumus_hancer": "hancer_gumus", "runlu_hancer": "hancer_runlu",
    "yildiz_hancer": "hancer_yildiz", "gumus_asa": "asa_gumus", "mithril_asa": "asa_mithril",
    "ork_totem_asasi": "asa_totem", "runlu_asa": "asa_runlu", "yildiz_asa": "asa_yildiz",
    "ruh_atesi_asasi": "asa_ruh_atesi", "egitim_topuzu": "topuz_egitim", "kutsal_topuz": "topuz_kutsal",
    "yasayan_dal_topuz": "topuz_dal", "gumus_topuz": "topuz_gumus", "runlu_topuz": "topuz_runlu",
    "yildiz_topuz": "topuz_yildiz", "goksel_topuz": "topuz_goksel", "kor_isigi_topuzu": "topuz_kor_isigi",
    "tunc_gurz": "gurz_tunc", "demir_gurz": "gurz_demir", "trol_sefi_topuzu": "gurz_trol",
    "runlu_gurz": "gurz_runlu", "yildiz_gurz": "gurz_yildiz", "goksel_gurz": "gurz_goksel",
    # Kutu, boss ve Şans Çarkı unique silahları (Tripo silah sayfaları, 22.12.2026)
    "safir_kilic": "kilic_safir", "yakut_ejder_kilici": "kilic_yakut", "gul_dikeni_kilici": "kilic_gul",
    "bordo_firtina_kilici": "kilic_firtina", "cark_kilici": "kilic_cark", "zumrut_dis_hancer": "hancer_zumrut",
    "gece_gulu_hanceri": "hancer_gece_gulu", "buz_kesen_hancer": "hancer_buz_kesen", "kan_pencesi_hancer": "hancer_kan",
    "gul_kristali_asasi": "asa_gul", "buzul_asasi": "asa_buzul", "alev_asasi": "asa_alev",
    "zumrut_yildiz_asasi": "asa_zumrut", "cark_asasi": "asa_cark", "yaprak_topuzu": "topuz_yaprak",
    "gul_isigi_topuzu": "topuz_gul", "gok_topuzu": "topuz_gok", "bordo_kutsal_topuz": "topuz_bordo",
    "cark_topuzu": "topuz_cark", "cark_gurzu": "gurz_cark", "cark_hanceri": "hancer_cark",
}


# Silah adları ve stat şartı (Yavuz kararı 18.12.2026, "Silah isimleri ve stat şartı" belgesi): kod → (ad, stat, değer).
# Kodlar değişmez; ad ve stat_sarti buradan yazılır. Normal silahlar her 10 seviyede bir (1, 10, 20, ..., 60).
SILAH_ADLARI = {
    "egitim_asasi": ("Oakwand", "zeka", 0),
    "egitim_hanceri": ("Stinger", "cev", 0),
    "egitim_topuzu": ("Cudgel", "zeka", 0),
    "egitim_kilici": ("Shortblade", "guc", 0),
    "kristal_asa": ("Viperon", "zeka", 45),
    "keskin_hancer": ("Krisk", "cev", 45),
    "kutsal_topuz": ("Tusk", "zeka", 45),
    "suvari_kilici": ("Gladrix", "guc", 45),
    "gumus_asa": ("Starcaller", "zeka", 80),
    "gumus_hancer": ("Jamdar", "cev", 80),
    "gumus_topuz": ("Lobran", "zeka", 80),
    "gumus_kilic": ("Falcora", "guc", 80),
    "mithril_asa": ("Lycanis", "zeka", 115),
    "mithril_hancer": ("Shardon", "cev", 115),
    "mithril_topuz": ("Smiter", "zeka", 115),
    "mithril_kilic": ("Rapcore", "guc", 115),
    "runlu_asa": ("Salamar", "zeka", 150),
    "runlu_hancer": ("Cleavor", "cev", 150),
    "runlu_topuz": ("Totarion", "zeka", 150),
    "runlu_kilic": ("Glaivex", "guc", 150),
    "yildiz_asa": ("Elixion", "zeka", 185),
    "yildiz_hancer": ("Miraje", "cev", 185),
    "yildiz_topuz": ("Ironpact", "zeka", 185),
    "yildiz_kilic": ("Stormrend", "guc", 185),
    "goksel_asa": ("Hysteron", "zeka", 200),
    "goksel_hancer": ("Darkvein", "cev", 200),
    "goksel_topuz": ("Hellcrush", "zeka", 200),
    "goksel_kilic": ("Imperax", "guc", 200),
    "haydut_hanceri": ("Cutthroat", "cev", 30),
    "gulyabani_pencesi": ("Ghoulfang", "cev", 45),
    "reis_kilici": ("Outrider", "guc", 45),
    "sarmasik_asasi": ("Vinecaller", "zeka", 50),
    "yasayan_dal_topuz": ("Barkmaul", "zeka", 60),
    "karabasan_asasi": ("Fiendrod", "zeka", 75),
    "gece_hancerleri": ("Nightfangs", "cev", 75),
    "kertenkele_kilici": ("Scalebiter", "guc", 85),
    "cadi_asasi": ("Hexwand", "zeka", 90),
    "trol_sefi_topuzu": ("Grimmaul", "guc", 100),  # Güç topuzu (Atak Sağlıkçısı), 18.12.2026
    "akrep_ignesi_hancer": ("Scorpex", "cev", 105),
    "ork_kilici": ("Gorehew", "guc", 110),
    "ork_totem_asasi": ("Totemfire", "zeka", 120),
    "usta_cekici_topuz": ("Forgemaul", "guc", 145),  # Güç topuzu (Atak Sağlıkçısı), 18.12.2026
    "kara_cam_hanceri": ("Obsidra", "cev", 160),
    "alev_ozu_asasi": ("Emberheart", "zeka", 170),
    "kul_kesen_kilic": ("Ashreaver", "guc", 200),
    "magma_topuzu": ("Magmor", "zeka", 200),
    "ruh_atesi_asasi": ("Soulpyre", "zeka", 200),
    "kor_isigi_topuzu": ("Cinderlight", "zeka", 200),
    "gul_kristali_asasi": ("Rose Crystal", "zeka", 65),
    "zumrut_dis_hancer": ("Emerald Fang", "cev", 65),
    "yaprak_topuzu": ("Verdant", "zeka", 65),
    "safir_kilic": ("Sapphire Edge", "guc", 65),
    "buzul_asasi": ("Glacius", "zeka", 80),
    "gece_gulu_hanceri": ("Nightrose", "cev", 80),
    "gul_isigi_topuzu": ("Roselight", "zeka", 80),
    "yakut_ejder_kilici": ("Ruby Drake", "guc", 80),
    "tepegoz_baltasi": ("Gigaxe", "guc", 90),
    "kam_asasi": ("Valor Staff", "zeka", 100),
    "alev_asasi": ("Flamecaller", "zeka", 100),
    "akinci_hanceri": ("Valor Fang", "cev", 100),
    "buz_kesen_hancer": ("Frostbite", "cev", 100),
    "otaci_topuzu": ("Valor Scepter", "zeka", 100),
    "gok_topuzu": ("Skyhammer", "zeka", 100),
    "alp_kilici": ("Valor Blade", "guc", 100),
    "gul_dikeni_kilici": ("Rosethorn", "guc", 100),
    "zumrut_yildiz_asasi": ("Emerald Star", "zeka", 115),
    "kan_pencesi_hancer": ("Bloodclaw", "cev", 115),
    "bordo_kutsal_topuz": ("Crimson Saint", "zeka", 115),
    "bordo_firtina_kilici": ("Crimson Storm", "guc", 115),
    "kahraman_kam_silahi": ("Titan Staff", "zeka", 170),
    "kahraman_akinci_silahi": ("Titan Fang", "cev", 170),
    "kahraman_otaci_silahi": ("Titan Scepter", "zeka", 170),
    "kahraman_alp_silahi": ("Titan Blade", "guc", 170),
    "efsane_kam_silahi": ("Dragonlord Staff", "zeka", 200),
    "efsane_akinci_silahi": ("Dragonlord Fang", "cev", 200),
    "efsane_otaci_silahi": ("Dragonlord Scepter", "zeka", 200),
    "efsane_alp_silahi": ("Dragonlord Blade", "guc", 200),
    # Çevik'in Okçu yolu (4. aşama, Yavuz onayı 18.12.2026): yaylar. 1. ve 10. kademe (Twigbow, Huntbow) esyalar.yaml'da elle.
    "gumus_yay": ("Ashbow", "cev", 80),
    "mithril_yay": ("Hawkstring", "cev", 115),
    "runlu_yay": ("Galebow", "cev", 150),
    "yildiz_yay": ("Starshot", "cev", 185),
    "goksel_yay": ("Skypiercer", "cev", 200),
    # Okçu'nun nadir ve unique yayları (Yavuz isteği 18.12.2026): şart hançerinkiyle aynı. Gravestring, Duskwing ve
    # Valor Bow esyalar.yaml'da elle (hançerlerinin yanında).
    "haydut_yayi": ("Thornshot", "cev", 30),
    "akrep_yayi": ("Venomarc", "cev", 105),
    "kara_cam_yayi": ("Obsidarc", "cev", 160),
    "kahraman_akinci_yayi": ("Titan Bow", "cev", 170),
    "efsane_akinci_yayi": ("Dragonlord Bow", "cev", 200),
    # Atak Sağlıkçısı Güç topuzları (Yavuz kararı 18.12.2026): saldırı aynı kademedeki Zekâ topuzununki. 10. kademe
    # (Bruxor) esyalar.yaml'da elle (Tusk'un yanında).
    "tunc_gurz": ("Bruxor", "guc", 45),
    "demir_gurz": ("Crushel", "guc", 80),
    "celik_gurz": ("Vorhamm", "guc", 115),
    "runlu_gurz": ("Thundrax", "guc", 150),
    "yildiz_gurz": ("Ragnor", "guc", 185),
    "goksel_gurz": ("Doomcrest", "guc", 200),
}
# Yay: aynı kademedeki hançerin saldırısı × YAY_SALDIRI (yay daha yavaş vurur, genel.yaml → yay.saldiri_araligi 1,6 sn;
# saniyedeki hasar hançerin ~%89'u, uzaktan vurmanın bedeli). Model gelene kadar yer tutucu yay.
YAY_SALDIRI = 1.1
YAY_MODELI = "yay_yer_tutucu"
# Güç topuzu kodu (kademe → kod). Havuzlarda aynı kademenin Zekâ topuzuyla ağırlığı paylaşır (10 → 5 + 5), böylece
# havuz toplamı ve başka eşyaların düşme şansı değişmez (Yavuz kararı 18.12.2026).
GUC_TOPUZ = {20: "demir_gurz", 30: "celik_gurz", 40: "runlu_gurz", 50: "yildiz_gurz", 60: "goksel_gurz"}
GUC_TOPUZ_YORUM = "Atak Sağlıkçısı Güç topuzu, Yavuz kararı 18.12.2026"
# Nadir ve unique hançerin Okçu yayı (Yavuz isteği 18.12.2026): hançer kodu → (yay kodu, yay adı). Yay hançerin bir kopyası
# (şart, ek stat, fiyat, nadirlik aynı), saldırısı × YAY_SALDIRI. Hançerle aynı kaynaktan düşer, hançerin payı ikiye
# bölünür: canavarda şans S → S/2 + S/2, havuzda ağırlık 10 → 5 + 5 (toplam ve başka eşyaların şansı değişmez).
# Gravestring (Hortlak), Duskwing (İblis) ve Valor Bow (unique_k3) elle yazılı bölümlerde; Kertenkele Savaşçısı'nın
# Nightfangs düşmesi EXTRA_DROPS'tan buradan bölünür.
HANCER_YAYI = {
    "haydut_hanceri": ("haydut_yayi", "Thornshot"),
    "gece_hancerleri": ("gece_yayi", "Duskwing"),
    "akrep_ignesi_hancer": ("akrep_yayi", "Venomarc"),
    "kara_cam_hanceri": ("kara_cam_yayi", "Obsidarc"),
    "kahraman_akinci_silahi": ("kahraman_akinci_yayi", "Titan Bow"),
    "efsane_akinci_silahi": ("efsane_akinci_yayi", "Dragonlord Bow"),
}


def hancer_yayi(h):
    """Hançer eşyasının Okçu yayı (aynı satırın kopyası; kod, ad, silah türü, saldırı ve model değişir)."""
    y, ad = HANCER_YAYI[h["kod"]]
    return dict(h, kod=y, ad=ad, silah_turu="yay", saldiri=round(h["saldiri"] * YAY_SALDIRI), model=YAY_MODELI)


def yayli(drops):
    """[(kod, şans)] düşme listesinde hançerin şansını yayıyla ikiye böler."""
    out = []
    for k, sans in drops:
        if k in HANCER_YAYI:
            out += [(k, sans / 2), (HANCER_YAYI[k][0], sans / 2)]
        else:
            out.append((k, sans))
    return out


# Havuzdaki ağırlığı 10 olmayan eşyalar (kod → ağırlık). Zekâ topuzları ile Güç topuzları yarı yarıya; nadir/unique hançer
# ile yayı yarı yarıya.
HAVUZ_AGIRLIGI = {k: 5 for k in GUC_TOPUZ.values()} | {f"{TIERS[T][0]}_topuz": 5 for T in GUC_TOPUZ} | \
                 {k: 5 for k in HANCER_YAYI} | {y: 5 for y, _ in HANCER_YAYI.values()}


def agirlik(kod):
    return HAVUZ_AGIRLIGI.get(kod, 10)
# Silahı kaldırılan kademeler: bu kademelerde silah üretilmez, havuzlarına bir üst kademenin silahı girer
# (kalkan silahların kayıtları sunucuda bir alt kademeye göç eder: gamedata.WeaponMigration).
SILAHSIZ_KADEMELER = {15, 25, 35, 45, 55}


def yitem(d):
    if d.get("tur") == "silah" and d.get("kod") in SILAH_ADLARI:
        ad, st, v = SILAH_ADLARI[d["kod"]]
        d = dict(d, ad=ad, stat_sarti=f"{{ {st}: {v} }}")
    order = ["kod", "ad", "tur", "siniflar", "stat_sarti", "silah_turu", "seviye", "saldiri", "zirh", "guc", "cev", "zeka", "day",
             "alev_direnci", "buz_direnci", "yildirim_direnci", "kilic_savunmasi", "hancer_savunmasi", "fiyat",
             "dukkanda", "nadir", "unique", "model", "renk", "aciklama"]
    if d.get("kod") in SILAH_MODELI:
        d = dict(d, model=SILAH_MODELI[d["kod"]])
    parts = []
    for k in order:
        if k not in d or d[k] in (None, 0, False, [], ""):
            continue
        v = d[k]
        if k == "siniflar":
            v = "[" + ", ".join(v) + "]"
        elif k in ("renk",):
            v = '"' + v + '"'
        elif k == "aciklama":
            v = '"' + v + '"'
        elif v is True:
            v = "true"
        parts.append(f"{k}: {v}")
    line = "  - { " + ", ".join(parts) + " }"
    return line + (f"  # {d['yorum']}" if d.get("yorum") else "")


def tier_items():
    """Normal (beyaz) kademe eşyaları: tier → [eşya]."""
    out = {}
    for T, (mk, mad, renk) in TIERS.items():
        lst = []
        for cls, (wk, wad, _, _, main, parts) in CLASS_GEAR.items():
            if T in SILAHSIZ_KADEMELER:
                # Bu kademede silah yok: havuzda bir üst kademenin silahı düşer (yalnız havuza girer, eşya üretilmez).
                lst.append(dict(kod=f"{TIERS[T + 5][0]}_{wk}", yalniz_havuz=True))
                if cls == "cevik":
                    lst.append(dict(kod=f"{TIERS[T + 5][0]}_yay", yalniz_havuz=True))
                if cls == "saglikci":
                    lst.append(dict(kod=GUC_TOPUZ[T + 5], yalniz_havuz=True))
            else:
                lst.append(dict(kod=f"{mk}_{wk}", ad=f"{mad} {wad}", tur="silah", siniflar=[cls], seviye=T,
                                saldiri=weapon_atk(T, cls), fiyat=PRICE["silah"] * T * T, dukkanda=T in SHOP_TIERS,
                                renk=renk))
                if cls == "cevik":
                    lst.append(dict(kod=f"{mk}_yay", ad=f"{mad} Yay", tur="silah", siniflar=[cls], silah_turu="yay",
                                    seviye=T, saldiri=round(weapon_atk(T, cls) * YAY_SALDIRI),
                                    fiyat=PRICE["silah"] * T * T, dukkanda=T in SHOP_TIERS, model=YAY_MODELI,
                                    renk=renk))
                if cls == "saglikci":
                    lst.append(dict(kod=GUC_TOPUZ[T], ad=f"{mad} Gürz", tur="silah", siniflar=[cls], seviye=T,
                                    saldiri=weapon_atk(T, cls), fiyat=PRICE["silah"] * T * T, dukkanda=T in SHOP_TIERS,
                                    renk=renk, yorum=GUC_TOPUZ_YORUM))
            for tur, pk, pad, coef in parts:
                if T not in ARMOR_SETS:
                    continue
                lv, D, shop = ARMOR_SETS[T]
                it = dict(kod=f"{mk}_{pk}", ad=f"{mad} {pad}", tur=tur, siniflar=[cls], seviye=lv,
                          zirh=armor_val(D, cls, coef), fiyat=PRICE[tur] * D * D, dukkanda=shop, renk=renk)
                b = GEAR_BONUS.get((cls, tur))
                if b:
                    it[b[0]] = max(1, round(D / b[1]))
                lst.append(it)
        out[T] = lst
    return out


def acc_items():
    out = {}
    for T, (mk, mad, shop) in METALS.items():
        lst = []
        for tur, tad in ACC:
            for gk, gad, stat, renk in GEMS:
                s = acc_stats(tur, T)
                it = dict(kod=f"{gk}_{mk}_{tur}", ad=f"{gad} {mad} {tad}", tur=tur, seviye=T,
                          saldiri=s.get("saldiri", 0), zirh=s.get("zirh", 0), fiyat=PRICE[tur] * T * T,
                          dukkanda=shop, renk=renk)
                it[stat] = s["stat"]
                it.update(acc_resist(tur, T))
                lst.append(it)
        out[T] = lst
    return out


def rare_item(kod, ad, tur, siniflar, L, stats, monster_ad):
    """Nadir eşya: aynı seviyedeki normal eşyadan ~%15 güçlü ve ek özellik puanlı."""
    it = dict(kod=kod, ad=ad, tur=tur, siniflar=siniflar, seviye=L, fiyat=max(200, 25 * L * L), nadir=True,
              aciklama=f"{monster_ad} düşürür.")
    cls = siniflar[0] if siniflar else "savasci"
    if tur == "silah":
        it["saldiri"] = round(2.5 * max(L, 2) * CLASS_GEAR[cls][2] * 1.15)
    elif tur in ("zirh", "kask", "eldiven", "cizme"):
        coef = {"zirh": 2.2, "kask": .8, "eldiven": .6, "cizme": .6}[tur]
        mul = CLASS_GEAR[cls][3] if len(siniflar) == 1 else .8
        it["zirh"] = max(1, round(L * coef * mul * 1.15))
    else:
        s = acc_stats(tur, max(L, 5))
        it["saldiri"] = round(s.get("saldiri", 0) * 1.15)
        it["zirh"] = round(s.get("zirh", 0) * 1.15)
        it.update(acc_resist_at(tur, L, NADIR_RESIST))
    bonus = max(1, round(L / 5) + 1)
    for st in stats:
        it[st] = bonus if len(stats) == 1 else max(1, round(bonus * .7))
    it["renk"] = "#4a7ad0"
    return it


# ---------------------------------------------------------------- canavarlar
# (kod, ad, seviye "a-b", rol, saldırgan, görüş, hız, saldırı aralığı, menzil, görünüm, renk, boyut,
#  nadir eşyaları [(kod, ad, tür, sınıflar, [özellikler])])
ZONES = [
    ("cayirlar", [
        ("cayir_tavsani", "Çayır Tavşanı", "1-2", "normal", False, 0, 4.5, 2.0, 1.5, "domuz", "#b8a07a", .5,
         [("tavsan_kurku_cizme", "Tavşan Kürkü Çizme", "cizme", [], ["cev"])]),
        ("sinsi_tilki", "Sinsi Tilki", "2-4", "normal", True, 6, 5, 1.8, 2, "kurt", "#c8641e", .7,
         [("tilki_kurku_baslik", "Tilki Kürkü Başlık", "kask", [], ["cev"])]),
        ("haydut_ciragi", "Haydut Çırağı", "5-7", "normal", True, 8, 4.5, 1.8, 2.5, "insansi", "#6b5a40", 1.0,
         [("haydut_hanceri", "Cutthroat", "silah", ["cevik"], ["cev"])]),
        ("boz_ayi", "Boz Ayı", "8-9", "normal", False, 0, 4, 2.2, 2.5, "domuz", "#6b4a2b", 1.3,
         [("ayi_pencesi_eldiven", "Ayı Pençesi Eldiven", "eldiven", [], ["guc"])]),
        ("suru_lideri_kurt", "Sürü Lideri Kurt", "9", "elit", True, 10, 5.5, 1.8, 2.5, "kurt", "#4a4a4a", 1.3,
         [("suru_lideri_postu", "Sürü Lideri Postu", "zirh", ["savasci", "cevik"], ["day"]),
          ("kurt_disi_kolye", "Kurt Dişi Kolye", "kolye", [], ["guc", "cev"])]),
        ("haydut_reisi", "Haydut Reisi", "10", "bekci", True, 10, 4.5, 2.0, 2.5, "insansi", "#8b2e2e", 1.4,
         [("reis_kilici", "Outrider", "silah", ["savasci"], ["guc"]),
          ("reis_kemeri", "Reis Kemeri", "kemer", [], ["day"])]),
    ]),
    ("orman", [
        ("orman_goblini", "Orman Goblini", "9-11", "normal", True, 8, 4.5, 1.8, 2, "insansi", "#5a8a3a", .8,
         [("goblin_disi_kupe", "Goblin Dişi Küpe", "kupe", [], ["cev"])]),
        ("zehirli_sarmasik", "Zehirli Sarmaşık", "11-13", "normal", True, 5, 1, 2.0, 3.5, "bitki", "#3f7a2a", 1.1,
         [("sarmasik_asasi", "Vinecaller", "silah", ["buyucu"], ["zeka"])]),
        ("goblin_okcusu", "Goblin Okçusu", "12-14", "normal", True, 12, 4.5, 2.2, 10, "insansi", "#4f7a35", .85,
         [("okcu_eldiveni", "Okçu Eldiveni", "eldiven", [], ["cev"])]),
        ("kara_ayi", "Kara Ayı", "13-15", "normal", True, 8, 4.5, 2.2, 2.5, "domuz", "#2a2420", 1.4,
         [("kara_ayi_postu", "Kara Ayı Postu", "zirh", ["savasci"], ["day"])]),
        ("agac_ruhu", "Ağaç Ruhu", "14-16", "normal", False, 0, 3.5, 2.4, 3, "dev", "#6b8f4a", 1.3,
         [("yasayan_dal_topuz", "Barkmaul", "silah", ["saglikci"], ["zeka"])]),
        ("dev_esekarisi", "Dev Eşekarısı", "15-17", "normal", True, 10, 6, 1.5, 2, "bocek", "#d8b020", .8,
         [("ari_ignesi_yuzuk", "Arı İğnesi Yüzük", "yuzuk", [], ["cev"])]),
        ("goblin_samani", "Goblin Şamanı", "16-17", "normal", True, 12, 4.5, 2.4, 10, "insansi", "#6a4a8a", .85,
         [("saman_basligi", "Şaman Başlığı", "kask", ["buyucu", "saglikci"], ["zeka"])]),
        ("yasli_agac_ruhu", "Yaşlı Ağaç Ruhu", "17", "elit", True, 8, 3.5, 2.4, 3.5, "dev", "#4a6a32", 1.8,
         [("agac_kabugu_zirh", "Ağaç Kabuğu Zırh", "zirh", ["saglikci"], ["zeka"]),
          ("yosun_kolye", "Yosun Kolye", "kolye", [], ["zeka", "day"])]),
        ("goblin_krali", "Goblin Kralı", "18", "bekci", True, 10, 4.5, 2.0, 2.5, "insansi", "#7a9a2a", 1.3,
         [("goblin_krali_taci", "Goblin Kralı Tacı", "kask", [], ["guc", "cev"]),
          ("kral_muhru_yuzuk", "Kral Mührü Yüzük", "yuzuk", [], ["guc"])]),
    ]),
    ("bataklik", [
        ("bataklik_kurbagasi", "Bataklık Kurbağası", "17-19", "normal", False, 0, 4, 2.0, 2.5, "domuz", "#4a7a3a", .7,
         [("kurbaga_derisi_cizme", "Kurbağa Derisi Çizme", "cizme", [], ["cev"])]),
        ("suluk_yigini", "Sülük Yığını", "18-20", "normal", True, 6, 3, 2.0, 2, "yilan", "#4a2a2a", 1.0,
         [("kan_emici_yuzuk", "Kan Emici Yüzük", "yuzuk", [], ["day"])]),
        ("kertenkele_adam", "Kertenkele Adam", "19-21", "normal", True, 9, 5, 1.8, 2.5, "insansi", "#5a7a4a", 1.0,
         [("kertenkele_pulu_eldiven", "Kertenkele Pulu Eldiven", "eldiven", [], ["day"])]),
        ("curuk_zombi", "Çürük Zombi", "20-22", "normal", True, 7, 3, 2.4, 2.5, "insansi", "#6a7a5a", 1.0,
         [("zombi_bezi_cubbe", "Zombi Bezi Cübbe", "zirh", ["buyucu"], ["zeka"])]),
        ("kertenkele_savascisi", "Kertenkele Savaşçısı", "21-23", "normal", True, 10, 5, 1.8, 2.5, "insansi", "#3a6a3a", 1.1,
         [("kertenkele_kilici", "Scalebiter", "silah", ["savasci"], ["guc"])]),
        ("bataklik_cadisi", "Bataklık Cadısı", "22-24", "normal", True, 12, 4.5, 2.4, 10, "insansi", "#5a3a6a", 1.0,
         [("cadi_asasi", "Hexwand", "silah", ["buyucu"], ["zeka"])]),
        ("su_yilani", "Su Yılanı", "23-25", "normal", True, 9, 5, 1.8, 3, "yilan", "#2a5a6a", 1.2,
         [("yilan_derisi_yelek", "Yılan Derisi Yelek", "zirh", ["cevik"], ["cev"])]),
        ("bataklik_trolu", "Bataklık Trolü", "24-25", "normal", False, 0, 4, 2.4, 3, "dev", "#5a6a4a", 1.5,
         [("trol_derisi_kemer", "Trol Derisi Kemer", "kemer", [], ["day"])]),
        ("trol_sefi", "Trol Şefi", "25", "elit", True, 10, 4, 2.4, 3.5, "dev", "#4a5a3a", 1.9,
         [("trol_sefi_topuzu", "Grimmaul", "silah", ["saglikci", "savasci"], ["guc"]),
          ("trol_disi_kolye", "Trol Dişi Kolye", "kolye", [], ["guc", "day"])]),
        ("sis_cadisi", "Sis Cadısı", "26", "bekci", True, 12, 4.5, 2.2, 10, "insansi", "#8a8aa0", 1.3,
         [("sis_cubbesi", "Sis Cübbesi", "zirh", ["saglikci"], ["zeka"]),
          ("sis_kupesi", "Sis Küpesi", "kupe", [], ["zeka"])]),
    ]),
    ("kanyon", [
        ("kanyon_akbabasi", "Kanyon Akbabası", "25-27", "normal", True, 12, 6, 1.8, 2.5, "kus", "#6a4a3a", 1.0,
         [("akbaba_tuyu_baslik", "Akbaba Tüyü Başlık", "kask", ["cevik"], ["cev"])]),
        ("kum_akrebi", "Kum Akrebi", "27-29", "normal", True, 8, 5, 1.8, 2.5, "bocek", "#c08a4a", 1.0,
         [("akrep_ignesi_hancer", "Scorpex", "silah", ["cevik"], ["cev"])]),
        ("ork_savascisi", "Ork Savaşçısı", "28-30", "normal", True, 10, 5, 2.0, 2.5, "insansi", "#6a8a4a", 1.2,
         [("ork_kilici", "Gorehew", "silah", ["savasci"], ["guc"])]),
        ("ork_okcusu", "Ork Okçusu", "29-31", "normal", True, 13, 5, 2.2, 11, "insansi", "#6a7a4a", 1.1,
         [("ork_deri_eldiven", "Ork Deri Eldiven", "eldiven", [], ["cev"])]),
        ("kum_solucani", "Kum Solucanı", "30-32", "normal", False, 0, 4, 2.4, 3.5, "yilan", "#b08a5a", 1.6,
         [("solucan_derisi_cizme", "Solucan Derisi Çizme", "cizme", [], ["day"])]),
        ("ork_buyucusu", "Ork Büyücüsü", "31-33", "normal", True, 13, 4.5, 2.4, 11, "insansi", "#7a4a6a", 1.1,
         [("ork_totem_asasi", "Totemfire", "silah", ["buyucu"], ["zeka"])]),
        ("harpi", "Harpi", "32-33", "normal", True, 12, 6, 1.6, 2.5, "kus", "#8a5a7a", 1.1,
         [("harpi_tuyu_kolye", "Harpi Tüyü Kolye", "kolye", [], ["cev", "zeka"])]),
        ("dev_akrep", "Dev Akrep", "33", "elit", True, 10, 5, 2.0, 3.5, "bocek", "#a0602a", 1.8,
         [("akrep_kabugu_zirh", "Akrep Kabuğu Zırh", "zirh", ["savasci"], ["day"]),
          ("zehir_yuzugu", "Zehir Yüzüğü", "yuzuk", [], ["cev"])]),
        ("ork_savas_beyi", "Ork Savaş Beyi", "34", "bekci", True, 12, 5, 2.0, 3, "insansi", "#4a6a2a", 1.5,
         [("savas_beyi_migferi", "Savaş Beyi Miğferi", "kask", ["savasci"], ["guc"]),
          ("savas_beyi_kemeri", "Savaş Beyi Kemeri", "kemer", [], ["guc", "day"])]),
    ]),
]

# ---------------------------------------------------------------- Aşama 2: Kül Dağları (34-60)
# Kurgu belgesi 14. bölüm. Tek harita, güneyden kuzeye dört kuşak; her kuşağın sonunda elit ve bölge bekçisi.
KUL = ("kul", [
    # 1. kuşak: Kül Etekleri (34-41)
    ("kul_kurdu", "Kül Kurdu", "34-36", "normal", True, 10, 5.5, 1.8, 2.5, "kurt", "#5a5550", 1.0,
     [("kul_postu_cizme", "Kül Postu Çizme", "cizme", [], ["cev"])]),
    ("ates_semenderi", "Ateş Semenderi", "35-37", "normal", True, 8, 4.5, 2.0, 3, "yilan", "#d0501a", 1.2,
     [("semender_derisi_eldiven", "Semender Derisi Eldiven", "eldiven", [], ["day"])]),
    ("kukurt_bocegi", "Kükürt Böceği", "36-38", "normal", True, 8, 5, 1.8, 2.5, "bocek", "#c8b830", 1.0,
     [("kukurt_yuzugu", "Kükürt Yüzüğü", "yuzuk", [], ["zeka"])]),
    ("komur_golemi", "Kömür Golemi", "37-39", "normal", False, 0, 3.5, 2.4, 3, "dev", "#2a2826", 1.5,
     [("komur_tasi_kemer", "Kömür Taşı Kemer", "kemer", [], ["day"])]),
    ("kul_yarasasi", "Kül Yarasası", "38-40", "normal", True, 12, 6.5, 1.6, 2.5, "kus", "#3a3236", 0.9,
     [("gece_kanadi_kupe", "Gece Kanadı Küpe", "kupe", [], ["cev"])]),
    ("ocak_hortlagi", "Ocak Hortlağı", "39-41", "normal", True, 10, 4.5, 2.0, 2.5, "insansi", "#8a6a50", 1.1,
     [("usta_cekici_topuz", "Forgemaul", "silah", ["saglikci", "savasci"], ["guc"])]),
    ("yasli_semender", "Yaşlı Semender", "41", "elit", True, 10, 4.5, 2.0, 3.5, "yilan", "#e06a20", 1.9,
     [("semender_pulu_zirh", "Semender Pulu Zırh", "zirh", ["savasci"], ["day"]),
      ("kor_tasi_kolye", "Kor Taşı Kolye", "kolye", [], ["guc", "zeka"])]),
    ("lanetli_ustabasi", "Lanetli Ustabaşı", "42", "bekci", True, 12, 4.5, 2.0, 3, "insansi", "#a04a20", 1.5,
     [("ustabasi_migferi", "Ustabaşı Miğferi", "kask", ["savasci"], ["guc"]),
      ("ocak_muhru_yuzuk", "Ocak Mührü Yüzük", "yuzuk", [], ["guc", "day"])]),
    # 2. kuşak: Kara Cam Sırtları (42-49)
    ("lav_golemi", "Lav Golemi", "42-44", "normal", False, 0, 3.5, 2.4, 3, "dev", "#c04010", 1.6,
     [("magma_kabugu_zirh", "Magma Kabuğu Zırh", "zirh", ["saglikci"], ["zeka"])]),
    ("kara_cam_akrebi", "Kara Cam Akrebi", "43-45", "normal", True, 8, 5, 1.8, 2.5, "bocek", "#1a1420", 1.1,
     [("kara_cam_hanceri", "Obsidra", "silah", ["cevik"], ["cev"])]),
    ("cehennem_tazisi", "Cehennem Tazısı", "44-46", "normal", True, 12, 6, 1.7, 2.5, "kurt", "#6a1a10", 1.1,
     [("tazi_disi_kupe", "Tazı Dişi Küpe", "kupe", [], ["guc"])]),
    ("ates_elementali", "Ateş Elementali", "45-47", "normal", True, 10, 4.5, 2.2, 8, "elemental", "#ff7a20", 1.2,
     [("alev_ozu_asasi", "Emberheart", "silah", ["buyucu"], ["zeka"])]),
    ("kul_cadisi", "Kül Cadısı", "46-48", "normal", True, 13, 4.5, 2.4, 11, "insansi", "#5a4a5a", 1.0,
     [("kul_cadisi_sapkasi", "Kül Cadısı Şapkası", "kask", ["buyucu", "saglikci"], ["zeka"])]),
    ("magma_solucani", "Magma Solucanı", "47-49", "normal", False, 0, 4, 2.4, 3.5, "yilan", "#e0501a", 1.7,
     [("magma_derisi_cizme", "Magma Derisi Çizme", "cizme", [], ["day"])]),
    ("kara_cam_muhafiz", "Kara Cam Muhafız", "49", "elit", True, 10, 4, 2.4, 3.5, "dev", "#2a2030", 2.0,
     [("kara_cam_yelek", "Kara Cam Yelek", "zirh", ["cevik"], ["cev"]),
      ("lav_damlasi_kolye", "Lav Damlası Kolye", "kolye", [], ["day", "zeka"])]),
    ("kor_lordu", "Kor Lordu", "50", "bekci", True, 12, 4.5, 2.2, 9, "elemental", "#ff4a10", 1.6,
     [("kor_taci", "Kor Tacı", "kask", ["buyucu"], ["zeka"]),
      ("kor_kemeri", "Kor Kemeri", "kemer", [], ["guc", "cev"])]),
    # 3. kuşak: İblis Kapısı (50-55). İblis (karabasan) elle yazılı kısımda, buraya sırasıyla eklenir.
    ("iblis_okcusu", "İblis Okçusu", "51-53", "normal", True, 14, 5, 2.2, 11, "insansi", "#4a1020", 1.1,
     [("alev_oku_eldiveni", "Alev Oku Eldiveni", "eldiven", [], ["cev"])]),
    ("alev_cini", "Alev Cini", "52-54", "normal", True, 12, 5.5, 2.0, 8, "elemental", "#ffb020", 1.1,
     [("cin_atesi_yuzugu", "Cin Ateşi Yüzüğü", "yuzuk", [], ["zeka"])]),
    ("kanatli_iblis", "Kanatlı İblis", "53-55", "normal", True, 13, 6.5, 1.6, 2.5, "kus", "#5a0a14", 1.2,
     [("kara_kanat_kolye", "Kara Kanat Kolye", "kolye", [], ["guc", "cev"])]),
    ("kul_devi", "Kül Devi", "54-55", "normal", False, 0, 3.5, 2.6, 3.5, "dev", "#4a4440", 1.9,
     [("kul_kesen_kilic", "Ashreaver", "silah", ["savasci"], ["guc"])]),
    ("iblis_komutani", "İblis Komutanı", "55", "elit", True, 12, 5, 2.0, 3, "insansi", "#2a0a18", 1.5,
     [("komutan_plaka_zirhi", "Komutan Plaka Zırhı", "zirh", ["savasci"], ["guc"]),
      ("alev_cubbesi", "Alev Cübbesi", "zirh", ["buyucu"], ["zeka"])]),
    ("lav_devi", "Lav Devi", "56", "bekci", True, 12, 4, 2.4, 3.5, "dev", "#d0400a", 2.2,
     [("magma_topuzu", "Magmor", "silah", ["saglikci"], ["zeka"]),
      ("lav_tasi_kupe", "Lav Taşı Küpe", "kupe", [], ["day"])]),
    # 4. kuşak: Kor Zirvesi (55-60)
    ("ejder_yavrusu", "Ejder Yavrusu", "55-57", "normal", True, 12, 5.5, 2.0, 3, "ejder", "#c03018", 1.3,
     [("yavru_pulu_eldiven", "Yavru Pulu Eldiven", "eldiven", [], ["day"])]),
    ("kor_sovalyesi", "Kor Şövalyesi", "56-58", "normal", True, 11, 5, 2.0, 2.5, "insansi", "#7a2a14", 1.2,
     [("kor_migferi", "Kor Miğferi", "kask", ["savasci"], ["guc"])]),
    ("ruh_yakan", "Ruh Yakan", "57-59", "normal", True, 13, 4.5, 2.4, 11, "elemental", "#8a4aff", 1.1,
     [("ruh_atesi_asasi", "Soulpyre", "silah", ["buyucu"], ["zeka"])]),
    ("alev_kartali", "Alev Kartalı", "58-60", "normal", True, 13, 7, 1.6, 2.5, "kus", "#ff6a1a", 1.3,
     [("alev_tuyu_baslik", "Alev Tüyü Başlık", "kask", ["cevik"], ["cev"])]),
    ("volkan_devi", "Volkan Devi", "58-60", "normal", False, 0, 3.5, 2.6, 3.5, "dev", "#3a2018", 2.2,
     [("volkan_kemeri", "Volkan Kemeri", "kemer", [], ["guc", "day"])]),
    ("kor_generali", "Kor Generali", "60", "elit", True, 12, 5, 2.0, 3, "insansi", "#ff3a0a", 1.6,
     [("general_yelegi", "General Yeleği", "zirh", ["cevik"], ["cev"]),
      ("kor_kalbi_kolye", "Kor Kalbi Kolye", "kolye", [], ["guc", "cev", "zeka"])]),
    ("kor_bekcisi", "Kor Bekçisi", "60", "bekci", True, 13, 4.5, 2.2, 9, "elemental", "#ffd040", 1.8,
     [("kor_isigi_topuzu", "Cinderlight", "silah", ["saglikci"], ["zeka"]),
      ("kadim_kor_yuzugu", "Kadim Kor Yüzüğü", "yuzuk", [], ["guc", "zeka"])]),
])
ZONES.append(KUL)

# Elle yazılı (eski) canavarların bu bölgede düşürdüğü yeni nadir eşyalar: bölgenin nadir havuzuna da girer.
EXISTING_RARES = {"karabasan": ("kul", "İblis", 50, [("iblis_boynuzu_kupe", "İblis Boynuzu Küpe", "kupe", [], ["guc", "cev"])])}

# Kül Dağları yerleşimi: kuşaklar güneyden (giriş, z 70) kuzeye. Her normal canavarın yolun (x = 512) iki
# yanında birer bölgesi var; elit kuşağın ortasında yolda, bekçi kuşağın sonunda yolun üstünde.
KUL_BANDS = [  # (ilk sıranın z'si, normal canavarlar sırayla, elit, bekçi)
    (150, ["kul_kurdu", "ates_semenderi", "kukurt_bocegi", "komur_golemi", "kul_yarasasi", "ocak_hortlagi"],
     "yasli_semender", "lanetli_ustabasi"),
    (345, ["lav_golemi", "kara_cam_akrebi", "cehennem_tazisi", "ates_elementali", "kul_cadisi", "magma_solucani"],
     "kara_cam_muhafiz", "kor_lordu"),
    (540, ["karabasan", "iblis_okcusu", "alev_cini", "kanatli_iblis", "kul_devi"], "iblis_komutani", "lav_devi"),
    (735, ["ejder_yavrusu", "kor_sovalyesi", "ruh_yakan", "alev_kartali", "volkan_devi"], "kor_generali", "kor_bekcisi"),
]


def kul_areas():
    lines = ["  # kul (Kül Dağları): kurgu belgesi 14. bölüm"]
    pairs = [(200, 640), (384, 828)]
    for z0, normals, elit, bekci in KUL_BANDS:
        for i, kod in enumerate(normals):
            z = z0 + (i // 2) * 62
            for x in pairs[i % 2]:
                lines.append(f"  - {{ harita: kul, canavar: {kod}, x: {x}, z: {z}, yaricap: 34, adet: 5 }}")
        lines.append(f"  - {{ harita: kul, canavar: {elit}, x: 512, z: {z0 + 62}, yaricap: 45, adet: 2 }}")
        lines.append(f"  - {{ harita: kul, canavar: {bekci}, x: 512, z: {z0 + 170}, yaricap: 4, adet: 1 }}")
    return lines


# Dünya bossları (bosslar.yaml'daki zamanlamayla çıkarlar). Değerler aynı seviyedeki normal canavarın katları.
# (kod, ad, seviye, görünüm, renk, boyut, kesin [(eşya, adet)], listeden_bir [(havuz, ağırlık)], bonus, yüce şansı)
BOSSES = [
    ("kara_cam_kolosu", "Kara Cam Kolosu", 42, "dev", "#241c2c", 3.2,
     [("dev_can_iksiri", 3), ("yuksek_parsomen", 1)],
     [("unique_kahraman_2", 60), ("unique_kahraman_1", 30), ("unique_kahraman_3", 10)], 10, 20),
    ("lav_titani", "Lav Titanı", 52, "dev", "#e0400a", 3.6,
     [("dev_can_iksiri", 5), ("yuksek_parsomen", 1), ("buyuk_mana_iksiri", 3)],
     [("unique_kahraman_3", 60), ("unique_efsane_1", 30), ("unique_efsane_2", 10)], 12, 25),  # 60/30/10 (Yavuz, 16.12.2026)
    ("kul_ejderi", "Kül Ejderi", 60, "ejder", "#3a3434", 4.0,
     [("dev_can_iksiri", 5), ("yuksek_parsomen", 2), ("dev_mana_iksiri", 3)],
     [("unique_efsane_3", 60), ("unique_efsane_2", 30), ("unique_efsane_1", 10)], 15, 35),
]
BOSS_MUL = dict(hp=8, saldiri=1.4, zirh=1.3, xp=8, gold=10)


def boss_yaml(b):
    kod, ad, L, gor, renk, boyut, kesin, liste, bonus, yuce = b
    st = mon_stats(L)
    out = [f"  - kod: {kod}  # dünya bossu (bosslar.yaml)", f"    ad: {ad}", f"    seviye: {L}",
           f"    hp: {round(st['hp'] * BOSS_MUL['hp'])}", f"    saldiri: {round(st['saldiri'] * BOSS_MUL['saldiri'])}",
           f"    zirh: {round(st['zirh'] * BOSS_MUL['zirh'])}", f"    xp: {round(st['xp'] * BOSS_MUL['xp'])}",
           f"    gold: [{round(st['gold'][0] * BOSS_MUL['gold'])}, {round(st['gold'][1] * BOSS_MUL['gold'])}]",
           "    saldirgan: true", "    gorus: 15", "    hiz: 4.5", "    saldiri_araligi: 2.4", "    menzil: 4",
           "    yeniden_dogma: 60", f"    gorunum: {gor}", f'    renk: "{renk}"', f"    boyut: {boyut}", "    boss: true",
           "    dusenler:", f"      - {{ esya: yuce_parsomen, sans: {yuce} }}",
           f"      - {{ esya: koruma_tilsimi, sans: {BOSS_TILSIM} }}", "    kesin:"]
    out += [f"      - {{ esya: {e}, adet: {n} }}" for e, n in kesin]
    out += ["    listeden_bir:", "      secenekler:"]
    out += [f"        - {{ havuz: {h}, agirlik: {w} }}" for h, w in liste]
    out.append(f"      bonus_sans: {bonus}")
    return "\n".join(out)


# Unique setler (kurgu belgesi 13.4): Kahraman (Kara Cam Kolosu, Lav Titanı) ve Efsane (Lav Titanı, Kül Ejderi).
# Her set 4 sınıf × 6 parça; 3 kademe: kemer ve küpe, yüzük ve kolye, silah ve zırh.
USETS = [("kahraman", "Kahraman", (38, 42, 46), "#d4a017"), ("efsane", "Efsane", (50, 55, 60), "#ff5a1a")]
UCLS = {  # sınıf: (kod öneki, set adı, kemer adı, silah adı, zırh adı, silah çarpanı, (zırh çarpanı, zırh özellikleri))
    "savasci": ("alp", "Şövalye", "Kemeri", "Kılıcı", "Zırhı", 3.12, (1.8, {"day": 3.1})),
    "cevik": ("akinci", "Suikastçı", "Kemeri", "Hançeri", "Yeleği", 2.88, (1.36, {"cev": 4.2})),
    "buyucu": ("kam", "Arkan", "Kuşağı", "Asası", "Cübbesi", 3.12, (1.12, {"zeka": 3.1})),
    "saglikci": ("otaci", "Rahip", "Kuşağı", "Topuzu", "Cübbesi", 2.88, (1.2, {"zeka": 4.2, "day": 6.2})),
}
MAIN = {"savasci": "guc", "cevik": "cev", "buyucu": "zeka", "saglikci": "zeka"}


def unique_sets():
    """→ (eşyalar, havuzlar {havuz kodu: [eşya kodları]})"""
    items, pools = [], {}
    for sk, sad, (l1, l2, l3), renk in USETS:
        for k in (1, 2, 3):
            pools[f"unique_{sk}_{k}"] = []
        for cls, (pre, cad, kemer, silah, zirh, wmul, (amul, astats)) in UCLS.items():
            m = MAIN[cls]
            def add(kademe, kod, ad, tur, L, **st):
                it = dict(kod=kod, ad=ad, tur=tur, siniflar=[cls], seviye=L, fiyat=40 * L * L, renk=renk,
                          aciklama=f"Unique {sad} seti. Bosslardan düşer.")
                it.update({k: v for k, v in st.items() if v})
                if tur in ("yuzuk", "kupe", "kolye", "kemer"):
                    it.update(acc_resist_at(tur, L, BOSS_RESIST))
                it["unique"] = True
                items.append(it)
                pools[f"unique_{sk}_{kademe}"].append(kod)
                if kod in HANCER_YAYI:
                    items.append(hancer_yayi(it))
                    pools[f"unique_{sk}_{kademe}"].append(HANCER_YAYI[kod][0])
            add(1, f"{sk}_{pre}_kemeri", f"{sad} {cad} {kemer}", "kemer", l1,
                zirh=round(l1 / 2.4), **{m: round(l1 / 3)}, day=round(l1 / 6))
            add(1, f"{sk}_{pre}_kupesi", f"{sad} {cad} Küpesi", "kupe", l1,
                zirh=round(l1 / 4), **{m: round(l1 / 4)}, day=round(l1 / 4))
            add(2, f"{sk}_{pre}_yuzugu", f"{sad} {cad} Yüzüğü", "yuzuk", l2,
                saldiri=round(l2 / 2.25), **{m: round(l2 / 3.6)})
            add(2, f"{sk}_{pre}_gerdanligi", f"{sad} {cad} Gerdanlığı", "kolye", l2,
                **{m: round(l2 / 3.6)}, day=round(l2 / 4.5))
            add(3, f"{sk}_{pre}_silahi", f"{sad} {cad} {silah}", "silah", l3,
                saldiri=round(wmul * l3), **{m: round(l3 / 2.5)})
            add(3, f"{sk}_{pre}_zirhi", f"{sad} {cad} {zirh}", "zirh", l3,
                zirh=round(amul * l3), **{k: round(l3 / d) for k, d in astats.items()})
    return items, pools


# Var olan canavarlar: yeni bölgelerdeki yerleri (kod → harita) ve yeni seviyeleri.
EXISTING = {"yaban_domuzu": "cayirlar", "boz_kurt": "cayirlar", "dev_orumcek": "cayirlar",
            "gulyabani": "orman", "tas_dev": "kanyon"}
RELEVEL = {"tas_dev": "26-28", "karabasan": "50-52"}
EXTRA_DROPS = {  # yeni bölgede düşmeye devam etsin diye nadir eşyası taşınanlar
    "kertenkele_savascisi": ["gece_hancerleri"], "bataklik_cadisi": ["karabasan_asasi"]}

# Bölge 1'de (şehrin haritası) seçilmiş yerler: kod → [(x, z, yarıçap, adet)]
# Harita Meshy'de yapılmış bir vadi; kale (542, 452) ortadaki çayırda. Yerler vadinin yürünebilir çayırlarından seçildi
# (orman kümeleri, nehir, göl ve dik kayalar hariç; tools/meshy/kale_kur.py'nin yükseklik haritasıyla): düşük seviyeler
# kaleye yakın (175-185 m), yükseklere doğru uzaklaşır, en güçlüler köşelerde. Bölgeler birbirine değmez.
# Nehrin batısındaki ve iki kolu arasındaki topraklar (0.38.0'dan beri köprülerle geçilir; tools/meshy/vadi_yurunur.py):
# kaleden uzak olduğu için Çayırlar'ın üst seviyeleri (5-9), en güneybatı köşede elit Sürü Lideri.
CAYIR_AREAS = {
    "yaban_domuzu": [(716, 452, 32, 5), (544, 628, 32, 5), (368, 452, 32, 5), (544, 276, 32, 5)],
    "cayir_tavsani": [(672, 584, 30, 4), (412, 584, 30, 4), (412, 320, 30, 4), (672, 320, 30, 4)],
    "sinsi_tilki": [(788, 540, 35, 5), (588, 724, 35, 5), (296, 364, 35, 5), (604, 200, 35, 5)],
    "boz_kurt": [(708, 672, 35, 5), (268, 484, 35, 5), (508, 180, 35, 5), (808, 392, 35, 5), (281, 827, 35, 5)],
    "haydut_ciragi": [(900, 440, 38, 5), (480, 796, 38, 5), (356, 72, 38, 5), (604, 108, 38, 5), (123, 693, 32, 5), (247, 749, 30, 5)],
    "dev_orumcek": [(716, 768, 38, 5), (576, 820, 38, 5), (504, 36, 38, 5), (872, 312, 38, 5), (99, 541, 35, 5), (225, 953, 35, 5)],
    "boz_ayi": [(952, 584, 38, 4), (676, 860, 38, 4), (168, 36, 38, 4), (676, 44, 38, 4), (175, 585, 35, 4), (143, 835, 35, 4)],
    "suru_lideri_kurt": [(952, 920, 40, 2), (35, 951, 35, 2)],
    "haydut_reisi": [(748, 28, 4, 1)],
}
EXISTING_ORDER = {"gulyabani": ("10-13", 1), "tas_dev": ("26-28", 1)}  # (seviye, bölgedeki sırası)

BOSS_MAPS = {"demir_tulpar": ("orman", 512, 450), "sahmeran": ("bataklik", 512, 480),
             "tepegoz": ("kanyon", 512, 560)}


def lvl_range(s):
    a, _, b = s.partition("-")
    return int(a), int(b or a)


def tier_for(maxL):
    ts = [T for T in TIERS if T <= maxL + 2]
    return max(ts) if ts else None


def acc_tier_for(maxL):
    ts = [T for T in METALS if T <= maxL + 2 and T >= 20]
    return max(ts) if ts else None


def potion(L):
    can = "kucuk_can_iksiri" if L < 10 else "orta_can_iksiri" if L < 18 else "buyuk_can_iksiri" if L < 40 \
        else "dev_can_iksiri"
    mana = "kucuk_mana_iksiri" if L < 10 else "orta_mana_iksiri" if L < 40 else "buyuk_mana_iksiri" if L < 55 \
        else "dev_mana_iksiri"
    return can, mana


def monster_yaml(m, zone):
    kod, ad, lv, rol, sald, gorus, hiz, aralik, menzil, gor, renk, boyut, rares = m
    lo, hi = lvl_range(lv)
    st = mon_stats(lo)
    r = ROLE[rol]
    gold = [round(st["gold"][0] * r["gold"]), round(st["gold"][1] * r["gold"])]
    respawn = {"normal": min(60, round(20 + 1.4 * lo)), "elit": 600, "bekci": 3600}[rol]
    can, mana = potion(lo)
    parsomen = min(1.0, round(0.3 + 0.04 * (lo - 1), 2))
    drops = []
    T = tier_for(hi)
    A = acc_tier_for(hi)
    if rol == "normal":
        drops += [("esya", "hafif_parsomen", parsomen), ("esya", can, 5 if lo < 18 else 3), ("esya", mana, 3)]
        drops += [("esya", k, sans) for k, sans in yayli([(rk[0], 0.4) for rk in rares])]
        drops += [("esya", k, sans) for k, sans in yayli([(x, 0.25) for x in EXTRA_DROPS.get(kod, [])])]
        if T:
            drops.append(("havuz", f"normal_k{T}", 0.8))
        if A:
            drops.append(("havuz", f"aks_k{A}", 0.4))
    else:
        # 13.7: kendine özgü nadir eşyaları (ozel_<kod>) "bölgeye özel nadir"; kademe eşyası o kademenin
        # silah, zırh ve takılarıdır (kademe_<T>[_<A>] havuzu). Seviye farkı kuralı (10.3) bunlara da uygulanır.
        big = rol == "bekci"
        EXTRA_POOLS[f"ozel_{kod}"] = [rk[0] for rk in rares]
        kp = kademe_pool(tier_for(hi + (5 if big else 0)), acc_tier_for(hi + (5 if big else 0)))
        if big:
            kesin = [(level_scroll(lo), 1)]
            listeden = f"ozel_{kod}"
            if kp:
                drops.append(("havuz", kp, BEKCI_DROP["sonraki_kademe"]))
            drops.append(("esya", "koruma_tilsimi", BEKCI_DROP["tilsim"]))
            drops.append(("esya", "yuce_parsomen", BEKCI_DROP["yuce"]))
        else:
            ip = f"iksir_{can.split('_')[0]}_{mana.split('_')[0]}"
            EXTRA_POOLS[ip] = [can, mana]
            drops.append(("havuz", f"ozel_{kod}", ELIT_DROP["nadir"]))
            if kp:
                drops.append(("havuz", kp, ELIT_DROP["kademe"]))
            drops += [("esya", level_scroll(lo), ELIT_DROP["parsomen"]), ("havuz", ip, ELIT_DROP["iksir"])]
    rolad = {"normal": "", "elit": "  # elit", "bekci": "  # bölge bekçisi (küçük boss)"}[rol]
    out = [f"  - kod: {kod}{rolad}", f"    ad: {ad}", f'    seviye: "{lv}"' if lo != hi else f"    seviye: {lo}",
           f"    hp: {round(st['hp'] * r['hp'])}", f"    saldiri: {round(st['saldiri'] * r['saldiri'])}",
           f"    zirh: {round(st['zirh'] * r['zirh'])}", f"    xp: {round(st['xp'] * r['xp'])}",
           f"    gold: [{gold[0]}, {gold[1]}]", f"    saldirgan: {'true' if sald else 'false'}",
           f"    gorus: {gorus}", f"    hiz: {hiz}", f"    saldiri_araligi: {aralik}", f"    menzil: {menzil}",
           f"    yeniden_dogma: {respawn}", f"    gorunum: {gor}", f'    renk: "{renk}"', f"    boyut: {boyut}",
           "    dusenler:"]
    for k, v, s in drops:
        out.append(f"      - {{ {k}: {v}, sans: {s} }}")
    if rol == "bekci":
        out[out.index("    dusenler:"):out.index("    dusenler:")] = ["    bekci: true"]
        out.append("    kesin:")
        out += [f"      - {{ esya: {e}, adet: {n} }}" for e, n in kesin]
        out += ["    listeden_bir:", "      secenekler:", f"        - {{ havuz: {listeden}, agirlik: 1 }}",
                "      bonus_sans: 0"]
    return "\n".join(out)


def kademe_pool(T, A):
    """Bir kademenin silah, zırh ve takılarını birlikte tutan havuz (elit ve bekçi için)."""
    if not T and not A:
        return None
    kod = "kademe_" + "_".join(str(x) for x in (T, A) if x)
    if kod not in EXTRA_POOLS:
        EXTRA_POOLS[kod] = ([x["kod"] for x in tier_items()[T]] if T else []) + \
                           ([x["kod"] for x in acc_items()[A]] if A else [])
    return kod


def zone_areas(zone, monsters):
    """Bölge 2-4: canavarlar seviyesine göre girişten (güney) kuzeye dizilir."""
    normals = [m for m in monsters if m[1] == "normal"]
    n = len(normals)
    lines = []
    for i, (kod, _) in enumerate(normals):
        # Yolun (x = 512) iki yanında, geniş ve seyrek bölgeler (yarıçap 42 m, 6 canavar).
        z = round(170 + i * (760 / max(1, n - 1)))
        lines += [f"  - {{ harita: {zone}, canavar: {kod}, x: 280, z: {z}, yaricap: 42, adet: 6 }}",
                  f"  - {{ harita: {zone}, canavar: {kod}, x: 744, z: {z}, yaricap: 42, adet: 6 }}"]
    for kod, rol in monsters:
        if rol == "elit":
            lines.append(f"  - {{ harita: {zone}, canavar: {kod}, x: 512, z: 640, yaricap: 60, adet: 2 }}")
        elif rol == "bekci":
            lines.append(f"  - {{ harita: {zone}, canavar: {kod}, x: 512, z: 900, yaricap: 4, adet: 1 }}")
    return lines


def write_block(name, body, header=None):
    path = os.path.join(DATA, name)
    s = open(path, encoding="utf-8").read() if os.path.exists(path) else ""
    block = BEGIN + "\n" + (header + "\n" if header else "") + body.rstrip() + "\n" + END + "\n"
    pat = re.compile(re.escape(BEGIN) + r".*?" + re.escape(END) + r"\n?", flags=re.S)
    if pat.search(s):
        # Blok varsa yerinde yenilenir (arkasına elle eklenenler yerinde kalır).
        s = pat.sub(lambda _: block, s, count=1)
    else:
        s = s.rstrip("\n") + "\n\n" + block
    open(path, "w", encoding="utf-8").write(s)


def main():
    # ---- eşyalar
    items, pools = [], []
    ti = tier_items()
    for T, lst in ti.items():
        items.append(f"\n  # ---- Kademe {T}: {TIERS[T][1]} ({'dükkân ve ' if T in SHOP_TIERS else ''}canavarlar) ----")
        items += [yitem(x) for x in lst if not x.get("yalniz_havuz")]
        pools.append(f"  - kod: normal_k{T}\n    esyalar:\n" +
                     "\n".join(f"      - {{ esya: {x['kod']}, agirlik: {agirlik(x['kod'])} }}" for x in lst))
    ai = acc_items()
    for T, lst in ai.items():
        items.append(f"\n  # ---- Takılar {T}: {METALS[T][1]} (Yakut Güç, Zümrüt Çeviklik, Safir Zekâ, Kehribar Dayanıklılık) ----")
        items += [yitem(x) for x in lst]
        pools.append(f"  - kod: aks_k{T}\n    esyalar:\n" +
                     "\n".join(f"      - {{ esya: {x['kod']}, agirlik: {agirlik(x['kod'])} }}" for x in lst))

    mons, areas = [], []
    for zone, ms in ZONES:
        zone_rares = []
        items.append(f"\n  # ---- Nadir eşyalar: {zone} ----")
        for m in ms:
            lo, _ = lvl_range(m[2])
            for kod, ad, tur, sin, stats in m[12]:
                it = rare_item(kod, ad, tur, sin, lo, stats, m[1])
                items.append(yitem(it))
                if kod in HANCER_YAYI:
                    items.append(yitem(hancer_yayi(it)))
                if m[3] == "normal":
                    zone_rares.append(kod)
                    if kod in HANCER_YAYI:
                        zone_rares.append(HANCER_YAYI[kod][0])
            mons.append(monster_yaml(m, zone))
        for ekod, (ez, ead, eL, erares) in EXISTING_RARES.items():
            if ez == zone:
                for kod, ad, tur, sin, stats in erares:
                    items.append(yitem(rare_item(kod, ad, tur, sin, eL, stats, ead)))
                    zone_rares.append(kod)
        pools.append(f"  - kod: nadir_{zone}\n    esyalar:\n" +
                     "\n".join(f"      - {{ esya: {k}, agirlik: {agirlik(k)} }}" for k in zone_rares))
        if zone == "cayirlar":
            for kod, lst in CAYIR_AREAS.items():
                for x, z, r, n in lst:
                    areas.append(f"  - {{ canavar: {kod}, x: {x}, z: {z}, yaricap: {r}, adet: {n} }}")
        elif zone == "kul":
            areas += kul_areas()
        else:
            order = [(m[0], m[3]) for m in ms]
            for kod, (lv, pos) in EXISTING_ORDER.items():
                if EXISTING[kod] == zone:
                    order.insert(pos, (kod, "normal"))
            areas += [f"  # {zone}"] + zone_areas(zone, order)

    mons.append("  # ---- Aşama 2: Kül Dağları dünya bossları (zamanlama bosslar.yaml) ----\n" +
                "\n\n".join(boss_yaml(b) for b in BOSSES))
    uitems, upools = unique_sets()
    items.append("\n  # ---- Unique setler: Kahraman (seviye 38-46) ve Efsane (seviye 50-60); Kül Dağları bossları ----")
    items += [yitem(x) for x in uitems]
    for kod, lst in upools.items():
        pools.append(f"  - kod: {kod}\n    esyalar:\n" + "\n".join(f"      - {{ esya: {x}, agirlik: {agirlik(x)} }}" for x in lst))
    for kod, lst in EXTRA_POOLS.items():
        pools.append(f"  - kod: {kod}\n    esyalar:\n" + "\n".join(f"      - {{ esya: {x}, agirlik: {agirlik(x)} }}" for x in lst))
    write_block("esyalar.yaml", "\n".join(items).lstrip("\n"),
                "  # İçerik planı Aşama 1 ve 2: kademe 15-60 zırhlar ve 20-60 silahlar, takılar, bölgelerin nadir eşyaları,\n"
                "  # Kahraman ve Efsane unique setleri.")
    write_block("havuzlar.yaml", "\n".join(pools),
                "  # Kademe havuzları: normal_kNN (o kademenin silah ve zırhları), aks_kNN (takılar),\n"
                "  # nadir_<harita> (bölgedeki normal canavarların nadir eşyaları),\n"
                "  # ozel_<canavar> (elit ve bekçinin kendi nadirleri), kademe_<T>_<A> (elit ve bekçinin kademe eşyası:\n"
                "  # silah, zırh ve takılar), iksir_<can>_<mana> (elitin iksiri). Kurgu belgesi 13.7.")
    write_block("canavarlar.yaml", "\n\n".join(mons),
                "  # İçerik planı Aşama 1 (Bölge 1-4) ve Aşama 2 (Kül Dağları). Değerler seviye formülünden (13.1).")
    write_block("bolgeler.yaml", "\n".join(areas),
                "  # İçerik planı Aşama 1. harita yazılmayanlar şehrin haritasında (Çayırlar).")
    print(f"{sum(len(v) for v in ti.values())} kademe eşyası, {sum(len(v) for v in ai.values())} takı, "
          f"{sum(len(m[12]) for _, ms in ZONES for m in ms)} nadir eşya, "
          f"{sum(len(ms) for _, ms in ZONES)} canavar üretildi.")


if __name__ == "__main__":
    main()
