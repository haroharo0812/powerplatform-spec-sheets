# Excel COM でブックを再計算し、数式の結果（キャッシュ値）を保存する。
# 併せてエラー値の有無を検査し、確認用 PDF を出力する。
param([Parameter(Mandatory = $true)][string]$File, [switch]$Pdf)
$ErrorActionPreference = "Stop"
try {
  $xl = New-Object -ComObject Excel.Application
  $xl.Visible = $false
  $xl.DisplayAlerts = $false
  $path = (Resolve-Path $File).Path
  $wb = $xl.Workbooks.Open($path)
  $xl.CalculateFullRebuild()

  # 数式セルのエラー検査
  $errors = 0
  foreach ($ws in $wb.Worksheets) {
    try {
      $f = $ws.Cells.SpecialCells(-4123)   # xlCellTypeFormulas
      foreach ($c in $f) {
        $v = $c.Text
        if ($v -match '^#(VALUE|REF|NAME|DIV/0|N/A|NUM|NULL)') {
          Write-Output ("ERROR " + $ws.Name + "!" + $c.Address(0, 0) + " = " + $v)
          $errors++
        }
      }
    }
    catch {}
  }
  Write-Output ("formula_errors=" + $errors)
  Write-Output ("sheets=" + $wb.Worksheets.Count)
  foreach ($ws in $wb.Worksheets) {
    Write-Output ("  " + $ws.Name + "  used=" + $ws.UsedRange.Address(0, 0))
  }
  # 区分別件数（凡例シート D 列）の計算結果を確認
  $lg = $wb.Worksheets.Item("02_凡例・記入要領")
  $vals = @()
  for ($r = 1; $r -le 80; $r++) {
    $c = $lg.Cells.Item($r, 4)
    if ($c.HasFormula) { $vals += ("" + $lg.Cells.Item($r, 2).Text + "=" + $c.Text) }
  }
  Write-Output ("counts: " + ($vals -join ", "))

  $wb.Save()
  if ($Pdf) {
    $pdfPath = [System.IO.Path]::ChangeExtension($path, ".pdf")
    $wb.ExportAsFixedFormat(0, $pdfPath)
    Write-Output ("PDF: " + $pdfPath)
  }
  $wb.Close($true)
  $xl.Quit()
  Write-Output "done"
}
catch {
  Write-Output ("NG: " + $_.Exception.Message)
  try { $wb.Close($false) } catch {}
  try { $xl.Quit() } catch {}
}
