@echo off
rem Avvio con doppio clic di tools\finish.ps1 (verifica, misure, commit e push).
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0finish.ps1"
echo.
echo Finito. Il log completo e' in tools\last-run.log. Questa finestra si chiude tra 60 secondi.
timeout /t 60 >nul
