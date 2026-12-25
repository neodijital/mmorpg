// Resmî site: geri sayım ve formlardaki küçük yardımlar. Betik çalışmasa da bütün sayfalar kullanılır.
{
  const kalan = ms => {
    const dk = Math.floor(ms / 60000), g = Math.floor(dk / 1440), s = Math.floor(dk / 60) % 24;
    if (g) return `${g} gün ${s} saat sonra`;
    if (s) return `${s} saat ${dk % 60} dakika sonra`;
    return dk ? `${dk} dakika sonra` : "birazdan başlıyor";
  };
  const saatler = [...document.querySelectorAll("time[data-an]")];
  for (const t of saatler) t.title = t.textContent + " (Türkiye saati)";
  const yaz = () => {
    for (const t of saatler) {
      const ms = t.dataset.an - Date.now();
      t.textContent = ms > 0 ? kalan(ms) : "Şu an sürüyor";
    }
  };
  if (saatler.length) { yaz(); setInterval(yaz, 20000); }

  // Karakter adı yalnız oyuncu şikâyetinde sorulur.
  const konu = document.getElementById("konu"), hedef = document.getElementById("hedef");
  if (konu && hedef) {
    const bak = () => {
      const o = konu.selectedOptions[0], var_ = !!o && o.hasAttribute("data-hedef");
      hedef.hidden = !var_;
      hedef.querySelector("input").required = var_;
    };
    konu.addEventListener("change", bak);
    bak();
  }

  // Aynı form iki kez gitmesin.
  for (const f of document.querySelectorAll("form[method=post]"))
    f.addEventListener("submit", e => { if (f.dataset.gitti) e.preventDefault(); f.dataset.gitti = "1"; });
  addEventListener("pageshow", () => { for (const f of document.querySelectorAll("form")) delete f.dataset.gitti; });
}
