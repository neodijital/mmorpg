// Scroll'ların (yükseltme, takı birleştirme, buff) ve Koruma Tılsımı'nın ikonlarını dört Tripo modelinden çizer:
// client-godot/Esya/Ikon/<kod>.png (128 px, şeffaf, 1 px koyu dış çizgi). Yükseltme scroll'ları zeminsiz, kurdeleli rulodur;
// buff scroll'ları (SC) ilk bakışta ayrılsın diye çerçeveli, renkli zeminli karedir. Mühür, yüzük, ışıma ve alevler
// burada eklenir.
//
// Kullanım (depo kökünden):
//   npm i --prefix /tmp/iksir three@0.170        (Playwright + Chromium da gerekir)
//   node tools/esya-ikonlari/scroll_ciz.js <modeller> /tmp/iksir/node_modules/three [çıktı klasörü] [kod1,kod2]
// <modeller>: scroll.glb, tilsim.glb, el.glb ve ferman.glb (Tripo dışa aktarımı, meshopt sıkıştırmalı olabilir).
const { chromium } = require('playwright');
const fs = require('fs'), path = require('path');

const [modeller, three, hedef, sadece] = process.argv.slice(2);
if (!modeller || !three) { console.error('Kullanım: scroll_ciz.js <modeller> <three klasörü> [çıktı] [kod,...]'); process.exit(1); }
const cikti = hedef || path.join(__dirname, '..', '..', 'client-godot', 'Esya', 'Ikon');

// renk: ışıma ve mühür. ton: kurdelenin renk tonu (derece). guc: ışıma gücü (0-1). simsek: çakan şimşek sayısı; sınıf
// yükseldikçe artar. muhur: sol üstte kabartmalı mühür (sağ altta çanta adet yazar), metal: çerçevesi. yuzuk: mühür yerine taşlı yüzük.
// kare: SC zemini [orta, kenar] rengi; model: el (scroll tutan zırhlı yumruk) ya da ferman (açık parşömen).
const IKONLAR = {
  hafif_parsomen: { renk: '#35c04a', ton: 128, guc: 0.6, simsek: 2 },
  orta_parsomen: { renk: '#2f86ff', ton: 214, guc: 0.75, simsek: 4 },
  yuksek_parsomen: { renk: '#b03cff', ton: 280, guc: 0.9, simsek: 6 },
  yuce_parsomen: { renk: '#ffae14', ton: 42, guc: 1, simsek: 9, muhur: 'yildiz', metal: 'altin' },
  birlestirme_parsomen: { renk: '#ff5cc8', ton: 322, guc: 0.6, simsek: 0, yuzuk: true },
  atak_sc: { renk: '#ff7a1c', kare: ['#ffc23a', '#8a1204'], model: 'el', metal: 'altin' },
  defans_sc: { renk: '#4aa8ff', kare: ['#4f9dff', '#081a5c'], model: 'ferman', muhur: 'kalkan', metal: 'altin' },
  can_sc: { renk: '#4be060', kare: ['#4fdc58', '#05400f'], model: 'ferman', muhur: 'kalp', metal: 'altin' },
  duello_can_sc: { renk: '#4be060', kare: ['#4fdc58', '#05400f'], model: 'ferman', muhur: 'kalp', metal: 'gumus' },
  duello_defans_sc: { renk: '#4aa8ff', kare: ['#4f9dff', '#081a5c'], model: 'ferman', muhur: 'kalkan', metal: 'gumus' },
  koruma_tilsimi: { renk: '#25d8c4', guc: 0.6, simsek: 0, tilsim: true },
};

(async () => {
  const b = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] });
  const p = await b.newPage();
  p.on('pageerror', e => { console.error(e); process.exitCode = 1; });
  await p.route('http://ikon/**', r => {
    const u = new URL(r.request().url()).pathname;
    if (u === '/') return r.fulfill({ contentType: 'text/html', body: '<script type="importmap">{"imports":{"three":"/three/build/three.module.js","three/addons/":"/three/examples/jsm/"}}</script>' });
    const f = u.startsWith('/three/') ? path.join(three, u.slice(7)) : path.join(modeller, u);
    if (!fs.existsSync(f)) return r.fulfill({ status: 404 });
    r.fulfill({ contentType: f.endsWith('.js') ? 'text/javascript' : 'application/octet-stream', body: fs.readFileSync(f) });
  });
  await p.goto('http://ikon/');
  const secili = Object.entries(IKONLAR).filter(([k]) => !sadece || sadece.split(',').includes(k));
  const sonuc = await p.evaluate(ciz, secili);
  for (const [kod, url] of Object.entries(sonuc)) fs.writeFileSync(path.join(cikti, kod + '.png'), Buffer.from(url.split(',')[1], 'base64'));
  console.log(Object.keys(sonuc).length + ' ikon -> ' + cikti);
  await b.close();
})();

