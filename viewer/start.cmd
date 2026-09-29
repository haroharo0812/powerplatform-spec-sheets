@echo off
rem Power Platform 調査結果ビューア を起動する。
rem 発行済みの実行ファイルがあればそれを、無ければビルドしてから起動する。
setlocal
cd /d "%~dp0"

set "EXE=publish\PpSpecViewer.exe"
if exist "%EXE%" (
    start "" "%EXE%"
    goto :eof
)

echo 初回起動のためビルドします。しばらくお待ちください...
dotnet build -c Release -v quiet
if errorlevel 1 (
    echo.
    echo ビルドに失敗しました。.NET 10 SDK がインストールされているか確認してください。
    pause
    exit /b 1
)
start "" "src\PpSpecViewer.App\bin\Release\net10.0-windows\PpSpecViewer.exe"
