# Power Platform 調査結果ビューア（Windows Forms）

Power Platform の調査結果（技術仕様書 16 章／パラメータ 337 件／出典 39 件）を、
1 つの画面で確認・検索・絞り込みするためのデスクトップアプリケーション。

表示するデータは HTML 版（`01_technical_spec.html` ほか）を解析して生成しているため、
**HTML 版・Word 版・Excel 版とアプリの内容は常に一致する**。

## 画面

| タブ | 内容 |
|---|---|
| ① ダッシュボード | 収録件数、区分別パラメータ件数（棒グラフ・クリックで一覧へ）、設計時にとくに注意すべき事項 6 件（クリックで該当パラメータへ）、関連文書（HTML／Word／Excel）を開くボタン |
| ② 技術仕様書 | 左に章立て（16 章・67 節）、右に本文。表や注記も HTML 版と同じ体裁で表示。語句を入力すると本文中を黄色で強調 |
| ③ パラメータ一覧 | 337 件を区分・キーワード（空白区切り AND）・出典・「非サポート／変更不可のみ」で絞り込み。行を選ぶと詳細と出典リンクを表示。表示中の内容を CSV 出力 |
| ④ 出典一覧 | 39 件。URL を既定のブラウザで開く。**その出典を根拠とするパラメータを逆引き**（ダブルクリックで移動） |
| ⑤ 横断検索 | 技術仕様書・パラメータ・出典をまとめて検索。行をダブルクリック（または Enter）で該当タブへ移動し、章本文では検索語を強調表示 |

`Ctrl+1`〜`Ctrl+5` でタブ切り替え、`Ctrl+F` で横断検索へ移動。

## 起動

デスクトップの **「Power Platform 調査結果ビューア」** ショートカット、または次のいずれか。

```
start.cmd              ソースから起動（初回はビルドが走る）
publish\PpSpecViewer.exe   発行済みの実行ファイル（.NET ランタイム同梱・単一ファイル）
```

- `publish.cmd` … 配布用の実行ファイルを `viewer\publish\` に作り直す
- `create_shortcut.cmd` … デスクトップのショートカットを作り直す（削除は `create_shortcut.cmd /remove`）

アイコンは `../build/make_icon.py` が生成する `src/PpSpecViewer.App/Resources/app.ico`（16〜256 px の 9 サイズ）。
実行ファイル（`ApplicationIcon`）とウィンドウ・タスクバー（埋め込みリソース）の両方で使う。

### 動作要件

- Windows 10 / 11
- .NET 10 SDK（ソースから実行する場合）
- Microsoft Edge WebView2 ランタイム（技術仕様書タブの表示に使用。Windows 11 には標準で同梱。
  無い場合は書式なしのテキスト表示に自動で切り替わる）

## 構成

```
viewer/
  PpSpecViewer.slnx
  src/PpSpecViewer.Core/      データモデル、絞り込み、横断検索、HTML 組み立て、CSV 出力
  src/PpSpecViewer.App/       画面（WinForms）。Resources/spec-data.json を実行ファイルに埋め込む
  tests/PpSpecViewer.Tests/   xUnit テスト 70 件
  build/capture_ui.ps1        画面確認用（起動 → 全タブ撮影 → 検索実行 → 遷移確認）
  build/create_shortcut.ps1   デスクトップのショートカット作成／削除
  start.cmd / publish.cmd / create_shortcut.cmd
../build/export_data.py       HTML 版 → spec-data.json を生成
../build/make_icon.py         app.ico を生成
```

## データの更新

HTML 版を直した場合は、次の順で反映する。

```
python ..\build\export_data.py     # spec-data.json を再生成
dotnet test                        # 件数・整合性を確認（70 件）
```

`dotnet test` には次の確認が含まれる。

- 収録件数が納品物と一致すること（章 16／パラメータ 337／出典 39／区分 13）
- パラメータ ID が一意で、ID 接頭辞と区分が一致すること
- すべてのパラメータに出典があり、その出典が出典一覧に存在すること
- 出典の逆引きが実在するパラメータを指し、総数が一致すること
- 区分別件数が実データと一致すること
- 画面が例外なく組み立てられ、全タブの切り替え・章／パラメータ／出典への移動・横断検索が動くこと
