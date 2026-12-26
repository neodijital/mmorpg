# Meshy.ai karakterleri ve geçit

Yavuz'un Meshy.ai aboneliğiyle üretildi (Aralık 2026). Ücretli Meshy aboneliğiyle üretilen modellerin sahibi
üreten kişidir ve ticari oyunda kullanılabilir (Meshy kullanım şartları; ücretsiz planda üretilenler CC BY 4.0 olur, isim vermek gerekir).

| Dosya | Meshy modeli | Not |
|---|---|---|
| `savasci_insan.glb` | **Tripo3D** insan savaşçı (0.96.0, Yavuz'un yeni tasarımı, 50 bin → 9,5 bin üçgen, T-pozu; 0.133.0'da 18 bin üçgen, 2048 renk + normal + metal/pürüzlülük haritası) | elf savaşçının iskeleti ve animasyonları aktarıldı (`iskelet_aktar.py`, `eklemler/savasci_insan2.json`) + Quaternius kılıcı |
| `savasci_elf.glb` | **Tripo3D** elf savaşçı (0.98.0, Yavuz'un istemiyle Tripo Studio MCP'den, T-pozu; 0.133.0'da 18 bin üçgen, 2048 renk, 1 milyon üçgenli kaynaktan pişirilmiş normal haritası) | eski elf savaşçının iskeleti ve animasyonları aktarıldı (`eklemler/savasci_elf2.json`) + Quaternius kılıcı |
| `cevik_insan.glb` | **Tripo3D** insan çevik (0.96.0, Yavuz'un yeni tasarımı, T-pozu; doku ikinci UV katmanında) | elf çevikin iskeleti ve animasyonları aktarıldı (`eklemler/cevik_insan2.json`) + Quaternius hançeri |
| `cevik_elf.glb` | **Tripo3D** elf çevik (0.98.0, Tripo Studio MCP, T-pozu) | eski elf çevikin iskeleti ve animasyonları aktarıldı (`eklemler/cevik_elf2.json`) + Quaternius hançeri |
| `buyucu_insan.glb` | **Tripo3D** insan büyücü (0.96.0, Yavuz'un yeni tasarımı, T-pozu; doku ikinci UV katmanında) | eski Human_Mage modelinin iskeleti ve animasyonları aktarıldı (`eklemler/buyucu_insan2.json`) + Quaternius asası |
| `buyucu_elf.glb` | **Tripo3D** elf büyücü (0.98.0, Tripo Studio MCP, T-pozu) | eski Human_Mage modelinin iskeleti ve animasyonları aktarıldı (`eklemler/buyucu_elf2.json`) + elf asası |
| `saglikci_insan.glb` | **Tripo3D** insan sağlıkçı (0.96.0, Yavuz'un yeni tasarımı, A-pozu) | eski Human_Priest modelinin iskeleti ve animasyonları aktarıldı (`eklemler/saglikci_insan2.json`) + Quaternius asası |
| `saglikci_elf.glb` | **Tripo3D** elf sağlıkçı (0.98.0, Tripo Studio MCP, T-pozu) | eski Human_Priest modelinin iskeleti ve animasyonları aktarıldı (`eklemler/saglikci_elf2.json`) + Quaternius asası |
| `../NPC/kahya.glb` | Hooded_Monk_Character_Reference | Kâhya (ödüller/görevler NPC'si); sağlıkçının iskeleti ve bekleme animasyonu |
| `../NPC/demirci.glb` | The_Armored_Blacksmith | Demirci; sağlıkçının iskeleti ve bekleme animasyonu |
| `../Gecit/gecit.glb` | Tuff_Ash_Portal | 2,07 milyon → 14 bin üçgen, 5 m |
| `../Doga/Yayla/yayla.glb` | Floating_Meadow_Plateau | 757 bin → 8 bin üçgen; `yayla_kanyon.glb` aynı model, kızıla boyanmış doku |
| `../Doga/Bitki/Meshy_Hus*` | Silver_Birch_Majesty | huş ağacı, fotoğraf kartı (2 üçgen + 1024 px atlas) |
| `../Doga/Bitki/Meshy_Koru*` | Emerald_Grove_Armory | yapraklı ağaç, fotoğraf kartı |
| `../Doga/Bitki/Meshy_Cimen_Kuru*` | Desert_Grass_Oasis | kuru çimen (Bataklık, Kanyon), fotoğraf kartı |
| `../Doga/Bitki/Meshy_Cimen_Yesil*` | Unreal_Grass_Cluster | yeşil çimen (Çayırlar, Orman), fotoğraf kartı |
| `../Doga/Bitki/Meshy_Cimen_Basak*` | Midnight_Grass_Bloom | başaklı çimen, fotoğraf kartı |
| `../Doga/Bitki/Kit_Sogut`, `Kit_BatakAgac`, `Kit_KuruAgac` | Whispering_Wetland_Grove | söğüt, yosunlu bataklık ağacı, kuru ağaç; 2-4 bin üçgen, ortak doku `Kit_Bataklik.jpg` |
| `../Doga/Bitki/Kit_Mantar*`, `Kit_TasYosun`, `Kit_Kutuk*` | Meshy değil (0.157.0) | orman tabanı süsleri: Poly Haven ve ambientCG (CC0) taramaları, mantarlar `tools/meshy/orman_uret.py` ile; ortak doku `Kit_Orman.jpg` |
| `../Doga/Sehir/fener.glb` | Rustic_Lantern_Post | → 3 bin üçgen, 3,2 m; Aurelia'nın yolları ve meydanı |

Karakterlerin iskeleti ve animasyonları Meshy'nin Rigging ve Animation API'sinden (aynı abonelik, Aralık 2026);
silahlar Quaternius "RPG Characters" paketinden (CC0, `KAYNAKLAR.md`).
Dönüştürme: `tools/meshy/` (animasyon.py, portal.py, cards.py; eski Quaternius iskeleti için rig.py). Bu .glb'ler silinirse oyun eski Quaternius modellerine döner.

Tripo3D modelleri (0.61.0) Yavuz'un Tripo hesabıyla üretildi; ücretli planla üretilen modeller ticari kullanılabilir.

Oyuncu karakterlerinin yüzleri (0.274.0) MakeHuman'ın baş modeli, hedefleri ve ten/göz/kaş dokularından (CC0, makehumancommunity.org)
`tools/meshy/yuz_yap.py` ile kuruldu; saç, giysi ve iskelet önceki modelden.
