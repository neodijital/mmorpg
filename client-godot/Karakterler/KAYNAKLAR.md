# Oyuncu karakter modelleri: kaynaklar ve lisanslar

**RPG Characters (Kasım 2020), yazar: Quaternius** — https://quaternius.com ,
lisans [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) (paketin kendi `Kaynak/License.txt` dosyası):
ücretli oyunda da serbestçe kullanılır, değiştirilir; isim vermek zorunlu değil.
Alındığı arşiv: GitHub `zuujis-cc0/opengameart-quaternius-3d-art` → `lowpoly-rpg-characters` (OpenGameArt kopyası,
dosyalar değiştirilmeden ve SHA-256'larıyla saklanıyor).

| Dosya | Paketteki adı | Oyunda |
|---|---|---|
| `Kaynak/Warrior.fbx` | Warrior | Savaşçı (insan ve elf) |
| `Kaynak/Rogue.fbx` | Rogue | Çevik (insan); hançeri ve hançer animasyonları elf çevikte de |
| `Kaynak/Ranger.fbx` | Ranger | Çevik (elf) gövdesi; kukuletası elf büyücüde |
| `Kaynak/Wizard.fbx` | Wizard | Büyücü (insan ve elf) |
| `Kaynak/Cleric.fbx` | Cleric | Sağlıkçı (insan ve elf) |
| `Doku/<Ad>_Texture.png` | aynı | Paketteki dokular (yay dokusu `Bow_Texture.png` adıyla) |
| `Doku/<Ad>_Texture_Elf.png` | — | Paketteki dokulardan **üretildi**: `tools/karakter-modelleri/elf_doku.py` (renk değişimi) |

Altı modelin hepsi aynı iskeleti kullanır; animasyonlar modellerin içinde: Idle, Walk, Run, Sword_Attack,
Dagger_Attack, Staff_Attack, Spell1/2, RecieveHit, Death ve diğerleri.

Elf görünüşü kodla yapılır (`Scripts/Entities/CharacterView.cs`): %14 daha ince, %5 daha uzun gövde, başa takılan sivri kulaklar,
açık ten ve elf dokuları (orman yeşili, zümrüt, gümüş-yeşil zırh, altın-taba deri). Elf büyücünün sakalı yok, yerine kukuleta.
