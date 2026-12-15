// game-icons.net SVG'lerinden renkli, gölgeli eşya ikonları üretir (PNG, şeffaf arka plan).
// Kullanım: node ciz.js <is.json> <game-icons klasörü> <çıktı klasörü> [boyut=128]
// is.json: [{kod, ikon, renk, rozet?, rozet_renk?}]  (uret.py hazırlar)
const fs = require('fs'), path = require('path'), { chromium } = require('playwright');
const [jobFile, iconDir, outDir, sizeArg] = process.argv.slice(2);
const SIZE = parseInt(sizeArg || '128', 10);

function paths(name) {
  const svg = fs.readFileSync(path.join(iconDir, name + '.svg'), 'utf8');
  const ds = [];
  for (const m of svg.matchAll(/<path([^>]*)\/?>/g)) {
    const d = (m[1].match(/\sd="([^"]+)"/) || [])[1];
    if (!d || /^M0 0h512v512H0z$/.test(d.trim())) continue; // siyah arka plan karesi
    ds.push(d);
  }
  return ds.join(' ');
}
const hex = h => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16));
const mix = (c, t, k) => '#' + hex(c).map((v, i) => Math.round(v + (t[i] - v) * k).toString(16).padStart(2, '0')).join('');

function svgFor(j) {
  const d = paths(j.ikon), c = j.renk;
  const light = mix(c, [255, 255, 255], 0.55), dark = mix(c, [0, 0, 0], 0.5), edge = mix(c, [0, 0, 0], 0.82);
  let badge = '';
  if (j.rozet) {
    const bc = j.rozet_renk || '#ffffff';
    badge = `<g transform="translate(392 392)">
      <circle r="112" fill="#17130f" stroke="${mix(bc, [0, 0, 0], 0.25)}" stroke-width="14"/>
      <g transform="scale(0.36) translate(-256 -256)"><path d="${paths(j.rozet)}" fill="${bc}"/></g></g>`;
  }
  const s = j.rozet ? 0.82 : 0.9, o = j.rozet ? -20 : 0;
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512" width="${SIZE}" height="${SIZE}">
  <defs>
    <linearGradient id="g" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0" stop-color="${light}"/><stop offset="0.5" stop-color="${c}"/><stop offset="1" stop-color="${dark}"/>
    </linearGradient>
    <filter id="sh" x="-20%" y="-20%" width="140%" height="140%">
      <feDropShadow dx="8" dy="12" stdDeviation="8" flood-color="#000" flood-opacity="0.6"/>
    </filter>
  </defs>
  <g transform="translate(${256 + o} ${256 + o}) scale(${s}) translate(-256 -256)">
    <path d="${d}" fill="url(#g)" stroke="${edge}" stroke-width="22" stroke-linejoin="round" paint-order="stroke" filter="url(#sh)"/>
    <path d="${d}" fill="none" stroke="#ffffff" stroke-opacity="0.22" stroke-width="5" stroke-linejoin="round"/>
  </g>${badge}
</svg>`;
}

(async () => {
  const jobs = JSON.parse(fs.readFileSync(jobFile, 'utf8'));
  fs.mkdirSync(outDir, { recursive: true });
  const b = await chromium.launch();
  const p = await b.newPage({ viewport: { width: SIZE, height: SIZE }, deviceScaleFactor: 1 });
  for (const j of jobs) {
    await p.setContent(`<html><body style="margin:0;background:transparent">${svgFor(j)}</body></html>`);
    await p.locator('svg').screenshot({ path: path.join(outDir, j.kod + '.png'), omitBackground: true });
  }
  await b.close();
  console.log(jobs.length + ' ikon çizildi');
})();
