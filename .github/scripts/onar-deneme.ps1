# onar-deneme.yml: canlidaki duzenin aynisini kurup guncelleyiciyi bozar ve onarir. Yalniz atilacak bir makinede calistir.
$ErrorActionPreference = "Stop"
$depo  = (Get-Location).Path
$eski  = "22a35b0e8309345faa7ce18569219e877d729fc2"      # 0.273.1: 26.12.2026'da canlida takili kalan surum (guncelleyicisi de eski)
$kok   = "C:\oyun"
$kaynak = "C:\kaynak.git"  # GitHub'in yerine
function Bekle($ne, $kosul) { if (& $kosul) { Write-Host "[TAMAM] $ne" -ForegroundColor Green } else { Get-Content "$kok\services\logs\auto-update.log" -Tail 60 -Encoding UTF8 -ErrorAction SilentlyContinue; throw "BEKLENEN OLMADI: $ne" } }
function Onar { Get-Content "$depo\server\scripts\onar.ps1" -Raw | Invoke-Expression 6>&1 | ForEach-Object { "$_" } | Tee-Object -Variable c | Out-Host; $script:son = $c -join "`n" }
function Git-Ol { $ErrorActionPreference = "Continue"; & git @args 2>&1 | ForEach-Object { "$_" } | Out-Host; if ($LASTEXITCODE) { throw "git $args" } }
function Hazir { (Get-Service mmo-login, mmo-game | Where-Object Status -ne "Running").Count -eq 0 }
function Ozet { (Get-FileHash "$kok\server\bin\gameserver.exe").Hash }

# ---------- Canlidaki duzen ----------
Git-Ol config --global core.longpaths true
Git-Ol clone --quiet --bare $depo $kaynak
Git-Ol -C $kaynak update-ref refs/heads/main HEAD
Git-Ol clone --quiet --branch main $kaynak $kok
Git-Ol -C $kok reset --hard --quiet $eski
Git-Ol clone --quiet --branch main $kaynak "$kok-build"
$tam = (& git -C $kok rev-parse HEAD)
$hedef = (& git -C $kaynak rev-parse main)
$pg = Get-Service postgresql* | Select-Object -First 1
Set-Service $pg.Name -StartupType Manual; Start-Service $pg.Name
$env:PGPASSWORD = "root"
& "$env:PGBIN\psql" -U postgres -c "create user mmo password 'mmo'" -c "create database mmo owner mmo" | Out-Host
(Get-Content "$kok\server\config.example.yaml" -Raw -Encoding UTF8).Replace("BURAYA_GUCLU_SIFRE", "mmo") | Set-Content "$kok\server\config.yaml" -Encoding UTF8
Push-Location "$kok\server"
New-Item -ItemType Directory -Force bin | Out-Null
& go build -o "bin\" ./cmd/...; if ($LASTEXITCODE) { throw "eski surum derlenmedi" }
.\scripts\install-services.ps1 -PostgresService $pg.Name
Pop-Location
Set-Content "$kok\services\deployed.commit" $tam
New-Item -ItemType Directory -Force C:\inetpub\vhosts\baska | Out-Null; Set-Content C:\inetpub\vhosts\baska\site.txt "dokunma"
$ayar = (Get-FileHash "$kok\server\config.yaml").Hash
Start-Sleep 5; Bekle "eski surum calisiyor" { Hazir }

# ---------- 1. Dolu disk: hicbir sey silinmeden durur ----------
Write-Host "::group::1 dolu disk"
$once = Ozet; $n = @(Get-ChildItem "$kok-build" -Recurse -Force -File).FullName
$env:OYUN_EN_AZ_GB = "99999"; Onar; Remove-Item env:OYUN_EN_AZ_GB
Bekle "dolu disk yazildi" { $son -match "NEDEN: C: diski dolmak" -and $son -match "DURDU" }
Bekle "hicbir sey silinmedi, oyun acik" { @($n | Where-Object { -not (Test-Path -LiteralPath $_) }).Count -eq 0 -and (Ozet) -eq $once -and (Hazir) }
Write-Host "::endgroup::"

