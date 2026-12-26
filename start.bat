@echo off
chcp 65001 >nul
cd /d "%~dp0"
docker info >nul 2>nul
if errorlevel 1 (
  echo Docker Desktop is not running: https://www.docker.com/products/docker-desktop/
  pause
  exit /b 1
)
docker compose up --build
pause
