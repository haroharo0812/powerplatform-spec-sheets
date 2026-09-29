# -*- coding: utf-8 -*-
"""
Power Platform パラメータシートを Excel(.xlsx) で生成する。

入力: 02_parameter_sheet.html（337 パラメータ）／03_source_list.html（出典 39 件）
出力: 02_Power_Platformパラメータシート.xlsx

シート構成:
  00_表紙 / 01_改訂履歴 / 02_凡例・記入要領 / 10_パラメータ一覧 / 20_出典一覧
"""
import os
import re

from bs4 import BeautifulSoup, NavigableString, Tag

from openpyxl import Workbook
from openpyxl.styles import Alignment, Border, Font, PatternFill, Side
from openpyxl.utils import get_column_letter
from openpyxl.worksheet.datavalidation import DataValidation
from openpyxl.formatting.rule import CellIsRule
from openpyxl.comments import Comment

BASE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(BASE, "02_Power_Platformパラメータシート.xlsx")

FONT = "游ゴシック"
MONO = "Consolas"
ACCENT = "1F4E79"
ACCENT_L = "E8EEF5"
INPUT_FILL = "FFF7D6"
GREY = "44556A"
LINE = "A6B7C8"

thin = Side(style="thin", color=LINE)
BORDER = Border(left=thin, right=thin, top=thin, bottom=thin)

GROUPS = [
    ("ENV", "環境・テナント"),
    ("DV", "Microsoft Dataverse"),
    ("APP", "Power Apps"),
    ("FLW", "Power Automate（クラウドフロー）"),
    ("RPA", "Power Automate（デスクトップフロー／RPA）"),
    ("PGS", "Power Pages"),
    ("CPS", "Microsoft Copilot Studio"),
    ("AIB", "AI Builder"),
    ("CON", "コネクタ"),
    ("GOV", "ガバナンス・セキュリティ"),
    ("ALM", "ALM（ソリューション管理）"),
    ("LIC", "ライセンス・容量"),
    ("OPS", "監査・監視・運用"),
]
GROUP_MAP = dict(GROUPS)


# ---------- HTML 解析 ----------
def cell_to_text(td):
    """セル内 HTML を Excel 用のプレーンテキストへ変換する。"""
    parts = []
    for node in td.descendants:
        if isinstance(node, NavigableString):
            parent = node.parent
            if isinstance(parent, Tag) and "tag" in (parent.get("class") or []):
                continue
            parts.append(str(node))
        elif isinstance(node, Tag) and "tag" in (node.get("class") or []):
            label = node.get_text(" ", strip=True)
            if label:
                parts.append("【" + label + "】")
    text = "".join(parts)
    text = text.replace(" ", " ")
    text = re.sub(r"[ \t]+", " ", text)
    text = re.sub(r"\s*\n\s*", " ", text)
    return text.strip()


def parse_parameters(path):
    with open(path, encoding="utf-8") as f:
        soup = BeautifulSoup(f.read(), "html.parser")
    rows = []
    table = soup.find("table", id="ps")
    for tr in table.find("tbody").find_all("tr"):
        if "grp" in (tr.get("class") or []):
            continue
        tds = tr.find_all("td")
        if len(tds) < 7:
            continue
        pid = cell_to_text(tds[0])
        grp = pid.split("-")[0]
        if grp == "LIC" and pid.startswith("LIC-BI"):
            grp = "LIC"
        rows.append({
            "id": pid,
            "group": grp,
            "group_name": GROUP_MAP.get(grp, ""),
            "name": cell_to_text(tds[1]),
            "default": cell_to_text(tds[2]),
            "range": cell_to_text(tds[3]),
            "unit": cell_to_text(tds[4]),
            "scope": cell_to_text(tds[5]),
            "src": cell_to_text(tds[6]),
        })
    return rows


def parse_sources(path):
    with open(path, encoding="utf-8") as f:
        soup = BeautifulSoup(f.read(), "html.parser")
    out = []
    table = soup.find("table", class_="tbl")
    for tr in table.find("tbody").find_all("tr"):
        tds = tr.find_all("td")
        if len(tds) < 6:
            continue
        title_cell = tds[1]
        strong = title_cell.find("strong")
        title = strong.get_text(" ", strip=True) if strong else ""
        desc = cell_to_text(title_cell)
        if title and desc.startswith(title):
            desc = desc[len(title):].strip()
        a = tds[4].find("a")
        url = a.get("href") if a else ""
        out.append({
            "id": cell_to_text(tds[0]),
            "title": title,
            "desc": desc,
            "publisher": cell_to_text(tds[2]),
            "updated": cell_to_text(tds[3]).replace(" (", "（").replace(")", "）"),
            "url": url,
            "refs": cell_to_text(tds[5]),
        })
    return out


