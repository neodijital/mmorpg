# Meshy.ai modellerini oyuna hazırlama

Meshy'den inen karakterler **iskeletsiz** ve A-pozunda gelir (yalnız mesh + 2048 px dokular). Bu klasördeki
betikler onları telefona uygun `.glb`'ye çevirir. Blender kurmak gerekmez: Blender'ın Python modülü (`pip install bpy`,
Python 3.13) yeterli.

## Karakter (`rig.py`)

Ne yapar:
1. Modeli ayak tabanı yerde, yüzü +Z'ye bakacak şekilde istenen boya (varsayılan 1,85 m) getirir.
2. Quaternius "RPG Characters" iskeletini (`client-godot/Karakterler/Kaynak/*.fbx`) modelin eklemlerine oturtur
   (omuz, dirsek, bilek, kalça, diz, bilek; mesh'ten otomatik bulunur).
3. Deri ağırlıklarını Blender'ın "bone heat" yöntemiyle verir, kolları kaynağın T-pozuna getirip dinlenme pozu yapar.
   Böylece kaynak modelin bütün animasyonları (Idle, Walk, Run, Sword/Dagger/Staff_Attack, Spell1/2, RecieveHit,
   Death) doğrudan çalışır.
4. Kaynak modelin silahını (kılıç, hançer, asa) sağ ele takar.
5. Yalnız renk dokusunu 1024 px JPEG olarak gömer (normal/metal/pürüz haritaları telefonda ısınmaya değmez).

```
python rig.py -- <meshy_texture.fbx> <meshy_texture.png> <Kaynak/Warrior.fbx> Warrior_Sword <Doku/Warrior_Sword_Texture.png> savasci_insan.glb 1.85
```

| Sınıf | Kaynak | Silah objesi | Silah dokusu |
|---|---|---|---|
| Savaşçı | Warrior.fbx | Warrior_Sword | Warrior_Sword_Texture.png |
| Çevik | Rogue.fbx | Rogue_Dagger | Rogue_Dagger_Texture.png |
| Büyücü | Wizard.fbx | Wizard_Staff | Wizard_Staff_Texture.png (elfte `_Elf`) |
| Sağlıkçı | Cleric.fbx | Cleric_Staff | Cleric_Staff_Texture.png |

Çıktıyı `client-godot/Karakterler/<sınıf>_<ırk>.glb` adıyla koy; oyun hazır modelin yerine onu kullanır.
Meshy'de karaktere **"A-pose / T-pose"** seçerek üret; kolları gövdeye yapışık modellerde iskelet oturmaz.

## Geçit ve dekor (`portal.py`)

Meshy'nin yapı/dekor modelleri milyonlarca üçgenle gelir (portal: 2,07 milyon). Betik üçgeni istenen sayıya indirir,
boyu ayarlar, dokuyu 1024 px yapar:

```
python portal.py -- <portal_texture.fbx> <portal_texture.png> gecit.glb 14000 5.0 Gecit
```

Telefon için ölçü: karakter ≤ 10 bin üçgen, tek dekor ≤ 15 bin, doku 1024 px.

## Yayla (arazi süsü)

`portal.py` ile aynı: `python portal.py -- <plateau_texture.fbx> <plateau_texture.png> yayla.glb 8000 1.0 Yayla`
(boy 1 m çıkar; oyun her yaylaya göre ölçekler). Kanyon sürümü için doku önce kızıla boyandı (çimen tonları turuncu-kızıl
toprağa, genel renk kızıla kaydırıldı), sonra aynı komutla `yayla_kanyon.glb`.
