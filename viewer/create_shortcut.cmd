@echo off
rem デスクトップにショートカットを作成する（削除する場合は引数に /remove を付ける）。
setlocal
cd /d "%~dp0"

if /i "%~1"=="/remove" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "build\create_shortcut.ps1" -Remove
) else (
    powershell -NoProfile -ExecutionPolicy Bypass -File "build\create_shortcut.ps1"
)
pause