# ---------- 書式ヘルパー ----------
def fit_page(ws, orientation="portrait", paper=None):
    ws.page_setup.orientation = orientation
    if paper:
        ws.page_setup.paperSize = paper
    ws.page_setup.fitToWidth = 1
    ws.page_setup.fitToHeight = 0
    ws.sheet_properties.pageSetUpPr.fitToPage = True
    ws.page_margins.left = ws.page_margins.right = 0.4
    ws.page_margins.top = ws.page_margins.bottom = 0.5


def style_header(ws, row, ncols, height=30, start_col=1):
    for c in range(start_col, ncols + 1):
        cell = ws.cell(row=row, column=c)
        cell.font = Font(name=FONT, size=9.5, bold=True, color="FFFFFF")
        cell.fill = PatternFill("solid", fgColor=ACCENT)
        cell.alignment = Alignment(horizontal="center", vertical="center", wrap_text=True)
        cell.border = BORDER
    ws.row_dimensions[row].height = height


def put(ws, row, col, value, *, size=9.5, bold=False, color="1A1A1A", fill=None,
        wrap=False, align="left", valign="top", font=FONT, border=True, number_format=None):
    cell = ws.cell(row=row, column=col, value=value)
    cell.font = Font(name=font, size=size, bold=bold, color=color)
    cell.alignment = Alignment(horizontal=align, vertical=valign, wrap_text=wrap)
    if fill:
        cell.fill = PatternFill("solid", fgColor=fill)
    if border:
        cell.border = BORDER
    if number_format:
        cell.number_format = number_format
    return cell


def set_widths(ws, widths):
    for i, w in enumerate(widths, start=1):
        ws.column_dimensions[get_column_letter(i)].width = w


# ---------- 各シート ----------
def sheet_cover(wb, n_param, n_src):
    ws = wb.create_sheet("00_表紙")
    ws.sheet_view.showGridLines = False
    set_widths(ws, [3, 22, 78, 3])

    put(ws, 2, 2, "PARAMETER SHEET", size=9, bold=True, color=ACCENT, border=False)
    ws.merge_cells("B2:C2")
    put(ws, 4, 2, "Microsoft Power Platform", size=22, bold=True, color="16202C", border=False)
    ws.merge_cells("B4:C4")
    ws.row_dimensions[4].height = 34
    put(ws, 5, 2, "パラメータシート", size=16, bold=True, color=ACCENT, border=False)
    ws.merge_cells("B5:C5")
    ws.row_dimensions[5].height = 24
    put(ws, 6, 2, "Power Apps／Power Automate／Power Pages／Copilot Studio／Dataverse",
        size=10, color=GREY, border=False)
    ws.merge_cells("B6:C6")

    rows = [
        ("文書番号", "PP-PARAM-2026-01"),
        ("版数", "1.0"),
        ("作成年月日", "2026年9月20日"),
        ("収録パラメータ数", f"{n_param} 件（13 区分）"),
        ("出典", f"Microsoft 公式ドキュメント {n_src} 件（一次情報のみ・参照日 2026-09-19）"),
        ("関連文書", "PP-SPEC-2026-01 技術仕様書／PP-SRC-2026-01 出典一覧表"),
        ("適用範囲", "Power Platform を用いた業務システムの設計・構築・運用"),
        ("機密区分", "社外秘"),
        ("記載方針", "数値は Microsoft 公式ドキュメントの記載のみを採用。公式値の記載がない項目は"
                     "「公式値の記載なし」と明示し、推測値は記載しない。"),
    ]
    r = 9
    for k, v in rows:
        put(ws, r, 2, k, bold=True, fill="F0F4F8", wrap=True)
        put(ws, r, 3, v, wrap=True)
        if len(v) < 45:
            ws.row_dimensions[r].height = 20
        r += 1

    r += 1
    put(ws, r, 2, "シート構成", size=11, bold=True, color=ACCENT, border=False)
    ws.merge_cells(start_row=r, start_column=2, end_row=r, end_column=3)
    r += 1
    sheets = [
        ("00_表紙", "本シート。文書情報。"),
        ("01_改訂履歴", "版数・改訂日・改訂内容。"),
        ("02_凡例・記入要領", "列の定義、記入対象セル、区分別件数、記入例。"),
        ("10_パラメータ一覧", f"全 {n_param} パラメータ。オートフィルタ・ウィンドウ枠固定つき。"
                              "K〜O 列が本案件での記入欄。"),
        ("20_出典一覧", f"出典 {n_src} 件。URL はハイパーリンク。"),
    ]
    for name, desc in sheets:
        put(ws, r, 2, name, bold=True, fill=ACCENT_L)
        put(ws, r, 3, desc, wrap=True)
        ws.row_dimensions[r].height = 18
        r += 1
    fit_page(ws)
    return ws