// Tarayıcıda çalışır.
async function ciz(liste) {
  const THREE = await import('three');
  const { RoomEnvironment } = await import('three/addons/environments/RoomEnvironment.js');
  const { GLTFLoader } = await import('three/addons/loaders/GLTFLoader.js');
  const { MeshoptDecoder } = await import('three/addons/libs/meshopt_decoder.module.js');
  const N = 1024, V = (x, y, z = 0) => new THREE.Vector3(x, y, z);
  let tohum = 1;
  const rast = () => { tohum = (tohum * 16807) % 2147483647; return tohum / 2147483647; }; // her çalıştırmada aynı çizim

  const r = new THREE.WebGLRenderer({ alpha: true, antialias: true, preserveDrawingBuffer: true });
  r.setSize(N, N, false);
  const ortam = new THREE.PMREMGenerator(r).fromScene(new RoomEnvironment(), 0.03).texture;

  const yukle = async ad => { // ortalanmış, boyu 1 birim
    const m = (await new GLTFLoader().setMeshoptDecoder(MeshoptDecoder).loadAsync(`/${ad}.glb`)).scene, g = new THREE.Group();
    m.position.sub(new THREE.Box3().setFromObject(m, true).getCenter(V(0, 0))); g.add(m); return g;
  };
  const MODEL = { scroll: await yukle('scroll'), tilsim: await yukle('tilsim'), el: await yukle('el'), ferman: await yukle('ferman') };
  MODEL.ferman.traverse(c => { if (c.isMesh) c.material.map = eskit(c.material.map); });

  function eskit(harita) { // fermanın kızıl kumaşını eskimiş parşömen rengine çevirir; altın uçlar kalır
    const im = harita.image, c = document.createElement('canvas'); c.width = im.width; c.height = im.height;
    const g = c.getContext('2d'); g.drawImage(im, 0, 0); const d = g.getImageData(0, 0, c.width, c.height), a = d.data;
    for (let i = 0; i < a.length; i += 4) {
      const R = a[i], G = a[i + 1], B = a[i + 2], C = R - Math.min(G, B);
      if (C <= 0 || C / R < 0.45 || (G - B) / C > 0.3) continue;
      const k = Math.min(1, R / 200) ** 1.4; a[i] = 238 * k; a[i + 1] = 200 * k; a[i + 2] = 135 * k;
    }
    g.putImageData(d, 0, 0); const t = harita.clone(); t.source = new THREE.Source(c); t.needsUpdate = true; return t;
  }

  let kaplama; MODEL.scroll.traverse(c => { if (c.isMesh) kaplama = c.material; });
  const hamDoku = kaplama.map;
  function kurdeleBoya(ton) { // yalnız kızıl kurdele piksellerinin tonunu değiştirir
    const im = hamDoku.image, c = document.createElement('canvas'); c.width = im.width; c.height = im.height;
    const g = c.getContext('2d'); g.drawImage(im, 0, 0); const d = g.getImageData(0, 0, c.width, c.height), a = d.data;
    for (let i = 0; i < a.length; i += 4) {
      const R = a[i], G = a[i + 1], B = a[i + 2], M = Math.max(R, G, B), C = M - Math.min(R, G, B);
      if (M !== R || C / M < 0.55 || (G - B) / C > 0.2) continue; // kâğıt turuncuya kaçar: G belirgin biçimde B'den büyük
      const P = Math.min(255, M * 1.15), D = P * C / M, f = n => { const k = (n + ton / 60) % 6; return P - D * Math.max(0, Math.min(k, 4 - k, 1)); };
      a[i] = f(5); a[i + 1] = f(3); a[i + 2] = f(1);
    }
    g.putImageData(d, 0, 0);
    const t = hamDoku.clone(); t.source = new THREE.Source(c); t.needsUpdate = true; return t;
  }

  const METAL = {
    altin: new THREE.MeshStandardMaterial({ color: '#f2b63c', metalness: 0.9, roughness: 0.28 }),
    gumus: new THREE.MeshStandardMaterial({ color: '#dfe6ee', metalness: 0.9, roughness: 0.25 }),
  };
  function sekil(ad) { // mühür kabartmaları, yaklaşık 1 birim yarıçap
    const s = new THREE.Shape();
    if (ad === 'kalp') { s.moveTo(0, -0.85); s.bezierCurveTo(-0.5, -0.4, -0.95, -0.05, -0.9, 0.38); s.bezierCurveTo(-0.85, 0.85, -0.2, 0.9, 0, 0.42); s.bezierCurveTo(0.2, 0.9, 0.85, 0.85, 0.9, 0.38); s.bezierCurveTo(0.95, -0.05, 0.5, -0.4, 0, -0.85); }
    if (ad === 'kalkan') { s.moveTo(0, 0.9); s.quadraticCurveTo(0.4, 0.65, 0.78, 0.68); s.quadraticCurveTo(0.85, -0.35, 0, -0.95); s.quadraticCurveTo(-0.85, -0.35, -0.78, 0.68); s.quadraticCurveTo(-0.4, 0.65, 0, 0.9); }
    if (ad === 'yildiz') for (let i = 0; i < 10; i++) { const a = Math.PI / 2 + i * Math.PI / 5, R = i % 2 ? 0.42 : 1; i ? s.lineTo(Math.cos(a) * R, Math.sin(a) * R) : s.moveTo(Math.cos(a) * R, Math.sin(a) * R); }
    s.closePath(); return s;
  }
  const kabart = (s, d, mat, pah = 0.07) => new THREE.Mesh(new THREE.ExtrudeGeometry(s, { depth: d, bevelThickness: pah, bevelSize: pah, bevelSegments: 4, curveSegments: 24 }), mat);

  function muhur(o, koyuluk) { // metal çerçeveli yuvarlak mühür, ortasında kabartma
    const m = new THREE.Group(), R = 1.42;
    const disk = new THREE.Mesh(new THREE.CylinderGeometry(R, R, 0.25, 64), new THREE.MeshStandardMaterial({ color: new THREE.Color(o.renk).multiplyScalar(koyuluk), roughness: 1, envMapIntensity: 0.25 })); disk.rotation.x = Math.PI / 2; m.add(disk);
    m.add(new THREE.Mesh(new THREE.TorusGeometry(R, 0.17, 20, 72), METAL[o.metal]));
    const s = kabart(sekil(o.muhur), 0.16, METAL[o.metal]); s.position.z = 0.12; m.add(s);
    return m;
  }

  function scroll(o) {
    const dis = new THREE.Group(), g = new THREE.Group();
    kaplama.map = kurdeleBoya(o.ton); kaplama.needsUpdate = true;
    MODEL.scroll.rotation.set(0, -0.85, 0); g.add(MODEL.scroll); g.rotation.set(0.6, 0, 0.42, 'ZXY'); dis.add(g);
    if (o.muhur) {
      const m = muhur(o, 0.16);
      m.scale.setScalar(0.15); m.rotation.set(-0.12, -0.12, 0); m.position.set(-0.2, 0.2, 0.8); dis.add(m);
    }
    if (o.yuzuk) {
      const m = new THREE.Group(); m.add(new THREE.Mesh(new THREE.TorusGeometry(1.15, 0.2, 24, 72), METAL.altin));
      const yuva = new THREE.Mesh(new THREE.CylinderGeometry(0.62, 0.35, 0.4, 8), METAL.altin); yuva.position.y = 1.4; m.add(yuva);
      const t = new THREE.Mesh(new THREE.OctahedronGeometry(0.72, 1), new THREE.MeshPhysicalMaterial({ color: o.renk, roughness: 0.05, flatShading: true, clearcoat: 1, emissive: o.renk, emissiveIntensity: 0.25 })); t.position.y = 1.95; m.add(t);
      m.scale.setScalar(0.155); m.rotation.set(0, 0.45, 0.3); m.position.set(-0.22, 0.13, 0.8); dis.add(m);
    }
    return dis;
  }

  function sc(o) {
    const g = new THREE.Group();
    if (o.model === 'el') { MODEL.el.rotation.set(0, -0.95, 0); g.add(MODEL.el); g.rotation.set(0.15, 0, 0.3, 'ZXY'); return g; }
    MODEL.ferman.rotation.set(0, -Math.PI / 2, 0); g.add(MODEL.ferman);
    const m = muhur({ ...o, renk: o.kare[1] }, 1); m.scale.setScalar(0.235); m.position.set(-0.01, 0, 0.12); g.add(m);
    g.rotation.set(0.12, 0.3, -0.12, 'ZXY'); return g;
  }

  // SC zemini: ortadan kenara koyulaşan renk ve ortadan yükselen alev dilleri.
  function kareZemin(o) {
    const [c, g] = tuval(N), h = g.createRadialGradient(N / 2, N * 0.5, N * 0.05, N / 2, N / 2, N * 0.68);
    h.addColorStop(0, o.kare[0]); h.addColorStop(1, o.kare[1]); g.fillStyle = h; g.fillRect(0, 0, N, N);
    g.globalCompositeOperation = 'lighter'; g.filter = 'blur(10px)';
    for (let i = 0; i < 46; i++) {
      const a = rast() * 2 * Math.PI, u = N * (0.3 + rast() * 0.32), w = 0.03 + rast() * 0.05, x = N / 2, y = N / 2;
      g.fillStyle = o.renk + '38'; g.beginPath(); g.moveTo(x, y);
      g.quadraticCurveTo(x + Math.cos(a - w * 3) * u * 0.6, y + Math.sin(a - w * 3) * u * 0.6, x + Math.cos(a) * u, y + Math.sin(a) * u);
      g.quadraticCurveTo(x + Math.cos(a + w * 3) * u * 0.6, y + Math.sin(a + w * 3) * u * 0.6, x, y); g.fill();
    }
    return c;
  }
  function kareCerceve(g, metal) { // 128 px üstüne: koyu dış çizgi, metal şerit
    const [d, o, k] = metal === 'altin' ? ['#fff0a8', '#e0a02c', '#7a4a08'] : ['#ffffff', '#b9c4d2', '#566273'];
    const l = g.createLinearGradient(0, 0, 128, 128); l.addColorStop(0, d); l.addColorStop(0.45, o); l.addColorStop(1, k);
    const cizgi = (p, w, r) => { g.lineWidth = w; g.strokeStyle = r; g.beginPath(); g.roundRect(p, p, 128 - 2 * p, 128 - 2 * p, 11 - p); g.stroke(); };
    cizgi(3.5, 7, '#0c0a10'); cizgi(4, 4, l);
  }

  function tilsim() {
    const g = new THREE.Group(); MODEL.tilsim.rotation.set(0, -Math.PI / 2, 0); g.add(MODEL.tilsim); g.rotation.set(-0.1, 0.18, -0.12); return g;
  }

  function simsek(g, a, b, renk, kalin) { // orta noktası rastgele kayan kırık çizgi
    let n = [a, b];
    for (let k = 0, s = Math.hypot(b[0] - a[0], b[1] - a[1]) * 0.2; k < 4; k++, s /= 2) n = n.flatMap((q, i) => i ? [[(q[0] + n[i - 1][0]) / 2 + (rast() - 0.5) * 2 * s, (q[1] + n[i - 1][1]) / 2 + (rast() - 0.5) * 2 * s], q] : [q]);
    const yol = () => { g.beginPath(); n.forEach((q, i) => i ? g.lineTo(...q) : g.moveTo(...q)); g.stroke(); };
    g.lineCap = g.lineJoin = 'round'; g.shadowColor = renk; g.shadowBlur = 26; g.strokeStyle = renk; g.lineWidth = kalin * 2.4; yol(); yol();
    g.shadowBlur = 0; g.strokeStyle = '#fffbe8'; g.lineWidth = kalin; yol();
  }
  const tuval = n => { const c = document.createElement('canvas'); c.width = c.height = n; const g = c.getContext('2d'); g.imageSmoothingQuality = 'high'; return [c, g]; };
  const kucult = c => { while (c.width > 128) { const [y, g] = tuval(c.width / 2); g.drawImage(c, 0, 0, y.width, y.width); c = y; } return c; };

  const disCizgi = (z, kc) => {
    for (const [x, y] of [[-1, 0], [1, 0], [0, -1], [0, 1], [-0.7, -0.7], [0.7, -0.7], [-0.7, 0.7], [0.7, 0.7]]) z.drawImage(kc, x, y);
    z.globalCompositeOperation = 'source-in'; z.fillStyle = '#0c0a10'; z.fillRect(0, 0, 128, 128);
  };

  const sonuc = {};
  for (const [kod, o] of liste) {
    tohum = 7;
    const sahne = new THREE.Scene(); sahne.environment = ortam; sahne.environmentIntensity = 0.75;
    const isik = (x, y, z, i, k = '#ffffff') => { const l = new THREE.DirectionalLight(k, i); l.position.set(x, y, z); sahne.add(l); };
    isik(-3, 5, 6, 2.6, '#fff4e0'); isik(5, -1, 2, 1.2, o.renk);
    const m = o.tilsim ? tilsim() : o.kare ? sc(o) : scroll(o); sahne.add(m); m.updateMatrixWorld(true);
    const k = new THREE.Box3().setFromObject(m, true), c = k.getCenter(V(0, 0)), s = k.getSize(V(0, 0)), R = Math.max(s.x, s.y) / 2 * 128 / (o.tilsim ? 118 : o.model === 'el' ? 138 : o.kare ? 112 : 116);
    if (o.model === 'el') c.y += s.y * 0.1; // bilek çerçevenin altında kalsın
    const kam = new THREE.OrthographicCamera(c.x - R, c.x + R, c.y + R, c.y - R, 0.1, 100); kam.position.z = 40; r.render(sahne, kam);

    if (o.kare) {
      const [son, g] = tuval(128), kc = kucult(r.domElement), [cz, z] = tuval(128);
      disCizgi(z, kc); g.beginPath(); g.roundRect(1, 1, 126, 126, 11); g.save(); g.clip();
      g.drawImage(kucult(kareZemin(o)), 0, 0); g.shadowColor = '#000000b0'; g.shadowBlur = 7; g.shadowOffsetY = 2; g.drawImage(cz, 0, 0); g.shadowColor = 'transparent'; g.drawImage(kc, 0, 0); g.restore();
      kareCerceve(g, o.metal); sonuc[kod] = son.toDataURL('image/png'); continue;
    }

    // Arkada renkli ışıma ve şimşekler, üstünde dış çizgili cisim.
    const [arka, a] = tuval(N), cisim = r.domElement;
    const h = a.createRadialGradient(N / 2, N / 2, N * 0.08, N / 2, N / 2, N * 0.5);
    h.addColorStop(0, o.renk); h.addColorStop(0.45, o.renk + 'a0'); h.addColorStop(1, o.renk + '00');
    a.globalAlpha = o.guc; a.fillStyle = h; a.fillRect(0, 0, N, N); a.globalAlpha = 1;
    for (let i = 0; i < o.simsek; i++) { // sol üst ve sağ alt boşluklara, rulonun içinden dışa
      const yan = i % 2 ? 1 : -1, u = (rast() - 0.5) * 0.5, x = N * (0.5 + u), y = N * (0.5 - u), aci = -Math.PI * 0.75 + (yan > 0 ? Math.PI : 0) + (rast() - 0.5) * 1.1, L = N * (0.3 + rast() * 0.14);
      simsek(a, [x, y], [Math.min(N * .96, Math.max(N * .04, x + Math.cos(aci) * L)), Math.min(N * .96, Math.max(N * .04, y + Math.sin(aci) * L))], o.renk, 9);
    }
    const [son, g] = tuval(128), kc = kucult(cisim), [cz, z] = tuval(128);
    disCizgi(z, kc);
    g.drawImage(kucult(arka), 0, 0); g.drawImage(cz, 0, 0); g.drawImage(kc, 0, 0);
    if (o.simsek > 3) { // güçlü scroll'larda rulonun üstünden de bir iki kıvılcım geçer
      const [on, q] = tuval(N);
      for (let i = 0; i < Math.floor(o.simsek / 3); i++) simsek(q, [N * (0.62 + i * 0.07), N * (0.12 + i * 0.09)], [N * (0.8 + i * 0.04), N * (0.42 - i * 0.05)], o.renk, 7);
      g.drawImage(kucult(on), 0, 0);
    }
    sonuc[kod] = son.toDataURL('image/png');
  }
  return sonuc;
}
