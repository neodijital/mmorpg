# GitHub'daki main dalında yeni commit varsa sunucuyu güvenli şekilde günceller.
# Zamanlanmış görev (install-auto-update.ps1) bunu SYSTEM olarak birkaç dakikada bir çalıştırır;
# elle de çalıştırılabilir (Yönetici PowerShell): .\scripts\auto-update.ps1
#
# Sıra (çalışan sunucuya dokunmadan önce her şey hazırlanır):
#   1. main'i ayrı bir derleme klasörüne (C:\oyun-build) çek.
#   2. Orada go vet + go test + go build. Başarısızsa DUR: çalışan sunucuya dokunulmaz.
#   3. Servisleri durdur, bin klasöründen hâlâ çalışan her süreci (servis dışında açılmış olanlar dahil)
#      kapat, yeni .exe'leri kopyala (eskileri bin\prev'e yedekle), C:\oyun'u yeni commit'e ilerlet
#      (git merge --ff-only), servisleri başlat.
#   4. Servisler 30 sn içinde ayağa kalkmazsa eski .exe'lere VE C:\oyun'un eski commit'ine geri dön.
# Veri (data klasörü, C:\oyun'daki git) ile .exe her zaman aynı sürümde kalır: biri değişemezse
# öbürü de eskiye döner. (20.12.2026: exe kilitli kaldı, veri yeni exe eski kaldı, oyun açılmadı.)
# Başarısız olan commit en çok $MaxTry kez, $RetryMinutes dakika arayla yeniden denenir (geçici bir takılma sunucuyu eskide
# bırakmasın); main'e yeni bir commit gelince sayaç baştan başlar.
# Disk dolmasın diye her çalışmada eski/yarım dosyalar silinir (Clear-Own), Go önbelleği $CacheMaxGB GB'ı geçince boşaltılır;
# boş yer yine de $StopFreeGB GB'ın altındaysa güncelleme yapılmaz: kalan yer veritabanına (oyuncu kayıtları) kalsın.
# Disk ya da derleme klasörü yüzünden takılırsa kendini onarır (Repair-Build). O da yetmezse sunucuda: scripts\onar.ps1.
# Son durum server\guncelleme\durum.txt'e yazılır, http://SUNUCU:7000/durum gösterir (sunucuya girmeden bakılabilsin).
# Ayrıca her çalışmada GitHub'daki en yeni Release'teki telefon APK'sını server\guncelleme'ye indirir (Sync-Apk).
# Yeni commit'in telefon sürümü de yeniyse (project.godot → config/version_code) sunucu onun APK'sı hazır olmadan
# yenilenmez (en çok $ApkWaitMinutes): APK servisler başlamadan hemen önce yayımlanır, eski sürümle geri girilemez.
# Log: C:\oyun\services\logs\auto-update.log

param(
    [switch]$Force,            # commit aynı olsa da (veya daha önce başarısız olduysa) yeniden dene
    [double]$MinFreeGB = 5,    # boş yer bunun altındaysa Go önbelleği hemen boşaltılır, /durum'da uyarı yazar
    [double]$StopFreeGB = 2,   # temizlikten sonra bile bunun altındaysa güncelleme yapılmaz (APK 0,7 GB + derleme ~1 GB)
    [double]$CacheMaxGB = 3    # Go önbelleğinin üst sınırı (baştan derleme ~0,5 GB doldurur, 1-2 dk uzar)
)

$ErrorActionPreference = "Stop"