def sheet_revision(wb):
    ws = wb.create_sheet("01_改訂履歴")
    ws.sheet_view.showGridLines = False
    set_widths(ws, [3, 8, 14, 70, 12, 12])
    put(ws, 2, 2, "改訂履歴", size=13, bold=True, color=ACCENT, border=False)
    heads = ["版数", "改訂日", "改訂内容", "作成", "承認"]
    for i, h in enumerate(heads, start=2):
        put(ws, 4, i, h)
    style_header(ws, 4, 6, height=22, start_col=2)
    data = [["1.0", "2026-09-20",
             "初版作成（Microsoft 公式ドキュメント 39 件に基づき 337 パラメータを収録）", "－", "－"]]
    r = 5
    for row in data:
        for i, v in enumerate(row, start=2):
            put(ws, r, i, v, wrap=True, valign="center")
        ws.row_dimensions[r].height = 20
        r += 1
    for rr in range(r, r + 6):
        for i in range(2, 7):
            put(ws, rr, i, None)
        ws.row_dimensions[rr].height = 18
    fit_page(ws, "landscape")
    return ws


COLS = [
    ("No", 6, "連番", False),
    ("区分", 7, "パラメータ区分コード", False),
    ("区分名", 24, "区分の名称", False),
    ("パラメータID", 12, "本シート内で一意。技術仕様書・設計書からの参照キー", False),
    ("パラメータ", 34, "パラメータの名称", False),
    ("既定値", 22, "初期状態の値。「—」は既定という概念がないもの", False),
    ("設定可能範囲・上限", 44, "変更できる範囲、または変更不可の固定上限", False),
    ("単位", 10, "値の単位", False),
    ("適用スコープ", 16, "値が評価される単位（テナント／環境／ユーザー／接続／フロー等）", False),
    ("出典ID", 12, "「20_出典一覧」シートの出典ID", False),
    ("設計値（本案件）", 22, "本案件で採用する値を記入", True),
    ("採否", 10, "採用／不採用／対象外／保留 から選択", True),
    ("確認者", 12, "確認した担当者名を記入", True),
    ("確認日", 12, "確認日を記入（YYYY/MM/DD）", True),
    ("設計根拠・備考", 40, "採用理由、制約、申し送り事項を記入", True),
]


