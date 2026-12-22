// Can (HP) ve Mana (MP) iksirlerinin ikonlarını Tripo şişe modellerinden çizer: client-godot/Esya/Ikon/<kod>.png
// (128 px, şeffaf, 1 px koyu dış çizgi). Her model iki kez boyanır: sıvısı kırmızı (can) ve mavi (mana); mantar, deri
// bağ ve metal süs kendi renginde kalır.
//
// Kullanım (depo kökünden):
//   npm i --prefix /tmp/iksir three@0.170        (Playwright + Chromium da gerekir)
//   node tools/esya-ikonlari/iksir_ciz.js <modeller> /tmp/iksir/node_modules/three [çıktı klasörü]
// <modeller>: kucuk/, orta/, buyuk/, dev/ alt klasörleri; her birinde Tripo zip'inin içi (bir .fbx + .fbm/ dokuları).
const { chromium } = require('playwright');
const fs = require('fs'), path = require('path');

const [modeller, three] = process.argv.slice(2);
if (!modeller || !three) { console.error('Kullanım: iksir_ciz.js <modeller> <three klasörü> [çıktı]'); process.exit(1); }
const cikti = process.argv[4] || path.join(__dirname, '..', '..', 'client-godot', 'Esya', 'Ikon');

// yaw: şişenin kameraya dönük yanı (derece). sivi: boyanacak doku pikselleri, h derece (kırmızı için eksi olabilir),
// s ve v 0-1. at: çizilmeyecek kopuk parçalar (taban diski, havada duran kurdele).
// doygun: renk doygunluğu çarpanı (açık renkli camda kırmızı pembeye kaçmasın).
const BOYLAR = {
  kucuk: { yaw: 90, sivi: { h: [75, 196], s: 0.4, v: 0.3 } },
  orta: { yaw: 70, sivi: { h: [-30, 6], s: 0.08, v: 0.42 } },
  buyuk: { yaw: 270, sivi: { h: [-20, 7], s: 0.68, v: 0.4 }, at: 'disk' },
  dev: { yaw: 315, sivi: { h: [150, 260], s: 0.05, v: 0 }, at: 'kurdele', doygun: 1.35 },
};
const RENKLER = { can: 354, mana: 214 };

(async () => {
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] });
  const p = await b.newPage();
  p.on('pageerror', e => { console.error(e); process.exitCode = 1; });
  await p.route('http://iksir/**', r => {
    const u = decodeURIComponent(new URL(r.request().url()).pathname);
    if (u === '/') return r.fulfill({ contentType: 'text/html', body: '<script type="importmap">{"imports":{"three":"/three/build/three.module.js","three/addons/":"/three/examples/jsm/"}}</script>' });
    const f = u.startsWith('/three/') ? path.join(three, u.slice(7)) : path.join(modeller, u);
    if (!fs.existsSync(f)) return r.fulfill({ status: 404 });
    r.fulfill({ contentType: f.endsWith('.js') ? 'text/javascript' : 'application/octet-stream', body: fs.readFileSync(f) });
  });
  await p.goto('http://iksir/');
  for (const [boy, ayar] of Object.entries(BOYLAR)) {
    const dir = path.join(modeller, boy);
    const fbx = fs.readdirSync(dir).find(x => x.endsWith('.fbx')), fbm = fs.readdirSync(dir).find(x => x.endsWith('.fbm'));
    const png = fs.readdirSync(path.join(dir, fbm)).find(x => /color/i.test(x));
    const sonuc = await p.evaluate(ciz, [`/${boy}/${encodeURIComponent(fbx)}`, `/${boy}/${encodeURIComponent(fbm)}/${encodeURIComponent(png)}`, ayar, RENKLER]);
    console.log(boy, 'parçalar:', JSON.stringify(sonuc.parcalar));
    for (const [renk, url] of Object.entries(sonuc.ikonlar))
      fs.writeFileSync(path.join(cikti, `${boy}_${renk}_iksiri.png`), Buffer.from(url.split(',')[1], 'base64'));
  }
  await b.close();
})();

