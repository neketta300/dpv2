@echo off
title OVD Backend
echo ==========================================
echo  Starting Backend (ASP.NET Core)
echo  URL: http://localhost:5050
echo  Swagger: http://localhost:5050/swagger
echo ==========================================
echo.
cd /d "%~dp0..\backend\src\Api"
dotnet run --urls "http://localhost:5050"
echo.
pause