def sheet_params(wb, rows):
    ws = wb.create_sheet("10_パラメータ一覧")
    ws.sheet_view.showGridLines = False

    ncols = len(COLS)
    # タイトル行
    put(ws, 1, 1, "Microsoft Power Platform パラメータシート　（PP-PARAM-2026-01 v1.0 / 2026-09-20）",
        size=11, bold=True, color=ACCENT, border=False)
    ws.merge_cells(start_row=1, start_column=1, end_row=1, end_column=ncols)
    ws.row_dimensions[1].height = 20
    put(ws, 2, 1, "K〜O 列（薄黄）が本案件での記入欄。A〜J 列は Microsoft 公式ドキュメントに基づく調査結果のため変更しない。",
        size=9, color=GREY, border=False)
    ws.merge_cells(start_row=2, start_column=1, end_row=2, end_column=ncols)

    hrow = 4
    for i, (name, width, note, is_input) in enumerate(COLS, start=1):
        c = put(ws, hrow, i, name)
        c.comment = Comment(note, "PP-PARAM-2026-01")
    style_header(ws, hrow, ncols, height=32)
    set_widths(ws, [c[1] for c in COLS])

    r = hrow + 1
    for n, p in enumerate(rows, start=1):
        put(ws, r, 1, n, align="center", valign="center")
        put(ws, r, 2, p["group"], align="center", valign="center", font=MONO, size=9)
        put(ws, r, 3, p["group_name"], wrap=True)
        put(ws, r, 4, p["id"], font=MONO, size=9, bold=True, color=ACCENT)
        put(ws, r, 5, p["name"], wrap=True)
        put(ws, r, 6, p["default"], wrap=True)
        put(ws, r, 7, p["range"], wrap=True)
        put(ws, r, 8, p["unit"], wrap=True, align="center")
        put(ws, r, 9, p["scope"], wrap=True)
        put(ws, r, 10, p["src"], font=MONO, size=9, align="center")
        for col in range(11, 16):
            put(ws, r, col, None, fill=INPUT_FILL, wrap=True)
        ws.cell(row=r, column=14).number_format = "yyyy/mm/dd"
        r += 1
    last = r - 1

    ws.auto_filter.ref = f"A{hrow}:{get_column_letter(ncols)}{last}"
    ws.freeze_panes = f"E{hrow + 1}"

    dv = DataValidation(type="list", formula1='"採用,不採用,対象外,保留"', allow_blank=True,
                        showErrorMessage=True, errorTitle="入力値が不正です",
                        error="採用／不採用／対象外／保留 のいずれかを選択してください。")
    ws.add_data_validation(dv)
    dv.add(f"L{hrow + 1}:L{last}")

    rng = f"L{hrow + 1}:L{last}"
    ws.conditional_formatting.add(rng, CellIsRule(
        operator="equal", formula=['"採用"'],
        font=Font(name=FONT, size=9.5, bold=True, color="1F6B3B")))
    ws.conditional_formatting.add(rng, CellIsRule(
        operator="equal", formula=['"不採用"'],
        font=Font(name=FONT, size=9.5, bold=True, color="8F2B2B")))

    ws.print_title_rows = f"{hrow}:{hrow}"
    fit_page(ws, "landscape", ws.PAPERSIZE_A3)
    return ws, hrow, last


def merge_desc(ws, row, start_col=5, end_col=7):
    """説明欄（E:G）を結合し、罫線を通す。"""
    ws.merge_cells(start_row=row, start_column=start_col, end_row=row, end_column=end_col)
    for c in range(start_col, end_col + 1):
        ws.cell(row=row, column=c).border = BORDER


