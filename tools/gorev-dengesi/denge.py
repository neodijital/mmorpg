# Harita görevleri (gorevler.yaml → harita_gorevleri): içerik ve XP eğrisi.
# Her bölüm bir seviye aralığını kapsar (a → b). Görevlerin ödül XP'si, görevdeki kesimlerin XP'siyle birlikte oyuncuyu
# bölüm içinde doğrusal ilerleyen hedef seviyeye taşıyacak kadardır (iki anlamlı basamağa yuvarlanır).
# Kullanım: python3 tools/gorev-dengesi/denge.py > /tmp/hg.yaml  (tablo stderr'e yazılır)
# Çıktıyı server/data/gorevler.yaml'da "harita_gorevleri:" satırının altına koy, sonra:
#   cd server && go test ./internal/game -run HaritaGorev
# DİKKAT (25.12.2026): görev adları ve açıklamaları artık hikâyeye uygun olarak gorevler.yaml'da elle yazılıyor (sözleri
# hikaye.yaml). Bu betiğin ürettiği ad/açıklama eskidir: yalnız adet ve ödül sütunlarını al. "eski_devler" burada yok.
import yaml, math, sys, os, json
D=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','server','data')+'/'
mons={c['kod']:c for c in yaml.safe_load(open(D+'canavarlar.yaml'))['canavarlar']}
need=yaml.safe_load(open(D+'seviyeler.yaml'))['gereken_xp']
inc=0.15
def lv(c):
    s=str(c['seviye']); a=[int(x) for x in s.split('-')]; return a[0],a[-1]
def killxp(kod, plv):
    c=mons[kod]; lo,hi=lv(c); avg=(lo+hi)/2
    x=c['xp']*(1+inc*(avg-lo)); diff=plv-avg
    if diff>=5: x*=max(1-0.2*(diff-5+1),0.1)
    return x
def avggold(kod):
    c=mons[kod]; lo,hi=lv(c); g=sum(c['gold'])/2; return g*(1+inc*((lo+hi)/2-lo))
cum=[0]
for n in need: cum.append(cum[-1]+n)
def tot(L): # fractional level -> cumulative xp
    i=int(L); f=L-i
    return cum[i-1]+f*(need[i-1] if i-1<len(need) else 0)
def level(x):
    i=1
    while i<60 and x>=cum[i]: i+=1
    return i + ((x-cum[i-1])/need[i-1] if i<60 else 0)

