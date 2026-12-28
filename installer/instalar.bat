@echo off
chcp 65001 >nul
echo ============================================
echo   Instalador do NetoRemote
echo ============================================
echo.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0instalar.ps1"
if %ERRORLEVEL% NEQ 0 (
  echo.
  echo Ocorreu um problema durante a instalacao. Veja a mensagem acima.
  pause
  exit /b %ERRORLEVEL%
)
echo.
echo Instalacao concluida! Voce pode fechar esta janela.
pause
