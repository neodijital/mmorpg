# install-services.ps1 ile kurulan servisleri durdurur ve kaldırır.
# Kod, ayar, veritabanı ve loglar silinmez.
# Kullanım (Yönetici PowerShell, server klasöründe): .\scripts\uninstall-services.ps1

#Requires -RunAsAdministrator
$ErrorActionPreference = "Stop"

$ServicesDir = Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) "services"

foreach ($id in @("mmo-game", "mmo-login", "mmo-garnet")) {
    if (-not (Get-Service -Name $id -ErrorAction SilentlyContinue)) {
        Write-Host "$id zaten kurulu değil."
        continue
    }
    Write-Host "==> Durduruluyor ve kaldırılıyor: $id" -ForegroundColor Cyan
    Stop-Service -Name $id -Force -ErrorAction SilentlyContinue
    $exe = Join-Path $ServicesDir "$id.exe"
    if (Test-Path $exe) { & $exe uninstall | Out-Null } else { sc.exe delete $id | Out-Null }
}
Write-Host "Tamam. Loglar $ServicesDir\logs klasöründe duruyor." -ForegroundColor Green
