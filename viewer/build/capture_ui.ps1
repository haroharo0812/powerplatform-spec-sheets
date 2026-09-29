# 画面確認用: アプリを起動し、タブを順に切り替えてウィンドウ画像を保存する。
# 併せて横断検索を実際に実行し、結果からの画面遷移まで確認する。
# Windows PowerShell 5.1 で実行する（UI Automation を使うため）。
#   powershell -NoProfile -ExecutionPolicy Bypass -File capture_ui.ps1 -Exe <path> -Out <folder>
param(
  [Parameter(Mandatory = $true)][string]$Exe,
  [Parameter(Mandatory = $true)][string]$Out,
  [string]$Keyword = "行サイズ",
  [int]$WaitMs = 1200
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms

Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class Win32Cap {
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd, int cmd);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
"@

$UIA = [System.Windows.Automation.AutomationElement]
$TreeScope = [System.Windows.Automation.TreeScope]

function Save-Window {
  param([IntPtr]$Handle, [string]$Path)
  $rect = New-Object Win32Cap+RECT
  [void][Win32Cap]::GetWindowRect($Handle, [ref]$rect)
  $bmp = New-Object System.Drawing.Bitmap(($rect.Right - $rect.Left), ($rect.Bottom - $rect.Top))
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $hdc = $g.GetHdc()
  # PW_RENDERFULLCONTENT(2) を指定すると WebView2 の内容も取得できる。
  [void][Win32Cap]::PrintWindow($Handle, $hdc, 2)
  $g.ReleaseHdc($hdc)
  $g.Dispose()
  $bmp.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
  $bmp.Dispose()
  Write-Output ("saved: " + $Path)
}

function Find-ByType {
  param($Root, [string]$TypeName)
  $cond = New-Object System.Windows.Automation.PropertyCondition(
    $UIA::ControlTypeProperty, [System.Windows.Automation.ControlType]::$TypeName)
  return $Root.FindAll($TreeScope::Descendants, $cond)
}

New-Item -ItemType Directory -Force -Path $Out | Out-Null
$proc = Start-Process -FilePath $Exe -PassThru
for ($i = 0; $i -lt 60; $i++) {
  Start-Sleep -Milliseconds 400
  $proc.Refresh()
  if ($proc.MainWindowHandle -ne 0) { break }
}
if ($proc.MainWindowHandle -eq 0) { throw "ウィンドウが表示されませんでした。" }

[void][Win32Cap]::ShowWindow($proc.MainWindowHandle, 3)   # 最大化
[void][Win32Cap]::SetForegroundWindow($proc.MainWindowHandle)
Start-Sleep -Milliseconds 2500

$root = $UIA::FromHandle($proc.MainWindowHandle)
$tabs = @(Find-ByType -Root $root -TypeName TabItem)
Write-Output ("tabs: " + $tabs.Count)

for ($i = 0; $i -lt $tabs.Count; $i++) {
  $tab = $tabs[$i]
  $name = $tab.Current.Name
  $tab.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
  Start-Sleep -Milliseconds $WaitMs
  $safe = ($name -replace '[^\w０-９぀-ヿ一-鿿]', '_')
  Save-Window -Handle $proc.MainWindowHandle -Path (Join-Path $Out ("tab{0}_{1}.png" -f ($i + 1), $safe))
}

# --- 横断検索を実際に実行する ---
$searchTab = $tabs | Where-Object { $_.Current.Name -like "*横断検索*" } | Select-Object -First 1
if ($null -eq $searchTab) { $searchTab = $tabs[$tabs.Count - 1] }
$searchTab.GetCurrentPattern(
  [System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
Start-Sleep -Milliseconds 800

$root = $UIA::FromHandle($proc.MainWindowHandle)
$edits = @(Find-ByType -Root $root -TypeName Edit)
if ($edits.Count -eq 0) { throw "検索ボックスが見つかりません。" }
$edits[0].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($Keyword)

$buttons = @(Find-ByType -Root $root -TypeName Button)
$searchButton = $null
for ($i = 0; $i -lt $buttons.Count; $i++) {
  if ($buttons[$i].Current.Name -eq "検索") { $searchButton = $buttons[$i]; break }
}
if ($null -eq $searchButton) { throw "検索ボタンが見つかりません。" }
$searchButton.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
Start-Sleep -Milliseconds 1500
Save-Window -Handle $proc.MainWindowHandle -Path (Join-Path $Out "search_result.png")

# 検索結果の件数を読み取り、先頭行から画面遷移させる
# （WinForms の ListView は UIA では Table + ListItem として見える）
$items = @(Find-ByType -Root $root -TypeName ListItem)
Write-Output ("search hits: " + $items.Count)
if ($items.Count -gt 0) {
  $items[0].GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
  Start-Sleep -Milliseconds 400
  [System.Windows.Forms.SendKeys]::SendWait("{ENTER}")
  Start-Sleep -Milliseconds 2500
  Save-Window -Handle $proc.MainWindowHandle -Path (Join-Path $Out "search_jump.png")
}

Start-Sleep -Milliseconds 300
$proc.CloseMainWindow() | Out-Null
Start-Sleep -Milliseconds 1000
if (-not $proc.HasExited) { $proc.Kill() }
Write-Output "done"
