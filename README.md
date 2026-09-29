# Microsoft Power Platform 技術仕様書・パラメータシート

Power Platform 全製品の仕様を、Microsoft の一次情報だけを根拠に整理した成果物です。技術仕様書・パラメータシート・出典一覧表の 3 部構成で、SIer 納品を想定した Word と Excel でも提供しています。

## 収録ファイル

| ファイル | 形式 | 内容 |
| --- | --- | --- |
| `01_Power_Platform技術仕様書.docx` | Word | — |
| `01_technical_spec.html` | HTML | Microsoft Power Platform 技術仕様書 |
| `02_Power_Platformパラメータシート.xlsx` | Excel | — |
| `02_parameter_sheet.html` | HTML | Microsoft Power Platform パラメータシート |
| `03_Power_Platform出典一覧表.docx` | Word | — |
| `03_source_list.html` | HTML | Microsoft Power Platform 技術仕様書 別冊 出典一覧表 |
| `index.html` | HTML | Microsoft Power Platform 技術仕様書・パラメータシート 一式 |
| `viewer/README.md` | Markdown | — |

## 同梱物

- **.csproj**（3 件）… `viewer/src/PpSpecViewer.App/PpSpecViewer.App.csproj`、`viewer/src/PpSpecViewer.Core/PpSpecViewer.Core.csproj`、`viewer/tests/PpSpecViewer.Tests/PpSpecViewer.Tests.csproj`
- **.exe**（1 件）… `viewer/publish/PpSpecViewer.exe`
- **.pdb**（2 件）… `viewer/publish/PpSpecViewer.Core.pdb`、`viewer/publish/PpSpecViewer.pdb`
- **.slnx**（1 件）… `viewer/PpSpecViewer.slnx`
- **.xml**（3 件）… `viewer/publish/Microsoft.Web.WebView2.Core.xml`、`viewer/publish/Microsoft.Web.WebView2.WinForms.xml`、`viewer/publish/Microsoft.Web.WebView2.Wpf.xml`
- **C#**（34 件）… `viewer/src/PpSpecViewer.App/Controls/GroupBarChart.cs`、`viewer/src/PpSpecViewer.App/Controls/KeyPointCard.cs`、`viewer/src/PpSpecViewer.App/Controls/UiFactory.cs`、`viewer/src/PpSpecViewer.App/Infrastructure/SpecStore.cs`、`viewer/src/PpSpecViewer.App/Infrastructure/Theme.cs` ほか 29 件
- **CSS**（1 件）… `assets/style.css`
- **JSON**（1 件）… `viewer/src/PpSpecViewer.App/Resources/spec-data.json`
- **PowerShell**（5 件）… `build/recalc_xlsx.ps1`、`build/update_docx.ps1`、`build/wordcheck.ps1`、`viewer/build/capture_ui.ps1`、`viewer/build/create_shortcut.ps1`
- **Python**（4 件）… `build/build_docx.py`、`build/build_xlsx.py`、`build/export_data.py`、`build/make_icon.py`
- **アイコン**（1 件）… `viewer/src/PpSpecViewer.App/Resources/app.ico`
- **バッチ**（3 件）… `viewer/create_shortcut.cmd`、`viewer/publish.cmd`、`viewer/start.cmd`
- **画像**（9 件）… `viewer/build/icon_preview.png`、`viewer/build/shots/search_jump.png`、`viewer/build/shots/search_result.png`、`viewer/build/shots/tab1___ダッシュボード.png`、`viewer/build/shots/tab2___技術仕様書.png` ほか 4 件

## 補足

- Excel 版は K〜O 列を設計値の記入欄にしています。
- 成果物を読むためのツール類（C#）と生成スクリプトを同梱しています。

---

Microsoft の公式情報（Microsoft Learn など）を根拠にした資料です。記載は作成時点の内容のため、利用時は最新の公式ドキュメントで確認してください。