$ServerDir  = Split-Path $PSScriptRoot -Parent          # C:\oyun\server
$RootDir    = Split-Path $ServerDir -Parent             # C:\oyun
$BuildDir   = "$RootDir-build"                          # C:\oyun-build
$LogDir     = Join-Path $RootDir "services\logs"
$LogFile    = Join-Path $LogDir "auto-update.log"
$StateFile  = Join-Path $RootDir "services\auto-update.state"   # başarısız olan: "<commit> <kaç kez denendi>"
$MaxTry       = 4
$RetryMinutes = 10
# Şu an çalışan .exe'lerin hangi commit'ten derlendiği. Yoksa (ilk kurulum veya elle git pull) yeniden derlenir.
$DeployedFile = Join-Path $RootDir "services\deployed.commit"
$Branch     = "main"
$GameServices = @("mmo-login", "mmo-game")
# Yeni sürümün APK'sı en çok bu kadar beklenir (GitHub Actions derleyemediyse sunucu yine de güncellensin).
$ApkWaitMinutes = 30
$FetchFailFile = Join-Path $RootDir "services\fetch-hatasi.state"   # derleme klasörü art arda kaç kez güncellenemedi
$DiskWarnFile = Join-Path $RootDir "services\disk-uyari.state"   # /durum'da disk uyarısı varken: uyarıdan önceki durum
$script:Step = "başlangıç"   # hata olursa /durum'da hangi adımda kaldığı yazsın
$ApkWaitFile = Join-Path $RootDir "services\apk-bekleme.state"   # beklemenin başladığı an

New-Item -ItemType Directory -Force -Path $LogDir | Out-Null

function Log($msg) {
    $line = "{0:yyyy-MM-dd HH:mm:ss} {1}" -f (Get-Date), $msg
    try {   # disk doluyken loga yazılamaması temizliği durdurmasın
        if ((Test-Path $LogFile) -and (Get-Item $LogFile).Length -gt 5MB) {
            Move-Item $LogFile "$LogFile.1" -Force
        }
        Add-Content -Path $LogFile -Value $line -Encoding UTF8
    }
    catch { Write-Host "(loga yazılamadı: $_)" }
    Write-Host $line
}

