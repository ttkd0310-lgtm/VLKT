@echo off
chcp 65001 >nul
title Vo Lam Ky Truyen - Launcher
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0launcher\VLKT-Updater.ps1"
if errorlevel 1 (
    echo.
    echo Co loi xay ra khi cap nhat. Nhan phim bat ky de dong...
    pause >nul
)
