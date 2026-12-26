#!/usr/bin/env bash
# Yaratık modellerinin sade kademelerini (LOD) yeniden üretir. Canavarlar/ içine yeni model konunca ya da model değişince
# çalıştır (~3 dk): tools/canavar-modelleri/lod/yap.sh   Gerekenler: godot (PATH'te), g++, git.
# Sonuç: Canavarlar/Lod/*.lod ve .glb.import'larda import_script/path; ikisi de depoya girer. Ayrıntı: Canavarlar/lod_ekle.gd
set -euo pipefail
BURASI="$(cd "$(dirname "$0")" && pwd)"; PROJE="$BURASI/../../../client-godot"; G=$(mktemp -d)
git clone -q --depth 1 --branch v1.0 https://github.com/zeux/meshoptimizer.git "$G/mo"
g++ -O2 -w -I"$G/mo/src" -o "$G/sade" "$BURASI/sade.cpp" "$G"/mo/src/*.cpp
mkdir -p "$PROJE/Canavarlar/Lod" "$G/y"
godot --headless --path "$PROJE" --import > "$G/ice1.log" 2>&1
godot --headless --path "$PROJE" -s "$BURASI/dok.gd" -- dok "$G/y" > "$G/dok.log" 2>&1
for f in "$G"/y/*.ham; do "$G/sade" "$f" "${f%.ham}.lod"; done
godot --headless --path "$PROJE" -s "$BURASI/dok.gd" -- topla "$G/y" > "$G/topla.log" 2>&1
sed -i 's#^import_script/path=.*#import_script/path="res://Canavarlar/lod_ekle.gd"#' "$PROJE"/Canavarlar/*.glb.import
for f in "$PROJE"/Canavarlar/*.glb; do rm -f "$PROJE/.godot/imported/$(basename "$f")"-*; done   # .lod değişince Godot kendiliğinden yenilemiyor
godot --headless --path "$PROJE" --import > "$G/ice2.log" 2>&1
grep -h "\[LOD\]" "$G/ice2.log" || echo "Bütün kademeler eklendi."
rm -rf "$G"
