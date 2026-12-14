# Garnet (Redis), login sunucusu ve oyun sunucusunu Windows servisi olarak kurar.
# Servisler bilgisayar açılınca kendiliğinden başlar, çökerse 5 sn sonra yeniden başlar,
# loglarını C:\oyun\services\logs altına yazar (10 MB'ta yeni dosyaya geçer, son 8 dosya kalır).
#
# Kullanım (Yönetici PowerShell, server klasöründe):
#   .\scripts\install-services.ps1
# Tekrar çalıştırmak güvenlidir: var olan servisleri kaldırıp yeniden kurar.
#
# Servis aracı: WinSW 2.12.0 (https://github.com/winsw/winsw), SHA256 ile doğrulanır.

#Requires -RunAsAdministrator
param(
    [string]$PostgresService = "postgresql-17",
    [int]$GarnetPort = 6379
)

$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$ServerDir   = Split-Path $PSScriptRoot -Parent          # C:\oyun\server
$RootDir     = Split-Path $ServerDir -Parent             # C:\oyun
$ServicesDir = Join-Path $RootDir "services"
$LogDir      = Join-Path $ServicesDir "logs"
$GarnetDir   = Join-Path $RootDir "tools\garnet"
$BinDir      = Join-Path $ServerDir "bin"
$ConfigPath  = Join-Path $ServerDir "config.yaml"
$Account     = "NT AUTHORITY\LocalService"   # yetkisi kısıtlı yerleşik hesap

$WinSWUrl    = "https://github.com/winsw/winsw/releases/download/v2.12.0/WinSW-x64.exe"
$WinSWSha256 = "05b82d46ad331cc16bdc00de5c6332c1ef818df8ceefcd49c726553209b3a0da"

function Step($msg) { Write-Host "==> $msg" -ForegroundColor Cyan }

# ---------- Ön kontroller ----------
Step "Ön kontroller"
foreach ($exe in @("loginserver.exe", "gameserver.exe")) {
    if (-not (Test-Path (Join-Path $BinDir $exe))) {
        throw "$BinDir\$exe yok. Önce .\scripts\build.ps1 çalıştır."
    }
}
if (-not (Test-Path $ConfigPath)) { throw "$ConfigPath yok. config.example.yaml dosyasını kopyalayıp düzenle." }
if (-not (Get-Service -Name $PostgresService -ErrorAction SilentlyContinue)) {
    throw "PostgreSQL servisi '$PostgresService' bulunamadı. Doğru adı -PostgresService ile ver (services.msc'de görünür)."
}

# ---------- Elle açılmış pencereleri kapat ----------
Step "Elle çalışan sunucular durduruluyor (varsa)"
Get-Process -Name loginserver, gameserver, garnet-server -ErrorAction SilentlyContinue | ForEach-Object {
    Write-Host "   durduruluyor: $($_.Name) (PID $($_.Id))"
    Stop-Process -Id $_.Id -Force
}

# ---------- Eski servisleri kaldır ----------
foreach ($name in @("mmo-game", "mmo-login", "mmo-garnet")) {
    $exe = Join-Path $ServicesDir "$name.exe"
    if (Get-Service -Name $name -ErrorAction SilentlyContinue) {
        Step "Eski servis kaldırılıyor: $name"
        Stop-Service -Name $name -Force -ErrorAction SilentlyContinue
        if (Test-Path $exe) { & $exe uninstall | Out-Null } else { sc.exe delete $name | Out-Null }
        Start-Sleep -Seconds 2
    }
}

New-Item -ItemType Directory -Force -Path $ServicesDir, $LogDir | Out-Null

# ---------- WinSW ----------
$winsw = Join-Path $ServicesDir "winsw.exe"
if (-not (Test-Path $winsw) -or (Get-FileHash $winsw -Algorithm SHA256).Hash -ne $WinSWSha256.ToUpper()) {
    Step "WinSW indiriliyor"
    Invoke-WebRequest -Uri $WinSWUrl -OutFile $winsw -UseBasicParsing
    $hash = (Get-FileHash $winsw -Algorithm SHA256).Hash
    if ($hash -ne $WinSWSha256.ToUpper()) {
        Remove-Item $winsw -Force
        throw "WinSW dosyasının SHA256 değeri beklenenden farklı ($hash). İndirme bozuk olabilir."
    }
}

