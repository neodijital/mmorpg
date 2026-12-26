# Sunucu guncellemesi takilinca calistirilir. Once nedeni yazar, sonra onarip gunceller. Yonetici PowerShell'de tek satir:
#   irm https://raw.githubusercontent.com/neodijital/mmorpg/main/server/scripts/onar.ps1 | iex
# GitHub'dan okunur, cunku takilan sunucudaki kopya eskidir. "| iex" ile bozulmasin diye bu dosyada Turkce harf ve BOM yok.
# Denemesi: .github/workflows/onar-deneme.yml (gercek Windows makinesinde kilitli dosya, yarim checkout, dolu disk, acilmayan surum).
#
# Yalniz C:\oyun, C:\oyun-build ve mmo-login / mmo-game servisleriyle ugrasir; baska sitelere, veritabanina, config.yaml'a
# dokunmaz. Disk doluysa HICBIR SEY silmeden durur ve oyunun silinebilecek dosyalarini yazar (silmek icin ayrica istenir).
# Asil guncellemeyi auto-update.ps1 yapar: yeni surum ayri klasorde derlenir ve denenir, acilmazsa eski surume donulur.
& {
    $ErrorActionPreference = "Continue"
    $Root   = if ($env:OYUN_KLASORU) { $env:OYUN_KLASORU } else { "C:\oyun" }
    $enAz   = if ($env:OYUN_EN_AZ_GB) { [double]$env:OYUN_EN_AZ_GB } else { 5 }     # deneme icin degistirilebilir
    $build  = "$Root-build"
    $apk    = Join-Path $Root "server/guncelleme"
    $cache  = Join-Path $Root "tools/go/cache"
    $log    = Join-Path $Root "services/logs/auto-update.log"
    $servis = @("mmo-login", "mmo-game")

    function Baslik($t) { Write-Host ""; Write-Host "== $t" -ForegroundColor Cyan }
    function BosGB { [Math]::Round((Get-Item $Root).PSDrive.Free / 1GB, 1) }
    function BoyMB($yollar) {
        $b = 0
        foreach ($p in $yollar) { if (Test-Path $p) { $b += (Get-ChildItem $p -Recurse -Force -File -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum } }
        [Math]::Round($b / 1MB)
    }
    # git'i calistirir; $script:cikti son satirlari tutar. Klasorun sahibi SYSTEM olabilir: safe.directory yalniz bu komuta.
    function Git-Dene([string[]]$a) {
        $script:cikti = @(& git -c safe.directory=* @a 2>&1 | ForEach-Object { "$_" } | Where-Object { $_ -and $_ -notlike "System.Management*" })
        return $LASTEXITCODE -eq 0
    }
    function Yaz-Cikti { $script:cikti | Select-Object -Last 6 | ForEach-Object { Write-Host "   $_" -ForegroundColor Yellow } }
    function Neden($t) { Write-Host "NEDEN: $t" -ForegroundColor Yellow }

    if (-not (Test-Path (Join-Path $Root "server/scripts/auto-update.ps1"))) { Write-Host "$Root klasorunde oyun yok, hicbir sey yapilmadi." -ForegroundColor Red; return }
    if ($env:OS -eq "Windows_NT" -and -not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        Write-Host "PowerShell'i 'Yonetici olarak calistir' ile acip yeniden dene. Hicbir sey yapilmadi." -ForegroundColor Red; return
    }
    foreach ($p in @("C:\Program Files\Go\bin", "C:\Program Files\Git\cmd")) { if ((Test-Path $p) -and ($env:Path -notlike "*$p*")) { $env:Path = "$p;$env:Path" } }
    $env:GIT_TERMINAL_PROMPT = "0"

    # Zamanlanmis guncelleme suruyorsa araya girilmez.
    $mutex = New-Object System.Threading.Mutex($false, "Global\mmo-auto-update")
    $bizde = $false
    try {
        try { $bizde = $mutex.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $bizde = $true }

        # ---------- Teshis: hicbir sey degismez ----------
        Baslik "TESHIS (bu bolumun ekran goruntusunu sakla)"
        $bos = BosGB
        $adres = @(& git -c safe.directory=* -C $Root remote get-url origin)[0]
        $github  = Git-Dene @("ls-remote", "--quiet", $adres, "refs/heads/main"); $githubCikti = $script:cikti
        $yapiVar = Test-Path $build
        $yapi = $true; $yapiCikti = @()
        if ($bizde -and $yapiVar) { $yapi = Git-Dene @("-C", $build, "fetch", "--quiet", "origin", "main"); $yapiCikti = $script:cikti }
        $kilit = Join-Path $Root ".git/index.lock"
        $kilitli = (Test-Path $kilit) -and -not (Get-Process git -ErrorAction SilentlyContinue)
        $degisen = @(& git -c safe.directory=* -C $Root --no-optional-locks status --porcelain --untracked-files=no 2>$null)

        if (-not $bizde) { Neden "su an bir guncelleme calisiyor (asagida gunlugun sonu)." }
        if ($bos -lt $enAz) { Neden "C: diski dolmak uzere, bos yer $bos GB (guncelleme icin en az $enAz GB gerekir)." }
        if (-not $github) { Neden "sunucu GitHub'a ulasamiyor."; $script:cikti = $githubCikti; Yaz-Cikti }
        elseif (-not $yapi) { Neden "derleme klasoru ($build) bozulmus, GitHub'a ulasiliyor."; $script:cikti = $yapiCikti; Yaz-Cikti }
        if ($kilitli) { Neden "$Root icinde yarida kesilmis bir git isleminin kilidi kalmis." }
        if ($degisen.Count) { Neden "$Root icinde $($degisen.Count) oyun dosyasi yarim ya da degismis."; $degisen | Select-Object -First 5 | ForEach-Object { Write-Host "   $_" } }
        if ($bizde -and $bos -ge $enAz -and $github -and $yapi -and -not $kilitli -and -not $degisen.Count) {
            Neden "su an engel gorunmuyor; onceki hata gecici olabilir (asagida gunlugun sonu)."
        }
        Write-Host "Bos disk: $bos GB. Oyunun yeniden olusturulabilen dosyalari: derleme $(BoyMB $build) MB, Go onbellegi $(BoyMB $cache) MB."
        Get-ChildItem $apk -File -ErrorAction SilentlyContinue | ForEach-Object { Write-Host ("   {0}  {1:N0} MB" -f $_.Name, ($_.Length / 1MB)) }
        Get-Service $servis -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "   servis $($_.Name): $($_.Status)" }
        if (Test-Path $log) { Write-Host "Gunlugun sonu:"; Get-Content $log -Tail 12 -Encoding UTF8 | ForEach-Object { Write-Host "   $_" } }

        if (-not $bizde) { Write-Host "Hicbir sey degistirilmedi. 15 dakika sonra yeniden dene." -ForegroundColor Red; return }
        if ($bos -lt $enAz -and -not $env:OYUN_TEMIZLE) {
            Baslik "DURDU: disk dolu, hicbir sey silinmedi"
            Write-Host "Oyun eski surumle calisiyor. Oyunun kendi gecici dosyalarini ($(BoyMB @($build, $cache)) MB) silip devam etmek istersen:"
            Write-Host '   $env:OYUN_TEMIZLE=1; irm https://raw.githubusercontent.com/neodijital/mmorpg/main/server/scripts/onar.ps1 | iex' -ForegroundColor Green
            return
        }
        if (-not $github) { Baslik "DURDU: GitHub'a ulasilamiyor"; Write-Host "Oyun eski surumle calisiyor, hicbir sey degistirilmedi. Ekran goruntusunu Claude'a gonder."; return }

        # ---------- Onarim ----------
        Baslik "ONARIM"
        if ($bos -lt $enAz) {
            Write-Host "Oyunun gecici dosyalari siliniyor"
            Remove-Item $build, $cache -Recurse -Force -ErrorAction SilentlyContinue
            Get-ChildItem $apk -File -ErrorAction SilentlyContinue | Where-Object { $_.Name -like "*.part" -or $_.Name -like "*.hazir" } | Remove-Item -Force
            if ((BosGB) -lt $enAz) { Write-Host "Disk hala dolu: $(BosGB) GB. Diskte baska yer acmak gerek; oyun eski surumle calisiyor." -ForegroundColor Red; return }
        }
        elseif (-not $yapi) {
            Write-Host "Derleme klasoru siliniyor, yeniden inecek"
            Remove-Item $build -Recurse -Force -ErrorAction SilentlyContinue
            if (Test-Path $build) {   # icindeki bir dosya baska programda acik: klasoru kenara al
                $yan = "$build-eski-$(Get-Date -Format yyyyMMddHHmmss)"
                try { Move-Item $build $yan -ErrorAction Stop; Write-Host "   bir dosyasi acikti, $yan olarak kenara alindi (sonra silebilirsin)" }
                catch { Write-Host "Klasordeki bir dosya kilitli: sunucuyu yeniden baslatip bu satiri bir daha calistir." -ForegroundColor Red; return }
            }
        }
        if ($kilitli) { Write-Host "Eski git kilidi kaldiriliyor"; Remove-Item $kilit -Force }
        if ($degisen.Count) {
            # Degisiklik kaybolmasin diye once dosyaya yazilir.
            $yedek = Join-Path $Root "services/yerel-degisiklik-$(Get-Date -Format yyyyMMddHHmmss).patch"
            & git -c safe.directory=* -C $Root diff --binary "--output=$yedek" HEAD
            if ($LASTEXITCODE -ne 0 -or -not (Test-Path $yedek)) { Write-Host "Degisiklikler yedeklenemedi, dokunulmadi." -ForegroundColor Red; return }
            Write-Host "Yarim dosyalar calisan surume getiriliyor (yedek: $yedek)"
            if (-not (Git-Dene @("-C", $Root, "reset", "--hard", "--quiet", "HEAD"))) { Yaz-Cikti; Write-Host "Olmadi. Ekran goruntusunu Claude'a gonder." -ForegroundColor Red; return }
        }
        Write-Host "Tamam."
    }
    finally {
        if ($bizde) { $mutex.ReleaseMutex() }
        $mutex.Dispose()
    }
    if ($env:OYUN_YALNIZ_ONAR) { return }   # deneme icin

    Baslik "GUNCELLEME (10-20 dk: indirir, derler, dener, sonra oyunu yeniler; pencereyi kapatma)"
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $Root "server\scripts\auto-update.ps1") -Force

    Baslik "SONUC"
    if (Test-Path (Join-Path $apk "durum.txt")) { Get-Content (Join-Path $apk "durum.txt") -Encoding UTF8 }
    # Guncelleme ne olursa olsun oyun acik kalsin.
    foreach ($s in Get-Service $servis -ErrorAction SilentlyContinue) {
        if ($s.Status -ne "Running") { Write-Host "$($s.Name) kapali, baslatiliyor"; Start-Service $s.Name -ErrorAction SilentlyContinue }
    }
    Get-Service $servis -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "servis $($_.Name): $($_.Status)" }
}