// Tarayıcıda çalışır.
async function ciz([fbxUrl, dokuUrl, ayar, renkler]) {
  const THREE = await import('three');
  const { FBXLoader } = await import('three/addons/loaders/FBXLoader.js');
  const model = await new FBXLoader().loadAsync(fbxUrl);
  model.updateMatrixWorld(true);
  let kaynak; model.traverse(c => { if (c.isMesh) kaynak = c; });
  let geo = kaynak.geometry.index ? kaynak.geometry.toNonIndexed() : kaynak.geometry;
  geo.applyMatrix4(kaynak.matrixWorld);
  geo.rotateX(-Math.PI / 2); // Tripo dışa aktarımı Z yukarı

  // Kopuk parçalar: aynı noktayı paylaşan üçgenler bir parçadır.
  const pos = geo.attributes.position, ata = [], kimlik = new Map(), kose = [];
  const bul = i => { while (ata[i] !== i) i = ata[i] = ata[ata[i]]; return i; };
  for (let i = 0; i < pos.count; i++) {
    const k = [pos.getX(i), pos.getY(i), pos.getZ(i)].map(v => Math.round(v * 100)).join();
    if (!kimlik.has(k)) { kimlik.set(k, ata.length); ata.push(ata.length); }
    kose.push(kimlik.get(k));
  }
  for (let i = 0; i < pos.count; i += 3) { ata[bul(kose[i + 1])] = bul(kose[i]); ata[bul(kose[i + 2])] = bul(kose[i]); }
  const parca = new Map();
  for (let i = 0; i < pos.count; i += 3) {
    const k = bul(kose[i]);
    if (!parca.has(k)) parca.set(k, { ucgen: [], kutu: new THREE.Box3() });
    const q = parca.get(k); q.ucgen.push(i);
    for (let j = 0; j < 3; j++) q.kutu.expandByPoint(new THREE.Vector3().fromBufferAttribute(pos, i + j));
  }
  const liste = [...parca.values()].sort((a, c) => c.ucgen.length - a.ucgen.length);
  const boyut = q => q.kutu.getSize(new THREE.Vector3());
  const kalan = liste.filter((q, i) => {
    const s = boyut(q);
    if (ayar.at === 'disk') return !(s.x > 80 && s.y < 15); // geniş ve yassı taban
    if (ayar.at === 'kurdele') return i === 0; // yalnız şişenin gövdesi
    return true;
  });
  const secili = kalan.flatMap(q => q.ucgen).flatMap(i => [i, i + 1, i + 2]);
  geo.setIndex(secili); geo = geo.toNonIndexed();

  // Dokuyu bir kez oku, her renk için sıvı piksellerinin tonunu değiştir.
  const img = await createImageBitmap(await (await fetch(dokuUrl)).blob(), { resizeWidth: 2048, resizeHeight: 2048 });
  const boya = ton => {
    const c = new OffscreenCanvas(2048, 2048), g = c.getContext('2d'); g.drawImage(img, 0, 0);
    const d = g.getImageData(0, 0, 2048, 2048), a = d.data, { h: [h0, h1], s: s0, v: v0 } = ayar.sivi;
    for (let i = 0; i < a.length; i += 4) {
      const r = a[i], y = a[i + 1], m = a[i + 2], V = Math.max(r, y, m), C = V - Math.min(r, y, m);
      if (!C || C / V < s0 || V / 255 < v0) continue;
      let h = 60 * (V === r ? (y - m) / C : V === y ? 2 + (m - r) / C : 4 + (r - y) / C);
      if (h > h1 && h - 360 >= h0) h -= 360;
      if (h < h0 || h > h1) continue;
      const D = Math.min(V, C * (ayar.doygun || 1));
      const f = n => { const k = (n + ton / 60) % 6; return V - D * Math.max(0, Math.min(k, 4 - k, 1)); };
      a[i] = f(5); a[i + 1] = f(3); a[i + 2] = f(1);
    }
    g.putImageData(d, 0, 0);
    const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 8; return t;
  };

  const N = 1024;
  const r = new THREE.WebGLRenderer({ alpha: true, antialias: true, preserveDrawingBuffer: true }); r.setSize(N, N, false);
  const mat = new THREE.MeshPhysicalMaterial({ roughness: 0.32, clearcoat: 0.6, clearcoatRoughness: 0.2, side: THREE.DoubleSide });
  const dis = new THREE.Group(), ic = new THREE.Mesh(geo, mat), sahne = new THREE.Scene();
  geo.computeBoundingBox(); const o = geo.boundingBox.getCenter(new THREE.Vector3()); geo.translate(-o.x, -o.y, -o.z);
  ic.rotation.y = THREE.MathUtils.degToRad(-ayar.yaw);
  dis.add(ic); dis.rotation.order = 'ZXY'; dis.rotation.set(THREE.MathUtils.degToRad(14), 0, THREE.MathUtils.degToRad(-20));
  sahne.add(dis, new THREE.HemisphereLight(0xffffff, 0x9090a0, 2.2));
  const isik = (x, y, z, g) => { const l = new THREE.DirectionalLight(0xffffff, g); l.position.set(x, y, z); sahne.add(l); };
  isik(-2, 3, 4, 2.6); isik(3, 1, 1, 0.9);
  // Kadraj: ekrandaki kutu 128 pikselin 122'sini doldurur (kalanı dış çizgi ve boşluk).
  dis.updateMatrixWorld(true);
  const k = new THREE.Box3().setFromObject(ic, true), m = k.getCenter(new THREE.Vector3()), s = k.getSize(new THREE.Vector3());
  const R = Math.max(s.x, s.y) / 2 * 128 / 122;
  const kam = new THREE.OrthographicCamera(m.x - R, m.x + R, m.y + R, m.y - R, 1, 1000); kam.position.z = 500;

  const ikonlar = {};
  for (const [ad, ton] of Object.entries(renkler)) {
    mat.map = boya(ton); mat.needsUpdate = true; r.render(sahne, kam);
    let c = r.domElement;
    for (let n = N / 2; n >= 128; n /= 2) { // yarı yarıya küçült: ince ayrıntı kırılmasın
      const y = document.createElement('canvas'); y.width = y.height = n;
      const g = y.getContext('2d'); g.imageSmoothingQuality = 'high'; g.drawImage(c, 0, 0, n, n); c = y;
    }
    const son = document.createElement('canvas'); son.width = son.height = 128;
    const g = son.getContext('2d');
    for (const [x, y] of [[-1, 0], [1, 0], [0, -1], [0, 1], [-0.7, -0.7], [0.7, -0.7], [-0.7, 0.7], [0.7, 0.7]]) g.drawImage(c, x, y);
    g.globalCompositeOperation = 'source-in'; g.fillStyle = '#0c0a10'; g.fillRect(0, 0, 128, 128);
    g.globalCompositeOperation = 'source-over'; g.drawImage(c, 0, 0);
    ikonlar[ad] = son.toDataURL('image/png');
  }
  return { ikonlar, parcalar: liste.map(q => [q.ucgen.length, ...boyut(q).toArray().map(Math.round), kalan.includes(q) ? '' : 'atıldı']) };
}
