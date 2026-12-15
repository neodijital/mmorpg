#!/bin/bash
# Meshy API: karakteri rig'le, animasyonları iste, dosyaları indir.
# Anahtar ortam değişkeninden okunur, hiçbir dosyaya yazılmaz:  export MESHY_API_KEY=msy_...
# Kullanım: meshy_api.sh <karakter.glb> <sinif: savasci|cevik|buyucu|saglikci> <cikti_klasoru>
# Çıktı: <klasor>/rig.glb walk.glb run.glb anim.glb  →  sonra animasyon.py
set -e
GLB=$1; CLS=$2; OUT=$3; mkdir -p "$OUT"
K="${MESHY_API_KEY:?MESHY_API_KEY yok}"
API=https://api.meshy.ai/openapi/v1
j() { python3 -c "import json,sys;d=json.load(sys.stdin);print(eval(sys.argv[1]))" "$1"; }
wait_task() { while :; do r=$(curl -sS "$API/$1/$2" -H "Authorization: Bearer $K"); s=$(echo "$r" | j "d['status']");
  [ "$s" = SUCCEEDED ] && { echo "$r"; return; }; [ "$s" = FAILED -o "$s" = CANCELED ] && { echo "$r" >&2; exit 1; }; sleep 10; done; }
python3 -c "import json,base64,sys;print(json.dumps({'model_url':'data:application/octet-stream;base64,'+base64.b64encode(open(sys.argv[1],'rb').read()).decode(),'height_meters':1.85}))" "$GLB" > "$OUT/_req.json"
rig=$(curl -sS -X POST $API/rigging -H "Authorization: Bearer $K" -H "Content-Type: application/json" --data @"$OUT/_req.json" | j "d['result']"); rm "$OUT/_req.json"
r=$(wait_task rigging $rig)
curl -sS -o "$OUT/rig.glb" "$(echo "$r" | j "d['result']['rigged_character_glb_url']")"
curl -sS -o "$OUT/walk.glb" "$(echo "$r" | j "d['result']['basic_animations']['walking_glb_url']")"
curl -sS -o "$OUT/run.glb" "$(echo "$r" | j "d['result']['basic_animations']['running_glb_url']")"
# Kütüphane kimlikleri: 0 Idle, 89 Combat Stance, 30 Casual Walk, 14 Run 2, 178 Hit Reaction, 189 Dying Backwards
case $CLS in
  savasci) X="219,242,92";;   # Right-hand Sword Slash, Charged Slash, Double Combo Attack
  cevik) X="240,97,91";;      # Thrust Slash, Left Slash, Double Blade Spin
  buyucu) X="129,125,130";;   # Mage Spell Cast, Charged Spell Cast, Mage Spell Cast 1
  saglikci) X="131,126,132";; # Mage Spell Cast 2, Charged Spell Cast 1, Mage Spell Cast 3
esac
an=$(curl -sS -X POST $API/animations -H "Authorization: Bearer $K" -H "Content-Type: application/json" \
  -d "{\"rig_task_id\":\"$rig\",\"action_ids\":[0,89,30,14,178,189,$X]}" | j "d['result']")
r=$(wait_task animations $an)
curl -sS -o "$OUT/anim.glb" "$(echo "$r" | j "d['result']['animation_glb_url']")"
echo "hazır: $OUT (rig $rig, animasyon $an)"
