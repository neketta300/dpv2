@echo off
chcp 1251 >nul
setlocal EnableDelayedExpansion

echo ==========================================
echo  Razblokirovka vseh USB-ustroistv
echo ==========================================
echo.

REM 1. Ensure PostgreSQL container is running
echo [1] Proverka PostgreSQL...
docker ps --filter "name=ovd-postgres" --format "{{.Names}}" | findstr /I "ovd-postgres" >nul
if errorlevel 1 (
    echo      PostgreSQL ne zapuschen. Zapuskaem konteiner...
    docker compose up -d postgres
    timeout /t 5 /nobreak >nul
) else (
    echo      PostgreSQL uzhe zapuschen.
)

REM 2. Unblock all devices in database
echo [2] Sbros statusa blocked -^> approved v baze dannyh...
docker exec -i ovd-postgres psql -U postgres -d security_monitoring < "%~dp0unblock-all.sql" >nul 2>&1
if errorlevel 1 (
    echo      Oshibka pri obnovlenii bazy dannyh.
    pause
    exit /b 1
)
echo      Gotovo.

REM 3. Clear Windows registry restrictions
echo [3] Ochistka reestra blokirovok USB...
powershell -NoProfile -ExecutionPolicy Bypass -Command "Remove-ItemProperty -Path 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\DeviceInstall\Restrictions' -Name 'DenyDeviceIDs' -ErrorAction SilentlyContinue; Remove-Item -Path 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\DeviceInstall\Restrictions\DenyDeviceIDsList' -Recurse -ErrorAction SilentlyContinue"
echo      Gotovo.

echo.
echo ==========================================
echo  Vse ustroistva razblokirovany.
echo  Perezapustite agenta, esli on zapuschen.
echo ==========================================
pause