# (tür, hedef, adet, ad, açıklama[, saat_boss])
K='k'; N='n'; Y='y'; V='v'
chains=[
 dict(kod='aurelia', bolum="Aurelia'ya Hoş Geldin", harita='cayirlar', a=1, b=3, q=[
  (N,'kahya',0,"Kâhya ile Tanış","Çeşmeli binanın önündeki Kâhya Theodora'yı bul. Giriş ödülünü ve günlük görevlerini her gün ondan alırsın."),
  (N,'tuccar',0,"Tüccarın Dükkânı","Doğu kapısının yanındaki Tüccar Hermes'e uğra. İksir ve eşya buradan alınır, ganimet buraya satılır."),
  (N,'demirci',0,"Demircinin Örsü","Batıdaki Demirci Hephaistos'u bul. Eşyalarını burada yükseltirsin (+1, +2...)."),
  (N,'hazinedar',0,"Hazinedarın Sandığı","Anıtın merdiveninin dibindeki Hazinedar Midas'a git. Kutular yalnız onun yanında açılır."),
  (N,'bankaci',0,"Ortak Banka","Kuzeydeki Bankacı Crassus'u ziyaret et. Bankaya koyduğunu hesabındaki üç karakter de görür."),
  (Y,'agora',0,"Agora Meydanı","Şehrin ortasındaki pazar yerine, Agora Meydanı'na git. Oyuncuların tezgâhları burada durur; Menü → Pazar her yerden açılır."),
  (N,'gecit',0,"Geçit Taşı","Şehrin geçit taşına dokun. Diğer haritalara buradan gidilir; her haritada bir geçit taşı vardır."),
 ]),
 dict(kod='cayirlar', bolum="Agora", harita='cayirlar', a=3, b=10, q=[
  (K,'cayir_tavsani',10,"Tavşan Avı","Şehir surlarının hemen dışındaki çayırlarda tavşanlar otlar. Canavara dokun, karakterin kendisi saldırır."),
  (K,'yaban_domuzu',12,"Tarla Bekçisi","Yaban domuzları tarlaları eşiyor. Düşen sandığa dokun, içindeki Gold ve eşya senin."),
  (K,'sinsi_tilki',12,"Sinsi Tilkiler","Tilkiler saldırgandır, yaklaşınca kendileri saldırır. Canın azalırsa iksir iç."),
  (K,'boz_kurt',15,"Gri Kurtlar","Gri Kurtlar sürüyle gezer. Yeteneklerini (skill) kullan, dövüş kısalır."),
  (K,'haydut_ciragi',15,"Haydut Çırakları","Haydut kampları adanın kenarlarında. Seviye atlayınca Karakter penceresinden stat puanı dağıt."),
  (K,'dev_orumcek',15,"Ağları Yak","Dev Örümcekler adanın dış kıyılarında. Düşen eşyaları Çanta'dan takabilirsin."),
  (K,'boz_ayi',12,"Ayı Postu","Boz Ayılar adanın uzak köşelerinde. Mini haritada canavar bölgeleri görünür."),
  (K,'suru_lideri_kurt',1,"Sürünün Lideri","Sürü Lideri Kurt güçlüdür (elit). Gerekirse bir parti kur: parti üyeleri de görevi sayar."),
  (K,'haydut_reisi',1,"Haydut Reisi","Haydutların reisi adanın kuzeyinde, saatte bir çıkar. Onu yenen Fısıldayan Orman'a hazırdır.",1),
 ]),
 dict(kod='orman', bolum="Fısıldayan Orman", harita='orman', a=10, b=18, q=[
  (V,'',0,"Ormana Adım","Şehirdeki geçit taşından Fısıldayan Orman'a geç."),
  (N,'bolge_tuccar',0,"Gezgin Tüccar","Girişin yanındaki gezgin tüccar Silvanus'la konuş. Şehre dönmeden iksir alırsın."),
  (K,'orman_goblini',20,"Goblin Akını","Orman Goblinleri girişin iki yanında. Ölürsen bu haritanın girişinde dirilirsin."),
  (K,'gulyabani',20,"Hortlak Gecesi","Hortlaklar ormanın derinliklerinde dolaşır."),
  (K,'zehirli_sarmasik',20,"Zehirli Sarmaşık","Sarmaşıklar yerinden kıpırdamaz ama zehirler. Uzaktan vuranlar için kolay av."),
  (K,'goblin_okcusu',20,"Okçuları Sustur","Goblin okçuları uzaktan vurur; yakına koş."),
  (K,'kara_ayi',20,"Kara Ayı","Kara Ayılar ormanın ortasında. Dönüş düğmesi seni haritanın girişine götürür."),
  (K,'agac_ruhu',20,"Ağaç Ruhları","Ağaç Ruhları sen vurmadıkça saldırmaz."),
  (K,'dev_esekarisi',20,"Eşekarısı Yuvası","Dev Eşekarıları hızlı ve saldırgandır."),
  (K,'goblin_samani',20,"Şamanın Büyüsü","Goblin Şamanları ormanın güney ucunda."),
  (K,'yasli_agac_ruhu',1,"Yaşlı Ağaç Ruhu","Ormanın kalbindeki Yaşlı Ağaç Ruhu elittir; parti kurmak iyi olur."),
  (K,'goblin_krali',1,"Goblin Kralı","Goblin Kralı ormanın en güneyinde, saatte bir çıkar.",1),
 ]),
 dict(kod='bataklik', bolum="Sisli Bataklık", harita='bataklik', a=18, b=26, q=[
  (V,'',0,"Sisin İçine","Geçit taşından Sisli Bataklık'a geç."),
  (N,'bolge_tuccar',0,"Kayıkçı","Girişteki gezgin tüccar Charon'u bul."),
  (K,'bataklik_kurbagasi',25,"Kurbağa Vakti","Bataklık Kurbağaları girişe yakın."),
  (K,'suluk_yigini',25,"Sülükler","Sülük Yığınları kanını emer; iksirini hazır tut."),
  (K,'kertenkele_adam',25,"Pullu Gözcüler","Kertenkele Adamlar bataklığın yollarını tutar."),
  (K,'curuk_zombi',25,"Çürük Zombiler","Çürük Zombiler bataklığın ortalarında dolaşır."),
  (K,'kertenkele_savascisi',25,"Pullu Savaşçılar","Kertenkele Savaşçıları sert vurur."),
  (K,'bataklik_cadisi',25,"Cadı Kulübesi","Bataklık Cadıları büyü yapar; önce onları indir."),
  (K,'su_yilani',25,"Su Yılanları","Su Yılanları güneydeki sularda."),
  (K,'bataklik_trolu',25,"Trol Avı","Bataklık Trolleri sen vurmadıkça saldırmaz."),
  (K,'trol_sefi',1,"Trol Şefi","Trol Şefi elittir; bataklığın ortasında gezer."),
  (K,'sis_cadisi',1,"Sis Cadısı","Sis Cadısı bataklığın en güneyinde, saatte bir çıkar.",1),
 ]),
 dict(kod='kanyon', bolum="Kızıl Kanyon", harita='kanyon', a=26, b=34, q=[
  (V,'',0,"Kızıl Topraklar","Geçit taşından Kızıl Kanyon'a geç."),
  (N,'bolge_tuccar',0,"Çöl Tüccarı","Girişteki gezgin tüccar Ptolemaios'u bul."),
  (K,'kanyon_akbabasi',25,"Akbabalar","Kanyon Akbabaları girişin iki yanında."),
  (K,'tas_dev',25,"Taş Kıran","Taş Devler sen vurmadıkça saldırmaz. Kanyonun yaylalarına dik yamaçlardan çıkılamaz, yolu bul."),
  (K,'kum_akrebi',25,"Kum Akrepleri","Kum Akrepleri kumların içinden çıkar."),
  (K,'ork_savascisi',25,"Ork Savaşçıları","Ork kampları kanyonun ortasında."),
  (K,'ork_okcusu',25,"Ork Okçuları","Ork Okçuları savaşçıların hemen ötesinde."),
  (K,'kum_solucani',25,"Kum Solucanı","Kum Solucanları sen vurmadıkça saldırmaz."),
  (K,'ork_buyucusu',25,"Ork Büyücüleri","Ork Büyücüleri güneydeki kampta."),
  (K,'harpi',25,"Harpi Yuvası","Harpiler kanyonun en güney ucunda."),
  (K,'dev_akrep',1,"Dev Akrep","Dev Akrep elittir; kanyonun ortasında gezer."),
  (K,'ork_savas_beyi',1,"Ork Savaş Beyi","Ork Savaş Beyi kanyonun en güneyinde, saatte bir çıkar.",1),
 ]),
 dict(kod='kul_etekler', bolum="Kül Dağları · Etekler", harita='kul', a=34, b=42, q=[
  (V,'',0,"Külün Eşiği","Geçit taşından Kül Dağları'na geç. Dağ kuşak kuşak yükselir; her kuşağın canavarı bir öncekinden güçlü."),
  (N,'bolge_tuccar',0,"Ocakbaşı","Girişteki gezgin tüccar Vulcanus'u bul."),
  (K,'kul_kurdu',30,"Kül Kurtları","Kül Kurtları girişe en yakın sırada."),
  (K,'ates_semenderi',30,"Semender Avı","Ateş Semenderleri de ilk sırada, kurtların yanında."),
  (K,'kukurt_bocegi',30,"Kükürt Böcekleri","Kükürt Böcekleri ikinci sırada."),
  (K,'komur_golemi',30,"Kömür Golemleri","Kömür Golemleri sen vurmadıkça saldırmaz."),
  (K,'kul_yarasasi',30,"Kül Yarasaları","Kül Yarasaları üçüncü sırada."),
  (K,'ocak_hortlagi',30,"Ocaklar Sönsün","Ocak Hortlakları da üçüncü sırada; Etekler'in son durağı."),
  (K,'yasli_semender',1,"Yaşlı Semender","Yaşlı Semender elittir; eteklerin ortasında."),
  (K,'lanetli_ustabasi',1,"Lanetli Ustabaşı","Lanetli Ustabaşı Etekler'in bittiği yerde, saatte bir çıkar.",1),
 ]),
 dict(kod='savas_ovasi', bolum="Savaş Ovası", harita='savas_ovasi', a=None, b=None, q=[
  (V,'',0,"Ovaya Bakış","Geçit taşından Savaş Ovası'na geç. Burası iki ırkın savaştığı PvP haritası: öbür ırkın oyuncuları sana saldırabilir. Ölünce kendi kampında dirilirsin.", 0, 36, 60000, 2000),
 ]),
 dict(kod='kul_karacam', bolum="Kül Dağları · Kara Cam", harita='kul', a=42, b=50, q=[
  (K,'lav_golemi',30,"Lav Golemleri","Kara Cam kuşağı Etekler'in ardında, girişten daha uzakta. Lav Golemleri sen vurmadıkça saldırmaz."),
  (K,'kara_cam_akrebi',30,"Kara Cam Akrepleri","Kara Cam Akrepleri golemlerin yanında."),
  (K,'cehennem_tazisi',30,"Cehennem Tazıları","Cehennem Tazıları sürüyle saldırır."),
  (K,'ates_elementali',30,"Ateş Elementalleri","Ateş Elementalleri bu kuşağın ortasında."),
  (K,'kul_cadisi',30,"Küllerin Cadısı","Kül Cadıları bu kuşağın son sırasında."),
  (K,'magma_solucani',30,"Magma Solucanları","Magma Solucanları sen vurmadıkça saldırmaz."),
  (K,'kara_cam_muhafiz',1,"Kara Cam Muhafız","Kara Cam Muhafızları elittir; kuşağın ortasında."),
  (K,'kor_lordu',1,"Kor Lordu","Kor Lordu kuşağın sonunda, saatte bir çıkar. Onu yenen 50. seviyeyi görür.",1),
 ]),
 dict(kod='kul_iblis', bolum="Kül Dağları · İblis Kapısı", harita='kul', a=50, b=54.5, q=[
  (K,'karabasan',30,"İblis Kapısı","İblisler Kapı'nın önünde nöbet tutar."),
  (K,'iblis_okcusu',30,"İblis Okçuları","İblis Okçuları uzaktan vurur."),
  (K,'alev_cini',30,"Cinleri Söndür","Alev Cinleri iblislerin ardında."),
  (K,'kanatli_iblis',30,"Kanatlı İblisler","Kanatlı İblisler cinlerin yanında."),
  (K,'kul_devi',30,"Kül Devleri","Kül Devleri sen vurmadıkça saldırmaz."),
  (K,'iblis_komutani',1,"İblis Komutanı","İblis Komutanları elittir."),
  (K,'lav_devi',1,"Lav Devi","Lav Devi kuşağın sonunda, saatte bir çıkar.",1),
 ]),
 dict(kod='kul_zirve', bolum="Kül Dağları · Zirve", harita='kul', a=55, b=57.5, q=[
  (K,'ejder_yavrusu',30,"Ejder Yavruları","Zirveye çıkan yol ejder yavrularının yuvasından geçer."),
  (K,'kor_sovalyesi',30,"Kor Yemini","Kor Şövalyeleri zirvenin muhafızları."),
  (K,'ruh_yakan',30,"Ruh Yakanlar","Ruh Yakanlar şövalyelerin ardında."),
  (K,'alev_kartali',30,"Alev Kartalları","Alev Kartalları ruh yakanların yanında."),
  (K,'volkan_devi',30,"Volkan Devleri","Volkan Devleri sen vurmadıkça saldırmaz."),
  (K,'kor_generali',1,"Kor Generali","Kor Generalleri elittir."),
  (K,'kor_bekcisi',1,"Kor Bekçisi","Kor Bekçisi dağın en uç noktasında, saatte bir çıkar. Onu yenen Kül Dağları'nın efendisidir.",1),
 ]),
]