# Harici komutu çalıştırır, çıktısını loga yazar, çıkış kodunu döndürür.
# (PowerShell 5.1'de stderr'e yazan git/go komutları "Stop" altında hata sayılmasın diye.)
function Run($exe, [string[]]$arguments, [switch]$Quiet) {
    $ErrorActionPreference = "Continue"
    $out = & $exe @arguments 2>&1 | ForEach-Object { "$_" }
    $code = $LASTEXITCODE
    $script:LastOut = @($out)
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

# Güncellemenin son durumunu herkesin açabildiği /durum sayfasına yazar: buraya yol, adres ya da hata dökümü koyma.
function Set-Status($text) {
    try {
        $f = Join-Path $ServerDir "guncelleme\durum.txt"
        New-Item -ItemType Directory -Force -Path (Split-Path $f -Parent) | Out-Null
        [IO.File]::WriteAllText($f, ("{0:yyyy-MM-dd HH:mm} {1} (boş disk {2} GB)`n" -f (Get-Date), $text, (Get-FreeGB)), (New-Object Text.UTF8Encoding $false))
        if (Test-Path $DiskWarnFile) { Remove-Item $DiskWarnFile -Force }
    }
    catch { Log "durum.txt yazılamadı: $_" }
}

function Get-FreeGB { return [Math]::Round((Get-Item $RootDir).PSDrive.Free / 1GB, 1) }

function Get-SizeGB($dir) {
    if (-not (Test-Path $dir)) { return 0 }
    return [Math]::Round((Get-ChildItem $dir -Recurse -Force -File -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum / 1GB, 1)
}

function Clear-GoCache($reason) {
    if (-not (Test-Path $env:GOCACHE)) { return }
    $size = Get-SizeGB $env:GOCACHE
    Remove-Item $env:GOCACHE -Recurse -Force -ErrorAction SilentlyContinue
    Log "Go önbelleği boşaltıldı ($size GB): $reason. Boş disk: $(Get-FreeGB) GB"
}

# Güncelleyicinin kendi artıklarını siler; hepsi yeniden oluşur. Kilit (mutex) bizdeyken çağrılır: yarım dosyaların sahibi yok.
# Yayındaki APK'ya, çalışan .exe'lere, config.yaml'a ve veritabanına dokunmaz.
function Clear-Own {
    Remove-OldApk
    # 30 dakikada bitmeyip kesilen derlemelerin geçici dosyaları (eskiden Windows'un Temp klasöründe birikirdi)
    Get-ChildItem $GoTmp -Force -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    $old = (Get-Date).AddDays(-1)
    Get-ChildItem $SystemTemp -Directory -Filter "go-build*" -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -lt $old } |
        Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    # Yarıda kesilen git indirmeleri ve onar.ps1'in kenara aldığı derleme klasörleri
    foreach ($d in @($RootDir, $BuildDir)) {
        Get-ChildItem (Join-Path $d ".git\objects\pack") -File -Force -Filter "tmp_*" -ErrorAction SilentlyContinue |
            Where-Object { $_.LastWriteTime -lt $old } | Remove-Item -Force -ErrorAction SilentlyContinue
    }
    Get-Item "$BuildDir-eski-*" -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue

    if ((Get-FreeGB) -lt $MinFreeGB) { Clear-GoCache "disk dolmak üzere" }

    # Hâlâ azsa yeri başka bir şey kaplıyor: /durum'da bir kez uyar, yer açılınca önceki durumu geri koy.
    $status = Join-Path $ApkDir "durum.txt"
    if ((Get-FreeGB) -ge $MinFreeGB) {
        if (Test-Path $DiskWarnFile) { Move-Item $DiskWarnFile $status -Force }
    }
    elseif (-not (Test-Path $DiskWarnFile)) {
        $before = if (Test-Path $status) { Get-Content $status -Raw -Encoding UTF8 } else { "" }
        Log "!!! Boş disk $(Get-FreeGB) GB, silinebilecek kendi dosyamız kalmadı"
        Set-Status "UYARI: disk dolmak üzere, oyunun geçici dosyaları temizlendi ama yetmedi; $StopFreeGB GB'ın altında güncelleme durur"
        [IO.File]::WriteAllText($DiskWarnFile, $before, (New-Object Text.UTF8Encoding $false))
    }
}

# Derleme klasörü güncellenemedi. GitHub'a ulaşılıyorsa sorun klasördedir (yarıda kesilen git'in kilidi, bozuk paket): üçüncü
# hatada silinir ve bir sonraki çalışmada yeniden iner. Çalışan sunucunun klasörü (C:\oyun) değildir.
function Repair-Build {
    $n = 1
    if (Test-Path $FetchFailFile) { $n = [int](Get-Content $FetchFailFile -Raw).Trim() + 1 }
    Set-Content -Path $FetchFailFile -Value $n
    if ($n -lt 3) { return }
    if ((Run git @("ls-remote", "--quiet", $repoUrl, "refs/heads/$Branch") -Quiet) -ne 0) { return }   # ağ sorunu: silmek çare değil
    Log "Derleme klasörü $n kez güncellenemedi ama GitHub'a ulaşılıyor: silinip yeniden indirilecek"
    Remove-Item $BuildDir -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item $FetchFailFile -Force
}

# Durum dosyasındaki "<commit> <deneme>" satırını okur (eski biçimde yalnız commit yazar: 1 deneme).
function Get-Failed {
    if (-not (Test-Path $StateFile)) { return @{ Commit = ""; Try = 0 } }
    $p = (Get-Content $StateFile -Raw).Trim() -split '\s+'
    return @{ Commit = $p[0]; Try = $(if ($p.Count -gt 1) { [int]$p[1] } else { 1 }) }
}

# Başarısız denemeyi sayar ve nedenini yazar.
function Set-Failed($commit, $reason) {
    $f = Get-Failed
    $n = if ($f.Commit -eq $commit) { $f.Try + 1 } else { 1 }
    Set-Content -Path $StateFile -Value "$commit $n"
    Set-Status "$($commit.Substring(0, 7)) kurulamadı ($n. deneme, en çok $MaxTry): $reason"
}

# Başarısız olmuş bu commit şimdi atlanmalı mı (deneme hakkı bitti ya da aradan yeterince zaman geçmedi).
function Test-SkipFailed($commit) {
    $f = Get-Failed
    if ($f.Commit -ne $commit) { return $false }
    if ($f.Try -ge $MaxTry) { return $true }
    return ((Get-Date) - (Get-Item $StateFile).LastWriteTime).TotalMinutes -lt $RetryMinutes
}

# SYSTEM hesabında PATH eksik olabilir: Go ve Git'i ekle, Go önbelleğini C:\oyun\tools altına al.
foreach ($p in @("C:\Program Files\Go\bin", "C:\Program Files\Git\cmd")) {
    if ((Test-Path $p) -and ($env:Path -notlike "*$p*")) { $env:Path = "$p;$env:Path" }
}
$env:GOPATH    = Join-Path $RootDir "tools\go"
$env:GOCACHE   = Join-Path $RootDir "tools\go\cache"
$env:GOTOOLCHAIN = "auto"
# Derleme ve testlerin geçici dosyaları da kendi klasörümüzde dursun: kesilen derlemenin artığı her çalışmada silinir.
$SystemTemp = $env:TEMP
$GoTmp      = Join-Path $RootDir "tools\go\tmp"
New-Item -ItemType Directory -Force -Path $GoTmp | Out-Null
$env:GOTMPDIR = $GoTmp
$env:TEMP = $GoTmp
$env:TMP  = $GoTmp
$env:GIT_TERMINAL_PROMPT = "0"

# ---------- Telefon APK'sı (GitHub Releases) ----------
# APK'lar depoda tutulmaz (GitHub 100 MB sınırı): her sürüm GitHub'da bir "Release"e dosya olarak eklenir.
# Bu fonksiyon her çalışmada en yeni Release'e bakar; içindeki elvoras-<sürüm>-<kod>.apk guncelleme klasöründe
# yoksa indirir (önce .part, boyutu tutunca .apk.hazir). Publish-Apk ona asıl adını verir ve eski APK'ları siler: o andan
# sonra eski sürümle oynanamaz (server/internal/apk). Sunucu yeniden başlatılmaz: login ve oyun sunucusu klasördeki en yeni
# APK'yı kendileri görür. İndirme olmazsa sunucu etkilenmez. (0.259.0'a kadar oyunun adı Diyarlar'dı: diyarlar- da tanınır.)
$ApkDir     = Join-Path $ServerDir "guncelleme"
$ReleaseApi = "https://api.github.com/repos/neodijital/mmorpg/releases/latest"

function Sync-Apk {
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $ProgressPreference = "SilentlyContinue"   # PowerShell 5.1'de ilerleme çubuğu indirmeyi çok yavaşlatıyor
        $headers = @{ "User-Agent" = "elvoras-auto-update"; "Accept" = "application/vnd.github+json" }
        $rel = Invoke-RestMethod -Uri $ReleaseApi -Headers $headers -TimeoutSec 30
        $asset = $rel.assets | Where-Object { $_.name -match '^(elvoras|diyarlar)-\d+\.\d+\.\d+-\d+\.apk$' } | Select-Object -First 1
        if (-not $asset) { return }
        New-Item -ItemType Directory -Force -Path $ApkDir | Out-Null
        $dest = Join-Path $ApkDir $asset.name
        foreach ($f in @($dest, "$dest.hazir")) {
            if ((Test-Path $f) -and ((Get-Item $f).Length -eq $asset.size)) { return }   # zaten var
        }

        Log ("APK indiriliyor: {0} ({1:N1} MB, Release {2})" -f $asset.name, ($asset.size / 1MB), $rel.tag_name)
        $part = "$dest.part"
        Invoke-WebRequest -Uri $asset.browser_download_url -OutFile $part -Headers @{ "User-Agent" = "elvoras-auto-update" } -UseBasicParsing -TimeoutSec 900
        if ((Get-Item $part).Length -ne $asset.size) {
            Remove-Item $part -Force
            throw "indirilen dosyanın boyutu tutmadı"
        }
        Move-Item $part "$dest.hazir" -Force
        # Beklerken art arda sürüm çıkarsa hazırlar birikmesin (her biri ~0,6 GB): yalnız en yenisi yayımlanır.
        Get-ChildItem $ApkDir -File -Filter "*.apk.hazir" | Where-Object { $_.Name -ne "$($asset.name).hazir" } | Remove-Item -Force
        Log "APK indi: $($asset.name)"
    }
    catch {
        Log "!!! APK indirilemedi: $_ (bir sonraki çalışmada yeniden denenecek)"
    }
}

