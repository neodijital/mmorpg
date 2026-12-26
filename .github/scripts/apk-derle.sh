#!/usr/bin/env bash
# Elvoras Android APK'sını Godot ile komut satırından derler (GitHub Actions bunu kullanır, elle de çalışır).
#
# Gerekenler (ortam değişkeni):
#   GODOT            Godot .NET (mono) editörünün yolu (Godot_v4.8-stable_mono_linux.x86_64)
#   GODOT_TEMPLATES  Godot_v4.8-stable_mono_export_templates.tpz dosyasının yolu
#   ANDROID_SDK      Android SDK klasörü (build-tools ve platform-tools kurulu)
#   JAVA_SDK         JDK 17 klasörü
#   KEYSTORE         diyarlar-debug.keystore dosyasının yolu (bütün sürümler bununla imzalanır)
#   CIKTI            APK'nın yazılacağı klasör
#
# Çıktı: $CIKTI/elvoras-<sürüm>-<kod>.apk. Sürüm ve kod TEK yerden, client-godot/project.godot'tan okunur
# ([application] config/version, config/version_code). APK'nın sürüm adı oradan gelir (export_presets.cfg'de
# version/name boş). Android'in sürüm kodu için boş bırakma yolu yok: export_presets.cfg'deki version/code
# project.godot'taki config/version_code ile aynı olmalı (değilse derlemeden durur; PR'da derleme.yml de bakar).
set -euo pipefail

: "${GODOT:?}" "${GODOT_TEMPLATES:?}" "${ANDROID_SDK:?}" "${JAVA_SDK:?}" "${KEYSTORE:?}" "${CIKTI:?}"
KOK="$(cd "$(dirname "$0")/../.." && pwd)"
PROJE="$KOK/client-godot"

SURUM=$(sed -n 's/^config\/version="\(.*\)"/\1/p' "$PROJE/project.godot")
KOD=$(sed -n 's/^config\/version_code=\([0-9]*\)/\1/p' "$PROJE/project.godot")
if [[ -z "$SURUM" || -z "$KOD" ]]; then echo "project.godot'ta config/version veya config/version_code yok"; exit 1; fi
ONAYAR_KOD=$(sed -n 's/^version\/code=\([0-9]*\)/\1/p' "$PROJE/export_presets.cfg")
if [[ "$KOD" != "$ONAYAR_KOD" ]]; then echo "Sürüm kodu uyuşmuyor: project.godot $KOD, export_presets.cfg $ONAYAR_KOD"; exit 1; fi
echo "Sürüm $SURUM, kod $KOD"

# Dışa aktarma şablonları: tpz içindeki templates/ klasörü Godot'nun beklediği yere
# (klasör adı tpz'deki version.txt'te yazar, ör. 4.8.stable.mono).
GODOT_SURUM=$(unzip -p "$GODOT_TEMPLATES" templates/version.txt | tr -d '[:space:]')
SABLON="$HOME/.local/share/godot/export_templates/$GODOT_SURUM"
if [[ ! -f "$SABLON/android_debug.apk" ]]; then
  GECICI=$(mktemp -d)
  unzip -q "$GODOT_TEMPLATES" -d "$GECICI"
  mkdir -p "$SABLON"
  cp -r "$GECICI"/templates/. "$SABLON/"
  rm -rf "$GECICI"
fi

# Editör ayarları: Android SDK ve Java yolu.
KISA=$(echo "$GODOT_SURUM" | cut -d. -f1-2)                    # ör. 4.8
mkdir -p "$HOME/.config/godot"
cat > "$HOME/.config/godot/editor_settings-$KISA.tres" <<TRES
[gd_resource type="EditorSettings" format=3]

[resource]
export/android/android_sdk_path = "$ANDROID_SDK"
export/android/java_sdk_path = "$JAVA_SDK"
TRES

# İmza: Godot bu ortam değişkenlerini editör ayarlarının yerine kullanır. Hızlı (release) derleme de baştan beri kullanılan
# aynı anahtarla imzalanır; anahtar değişirse telefon güncellemeyi kurmaz, oyuncu uygulamayı silmek zorunda kalır.
export GODOT_ANDROID_KEYSTORE_RELEASE_PATH="$KEYSTORE"
export GODOT_ANDROID_KEYSTORE_RELEASE_USER="androiddebugkey"
export GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD="android"
IMZA="9193ebe8e0335848d6fbc30993d7052c7d79f7e5ad928238ee443001f9abe7f5"   # yayımlanan bütün APK'ların parmak izi (SHA-256)

# İçe aktarma (ilk açılışta .godot/ klasörü oluşur), sonra C# dahil dışa aktarma. --export-release: motorun ve C# kodunun
# hızlandırılmış hâli (0.279.0'a kadar --export-debug'dı; 60 kişilik kalabalıkta kare başına işlemci payı ~%18 azaldı).
# Önbellekten gelen çıktılardan ayarı değişmiş olanlar önce silinir (Godot bunu temiz kopyada fark etmez).
python3 "$KOK/.github/scripts/iceaktarma-tazele.py" "$PROJE"
"$GODOT" --headless --path "$PROJE" --import
mkdir -p "$CIKTI"
APK="$CIKTI/elvoras-$SURUM-$KOD.apk"
"$GODOT" --headless --path "$PROJE" --export-release "Android" "$APK"

if [[ ! -s "$APK" ]]; then echo "APK oluşmadı"; exit 1; fi
APKSIGNER=$(ls -d "$ANDROID_SDK"/build-tools/*/ | sort -V | tail -1)apksigner
"$APKSIGNER" verify --print-certs "$APK" | grep -i "certificate SHA-256" | tee /tmp/imza.txt
if ! grep -q "$IMZA" /tmp/imza.txt; then echo "İmza yayımdakilerle aynı değil: bu APK eskisinin üstüne kurulmaz"; exit 1; fi
ls -la "$APK"
if [[ -n "${GITHUB_OUTPUT:-}" ]]; then
  { echo "surum=$SURUM"; echo "kod=$KOD"; echo "apk=$APK"; } >> "$GITHUB_OUTPUT"
fi