def r2(x):  # iki anlamlı basamak
    if x<=0: return 0
    e=10**max(0,int(math.log10(x))-1); return int(round(x/e)*e)
def weight(t,adet): return 0.35 if t in (N,Y,V) else (0.7 if adet==1 else 1.0)

out=[]
xp=0.0  # simülasyondaki toplam XP
for ch in chains:
    # zincir başı: oyuncunun hedefteki seviyede olduğunu varsay (curve)
    ws=[weight(q[0],q[2]) for q in ch['q']]; W=sum(ws); acc=0
    qs=[]
    for q,wt in zip(ch['q'],ws):
        t,hedef,adet,ad,ac=q[:5]; hourly=len(q)>5 and q[5]==1
        acc+=wt
        cur=level(xp)
        if ch['a'] is None:
            minlv=q[6]; rx,rg=q[7],q[8]; kx=0
        else:
            minlv=1 if ch['kod']=='aurelia' else max(1,int(cur+1e-6)-(2 if cur>=49.5 else 1))
            kx=sum(killxp(hedef,level(xp)) for _ in range(1)) * adet if t==K else 0
            tgt=ch['a']+0.1+(ch['b']-ch['a'])*acc/W
            rx=r2(max(tot(tgt)-xp-kx, (need[int(cur)-1]*0.05)))
            rg=0
            if t==K and (adet==1 or len(qs)%3==1): rg=r2(avggold(hedef)*max(adet,8)*0.6)
            if t==N and hedef=='tuccar': rg=100
        xp+=kx+rx
        qs.append(dict(t=t,hedef=hedef,adet=adet,ad=ad,ac=ac,seviye=minlv,xp=rx,gold=rg,kx=kx,after=level(xp),hourly=hourly))
    ch['out']=qs

