# GitHub'daki main dalında yeni commit varsa sunucuyu güvenli şekilde günceller.
# Zamanlanmış görev (install-auto-update.ps1) bunu SYSTEM olarak birkaç dakikada bir çalıştırır;
# elle de çalıştırılabilir (Yönetici PowerShell): .\scripts\auto-update.ps1
#
# Sıra (çalışan sunucuya dokunmadan önce her şey hazırlanır):
#   1. main'i ayrı bir derleme klasörüne (C:\oyun-build) çek.
#   2. Orada go vet + go test + go build. Başarısızsa DUR: çalışan sunucuya dokunulmaz.
#   3. Servisleri durdur, C:\oyun'u yeni commit'e ilerlet (git merge --ff-only),
#      yeni .exe'leri kopyala (eskileri bin\prev'e yedekle), servisleri başlat.
#   4. Servisler 30 sn içinde ayağa kalkmazsa eski .exe'lere geri dön.
# Başarısız olan commit tekrar denenmez; main'e yeni bir commit gelince yeniden denenir.
# Ayrıca her çalışmada GitHub'daki en yeni Release'teki telefon APK'sını server\guncelleme'ye indirir (Sync-Apk).
# Log: C:\oyun\services\logs\auto-update.log

param([switch]$Force)   # -Force: commit aynı olsa da (veya daha önce başarısız olduysa) yeniden dene

$ErrorActionPreference = "Stop"

$ServerDir  = Split-Path $PSScriptRoot -Parent          # C:\oyun\server
$RootDir    = Split-Path $ServerDir -Parent             # C:\oyun
$BuildDir   = "$RootDir-build"                          # C:\oyun-build
$LogDir     = Join-Path $RootDir "services\logs"
$LogFile    = Join-Path $LogDir "auto-update.log"
$StateFile  = Join-Path $RootDir "services\auto-update.state"
# Şu an çalışan .exe'lerin hangi commit'ten derlendiği. Yoksa (ilk kurulum veya elle git pull) yeniden derlenir.
$DeployedFile = Join-Path $RootDir "services\deployed.commit"
$Branch     = "main"
$GameServices = @("mmo-login", "mmo-game")

New-Item -ItemType Directory -Force -Path $LogDir | Out-Null

function Log($msg) {
    $line = "{0:yyyy-MM-dd HH:mm:ss} {1}" -f (Get-Date), $msg
    if ((Test-Path $LogFile) -and (Get-Item $LogFile).Length -gt 5MB) {
        Move-Item $LogFile "$LogFile.1" -Force
    }
    Add-Content -Path $LogFile -Value $line -Encoding UTF8
    Write-Host $line
}

# Harici komutu çalıştırır, çıktısını loga yazar, çıkış kodunu döndürür.
# (PowerShell 5.1'de stderr'e yazan git/go komutları "Stop" altında hata sayılmasın diye.)
function Run($exe, [string[]]$arguments, [switch]$Quiet) {
    $ErrorActionPreference = "Continue"
    $out = & $exe @arguments 2>&1 | ForEach-Object { "$_" }
    $code = $LASTEXITCODE
    if (-not $Quiet -or $code -ne 0) {
        foreach ($l in $out) { if ($l.Trim()) { Log "   $l" } }
    }
    return $code
}

function RunOut($exe, [string[]]$arguments) {
    $ErrorActionPreference = "Continue"
    $out = & $exe @arguments 2>$null
    if ($LASTEXITCODE -ne 0) { throw "$exe $($arguments -join ' ') başarısız" }
    return ($out | Select-Object -Last 1).Trim()
}

# SYSTEM hesabında PATH eksik olabilir: Go ve Git'i ekle, Go önbelleğini C:\oyun\tools altına al.
foreach ($p in @("C:\Program Files\Go\bin", "C:\Program Files\Git\cmd")) {
    if ((Test-Path $p) -and ($env:Path -notlike "*$p*")) { $env:Path = "$p;$env:Path" }
}
$env:GOPATH    = Join-Path $RootDir "tools\go"
$env:GOCACHE   = Join-Path $RootDir "tools\go\cache"
$env:GOTOOLCHAIN = "auto"
$env:GIT_TERMINAL_PROMPT = "0"