# İndirilmiş (.hazir) APK'yı telefonlara sunar ve eskileri siler.
function Publish-Apk {
    try {
        $new = Get-ChildItem $ApkDir -File -Filter "*.apk.hazir" -ErrorAction SilentlyContinue |
            Sort-Object { Get-ApkCode $_.Name } | Select-Object -Last 1
        if (-not $new) { return }
        $name = $new.Name -replace '\.hazir$', ''
        Move-Item $new.FullName (Join-Path $ApkDir $name) -Force

        Remove-OldApk $name
        Log "APK yayımlandı: $name (daha eski sürümle oynanamaz)"
    }
    catch {
        Log "!!! APK yayımlanamadı: $_ (bir sonraki çalışmada yeniden denenecek)"
    }
}

# $keep (verilmezse en yeni yayımlanmış) dışındaki APK'ları ve yarım inenleri siler. Yayımlanmayı bekleyen en yeni .hazir kalır;
# $keep verildiyse o yayımlanmıştır, bekleyen kalmaz. Telefona inmekte olan dosya kilitli olabilir: sonraki çalışmada silinir.
# Depoda izlenen bir dosya kaldıysa ona dokunulmaz: git merge'ü bozmasın.
function Remove-OldApk($keep) {
    $ErrorActionPreference = "Continue"
    $files = @(Get-ChildItem $ApkDir -File -ErrorAction SilentlyContinue | Sort-Object { Get-ApkCode $_.Name })
    $wait = $null
    if (-not $keep) {
        $keep = ($files | Where-Object { $_.Name -like "*.apk" } | Select-Object -Last 1).Name
        $wait = ($files | Where-Object { $_.Name -like "*.apk.hazir" } | Select-Object -Last 1).Name
    }
    $old = @($files | Where-Object {
        ((Get-ApkCode $_.Name) -gt 0 -or $_.Name -like "*.part" -or $_.Name -like "*.hazir") -and $_.Name -ne $keep -and $_.Name -ne $wait
    })
    if ($old.Count -eq 0) { return }
    $tracked = @(& git -C $RootDir ls-files "server/guncelleme" 2>$null | ForEach-Object { Split-Path $_ -Leaf })
    foreach ($f in $old) {
        if ($tracked -contains $f.Name) { continue }
        Remove-Item $f.FullName -Force -ErrorAction SilentlyContinue
        if (-not (Test-Path $f.FullName)) { Log "Eski/yarım APK silindi: $($f.Name)" }
    }
}

