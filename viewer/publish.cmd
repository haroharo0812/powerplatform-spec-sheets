@echo off
rem 配布用の実行ファイルを viewer\publish に作成する。
rem 既定は .NET ランタイム同梱（self-contained）。実行先の PC に .NET 10 が不要になる。
setlocal
cd /d "%~dp0"

echo データファイルを HTML 版から作り直します...
python "..\build\export_data.py"
if errorlevel 1 (
    echo データ生成に失敗しました。Python と beautifulsoup4 が必要です。
    pause
    exit /b 1
)

echo 発行しています...
dotnet publish "src\PpSpecViewer.App\PpSpecViewer.App.csproj" ^
    -c Release -r win-x64 --self-contained true ^
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
    -o publish
if errorlevel 1 (
    echo 発行に失敗しました。
    pause
    exit /b 1
)

echo.
echo 完了しました: %cd%\publish\PpSpecViewer.exe
echo （表示には Microsoft Edge WebView2 ランタイムが必要です。Windows 11 には標準で入っています）
pause