def sheet_legend(wb, rows, hrow, last):
    ws = wb.create_sheet("02_凡例・記入要領")
    ws.sheet_view.showGridLines = False
    set_widths(ws, [3, 22, 26, 12, 18, 14, 58])

    put(ws, 2, 2, "凡例・記入要領", size=13, bold=True, color=ACCENT, border=False)

    put(ws, 4, 2, "1. 列の定義（10_パラメータ一覧）", size=11, bold=True, color=ACCENT, border=False)
    for i, h in enumerate(["列", "列名", "区分", "内容"], start=2):
        put(ws, 5, i, h)
    merge_desc(ws, 5)
    style_header(ws, 5, 7, height=20, start_col=2)
    r = 6
    for i, (name, width, note, is_input) in enumerate(COLS, start=1):
        put(ws, r, 2, get_column_letter(i) + " 列", align="center")
        put(ws, r, 3, name, bold=True, wrap=True)
        put(ws, r, 4, "記入欄" if is_input else "調査結果",
            align="center", fill=INPUT_FILL if is_input else None, bold=is_input)
        put(ws, r, 5, note, wrap=True)
        merge_desc(ws, r)
        ws.row_dimensions[r].height = 17
        r += 1

    r += 1
    put(ws, r, 2, "2. 記入例（この行は例示です。10_パラメータ一覧には記入されていません）",
        size=11, bold=True, color=ACCENT, border=False)
    r += 1
    ex_heads = ["パラメータID", "設計値（本案件）", "採否", "確認者", "確認日", "設計根拠・備考"]
    for i, h in enumerate(ex_heads, start=2):
        put(ws, r, i, h)
    style_header(ws, r, 7, height=20, start_col=2)
    r += 1
    ex = ["APP-003", "500（既定のまま）", "採用", "情報システム部 山田", "2026/10/01",
          "対象データ 300 件のため既定値で充足。将来 2,000 件超が見込まれる場合は委任設計へ変更する。"]
    for i, v in enumerate(ex, start=2):
        put(ws, r, i, v, wrap=True, fill=INPUT_FILL if i > 2 else None)
    ws.row_dimensions[r].height = 30

    r += 2
    put(ws, r, 2, "3. 区分別件数（件数は 10_パラメータ一覧 から自動集計）",
        size=11, bold=True, color=ACCENT, border=False)
    r += 1
    for i, h in enumerate(["区分", "区分名", "件数", "主な収録内容"], start=2):
        put(ws, r, i, h)
    merge_desc(ws, r)
    style_header(ws, r, 7, height=20, start_col=2)
    head_row = r
    summaries = {
        "ENV": "環境種別、既定環境の含有容量、バックアップ保持と復元マトリクス、容量通知しきい値",
        "DV": "行サイズ 8,060 バイト、列型の既定値／上限、サービス保護制限、Web API、セキュリティモデル",
        "APP": "要求タイムアウト、非委任データ行制限、対応ブラウザ／OS、数値精度、埋め込み制約",
        "FLW": "アクション数 500、実行時間 30 日、同時実行、スループット、PPR、リトライ",
        "RPA": "並列実行条件と RDS 要件、Bot とライセンスの対応、プロセスマイニング容量",
        "PGS": "容量パック、Tier 別価格、ユーザー計上ルール、含有 Dataverse 容量",
        "CPS": "RPM／RPH クォータ、ナレッジソース上限、Copilot Credits の課金レート、125 % 強制",
        "AIB": "ライセンス別クレジット、2026-11-01 の同梱クレジット削除、割当と超過の挙動",
        "CON": "主要 4 コネクタのスロットリング値、認証方式、委任不可列",
        "GOV": "データポリシーの 3 グループと優先関係、反映レイテンシ、マネージド環境、環境グループ",
        "ALM": "ソリューション前提条件、復元後の挙動、行サイズ超過時のインポート失敗",
        "LIC": "PPR 上限、Dataverse 容量アクルーアル、参考価格、Dataverse for Teams、Power BI 境界情報",
        "OPS": "監査保持期間 24,855 日、監査対象外操作、PPR レポートの制約、容量レポート権限",
    }
    r += 1
    for code, name in GROUPS:
        put(ws, r, 2, code, align="center", font=MONO, size=9, bold=True)
        put(ws, r, 3, name, wrap=True)
        c = put(ws, r, 4, f'=COUNTIF(\'10_パラメータ一覧\'!$B${hrow + 1}:$B${last},$B{r})',
                align="center")
        put(ws, r, 5, summaries.get(code, ""), wrap=True)
        merge_desc(ws, r)
        ws.row_dimensions[r].height = 17
        r += 1
    put(ws, r, 2, "合計", bold=True, align="center", fill=ACCENT_L)
    put(ws, r, 3, "", fill=ACCENT_L)
    put(ws, r, 4, f"=SUM(D{head_row + 1}:D{r - 1})", bold=True, align="center", fill=ACCENT_L)
    put(ws, r, 5, "", fill=ACCENT_L)
    merge_desc(ws, r)

    r += 2
    put(ws, r, 2, "4. 設計時にとくに確認すべきパラメータ", size=11, bold=True, color=ACCENT, border=False)
    r += 1
    for i, h in enumerate(["パラメータID", "要旨"], start=2):
        put(ws, r, i, h)
    ws.merge_cells(start_row=r, start_column=3, end_row=r, end_column=7)
    for c in range(3, 8):
        ws.cell(row=r, column=c).border = BORDER
    style_header(ws, r, 7, height=20, start_col=2)
    r += 1
    keys = [
        ("FLW-028 / LIC-001", "Power Automate の PPR は移行期間値で緩和中。終了後は公式値（Premium 40,000/ユーザー/24時間）へ切り替わる。"),
        ("FLW-020", "同時実行制御は一度 ON にすると OFF に戻せない（トリガーの削除・再追加が必要）。"),
        ("DV-001 / ALM-007", "Dataverse の行サイズ上限 8,060 バイトは拡張不可。列追加を続けるとソリューションインポートが失敗する。"),
        ("DV-007", "File 列の最大サイズは保存後に変更できない。"),
        ("AIB-006 / AIB-007", "AI Builder の同梱クレジットは 2026-11-01 に削除。新規顧客はアドオンを購入できない。"),
        ("CPS-042", "Copilot Studio はプリペイド容量の 125 % でカスタムエージェントが無効化される。"),
        ("LIC-022", "Power Apps per app は 2026-01-02 以降、一部チャネルで新規顧客に提供されない。"),
        ("ENV-012 / ENV-018", "バックアップ保持は既定 7 日（運用マネージド環境のみ最大 28 日）。運用環境へ直接復元できない。"),
    ]
    for pid, desc in keys:
        put(ws, r, 2, pid, font=MONO, size=9, bold=True, color=ACCENT, wrap=True)
        put(ws, r, 3, desc, wrap=True)
        ws.merge_cells(start_row=r, start_column=3, end_row=r, end_column=7)
        for c in range(3, 8):
            ws.cell(row=r, column=c).border = BORDER
        ws.row_dimensions[r].height = 28
        r += 1
    fit_page(ws)
    return ws


