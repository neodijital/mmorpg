# GLB içindeki dokuları küçültür (JPEG): python kucult.py <girdi.glb> <cikti.glb> <px>
import json, struct, sys, io
from PIL import Image
src, dst, px = sys.argv[1], sys.argv[2], int(sys.argv[3])
b = open(src, 'rb').read()
L = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + L])
binoff = 20 + L + 8; binlen = struct.unpack('<I', b[20 + L:24 + L])[0]; data = b[binoff:binoff + binlen]
views = j['bufferViews']
imgview = {im['bufferView']: k for k, im in enumerate(j['images'])}
out = bytearray(); 
for vi, v in enumerate(views):
    chunk = data[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']]
    if vi in imgview:
        im = Image.open(io.BytesIO(chunk)).convert('RGB'); im.thumbnail((px, px), Image.LANCZOS)
        o = io.BytesIO(); im.save(o, 'JPEG', quality=85); chunk = o.getvalue()
        j['images'][imgview[vi]]['mimeType'] = 'image/jpeg'
    while len(out) % 4: out.append(0)
    v['byteOffset'] = len(out); v['byteLength'] = len(chunk); out += chunk
while len(out) % 4: out.append(0)
j['buffers'][0]['byteLength'] = len(out)
js = json.dumps(j, separators=(',', ':')).encode()
while len(js) % 4: js += b' '
glb = struct.pack('<III', 0x46546C67, 2, 12 + 8 + len(js) + 8 + len(out)) + struct.pack('<II', len(js), 0x4E4F534A) + js + struct.pack('<II', len(out), 0x004E4942) + out
open(dst, 'wb').write(glb)
print(dst, len(glb) // 1024, 'KB')
