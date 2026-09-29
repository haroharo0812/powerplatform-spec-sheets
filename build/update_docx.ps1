# Word COM で目次フィールドを更新し、確認用 PDF を書き出す
param(
  [Parameter(Mandatory = $true)][string[]]$Files
)

$word = New-Object -ComObject Word.Application
$word.Visible = $false
$word.DisplayAlerts = 0

foreach ($f in $Files) {
  $path = (Resolve-Path $f).Path
  Write-Output ("open : " + $path)
  $doc = $word.Documents.Open($path)
  # フィールド（TOC / PAGE / NUMPAGES）を更新
  $doc.Fields.Update() | Out-Null
  foreach ($toc in $doc.TablesOfContents) { $toc.Update() | Out-Null }
  $doc.Repaginate()
  # ヘッダー・フッター内のフィールドも更新
  foreach ($sec in $doc.Sections) {
    foreach ($hf in $sec.Headers) { $hf.Range.Fields.Update() | Out-Null }
    foreach ($hf in $sec.Footers) { $hf.Range.Fields.Update() | Out-Null }
  }
  $doc.Save()
  $pdf = [System.IO.Path]::ChangeExtension($path, ".pdf")
  $doc.ExportAsFixedFormat($pdf, 17, $false, 0)
  Write-Output ("pages: " + $doc.ComputeStatistics(2))
  Write-Output ("pdf  : " + $pdf)
  $doc.Close($false)
}

$word.Quit()
[System.Runtime.InteropServices.Marshal]::ReleaseComObject($word) | Out-Null
Write-Output "done"