# ---------- 2. Bozuk derleme klasoru + yarim checkout + git kilidi + exe'yi kilitleyen surec ----------
Write-Host "::group::2 bozuk ve kilitli"
Set-Content "$kok-build\.git\HEAD" "bozuk"
Set-Content "$kok\.git\index.lock" ""
Set-Content "$kok\server\data\esyalar.yaml" "yarim"
Remove-Item "$kok\server\data\klanlar.yaml"
$acik = [IO.File]::Open("$kok-build\README.md", "Open", "Read", "Read")          # derleme klasorunde acik dosya
$kacak = Start-Process "$kok\server\bin\bot.exe" "-n 1 -login 127.0.0.1:1" -PassThru -WindowStyle Hidden   # servis disi surec
Onar
$acik.Close()
Bekle "nedenler yazildi" { $son -match "derleme klasoru .* bozulmus" -and $son -match "git isleminin kilidi" -and $son -match "yarim ya da degismis" }
Write-Host "::endgroup::"
if ($son -match "bir daha calistir") { Write-Host "acik dosya yuzunden durdu, dosya kapaninca yeniden"; Bekle "durunca oyun acik" { Hazir }; Onar }
Bekle "yeni surum kuruldu" { (Get-Content "$kok\services\deployed.commit").Trim() -eq $hedef -and (& git -C $kok rev-parse HEAD) -eq $hedef }
Bekle "servisler acik" { Hazir }
Bekle "durum sayfasi" { (Invoke-WebRequest http://127.0.0.1:7000/durum -UseBasicParsing).StatusCode -eq 200 }
Bekle "degisiklik yedeklendi" { @(Get-ChildItem "$kok\services\yerel-degisiklik-*.patch").Count -ge 1 }

# ---------- 3. Acilmayan yeni surum: calisan surume donulur ----------
Write-Host "::group::3 acilmayan surum"
$calisan = Ozet
Git-Ol clone --quiet --branch main $kaynak C:\bozuk
$m = "C:\bozuk\server\cmd\gameserver\main.go"
$t = [IO.File]::ReadAllText($m); $t = $t -replace 'func main\(\) \{', "func main() {`n`tos.Exit(3)"
if ($t -notmatch '"os"') { $t = $t -replace 'import \(', "import (`n`t`"os`"" }
[IO.File]::WriteAllText($m, $t)
Git-Ol -C C:\bozuk -c user.email=a@b -c user.name=deneme commit -qam "acilmayan surum"
Git-Ol -C C:\bozuk push --quiet origin main
Onar
Write-Host "::endgroup::"
Get-Content "$kok\services\logs\auto-update.log" -Tail 25 -Encoding UTF8
Bekle "eski surume donuldu" { (Ozet) -eq $calisan -and (& git -C $kok rev-parse HEAD) -eq $hedef -and (Get-Content "$kok\services\deployed.commit").Trim() -eq $hedef }
Start-Sleep 5; Bekle "oyun acik" { Hazir }
Bekle "baska siteye ve ayara dokunulmadi" { (Get-Content C:\inetpub\vhosts\baska\site.txt) -eq "dokunma" -and (Get-FileHash "$kok\server\config.yaml").Hash -eq $ayar }

# ---------- 4. Disk kendini temizler ----------
Write-Host "::group::4 otomatik temizlik"
$g = "$kok\server\guncelleme"; $durum = "$g\durum.txt"; $onbellek = "$kok\tools\go\cache"
function Guncelle { & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$kok\server\scripts\auto-update.ps1" @args | Out-Host }
function Sahte($ad, [int]$gunOnce) { New-Item -ItemType Directory -Force (Split-Path $ad) | Out-Null; Set-Content $ad "x"; (Get-Item $ad).LastWriteTime = (Get-Date).AddDays(-$gunOnce) }
$cop = @("$g\elvoras-0.0.1-1.apk", "$g\diyarlar-0.0.2-2.apk", "$g\elvoras-0.0.3-3.apk.part", "$g\elvoras-0.0.4-4.apk.hazir", "$kok\tools\go\tmp\go-build1\a.exe",
    "$kok-build\.git\objects\pack\tmp_pack_eski", "$kok\.git\objects\pack\tmp_pack_eski", "$kok-build-eski-1\a.txt")
$kalsin = @("$g\elvoras-99.0.0-99999.apk", "$g\elvoras-99.0.1-100000.apk.hazir", "$g\OKU.md", "$kok\server\config.yaml", "$kok\server\bin\prev\gameserver.exe")
$cop | ForEach-Object { Sahte $_ 2 }
$kalsin[0..1] | ForEach-Object { Sahte $_ 2 }
Bekle "Go onbellegi dolu" { Test-Path $onbellek }
Guncelle -MinFreeGB 99999 -StopFreeGB 99999      # disk dolu ve temizlik yetmiyor
Write-Host "::endgroup::"
Bekle "artiklar silindi" { -not @($cop | Where-Object { Test-Path $_ }).Count }
Bekle "yayindaki ve bekleyen APK, ayar, yedek exe duruyor" { -not @($kalsin | Where-Object { -not (Test-Path $_) }).Count }
Bekle "Go onbellegi bosaldi" { -not (Test-Path $onbellek) }
Bekle "durum sayfasi uyariyor" { (Get-Content $durum -Raw -Encoding UTF8) -match "UYARI: disk .* GB\)" }
Bekle "oyuna dokunulmadi" { (Hazir) -and (Ozet) -eq $calisan }
Remove-Item $kalsin[0], $kalsin[1]

# Derlenmeyen surum: onbellek siniri derlemeden once uygulanir, yer acilinca uyari kalkar.
Write-Host "::group::5 onbellek siniri"
New-Item -ItemType Directory -Force $onbellek | Out-Null
$f = [IO.File]::Create("$onbellek\sisme"); $f.SetLength(200MB); $f.Close()
Add-Content $m "bozuk kod"
Git-Ol -C C:\bozuk -c user.email=a@b -c user.name=deneme commit -qam "derlenmeyen surum"
Git-Ol -C C:\bozuk push --quiet origin main
Guncelle -CacheMaxGB 0.1 -Force
Write-Host "::endgroup::"
Bekle "onbellek siniri uygulandi" { -not (Test-Path "$onbellek\sisme") }
Bekle "derlenmeyen surum yazildi, oyun acik" { (Get-Content $durum -Raw -Encoding UTF8) -match "kurulamad" -and (Hazir) -and (Ozet) -eq $calisan }
Bekle "uyari kalkti" { -not (Test-Path "$kok\services\disk-uyari.state") }
Write-Host "HEPSI TAMAM" -ForegroundColor Green
exit 0   # son guncelleme bilerek basarisiz (cikis kodu 1); buraya gelindiyse her beklenen oldu