# Dosya adındaki sürüm kodu (elvoras-0.20.0-21.apk → 21); ad uymuyorsa 0.
function Get-ApkCode($name) {
    if ($name -match '^(?:elvoras|diyarlar)-\d+\.\d+\.\d+-(\d+)\.apk') { return [int]$Matches[1] }
    return 0
}

# Verilen commit'teki telefon sürümünün APK'sı henüz inmediyse ve bekleme süresi dolmadıysa $true.
function Test-ApkPending($commit) {
    $need = 0
    foreach ($l in @(& git -C $BuildDir show "${commit}:client-godot/project.godot" 2>$null)) {
        if ($l -match '^config/version_code=(\d+)') { $need = [int]$Matches[1] }
    }
    $have = 0
    foreach ($f in @(Get-ChildItem $ApkDir -File -Filter "*.apk*" -ErrorAction SilentlyContinue)) {
        if ($f.Name -match '\.apk(\.hazir)?$') { $have = [Math]::Max($have, (Get-ApkCode $f.Name)) }
    }
    if ($need -le $have) {
        if (Test-Path $ApkWaitFile) { Remove-Item $ApkWaitFile -Force }
        return $false
    }
    if (-not (Test-Path $ApkWaitFile)) {
        Set-Content -Path $ApkWaitFile -Value $need
        Log "Yeni sürümün APK'sı bekleniyor (kod $need, eldeki $have); sunucu o hazır olunca yenilenecek."
    }
    # Beklerken yeni commit gelirse süre baştan sayılmaz: art arda birleştirmeler güncellemeyi sonsuza kadar ertelemesin.
    if (((Get-Date) - (Get-Item $ApkWaitFile).LastWriteTime).TotalMinutes -lt $ApkWaitMinutes) { return $true }
    Log "!!! APK $ApkWaitMinutes dakikada gelmedi (kod $need); sunucu onsuz yenileniyor. GitHub Actions'a bak."
    return $false
}

