# GLB'den istenmeyen animasyonları atar, dokuları en çok N px'e küçültür, kullanılmayan veriyi temizler.
# Kullanım: python3 -I tools/canavar-modelleri/glb_kirp.py giris.glb cikis.glb "Idle,Walking_A,..." [max_px]
import json, struct, sys, io
from PIL import Image

src, dst, keep = sys.argv[1], sys.argv[2], sys.argv[3].split(",")
maxpx = int(sys.argv[4]) if len(sys.argv) > 4 else 512
data = open(src, "rb").read()
jl = struct.unpack("<I", data[12:16])[0]
j = json.loads(data[20:20 + jl])
off = 20 + jl
bl = struct.unpack("<I", data[off:off + 4])[0]
binb = data[off + 8: off + 8 + bl]

anims = [a for a in j.get("animations", []) if a["name"] in keep]
missing = set(keep) - {a["name"] for a in anims}
if missing: print("UYARI: bulunamayan animasyonlar:", missing)
j["animations"] = anims

used_acc = set()
for m in j.get("meshes", []):
    for p in m["primitives"]:
        used_acc.update(p["attributes"].values())
        if "indices" in p: used_acc.add(p["indices"])
        for t in p.get("targets", []): used_acc.update(t.values())
for s in j.get("skins", []):
    if "inverseBindMatrices" in s: used_acc.add(s["inverseBindMatrices"])
for a in anims:
    for sm in a["samplers"]:
        used_acc.add(sm["input"]); used_acc.add(sm["output"])
acc_map = {}
new_acc = []
for i, a in enumerate(j["accessors"]):
    if i in used_acc:
        acc_map[i] = len(new_acc); new_acc.append(a)
used_bv = {a["bufferView"] for a in new_acc if "bufferView" in a}
for im in j.get("images", []):
    if "bufferView" in im: used_bv.add(im["bufferView"])

# Dokuları küçült (bufferView içeriğini değiştir).
bv_data = {}
for i, bv in enumerate(j["bufferViews"]):
    if i in used_bv:
        o = bv.get("byteOffset", 0)
        bv_data[i] = binb[o:o + bv["byteLength"]]
for im in j.get("images", []):
    if "bufferView" in im:
        img = Image.open(io.BytesIO(bv_data[im["bufferView"]]))
        if max(img.size) > maxpx:
            k = maxpx / max(img.size)
            img = img.resize((max(1, int(img.size[0] * k)), max(1, int(img.size[1] * k))), Image.LANCZOS)
            out = io.BytesIO(); img.save(out, "PNG", optimize=True)
            bv_data[im["bufferView"]] = out.getvalue()
            im["mimeType"] = "image/png"

bv_map = {}
new_bv = []
blob = bytearray()
for i, bv in enumerate(j["bufferViews"]):
    if i not in used_bv: continue
    while len(blob) % 4: blob.append(0)
    nb = dict(bv); nb["byteOffset"] = len(blob); nb["byteLength"] = len(bv_data[i]); nb["buffer"] = 0
    blob += bv_data[i]
    bv_map[i] = len(new_bv); new_bv.append(nb)
for a in new_acc:
    if "bufferView" in a: a["bufferView"] = bv_map[a["bufferView"]]
for im in j.get("images", []):
    if "bufferView" in im: im["bufferView"] = bv_map[im["bufferView"]]
for m in j.get("meshes", []):
    for p in m["primitives"]:
        p["attributes"] = {k: acc_map[v] for k, v in p["attributes"].items()}
        if "indices" in p: p["indices"] = acc_map[p["indices"]]
        if "targets" in p: p["targets"] = [{k: acc_map[v] for k, v in t.items()} for t in p["targets"]]
for s in j.get("skins", []):
    if "inverseBindMatrices" in s: s["inverseBindMatrices"] = acc_map[s["inverseBindMatrices"]]
for a in anims:
    for sm in a["samplers"]:
        sm["input"] = acc_map[sm["input"]]; sm["output"] = acc_map[sm["output"]]
j["accessors"] = new_acc
j["bufferViews"] = new_bv
while len(blob) % 4: blob.append(0)
j["buffers"] = [{"byteLength": len(blob)}]
js = json.dumps(j, separators=(",", ":")).encode()
while len(js) % 4: js += b" "
out = bytearray(b"glTF") + struct.pack("<II", 2, 12 + 8 + len(js) + 8 + len(blob))
out += struct.pack("<I", len(js)) + b"JSON" + js + struct.pack("<I", len(blob)) + b"BIN\x00" + blob
open(dst, "wb").write(out)
tri = sum(j["accessors"][p["indices"]]["count"] // 3 for m in j["meshes"] for p in m["primitives"] if "indices" in p)
print(dst, len(out) // 1024, "KB, üçgen", tri, "animasyon", [a["name"] for a in anims])