kills=0
for ch in chains:
    print(f"## {ch['bolum']}",file=sys.stderr)
    for q in ch['out']:
        kills+=q['adet']
        print(f"  sv{q['seviye']:>2} {q['ad']:<22} adet {q['adet']:>3} killxp {int(q['kx']):>8} odul {q['xp']:>9} gold {q['gold']:>5} -> {q['after']:.2f}",file=sys.stderr)
print('toplam kesim',kills,file=sys.stderr)
P=[dict(kod=c['kod'],bolum=c['bolum'],harita=c['harita'],out=c['out']) for c in chains]

def q(s): return '"'+s.replace('"','\\"')+'"'
L=[]
for ch in P:
    L.append(f"  - kod: {ch['kod']}")
    L.append(f"    bolum: {q(ch['bolum'])}")
    L.append(f"    harita: {ch['harita']}")
    L.append(f"    gorevler:")
    for g in ch['out']:
        t,h=g['t'],g['hedef']
        if t=='k': kod=f"{ch['kod']}_{h}"; hed=f"canavar: {h}, adet: {g['adet']}"
        elif t=='n': kod=f"{ch['kod']}_{'tuccar' if h=='bolge_tuccar' else h}"; hed=f"npc: {h}"
        elif t=='y': kod=f"{ch['kod']}_{h}"; hed=f"yer: {h}"
        else: kod=f"{ch['kod']}_giris"; hed="varis: true"
        od=f"xp: {g['xp']}"+(f", gold: {g['gold']}" if g['gold'] else "")
        L.append(f"      - {{ kod: {kod}, ad: {q(g['ad'])}, seviye: {g['seviye']}, {hed}, odul: {{ {od} }},")
        L.append(f"          aciklama: {q(g['ac'])} }}")
sys.stdout.write("\n".join(L)+"\n")
