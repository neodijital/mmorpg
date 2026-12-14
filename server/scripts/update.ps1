# Elle güncelleme: otomatik güncellemeyle aynı güvenli yolu kullanır
# (önce ayrı klasörde derle ve test et, başarılıysa servisleri yenile).
# Kullanım (Yönetici PowerShell, server klasöründe): .\scripts\update.ps1

#Requires -RunAsAdministrator
& (Join-Path $PSScriptRoot "auto-update.ps1") -Force
Get-Service mmo-* | Format-Table Name, Status -AutoSize
