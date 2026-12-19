# Giyim: karakterin üstünde görünen eşya modelleri

Kask, zırh, eldiven, çizme, yüzük, küpe, kemer ve kolyenin karakterde görünen 3B modelleri bu klasöre konur
(silahlar `../Silahlar/`). Kod: `Scripts/Entities/CharacterGear.cs`. Bir eşyanın görünmesi için iki adım yeter:

1. Modeli buraya koy: `Giyim/<model>.glb` (ör. `Giyim/kask_demir.glb`).
2. Eşyaya yaz: `server/data/esyalar.yaml` → `model: kask_demir`.

Model yoksa ya da `model:` boşsa eşya karakterde görünmez (pencerede yalnız ikonu durur). Aynı modeli birden çok eşya
kullanabilir. Diğer oyuncular da görür: sunucu takılı eşyaları `EntityInfo.gear` ile yollar (0.59.0+).

## Nereye takılır (soketler)

Her karakter modelinde kendiliğinden ölçülür; insan/elf ve dört sınıfta aynı model doğru yere oturur.

| Yuva | Soket | Modelin başlangıç noktası (0,0,0) |
|---|---|---|
| Kask | baş | başın ortası |
| Küpe 1 / Küpe 2 | sağ / sol kulak | kulak memesi (küpe buradan aşağı sarkar) |
| Kolye | boyun | boynun dibinin önü (kolye buradan göğse sarkar) |
| Zırh | göğüs | göğsün ortası |
| Eldiven | iki el | elin ortası; model **sağ el** için yapılır, sol ele aynalanarak takılır |
| Yüzük 1 / Yüzük 2 | sağ / sol el | parmak hizası (yüzük halkasının ortası) |
| Kemer | bel | belin ortası (kalça kemiği hizası) |
| Çizme | iki ayak | tabanın ortası; model **sağ ayak** için yapılır, sol ayağa aynalanır |

## Model biçimi

- +Y yukarı, karakter **-Z yönüne bakar** (önü -Z), +X karakterin sağı.
- 1 birim = 1 metre, 1,8 m boyunda bir karaktere göre ölçülü (yüzük çapı ~3-4 cm, kask ~25 cm).
  Karakter daha kısa/uzunsa model aynı oranda ölçeklenir.
- Dokulu olsun (düz renkli low-poly model kullanılmaz). Gölge düşürmez; toon stili kodla uygulanır.
- Gerekirse ince ayar: `CharacterGear.cs → GearFit` tablosuna `{ "model_adi", (kaydırma, boy çarpanı) }`.

## Tam zırh (giyilen gövde)

`.glb` kendi iskeletini ve deriye bağlı mesh'ini içeriyorsa (karakterlerle aynı kemik adları: Hips, Spine02, neck,
Head, LeftHand, RightFoot...), mesh karakterin iskeletine bağlanır ve animasyonlarla birlikte hareket eder.

- **Zırh** yuvasında böyle bir model takılınca karakterin kendi gövdesi gizlenir: model karakterin tamamıdır
  ("aynı savaşçı, bu zırhla" Meshy'de üretilip aynı iskelete bağlanır, `tools/meshy/iskelet_aktar.py`).
- Kask, eldiven ve çizmede deriye bağlı model gövdenin üstüne giyilir (gövde gizlenmez).

## Deneme

`godot --path client-godot -- --oto-test --giyim-soket --cikti=DIR`: 8 karakterde bütün soketlere renkli deneme
işaretleri takar ve önden/yandan çeker (işaretler yalnız bu testte var).
