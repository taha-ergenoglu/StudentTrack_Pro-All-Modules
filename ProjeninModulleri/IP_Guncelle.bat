@echo off
chcp 65001 >nul
powershell -NoProfile -ExecutionPolicy Bypass -Command "$rg='StudentTracking_RG'; $srv='student-tracking-pro-server'; $rule='Guncel_Bilgisayarim'; $ip=(Invoke-RestMethod -Uri 'https://api.ipify.org').Trim(); Write-Host \"Algılanan IP: $ip - Azure güvenlik duvarı güncelleniyor...\" -ForegroundColor Cyan; az sql server firewall-rule create -g $rg -s $srv -n $rule --start-ip-address $ip --end-ip-address $ip; Write-Host 'IP başarıyla güncellendi!' -ForegroundColor Green"
pause