# ---------- Garnet'i sistem klasörüne kur ----------
$garnetExe = Join-Path $GarnetDir "garnet-server.exe"
if (-not (Test-Path $garnetExe)) {
    Step "Garnet $GarnetDir klasörüne kuruluyor"
    $dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
    if (-not $dotnet) { $dotnet = "C:\Program Files\dotnet\dotnet.exe" }
    if (-not (Test-Path $dotnet)) { throw ".NET bulunamadı. .NET 8 SDK kurulu olmalı." }
    & $dotnet tool install garnet-server --tool-path $GarnetDir
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $garnetExe)) { throw "Garnet kurulamadı." }
}

# ---------- Dosya izinleri ----------
Step "Dosya izinleri ayarlanıyor ($Account)"
# Okuma + çalıştırma: kod, ayar, Garnet. Yazma: sadece log klasörü.
icacls $RootDir /grant "${Account}:(OI)(CI)RX" /T /Q | Out-Null
icacls $LogDir  /grant "${Account}:(OI)(CI)M"  /T /Q | Out-Null

# ---------- Servis tanımları ----------
function Write-ServiceXml($id, $name, $desc, $exe, $arguments, $workdir, $depends, $stopTimeout) {
    $dep = ($depends | ForEach-Object { "  <depend>$_</depend>" }) -join "`r`n"
    $xml = @"
<service>
  <id>$id</id>
  <name>$name</name>
  <description>$desc</description>
  <executable>$exe</executable>
  <arguments>$arguments</arguments>
  <workingdirectory>$workdir</workingdirectory>
  <startmode>Automatic</startmode>
$dep
  <stoptimeout>$stopTimeout</stoptimeout>
  <onfailure action="restart" delay="5 sec"/>
  <onfailure action="restart" delay="10 sec"/>
  <onfailure action="restart" delay="30 sec"/>
  <resetfailure>1 hour</resetfailure>
  <logpath>$LogDir</logpath>
  <log mode="roll-by-size">
    <sizeThreshold>10240</sizeThreshold>
    <keepFiles>8</keepFiles>
  </log>
</service>
"@
    $utf8 = New-Object System.Text.UTF8Encoding($false)
    [IO.File]::WriteAllText((Join-Path $ServicesDir "$id.xml"), $xml, $utf8)
    Copy-Item $winsw (Join-Path $ServicesDir "$id.exe") -Force
}

Write-ServiceXml "mmo-garnet" "MMO Garnet (Redis)" "Oyun oturum önbelleği (Redis uyumlu)" `
    $garnetExe "--port $GarnetPort --bind 127.0.0.1" $GarnetDir @() "15 sec"

# Oyun sunucusu kapanırken herkesi kaydeder: ona daha uzun süre tanı.
Write-ServiceXml "mmo-login" "MMO Login Sunucusu" "Hesap girişi ve karakter seçimi" `
    (Join-Path $BinDir "loginserver.exe") "-config `"$ConfigPath`"" $ServerDir @($PostgresService, "mmo-garnet") "15 sec"

Write-ServiceXml "mmo-game" "MMO Oyun Sunucusu" "Harita, oyuncular, sohbet" `
    (Join-Path $BinDir "gameserver.exe") "-config `"$ConfigPath`"" $ServerDir @($PostgresService, "mmo-garnet") "45 sec"

# ---------- Kur ve başlat ----------
foreach ($id in @("mmo-garnet", "mmo-login", "mmo-game")) {
    Step "Servis kuruluyor: $id"
    & (Join-Path $ServicesDir "$id.exe") install
    if ($LASTEXITCODE -ne 0) { throw "$id kurulamadı." }
    # Servisi yetkisi kısıtlı hesapla çalıştır (sc.exe yerine CIM: boş şifreyi PowerShell 5.1 sc.exe'ye geçiremiyor).
    $r = Get-CimInstance Win32_Service -Filter "Name='$id'" |
        Invoke-CimMethod -MethodName Change -Arguments @{ StartName = $Account; StartPassword = "" }
    if ($r.ReturnValue -ne 0) { throw "$id hesabı ayarlanamadı (kod $($r.ReturnValue))." }
    # Elle durdurulmadıkça çökme sonrası Windows da yeniden başlatsın (WinSW'nin kendisi çökerse diye).
    sc.exe failure $id reset= 3600 actions= restart/5000/restart/10000/restart/30000 | Out-Null
}

foreach ($id in @("mmo-garnet", "mmo-login", "mmo-game")) {
    Step "Başlatılıyor: $id"
    Start-Service -Name $id
}
Start-Sleep -Seconds 3

Write-Host ""
Get-Service mmo-garnet, mmo-login, mmo-game | Format-Table Name, Status, StartType -AutoSize
Write-Host "Loglar: $LogDir" -ForegroundColor Green
Write-Host "Durum için: Get-Service mmo-*    Yeniden başlatmak için: Restart-Service mmo-game" -ForegroundColor Green
