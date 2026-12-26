# Sunucu guncellemesi takilinca calistirilir: once teshis yazar, sonra yalniz yeniden uretilebilen dosyalari temizler ve
# guncellemeyi bastan dener. Yonetici PowerShell'de tek satir:
#   irm https://raw.githubusercontent.com/neodijital/mmorpg/main/server/scripts/onar.ps1 | iex
# GitHub'dan okunur, cunku takilan sunucudaki kopya eskidir. "| iex" ile bozulmasin diye bu dosyada Turkce harf ve BOM yok.
#
# Dokundugu yerler yalniz sunlardir (baska sitelere, veritabanina, config.yaml'a dokunmaz):
#   C:\oyun-build                       guncellemenin derleme klasoru (yeniden iner)
#   C:\oyun\tools\go\cache              Go derleme onbellegi (yeniden olusur)
#   C:\oyun\server\guncelleme\*.part, *.hazir   yarim ya da henuz yayimlanmamis APK (yeniden iner)
& {
    param($Root = $(if ($env:OYUN_KLASORU) { $env:OYUN_KLASORU } else { "C:\oyun" }))
    $ErrorActionPreference = "Continue"
    $build = "$Root-build"
    $apk   = Join-Path $Root "server/guncelleme"
    $cache = Join-Path $Root "tools/go/cache"
    $log   = Join-Path $Root "services/logs/auto-update.log"

    function Baslik($t) { Write-Host ""; Write-Host "== $t" -ForegroundColor Cyan }
    function BosGB { [Math]::Round((Get-Item $Root).PSDrive.Free / 1GB, 1) }
    function BoyMB($p) {
        if (-not (Test-Path $p)) { return 0 }
        [Math]::Round((Get-ChildItem $p -Recurse -Force -File -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum / 1MB)
    }
    # git'in ciktisini yazar; basarili mi doner. Klasorun sahibi SYSTEM olabilir: safe.directory bu komuta ozeldir.
    function Git-Dene([string[]]$a) {
        $o = & git -c safe.directory=* @a 2>&1 | ForEach-Object { "$_" }
        $ok = $LASTEXITCODE -eq 0
        if (-not $ok) { $o | Select-Object -Last 6 | ForEach-Object { Write-Host "   $_" -ForegroundColor Yellow } }
        return $ok
    }

    if (-not (Test-Path (Join-Path $Root "server/scripts/auto-update.ps1"))) { Write-Host "$Root klasorunde oyun yok, hicbir sey yapilmadi." -ForegroundColor Red; return }
    if ($env:OS -eq "Windows_NT" -and -not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        Write-Host "PowerShell'i 'Yonetici olarak calistir' ile acip yeniden dene. Hicbir sey yapilmadi." -ForegroundColor Red; return
    }
    foreach ($p in @("C:\Program Files\Go\bin", "C:\Program Files\Git\cmd")) { if ((Test-Path $p) -and ($env:Path -notlike "*$p*")) { $env:Path = "$p;$env:Path" } }
    $env:GIT_TERMINAL_PROMPT = "0"

    Baslik "TESHIS (bu bolumun ekran goruntusunu sakla)"
    Write-Host "Bos disk: $(BosGB) GB"
    Write-Host "Derleme klasoru: $(BoyMB $build) MB, Go onbellegi: $(BoyMB $cache) MB, APK klasoru: $(BoyMB $apk) MB"
    Get-ChildItem $apk -File -ErrorAction SilentlyContinue | ForEach-Object { Write-Host ("   {0}  {1:N0} MB" -f $_.Name, ($_.Length / 1MB)) }
    if (Get-Command Get-Service -ErrorAction SilentlyContinue) { Get-Service mmo-* -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "   servis $($_.Name): $($_.Status)" } }
    Write-Host "Guncelleme gunlugunun sonu:"
    if (Test-Path $log) { Get-Content $log -Tail 15 -Encoding UTF8 | ForEach-Object { Write-Host "   $_" } }

    # Zamanlanmis guncelleme o sirada calisiyorsa bitmesi beklenir (en cok 15 dk).
    $mutex = New-Object System.Threading.Mutex($false, "Global\mmo-auto-update")
    $bizde = $false
    try {
        try { $bizde = $mutex.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $bizde = $true }
        if (-not $bizde) {
            Baslik "Su an bir guncelleme suruyor, bitmesi bekleniyor (en cok 15 dk)"
            try { $bizde = $mutex.WaitOne(900000) } catch [System.Threading.AbandonedMutexException] { $bizde = $true }
        }
        if (-not $bizde) { Write-Host "Suren guncelleme bitmedi. Hicbir sey degistirilmedi, biraz sonra yeniden dene." -ForegroundColor Red; return }

        Baslik "CARE"
        Get-ChildItem $apk -File -ErrorAction SilentlyContinue | Where-Object { $_.Name -like "*.part" -or $_.Name -like "*.hazir" } | Remove-Item -Force
        if ((BosGB) -lt 10 -and (Test-Path $cache)) {
            Write-Host "Disk dolmus: Go onbellegi siliniyor"
            Remove-Item $cache -Recurse -Force -ErrorAction SilentlyContinue
        }
        Write-Host "GitHub deneniyor..."
        $adres = & git -c safe.directory=* -C $Root remote get-url origin
        if (-not (Git-Dene @("ls-remote", "--quiet", $adres, "refs/heads/main"))) {
            Write-Host "Sunucu GitHub'a ulasamiyor (yukaridaki sari yazi nedeni). Internet, guvenlik duvari ya da GitHub kesintisi." -ForegroundColor Red
            Write-Host "Oyun eski surumle calismaya devam ediyor. Ekranin goruntusunu Claude'a gonder."
            return
        }
        Write-Host "   GitHub'a ulasiliyor."
        if (Test-Path $build) {
            if (-not (Git-Dene @("-C", $build, "fetch", "--quiet", "origin", "main"))) {
                Write-Host "Derleme klasoru bozuk ya da disk dolu: siliniyor, yeniden inecek"
                Remove-Item $build -Recurse -Force -ErrorAction SilentlyContinue
            }
            else { Write-Host "   Derleme klasoru saglam." }
        }
        Write-Host "Bos disk: $(BosGB) GB"
        if ((BosGB) -lt 5) {
            Write-Host "Disk hala dolu (en az 5 GB gerekir). Guncelleme denenmedi; C: diskinde yer acip bu satiri yeniden calistir." -ForegroundColor Red
            return
        }
        if (-not (Git-Dene @("-C", $Root, "fetch", "--quiet", "origin", "main"))) {
            Write-Host "$Root klasorunde git calismiyor (yukaridaki sari yazi nedeni). Ekranin goruntusunu Claude'a gonder." -ForegroundColor Red
            return
        }
    }
    finally {
        if ($bizde) { $mutex.ReleaseMutex() }
        $mutex.Dispose()
    }
    if ($env:OYUN_YALNIZ_ONAR) { Write-Host "Yalniz onarildi."; return }   # deneme icin

    Baslik "GUNCELLEME (5-15 dk; derler, dener, oyunu yeniler)"
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $Root "server\scripts\auto-update.ps1") -Force
    Baslik "SONUC"
    Get-Content (Join-Path $apk "durum.txt") -Encoding UTF8
    Get-Service mmo-* | Format-Table Name, Status -AutoSize
}
