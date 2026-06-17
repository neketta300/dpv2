@echo off
title OVD Stop All
echo ==========================================
echo  Stopping all OVD services
echo ==========================================
echo.

echo [1] Stopping Backend (port 5050)...
for /f "tokens=5" %%a in ('netstat -ano ^| findstr :5050') do (
    echo    Killing PID %%a
    taskkill /PID %%a /F >nul 2>&1
)

echo [2] Stopping Frontend (port 5173)...
for /f "tokens=5" %%a in ('netstat -ano ^| findstr :5173') do (
    echo    Killing PID %%a
    taskkill /PID %%a /F >nul 2>&1
)

echo [3] Stopping window processes (fallback)...
taskkill /F /FI "WINDOWTITLE eq OVD Backend" >nul 2>&1
taskkill /F /FI "WINDOWTITLE eq OVD Frontend" >nul 2>&1

echo [4] Stopping Docker Compose...
cd /d "%~dp0.."
docker compose down

echo.
echo ==========================================
echo  All services stopped.
echo ==========================================
pause
