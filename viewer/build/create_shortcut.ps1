# デスクトップに「Power Platform 調査結果ビューア」のショートカットを作成する。
# 発行済み実行ファイル（publish\PpSpecViewer.exe）があればそれを、無ければ Release ビルドを指す。
param(
  [string]$Name = "Power Platform 調査結果ビューア",
  [switch]$Remove
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot          # viewer フォルダー
$desktop = [Environment]::GetFolderPath("Desktop")
$linkPath = Join-Path $desktop ($Name + ".lnk")

if ($Remove) {
  if (Test-Path $linkPath) { Remove-Item $linkPath -Force; Write-Output ("removed: " + $linkPath) }
  else { Write-Output "ショートカットはありません。" }
  return
}

$candidates = @(
  (Join-Path $root "publish\PpSpecViewer.exe"),
  (Join-Path $root "src\PpSpecViewer.App\bin\Release\net10.0-windows\PpSpecViewer.exe"),
  (Join-Path $root "src\PpSpecViewer.App\bin\Debug\net10.0-windows\PpSpecViewer.exe")
)
$target = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $target) {
  throw "実行ファイルが見つかりません。先に viewer\publish.cmd または dotnet build を実行してください。"
}

$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut($linkPath)
$link.TargetPath = $target
$link.WorkingDirectory = (Split-Path -Parent $target)
$link.IconLocation = ($target + ",0")
$link.Description = "Power Platform の調査結果（技術仕様書・パラメータ 337 件・出典 39 件）を閲覧する"
$link.WindowStyle = 1
$link.Save()
[System.Runtime.InteropServices.Marshal]::ReleaseComObject($shell) | Out-Null

Write-Output ("target  : " + $target)
Write-Output ("shortcut: " + $linkPath)
