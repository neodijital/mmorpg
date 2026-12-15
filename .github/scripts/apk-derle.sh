#!/usr/bin/env bash
# Diyarlar Android APK'sını Godot ile komut satırından derler (GitHub Actions bunu kullanır, elle de çalışır).
#
# Gerekenler (ortam değişkeni):
#   GODOT            Godot .NET (mono) editörünün yolu (Godot_v4.8-stable_mono_linux.x86_64)
#   GODOT_TEMPLATES  Godot_v4.8-stable_mono_export_templates.tpz dosyasının yolu
#   ANDROID_SDK      Android SDK klasörü (build-tools ve platform-tools kurulu)
#   JAVA_SDK         JDK 17 klasörü
#   KEYSTORE         diyarlar-debug.keystore dosyasının yolu (bütün sürümler bununla imzalanır)
#   CIKTI            APK'nın yazılacağı klasör
#
# Çıktı: $CIKTI/diyarlar-<sürüm>-<kod>.apk. Sürüm ve kod client-godot/export_presets.cfg'den okunur;
# Scripts/Settings.cs'teki AppVersionName/AppVersionCode ile aynı değilse derlemeden durur.
set -euo pipefail

: "${GODOT:?}" "${GODOT_TEMPLATES:?}" "${ANDROID_SDK:?}" "${JAVA_SDK:?}" "${KEYSTORE:?}" "${CIKTI:?}"
KOK="$(cd "$(dirname "$0")/../.." && pwd)"
PROJE="$KOK/client-godot"

SURUM=$(sed -n 's/^version\/name="\(.*\)"/\1/p' "$PROJE/export_presets.cfg")
KOD=$(sed -n 's/^version\/code=\([0-9]*\)/\1/p' "$PROJE/export_presets.cfg")
AYAR_SURUM=$(sed -n 's/.*AppVersionName *= *"\(.*\)".*/\1/p' "$PROJE/Scripts/Settings.cs")
AYAR_KOD=$(sed -n 's/.*AppVersionCode *= *\([0-9]*\).*/\1/p' "$PROJE/Scripts/Settings.cs")
if [[ -z "$SURUM" || -z "$KOD" ]]; then echo "export_presets.cfg'de version/name veya version/code yok"; exit 1; fi
if [[ "$SURUM" != "$AYAR_SURUM" || "$KOD" != "$AYAR_KOD" ]]; then
  echo "Sürüm uyuşmuyor: export_presets.cfg $SURUM ($KOD), Settings.cs $AYAR_SURUM ($AYAR_KOD)"; exit 1
fi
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

# İmza: Godot bu ortam değişkenlerini editör ayarlarının yerine kullanır.
export GODOT_ANDROID_KEYSTORE_DEBUG_PATH="$KEYSTORE"
export GODOT_ANDROID_KEYSTORE_DEBUG_USER="androiddebugkey"
export GODOT_ANDROID_KEYSTORE_DEBUG_PASSWORD="android"

# İçe aktarma (ilk açılışta .godot/ klasörü oluşur), sonra C# dahil dışa aktarma.
"$GODOT" --headless --path "$PROJE" --import
mkdir -p "$CIKTI"
APK="$CIKTI/diyarlar-$SURUM-$KOD.apk"
"$GODOT" --headless --path "$PROJE" --export-debug "Android" "$APK"

if [[ ! -s "$APK" ]]; then echo "APK oluşmadı"; exit 1; fi
APKSIGNER=$(ls -d "$ANDROID_SDK"/build-tools/*/ | sort -V | tail -1)apksigner
"$APKSIGNER" verify --print-certs "$APK" | grep -i "SHA-256" | head -1
ls -la "$APK"
if [[ -n "${GITHUB_OUTPUT:-}" ]]; then
  { echo "surum=$SURUM"; echo "kod=$KOD"; echo "apk=$APK"; } >> "$GITHUB_OUTPUT"
fi