# ---------- Telefon APK'sı (GitHub Releases) ----------
# APK'lar depoda tutulmaz (GitHub 100 MB sınırı): her sürüm GitHub'da bir "Release"e dosya olarak eklenir.
# Bu fonksiyon her çalışmada en yeni Release'e bakar; içindeki diyarlar-<sürüm>-<kod>.apk guncelleme klasöründe
# yoksa indirir (önce .part olarak, boyutu tutunca adını verir) ve eski APK'ları siler. Sunucu yeniden başlatılmaz:
# login sunucusu /surum'da klasördeki en yeni APK'yı her istekte yeniden bulur. İndirme olmazsa sunucu etkilenmez.
$ApkDir     = Join-Path $ServerDir "guncelleme"
$ReleaseApi = "https://api.github.com/repos/neodijital/mmorpg/releases/latest"

function Sync-Apk {
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $ProgressPreference = "SilentlyContinue"   # PowerShell 5.1'de ilerleme çubuğu indirmeyi çok yavaşlatıyor
        $headers = @{ "User-Agent" = "diyarlar-auto-update"; "Accept" = "application/vnd.github+json" }
        $rel = Invoke-RestMethod -Uri $ReleaseApi -Headers $headers -TimeoutSec 30
        $asset = $rel.assets | Where-Object { $_.name -match '^diyarlar-\d+\.\d+\.\d+-\d+\.apk$' } | Select-Object -First 1
        if (-not $asset) { return }
        New-Item -ItemType Directory -Force -Path $ApkDir | Out-Null
        $dest = Join-Path $ApkDir $asset.name
        if ((Test-Path $dest) -and ((Get-Item $dest).Length -eq $asset.size)) { return }   # zaten var

        Log ("APK indiriliyor: {0} ({1:N1} MB, Release {2})" -f $asset.name, ($asset.size / 1MB), $rel.tag_name)
        $part = "$dest.part"
        Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $part -Headers @{ "User-Agent" = "diyarlar-auto-update" } -UseBasicParsing -TimeoutSec 900
        if ((Get-Item $part).Length -ne $asset.size) {
            Remove-Item $part -Force
            throw "indirilen dosyanın boyutu tutmadı"
        }
        Move-Item $part $dest -Force

        # Eski APK'ları sil (depoda izlenen bir dosya kaldıysa ona dokunma: git merge'ü bozmasın).
        $ErrorActionPreference = "Continue"
        $tracked = @(& git -C $RootDir ls-files "server/guncelleme" 2>$null | ForEach-Object { Split-Path $_ -Leaf })
        Get-ChildItem $ApkDir -File | Where-Object {
            ($_.Name -like "diyarlar-*.apk" -or $_.Name -like "*.part") -and $_.Name -ne $asset.name -and $tracked -notcontains $_.Name
        } | Remove-Item -Force
        Log "APK hazır: $($asset.name) (telefonlar bir sonraki açılışta güncellemeyi görür)"
    }
    catch {
        Log "!!! APK indirilemedi: $_ (bir sonraki çalışmada yeniden denenecek)"
    }
}

# ---------- Aynı anda tek çalışma ----------
$mutex = New-Object System.Threading.Mutex($false, "Global\mmo-auto-update")
$locked = $false
try { $locked = $mutex.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $locked = $true }
if (-not $locked) { Write-Host "Başka bir güncelleme sürüyor, çıkılıyor."; exit 0 }

