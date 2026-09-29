# 指定した .docx を Word で開き、ページ数算出（＝レイアウト）と PDF 出力が通るか確認する
param([Parameter(Mandatory = $true)][string]$File, [switch]$Pdf)
$ErrorActionPreference = "Stop"
try {
  $w = New-Object -ComObject Word.Application
  $w.Visible = $false
  $p = (Resolve-Path $File).Path
  $d = $w.Documents.Open($p)
  $pages = $d.ComputeStatistics(2)
  Write-Output ("OK pages=" + $pages + "  " + [System.IO.Path]::GetFileName($p))
  if ($Pdf) {
    $pdf = [System.IO.Path]::ChangeExtension($p, ".pdf")
    $d.ExportAsFixedFormat($pdf, 17)
    Write-Output ("PDF OK " + $pdf)
  }
  $d.Close(0)
  $w.Quit()
}
catch {
  Write-Output ("NG " + $File + " : " + $_.Exception.Message)
  try { $w.Quit() } catch {}
  Get-Process WINWORD -ErrorAction SilentlyContinue | Stop-Process -Force
}
