@echo off
setlocal
echo Removendo o atalho "Cor do Teclado" da Area de Trabalho...
powershell -NoProfile -ExecutionPolicy Bypass -Command "Remove-Item -ErrorAction SilentlyContinue ([Environment]::GetFolderPath('Desktop')+'\Cor do Teclado.lnk')"
if exist "%LOCALAPPDATA%\G15-Teclado\teclas.json" del "%LOCALAPPDATA%\G15-Teclado\teclas.json"
rd "%LOCALAPPDATA%\G15-Teclado" 2>nul
if exist "%ProgramFiles%\G15-ModoG\G15-ModoG.exe" (
  echo Removendo a tecla G ^(o Windows vai pedir permissao de administrador^)...
  start "" /wait "%ProgramFiles%\G15-ModoG\G15-ModoG.exe" --desinstalar
)
echo.
echo Pronto. A cor gravada no teclado continua valendo ate voce escolher outra.
echo Para remover a biblioteca tambem, rode:  python -m pip uninstall hidapi
echo.
pause