# bin klasöründeki .exe'lerden çalışan her süreci kapatır (servis dışında elle açılmış olanlar dahil).
# Önce kendi kapanmaları için bekler (oyun sunucusu oyuncuları kaydediyor olabilir), sonra zorla kapatır.
function Stop-BinProcesses($binDir) {
    $names = @(Get-ChildItem $binDir -Filter *.exe -Recurse -ErrorAction SilentlyContinue |
        ForEach-Object { $_.BaseName } | Sort-Object -Unique)
    if ($names.Count -eq 0) { return }
    $prefix = (Resolve-Path $binDir).Path.TrimEnd('\') + '\'
    $find = {
        @(Get-Process -Name $names -ErrorAction SilentlyContinue | Where-Object {
            -not $_.Path -or $_.Path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)
        })
    }
    for ($i = 0; $i -lt 30 -and (& $find).Count -gt 0; $i++) { Start-Sleep -Seconds 2 }
    foreach ($p in (& $find)) {
        Log "   hâlâ çalışan süreç zorla kapatılıyor: $($p.Name) (PID $($p.Id), $($p.Path))"
        Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
    }
    Start-Sleep -Seconds 2
    $left = & $find
    if ($left.Count -gt 0) {
        throw "kapatılamayan süreç: $(($left | ForEach-Object { "$($_.Name) PID $($_.Id)" }) -join ', ')"
    }
}

# C:\oyun'u verilen commit'e geri alır (yalnız izlenen dosyalar; config.yaml gibi izlenmeyenlere dokunmaz).
function Restore-Repo($commit) {
    $now = RunOut git @("-C", $RootDir, "rev-parse", "HEAD")
    if ($now -eq $commit) { return }
    if ((Run git @("-C", $RootDir, "reset", "--keep", "--quiet", $commit)) -ne 0) {
        Log "!!! C:\oyun eski commit'e ($($commit.Substring(0,7))) geri alınamadı: veri ve exe farklı sürümde olabilir!"
        return
    }
    Log "   C:\oyun eski commit'e geri alındı: $($commit.Substring(0,7))"
}

# ---------- Aynı anda tek çalışma ----------
$mutex = New-Object System.Threading.Mutex($false, "Global\mmo-auto-update")
$locked = $false
try { $locked = $mutex.WaitOne(0) } catch [System.Threading.AbandonedMutexException] { $locked = $true }
if (-not $locked) { Write-Host "Başka bir güncelleme sürüyor, çıkılıyor."; exit 0 }

