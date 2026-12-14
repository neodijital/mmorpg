# Yeni kodu alır, derler ve servisleri yeniden başlatır.
# Kullanım (Yönetici PowerShell, server klasöründe): .\scripts\update.ps1

#Requires -RunAsAdministrator
$ErrorActionPreference = "Stop"
$ServerDir = Split-Path $PSScriptRoot -Parent
Set-Location $ServerDir

Write-Host "==> git pull" -ForegroundColor Cyan
git pull
if ($LASTEXITCODE -ne 0) { throw "git pull başarısız." }

# Çalışan .exe dosyaları kilitli olduğu için önce oyun servislerini durdur.
Write-Host "==> Servisler durduruluyor (oyun sunucusu herkesi kaydeder)" -ForegroundColor Cyan
Stop-Service mmo-game, mmo-login -ErrorAction SilentlyContinue

try {
    & (Join-Path $PSScriptRoot "build.ps1")
}
finally {
    Write-Host "==> Servisler başlatılıyor" -ForegroundColor Cyan
    Start-Service mmo-login, mmo-game
}
Get-Service mmo-* | Format-Table Name, Status -AutoSize
