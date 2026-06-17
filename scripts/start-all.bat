@echo off
title OVD Monitor Launcher
echo ==========================================
echo  Starting Backend + Frontend
echo ==========================================
echo.
echo [1] Starting Backend (http://localhost:5050)...
start "OVD Backend" cmd /k call "%~dp0start-backend.bat"

echo [2] Starting Frontend (http://localhost:5173)...
start "OVD Frontend" cmd /k call "%~dp0start-frontend.bat"

echo.
echo ==========================================
echo  Both services started in separate windows.
echo ==========================================
timeout /t 3 >nul
