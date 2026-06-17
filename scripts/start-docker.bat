@echo off
title OVD Docker Infrastructure
echo ==========================================
echo  Starting Docker Compose
echo  (Postgres, Redis, RabbitMQ, Guacamole)
echo ==========================================
echo.
cd /d "%~dp0.."
docker compose up -d
echo.
echo ==========================================
echo  Infrastructure is up.
echo  PostgreSQL: localhost:5432
echo  RabbitMQ:   localhost:15672
echo  Guacamole:  localhost:8080/guacamole
echo ==========================================
pause
