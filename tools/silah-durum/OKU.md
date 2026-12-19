# Silah durumu ve Tripo listesi

APK'ya girmeyen yardımcılar (yalnız Python 3 + PyYAML, sunucu gerekmez):

- `python3 tools/silah-durum/rapor.py [-o rapor.md]`: `server/data/esyalar.yaml`'daki her silahın kodu, adı, sınıfı, türü,
  seviyesi, nadirliği, modeli, `Silahlar/<model>.glb` var mı, model durumu (gerçek / geçici / yer tutucu / yok) ve ikonun
  3B modelden mi game-icons sembolünden mi geldiği; özet sayılar; aynı sınıfta aynı boyanan modelde rengi çok yakın silahlar.
- `python3 tools/silah-durum/tripo_listesi.py -o tools/silah-durum/tripo_listesi.md`: geçici modelli ve yer tutucu silahlar
  için Tripo istemleri (unique tek tek, normal/nadir 6'lık sayfalar, bekleyen yaylar).
- Gelen modeli oyuna almak: `tools/meshy/silah_ekle.py` (`tools/meshy/OKU.md`). Sonra iki betiği yeniden çalıştır.
