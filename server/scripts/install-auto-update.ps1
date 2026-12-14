# Otomatik güncellemeyi kurar: GitHub'da main'e yeni kod gelince VPS birkaç dakika içinde
# kendini günceller (derleme/test başarısızsa çalışan sunucuya dokunmaz).
# Kullanım (Yönetici PowerShell, server klasöründe): .\scripts\install-auto-update.ps1
# Kaldırmak için: .\scripts\uninstall-auto-update.ps1

#Requires -RunAsAdministrator
param([int]$IntervalMinutes = 3)

$ErrorActionPreference = "Stop"
$ServerDir = Split-Path $PSScriptRoot -Parent
$RootDir   = Split-Path $ServerDir -Parent
$TaskName  = "MMO Otomatik Guncelleme"
$Script    = Join-Path $PSScriptRoot "auto-update.ps1"

if (-not (Get-Service mmo-game -ErrorAction SilentlyContinue)) {
    throw "mmo-game servisi yok. Önce .\scripts\install-services.ps1 çalıştır."
}
if (-not (Get-Command git -ErrorAction SilentlyContinue)) { throw "git bulunamadı." }

# Depo Administrator tarafından klonlandı; SYSTEM hesabının bu depoda git çalıştırabilmesi için.
Write-Host "==> git safe.directory ayarlanıyor" -ForegroundColor Cyan
$safe = @(& git config --system --get-all safe.directory 2>$null)
foreach ($dir in @(($RootDir -replace '\\', '/'), ("$RootDir-build" -replace '\\', '/'))) {
    if ($safe -notcontains $dir) { & git config --system --add safe.directory $dir }
}

Write-Host "==> Zamanlanmış görev kuruluyor: her $IntervalMinutes dakikada bir + açılışta" -ForegroundColor Cyan
$action = New-ScheduledTaskAction -Execute "powershell.exe" `
    -Argument "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File `"$Script`""
$repeat = New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(1) -RepetitionInterval (New-TimeSpan -Minutes $IntervalMinutes)
$boot   = New-ScheduledTaskTrigger -AtStartup
$principal = New-ScheduledTaskPrincipal -UserId "SYSTEM" -LogonType ServiceAccount -RunLevel Highest
$settings = New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -StartWhenAvailable `
    -ExecutionTimeLimit (New-TimeSpan -Minutes 30) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger @($repeat, $boot) `
    -Principal $principal -Settings $settings -Description "C:\oyun main dalını izler ve sunucuyu günceller" -Force | Out-Null

Write-Host "==> İlk kontrol şimdi çalıştırılıyor" -ForegroundColor Cyan
Start-ScheduledTask -TaskName $TaskName
Write-Host ""
Write-Host "Tamam. Görev: '$TaskName' (Görev Zamanlayıcı'da görünür)." -ForegroundColor Green
Write-Host "Log: $RootDir\services\logs\auto-update.log" -ForegroundColor Green
Write-Host "Logu canlı izlemek için: Get-Content $RootDir\services\logs\auto-update.log -Wait -Tail 30" -ForegroundColor Green
