# Canavar ve sandık modelleri (Meshy.ai)

Yavuz'un Meshy.ai aboneliğiyle üretildi (Aralık 2026); ücretli abonelikle üretilen modeller ticari oyunda kullanılabilir.
Hepsi iskeletsiz; hareketleri kod verir (`Scripts/Game/EntityVisuals.cs → MonsterView`). Hazırlama: `tools/meshy/canavar.py`.

| Dosya | Meshy modeli | Üçgen (önce → sonra) | Kullanan canavarlar |
|---|---|---|---|
| `yaban_domuzu.glb` | Tusker_of_the_Wild | 3,3 bin | Yaban Domuzu |
| `boz_kurt.glb` | giant_mythical_white_wolf | 4,6 milyon → 8 bin | Gri Kurt (griye boyalı), Sürü Lideri Kurt (koyu) |
| `dev_orumcek.glb` | Emberclaw_Scorpion (örümcek) | 4,0 milyon → 8 bin | Dev Örümcek |
| `boz_ayi.glb` | model_20260821 | 3,3 bin | Boz Ayı, Kara Ayı (koyu) |
| `orman_goblini.glb` | Dungeon_Goblin_Warlord | 3,0 milyon → 8 bin | Orman Goblini, Goblin Okçusu, Goblin Şamanı, Goblin Kralı (renk farkıyla) |
| `tas_dev.glb` | RockGolemCreature3D | 5,9 milyon → 9,5 bin | Taş Dev |
| `sandik.glb` | Rune_etched_Treasure | 32 bin → 4 bin | ölen canavarın ganimet sandığı, etkinlik hazinesi |
| `bataklik_trolu.glb` | Siege_Colossus_Tower_Shield | → 8 bin | Bataklık Trolü (yeşile çalan), Trol Şefi (koyu) |
| `ork_savascisi.glb` | Armored_Orc_Warrior | → 8 bin | Ork Savaşçısı, Ork Savaş Beyi (altın tonlu) |
| `ork_okcusu.glb` | Hobgoblin_Archer | → 8 bin | Ork Okçusu |
| `harpi.glb` | Grimfeather_Wanderer | → 8 bin | Harpi, Kanyon Akbabası (kahveye çalan) |
| `alev_kartali.glb` | Emberwing_Harbinger | → 8 bin | Alev Kartalı |
| `kara_cam_akrebi.glb` | Molten_Scorpion | → 8 bin | Kara Cam Akrebi, Kum Akrebi (soluk), Dev Akrep |
| `ates_semenderi.glb` | Spined_Sentinel | → 8 bin | Ateş Semenderi (turuncu), Yaşlı Semender (kızıl) |

Hepsi `canavar.py` ile 8 bin üçgene indirildi, dosyada son boylarında (trol 2,0 m, ork 1,8, okçu 1,7, harpi 1,8, kartal 1,6,
akrep 0,9, semender 0,7; yaml'daki `boyut` bunun üstüne çarpılır). Gömülü dokunun adı model adına çevrildi ki Godot
`<ad>_<ad>.jpg` olarak çıkarsın. Görmek için `--oto-test --canavarlar2`.
