@echo off
title OVD Frontend
echo ==========================================
echo  Starting Frontend (React + Vite)
echo  URL: http://localhost:5173
echo ==========================================
echo.
cd /d "%~dp0..\frontend"
npm run dev
echo.
pause