try {
    Clear-Own
    if ((Get-FreeGB) -lt $StopFreeGB) { exit 0 }   # /durum'da yazıyor; kalan yeri biz bitirmeyelim
    $script:Step = "derleme klasörü GitHub'dan alınamadı"
    $repoUrl = RunOut git @("-C", $RootDir, "remote", "get-url", "origin")

    # ---------- 1. Derleme klasörünü güncelle ----------
    if (-not (Test-Path (Join-Path $BuildDir ".git"))) {
        Log "Derleme klasörü oluşturuluyor: $BuildDir"
        if (Test-Path $BuildDir) { Remove-Item $BuildDir -Recurse -Force }   # yarım kalmış klasörün üstüne klonlanamaz
        if ((Run git @("clone", "--quiet", "--branch", $Branch, $repoUrl, $BuildDir)) -ne 0) { throw "git clone başarısız" }
    }
    if ((Run git @("-C", $BuildDir, "fetch", "--quiet", "origin", $Branch) -Quiet) -ne 0) {
        Repair-Build
        throw "git fetch başarısız (internet / GitHub erişimi?)"
    }
    if (Test-Path $FetchFailFile) { Remove-Item $FetchFailFile -Force }
    $script:Step = "yeni sürüm hazırlanamadı"
    $target  = RunOut git @("-C", $BuildDir, "rev-parse", "FETCH_HEAD")
    $current = if (Test-Path $DeployedFile) { (Get-Content $DeployedFile -Raw).Trim() } else { "bilinmiyor" }

    Sync-Apk   # sunucu kodu değişmese de yeni APK yayımlanmış olabilir: her çalışmada bakılır

    if ($target -eq $current -and -not $Force) { Publish-Apk; exit 0 }   # yeni bir şey yok (log kirletme)

    if (-not $Force -and (Test-SkipFailed $target)) { Publish-Apk; exit 0 }   # bu commit denendi ve başarısız oldu

    if (-not $Force -and (Test-ApkPending $target)) { exit 0 }

    $short = $target.Substring(0, 7)
    $subject = RunOut git @("-C", $BuildDir, "log", "-1", "--format=%s", "FETCH_HEAD")
    Log "=== Yeni sürüm bulundu: $short '$subject' (çalışan: $($current.Substring(0, [Math]::Min(7, $current.Length))))"

    if ((Run git @("-C", $BuildDir, "checkout", "--quiet", "--force", "--detach", $target)) -ne 0) { throw "checkout başarısız" }
    Run git @("-C", $BuildDir, "clean", "-fdq") -Quiet | Out-Null

    # ---------- 2. Derle ve test et (çalışan sunucuya dokunmadan) ----------
    # Önbellek yalnız derlemede büyür, boyu da yalnız burada ölçülür (her 3 dakikada on binlerce dosya saymamak için).
    if ((Get-SizeGB $env:GOCACHE) -gt $CacheMaxGB) { Clear-GoCache "üst sınır $CacheMaxGB GB" }
    $buildServer = Join-Path $BuildDir "server"
    $stageBin = Join-Path $buildServer "bin"
    Push-Location $buildServer
    try {
        Log "go vet"
        if ((Run go @("vet", "./...")) -ne 0) { throw "go vet başarısız" }
        Log "go test"
        if ((Run go @("test", "./...") -Quiet) -ne 0) {
            $bad = @($LastOut | Where-Object { $_ -match '^\s*--- FAIL: (\S+)|^(panic: .*)|^FAIL\s+(\S+)' } | ForEach-Object { $_.Trim() } | Select-Object -First 6)
            throw "testler başarısız: $($bad -join '; ')"
        }
        Log "go build"
        New-Item -ItemType Directory -Force -Path $stageBin | Out-Null
        if ((Run go @("build", "-o", ($stageBin + [IO.Path]::DirectorySeparatorChar), "./cmd/...")) -ne 0) { throw "derleme başarısız" }
    }
    catch {
        Set-Failed $target "$_"
        Log "!!! $short derlenemedi/test geçmedi: $_ . Çalışan sunucuya dokunulmadı."
        exit 1
    }
    finally { Pop-Location }

    # ---------- 3. Değiştir ----------
    $bin  = Join-Path $ServerDir "bin"
    $prev = Join-Path $bin "prev"
    # Geri dönüş noktası: çalışan exe'lerin commit'i (deployed.commit) biliniyorsa veri de oraya döner,
    # bilinmiyorsa C:\oyun'un şu anki commit'ine. Böylece bin\prev'deki exe ile veri aynı sürümde kalır.
    $oldHead = if ($current -match '^[0-9a-f]{40}$') { $current } else { RunOut git @("-C", $RootDir, "rev-parse", "HEAD") }

    Log "Servisler durduruluyor (oyun sunucusu oyuncuları kaydediyor)"
    Stop-Service -Name $GameServices -ErrorAction SilentlyContinue

    $copied = $false
    try {
        New-Item -ItemType Directory -Force -Path $bin, $prev | Out-Null
        Stop-BinProcesses $bin   # servis dışında kalmış gameserver.exe exe'yi kilitlemesin

        if ((Run git @("-C", $RootDir, "fetch", "--quiet", "origin", $Branch) -Quiet) -ne 0) { throw "git fetch (C:\oyun) başarısız" }

        # Önce exe'ler: kopyalanamazsa veri hiç değişmemiş olur.
        Get-ChildItem $bin -Filter *.exe | Copy-Item -Destination $prev -Force
        $copied = $true
        Get-ChildItem $stageBin -Filter *.exe | Copy-Item -Destination $bin -Force

        if ((Run git @("-C", $RootDir, "merge", "--ff-only", "--quiet", $target)) -ne 0) {
            throw "C:\oyun ilerletilemedi (orada elle değiştirilmiş dosya olabilir: 'git status' ile bak)"
        }
    }
    catch {
        Log "!!! Değiştirme başarısız: $_ . Eski sürüme (exe + veri) dönülüyor."
        try {
            if ($copied) {
                Stop-BinProcesses $bin
                Get-ChildItem $prev -Filter *.exe | Copy-Item -Destination $bin -Force
            }
            Restore-Repo $oldHead
        }
        catch { Log "!!! Eski sürüme dönülürken hata: $_" }
        Set-Failed $target "yeni dosyalar yerine konamadı, eski sürüm çalışıyor"
        Start-Service -Name $GameServices -ErrorAction SilentlyContinue
        exit 1
    }

    # ---------- 4. Başlat ve kontrol et ----------
    Publish-Apk   # login sunucusu açılırken yeni APK yerinde olsun: kopan oyuncu eski sürümle geri giremez
    if (Test-Path $ApkWaitFile) { Remove-Item $ApkWaitFile -Force }
    Log "Servisler başlatılıyor"
    Start-Service -Name $GameServices -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 30
    $down = @(Get-Service -Name $GameServices | Where-Object { $_.Status -ne "Running" })
    if ($down.Count -gt 0) {
        Log "!!! Yeni sürümle ayağa kalkmayan servis: $(($down | ForEach-Object Name) -join ', '). Eski sürüme (exe + veri) dönülüyor."
        Log "    Nedeni için: $LogDir\mmo-game.err.log / mmo-login.err.log / *.out.log"
        Stop-Service -Name $GameServices -ErrorAction SilentlyContinue
        try {
            Stop-BinProcesses $bin
            Get-ChildItem $prev -Filter *.exe | Copy-Item -Destination $bin -Force
            Restore-Repo $oldHead
        }
        catch { Log "!!! Eski sürüme dönülürken hata: $_" }
        Start-Service -Name $GameServices -ErrorAction SilentlyContinue
        Set-Failed $target "yeni sürümle açılmayan servis: $(($down | ForEach-Object Name) -join ', '); eski sürüm çalışıyor"
        exit 1
    }

    if (Test-Path $StateFile) { Remove-Item $StateFile -Force }
    Set-Content -Path $DeployedFile -Value $target
    Set-Status "$short çalışıyor"
    Log "=== Güncelleme tamam: $short çalışıyor."
}
catch {
    Log "!!! Hata: $_"
    if (-not (Get-Failed).Commit) { Set-Status "güncelleme yapılamadı: $script:Step, birazdan yeniden denenecek" }
    exit 1
}
finally {
    if ($locked) { $mutex.ReleaseMutex() }
    $mutex.Dispose()
}
