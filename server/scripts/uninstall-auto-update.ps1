# Otomatik güncelleme görevini kaldırır. Servisler ve sunucu çalışmaya devam eder.
#Requires -RunAsAdministrator
$TaskName = "MMO Otomatik Guncelleme"
if (Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue) {
    Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false
    Write-Host "Otomatik güncelleme kaldırıldı." -ForegroundColor Green
} else {
    Write-Host "Görev zaten yok."
}