try {
    $repoUrl = RunOut git @("-C", $RootDir, "remote", "get-url", "origin")

    # ---------- 1. Derleme klasörünü güncelle ----------
    if (-not (Test-Path (Join-Path $BuildDir ".git"))) {
        Log "Derleme klasörü oluşturuluyor: $BuildDir"
        if ((Run git @("clone", "--quiet", "--branch", $Branch, $repoUrl, $BuildDir)) -ne 0) { throw "git clone başarısız" }
    }
    if ((Run git @("-C", $BuildDir, "fetch", "--quiet", "origin", $Branch) -Quiet) -ne 0) {
        throw "git fetch başarısız (internet / GitHub erişimi?)"
    }
    $target  = RunOut git @("-C", $BuildDir, "rev-parse", "FETCH_HEAD")
    $current = if (Test-Path $DeployedFile) { (Get-Content $DeployedFile -Raw).Trim() } else { "bilinmiyor" }

    Sync-Apk   # sunucu kodu değişmese de yeni APK yayımlanmış olabilir: her çalışmada bakılır

    if ($target -eq $current -and -not $Force) { exit 0 }   # yeni bir şey yok (log kirletme)

    $lastFailed = if (Test-Path $StateFile) { (Get-Content $StateFile -Raw).Trim() } else { "" }
    if ($target -eq $lastFailed -and -not $Force) { exit 0 } # bu commit zaten denendi ve başarısız oldu

    $short = $target.Substring(0, 7)
    $subject = RunOut git @("-C", $BuildDir, "log", "-1", "--format=%s", "FETCH_HEAD")
    Log "=== Yeni sürüm bulundu: $short '$subject' (çalışan: $($current.Substring(0, [Math]::Min(7, $current.Length))))"

    if ((Run git @("-C", $BuildDir, "checkout", "--quiet", "--force", "--detach", $target)) -ne 0) { throw "checkout başarısız" }
    Run git @("-C", $BuildDir, "clean", "-fdq") -Quiet | Out-Null

    # ---------- 2. Derle ve test et (çalışan sunucuya dokunmadan) ----------
    $buildServer = Join-Path $BuildDir "server"
    $stageBin = Join-Path $buildServer "bin"
    Push-Location $buildServer
    try {
        Log "go vet"
        if ((Run go @("vet", "./...")) -ne 0) { throw "go vet başarısız" }
        Log "go test"
        if ((Run go @("test", "./...") -Quiet) -ne 0) { throw "testler başarısız" }
        Log "go build"
        New-Item -ItemType Directory -Force -Path $stageBin | Out-Null
        if ((Run go @("build", "-o", ($stageBin + [IO.Path]::DirectorySeparatorChar), "./cmd/...")) -ne 0) { throw "derleme başarısız" }
    }
    catch {
        Set-Content -Path $StateFile -Value $target
        Log "!!! $short derlenemedi/test geçmedi: $_ . Çalışan sunucuya dokunulmadı."
        exit 1
    }
    finally { Pop-Location }

    # ---------- 3. Değiştir ----------
    Log "Servisler durduruluyor (oyun sunucusu oyuncuları kaydediyor)"
    Stop-Service -Name $GameServices -ErrorAction SilentlyContinue

    try {
        if ((Run git @("-C", $RootDir, "fetch", "--quiet", "origin", $Branch) -Quiet) -ne 0) { throw "git fetch (C:\oyun) başarısız" }
        if ((Run git @("-C", $RootDir, "merge", "--ff-only", "--quiet", $target)) -ne 0) {
            throw "C:\oyun ilerletilemedi (orada elle değiştirilmiş dosya olabilir: 'git status' ile bak)"
        }

        $bin  = Join-Path $ServerDir "bin"
        $prev = Join-Path $bin "prev"
        New-Item -ItemType Directory -Force -Path $bin, $prev | Out-Null
        Get-ChildItem $bin -Filter *.exe | Copy-Item -Destination $prev -Force
        Get-ChildItem $stageBin -Filter *.exe | Copy-Item -Destination $bin -Force
    }
    catch {
        Log "!!! Değiştirme başarısız: $_ . Eski sürümle devam ediliyor."
        Set-Content -Path $StateFile -Value $target
        Start-Service -Name $GameServices -ErrorAction SilentlyContinue
        exit 1
    }

    # ---------- 4. Başlat ve kontrol et ----------
    Log "Servisler başlatılıyor"
    Start-Service -Name $GameServices -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 30
    $down = @(Get-Service -Name $GameServices | Where-Object { $_.Status -ne "Running" })
    if ($down.Count -gt 0) {
        Log "!!! Yeni sürümle ayağa kalkmayan servis: $(($down | ForEach-Object Name) -join ', '). Eski .exe'lere dönülüyor."
        Log "    Nedeni için: $LogDir\mmo-game.err.log / mmo-login.err.log / *.out.log"
        Stop-Service -Name $GameServices -ErrorAction SilentlyContinue
        Get-ChildItem $prev -Filter *.exe | Copy-Item -Destination $bin -Force
        Start-Service -Name $GameServices -ErrorAction SilentlyContinue
        Set-Content -Path $StateFile -Value $target
        exit 1
    }

    if (Test-Path $StateFile) { Remove-Item $StateFile -Force }
    Set-Content -Path $DeployedFile -Value $target
    Log "=== Güncelleme tamam: $short çalışıyor."
}
catch {
    Log "!!! Hata: $_"
    exit 1
}
finally {
    if ($locked) { $mutex.ReleaseMutex() }
    $mutex.Dispose()
}