def sheet_sources(wb, sources):
    ws = wb.create_sheet("20_出典一覧")
    ws.sheet_view.showGridLines = False
    set_widths(ws, [8, 40, 46, 18, 16, 52, 40])

    put(ws, 1, 1, "出典一覧（Microsoft 公式ドキュメント・参照日 2026-09-19）",
        size=11, bold=True, color=ACCENT, border=False)
    ws.merge_cells("A1:G1")
    put(ws, 2, 1, "「文書更新日」は各記事の ms.date（括弧内は公開反映日時）。内容は予告なく変更されるため、適用前に URL で最新の記載を確認すること。",
        size=9, color=GREY, border=False)
    ws.merge_cells("A2:G2")

    heads = ["出典ID", "文書タイトル（原題）", "内容", "発行者・サイト", "文書更新日", "URL", "主な参照箇所"]
    for i, h in enumerate(heads, start=1):
        put(ws, 4, i, h)
    style_header(ws, 4, len(heads), height=26)

    r = 5
    for s in sources:
        put(ws, r, 1, s["id"], font=MONO, size=9, bold=True, color=ACCENT, align="center")
        put(ws, r, 2, s["title"], wrap=True, bold=True)
        put(ws, r, 3, s["desc"], wrap=True)
        put(ws, r, 4, s["publisher"], wrap=True)
        put(ws, r, 5, s["updated"], wrap=True, align="center")
        c = put(ws, r, 6, s["url"], wrap=True, color="2B6CB0", size=9)
        if s["url"]:
            c.hyperlink = s["url"]
            c.font = Font(name=FONT, size=9, color="2B6CB0", underline="single")
        put(ws, r, 7, s["refs"], wrap=True, size=9)
        # 行高は Excel の自動調整に任せる（固定するとテキストが切れる）
        r += 1

    ws.auto_filter.ref = f"A4:G{r - 1}"
    ws.freeze_panes = "B5"
    ws.print_title_rows = "4:4"
    fit_page(ws, "landscape", ws.PAPERSIZE_A3)
    return ws


def main():
    params = parse_parameters(os.path.join(BASE, "02_parameter_sheet.html"))
    sources = parse_sources(os.path.join(BASE, "03_source_list.html"))
    print("parsed params:", len(params), " sources:", len(sources))

    wb = Workbook()
    wb.remove(wb.active)

    sheet_cover(wb, len(params), len(sources))
    sheet_revision(wb)
    ws_p, hrow, last = sheet_params(wb, params)
    sheet_legend(wb, params, hrow, last)
    sheet_sources(wb, sources)

    # シート順を整える
    wb._sheets = [wb["00_表紙"], wb["01_改訂履歴"], wb["02_凡例・記入要領"],
                  wb["10_パラメータ一覧"], wb["20_出典一覧"]]
    wb.active = 0

    props = wb.properties
    props.title = "Microsoft Power Platform パラメータシート"
    props.subject = "PP-PARAM-2026-01 v1.0"
    props.creator = "PP-PARAM-2026-01"
    props.category = "技術仕様"

    wb.save(OUT)
    print("written:", OUT)
    print("params rows:", hrow + 1, "-", last)


if __name__ == "__main__":
    main()
