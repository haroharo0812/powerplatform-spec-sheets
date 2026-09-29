# -*- coding: utf-8 -*-
"""
Power Platform 技術仕様書／別冊 出典一覧表 を Word(.docx) で生成する。

入力: 01_technical_spec.html / 03_source_list.html（HTML 版と内容を一致させるため解析して流し込む）
出力: 01_Power_Platform技術仕様書.docx / 03_Power_Platform出典一覧表.docx

生成後に Word COM で目次フィールドを更新し PDF を書き出す想定（update_docx.ps1）。
"""
import os
import re
import sys
from copy import deepcopy

from bs4 import BeautifulSoup, NavigableString, Tag

from docx import Document
from docx.enum.section import WD_SECTION
from docx.enum.table import WD_TABLE_ALIGNMENT
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_LINE_SPACING, WD_BREAK
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from docx.shared import Pt, Mm, RGBColor, Emu

BASE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

# ---------- 体裁定義 ----------
F_MINCHO = "游明朝"          # 本文（和文）
F_GOTHIC = "游ゴシック"      # 見出し・表（和文）
F_LATIN = "Segoe UI"         # 欧文
F_MONO = "Consolas"          # コード
C_ACCENT = RGBColor(0x1F, 0x4E, 0x79)
C_ACCENT_HEX = "1F4E79"
C_LINE_HEX = "A6B7C8"
C_HDRTEXT = RGBColor(0xFF, 0xFF, 0xFF)
C_GREY = RGBColor(0x44, 0x55, 0x6A)


# ---------- OOXML の子要素順序（CT_* のシーケンス順）----------
# 順序違反は Word の再計算・PDF 書き出しで異常終了を招くため、必ずこの順に挿入する。
ORDER_TBLPR = ["tblStyle", "tblpPr", "tblOverlap", "bidiVisual", "tblStyleRowBandSize",
               "tblStyleColBandSize", "tblW", "jc", "tblCellSpacing", "tblInd", "tblBorders",
               "shd", "tblLayout", "tblCellMar", "tblLook", "tblCaption", "tblDescription"]
ORDER_TCPR = ["cnfStyle", "tcW", "gridSpan", "hMerge", "vMerge", "tcBorders", "shd", "noWrap",
              "tcMar", "textDirection", "tcFitText", "vAlign", "hideMark"]
ORDER_TRPR = ["cnfStyle", "divId", "gridBefore", "gridAfter", "wBefore", "wAfter", "cantSplit",
              "trHeight", "tblHeader", "tblCellSpacing", "jc", "hidden"]
ORDER_PPR = ["pStyle", "keepNext", "keepLines", "pageBreakBefore", "framePr", "widowControl",
             "numPr", "suppressLineNumbers", "pBdr", "shd", "tabs", "suppressAutoHyphens",
             "kinsoku", "wordWrap", "overflowPunct", "topLinePunct", "autoSpaceDE",
             "autoSpaceDN", "bidi", "adjustRightInd", "snapToGrid", "spacing", "ind",
             "contextualSpacing", "mirrorIndents", "suppressOverlap", "jc", "textDirection",
             "textAlignment", "textboxTightWrap", "outlineLvl", "divId", "cnfStyle", "rPr",
             "sectPr", "pPrChange"]
ORDER_SECTPR = ["footnotePr", "endnotePr", "type", "pgSz", "pgMar", "paperSrc", "pgBorders",
                "lnNumType", "pgNumType", "cols", "formProt", "vAlign", "noEndnote", "titlePg",
                "textDirection", "bidi", "rtlGutter", "docGrid", "printerSettings",
                "sectPrChange"]


def localname(el):
    return el.tag.split("}")[-1]


def insert_ordered(parent, child, order):
    """スキーマ順序を守って child を parent に挿入する。"""
    name = localname(child)
    if name not in order:
        parent.append(child)
        return child
    idx = order.index(name)
    for existing in list(parent):
        en = localname(existing)
        if en in order and order.index(en) > idx:
            existing.addprevious(child)
            return child
    parent.append(child)
    return child


def set_run_fonts(run, ascii_font=F_LATIN, ea_font=F_MINCHO):
    """欧文/和文フォントを個別に設定する（w:rFonts の eastAsia 指定）。"""
    run.font.name = ascii_font
    rpr = run._element.get_or_add_rPr()
    rfonts = rpr.find(qn("w:rFonts"))
    if rfonts is None:
        rfonts = OxmlElement("w:rFonts")
        rpr.insert(0, rfonts)
    rfonts.set(qn("w:ascii"), ascii_font)
    rfonts.set(qn("w:hAnsi"), ascii_font)
    rfonts.set(qn("w:cs"), ascii_font)
    rfonts.set(qn("w:eastAsia"), ea_font)


def cell_shade(cell, fill_hex):
    tcpr = cell._tc.get_or_add_tcPr()
    old = tcpr.find(qn("w:shd"))
    if old is not None:
        tcpr.remove(old)
    shd = OxmlElement("w:shd")
    shd.set(qn("w:val"), "clear")
    shd.set(qn("w:color"), "auto")
    shd.set(qn("w:fill"), fill_hex)
    insert_ordered(tcpr, shd, ORDER_TCPR)


def cell_borders(cell, spec):
    """spec: {"left": (sz, color), ...}"""
    tcpr = cell._tc.get_or_add_tcPr()
    old = tcpr.find(qn("w:tcBorders"))
    if old is not None:
        tcpr.remove(old)
    borders = OxmlElement("w:tcBorders")
    for edge in ("top", "left", "bottom", "right"):
        if edge not in spec:
            continue
        sz, color = spec[edge]
        e = OxmlElement("w:" + edge)
        e.set(qn("w:val"), "single")
        e.set(qn("w:sz"), str(sz))
        e.set(qn("w:space"), "0")
        e.set(qn("w:color"), color)
        borders.append(e)
    insert_ordered(tcpr, borders, ORDER_TCPR)


def cell_margins(table, top=40, bottom=40, left=80, right=80):
    tblpr = table._tbl.tblPr
    old = tblpr.find(qn("w:tblCellMar"))
    if old is not None:
        tblpr.remove(old)
    mar = OxmlElement("w:tblCellMar")
    for tag, val in (("top", top), ("left", left), ("bottom", bottom), ("right", right)):
        e = OxmlElement("w:" + tag)
        e.set(qn("w:w"), str(val))
        e.set(qn("w:type"), "dxa")
        mar.append(e)
    insert_ordered(tblpr, mar, ORDER_TBLPR)


def table_borders(table, color=C_LINE_HEX, sz=6):
    tblpr = table._tbl.tblPr
    old = tblpr.find(qn("w:tblBorders"))
    if old is not None:
        tblpr.remove(old)
    borders = OxmlElement("w:tblBorders")
    for edge in ("top", "left", "bottom", "right", "insideH", "insideV"):
        e = OxmlElement("w:" + edge)
        e.set(qn("w:val"), "single")
        e.set(qn("w:sz"), str(sz))
        e.set(qn("w:space"), "0")
        e.set(qn("w:color"), color)
        borders.append(e)
    insert_ordered(tblpr, borders, ORDER_TBLPR)


def repeat_header(row):
    trpr = row._tr.get_or_add_trPr()
    e = OxmlElement("w:tblHeader")
    e.set(qn("w:val"), "true")
    insert_ordered(trpr, e, ORDER_TRPR)


def keep_with_next(paragraph):
    paragraph.paragraph_format.keep_with_next = True


def para_border(paragraph, edge="bottom", sz=12, color=C_ACCENT_HEX, space=4):
    ppr = paragraph._p.get_or_add_pPr()
    pbdr = ppr.find(qn("w:pBdr"))
    if pbdr is None:
        pbdr = OxmlElement("w:pBdr")
        insert_ordered(ppr, pbdr, ORDER_PPR)
    old = pbdr.find(qn("w:" + edge))
    if old is not None:
        pbdr.remove(old)
    e = OxmlElement("w:" + edge)
    e.set(qn("w:val"), "single")
    e.set(qn("w:sz"), str(sz))
    e.set(qn("w:space"), str(space))
    e.set(qn("w:color"), color)
    # pBdr 内も top,left,bottom,right,between,bar の順
    pbdr_order = ["top", "left", "bottom", "right", "between", "bar"]
    insert_ordered(pbdr, e, pbdr_order)


def add_field(paragraph, instr, ascii_font=F_LATIN, size=9, color=C_GREY):
    """PAGE / NUMPAGES などのフィールドを挿入する。"""
    r1 = paragraph.add_run()
    set_run_fonts(r1, ascii_font, F_GOTHIC)
    r1.font.size = Pt(size)
    r1.font.color.rgb = color
    fld = OxmlElement("w:fldChar")
    fld.set(qn("w:fldCharType"), "begin")
    r1._element.append(fld)

    r2 = paragraph.add_run()
    set_run_fonts(r2, ascii_font, F_GOTHIC)
    instr_el = OxmlElement("w:instrText")
    instr_el.set(qn("xml:space"), "preserve")
    instr_el.text = instr
    r2._element.append(instr_el)

    r3 = paragraph.add_run()
    fld2 = OxmlElement("w:fldChar")
    fld2.set(qn("w:fldCharType"), "separate")
    r3._element.append(fld2)

    r4 = paragraph.add_run("1")
    set_run_fonts(r4, ascii_font, F_GOTHIC)
    r4.font.size = Pt(size)
    r4.font.color.rgb = color

    r5 = paragraph.add_run()
    fld3 = OxmlElement("w:fldChar")
    fld3.set(qn("w:fldCharType"), "end")
    r5._element.append(fld3)


def add_toc_field(paragraph, levels="1-3"):
    run = paragraph.add_run()
    fld = OxmlElement("w:fldChar")
    fld.set(qn("w:fldCharType"), "begin")
    fld.set(qn("w:dirty"), "true")
    run._element.append(fld)
    instr = OxmlElement("w:instrText")
    instr.set(qn("xml:space"), "preserve")
    instr.text = f' TOC \\o "{levels}" \\h \\z \\u '
    run._element.append(instr)
    fld2 = OxmlElement("w:fldChar")
    fld2.set(qn("w:fldCharType"), "separate")
    run._element.append(fld2)
    t = OxmlElement("w:t")
    t.text = "［Word 上で F9 キーを押すと目次が更新されます］"
    run._element.append(t)
    fld3 = OxmlElement("w:fldChar")
    fld3.set(qn("w:fldCharType"), "end")
    run._element.append(fld3)


# ---------- スタイル定義 ----------
def setup_styles(doc):
    st = doc.styles["Normal"]
    st.font.size = Pt(10.5)
    st.font.color.rgb = RGBColor(0x1A, 0x1A, 0x1A)
    set_run_fonts_style(st, F_LATIN, F_MINCHO)
    pf = st.paragraph_format
    pf.line_spacing_rule = WD_LINE_SPACING.MULTIPLE
    pf.line_spacing = 1.15
    pf.space_after = Pt(6)

    specs = [
        ("Heading 1", 15, True, C_ACCENT, 18, 8),
        ("Heading 2", 12.5, True, C_ACCENT, 14, 6),
        ("Heading 3", 11, True, RGBColor(0x22, 0x33, 0x44), 10, 4),
    ]
    for name, size, bold, color, before, after in specs:
        s = doc.styles[name]
        s.font.size = Pt(size)
        s.font.bold = bold
        s.font.color.rgb = color
        set_run_fonts_style(s, F_LATIN, F_GOTHIC)
        s.paragraph_format.space_before = Pt(before)
        s.paragraph_format.space_after = Pt(after)
        s.paragraph_format.line_spacing_rule = WD_LINE_SPACING.MULTIPLE
        s.paragraph_format.line_spacing = 1.1
        s.paragraph_format.keep_with_next = True


def set_run_fonts_style(style, ascii_font, ea_font):
    rpr = style.element.get_or_add_rPr()
    rfonts = rpr.find(qn("w:rFonts"))
    if rfonts is None:
        rfonts = OxmlElement("w:rFonts")
        rpr.insert(0, rfonts)
    rfonts.set(qn("w:ascii"), ascii_font)
    rfonts.set(qn("w:hAnsi"), ascii_font)
    rfonts.set(qn("w:cs"), ascii_font)
    rfonts.set(qn("w:eastAsia"), ea_font)


def setup_section(section, first_page_different=False):
    section.page_width = Mm(210)
    section.page_height = Mm(297)
    section.top_margin = Mm(25)
    section.bottom_margin = Mm(22)
    section.left_margin = Mm(22)
    section.right_margin = Mm(18)
    section.header_distance = Mm(12)
    section.footer_distance = Mm(12)
    section.different_first_page_header_footer = first_page_different


def build_header(section, doc_no, doc_title):
    hp = section.header.paragraphs[0]
    hp.text = ""
    hp.paragraph_format.tab_stops.clear_all()
    from docx.enum.text import WD_TAB_ALIGNMENT
    usable = section.page_width - section.left_margin - section.right_margin
    hp.paragraph_format.tab_stops.add_tab_stop(usable, WD_TAB_ALIGNMENT.RIGHT)
    r = hp.add_run(doc_title)
    set_run_fonts(r, F_LATIN, F_GOTHIC)
    r.font.size = Pt(9)
    r.font.color.rgb = C_GREY
    r2 = hp.add_run("\t" + doc_no)
    set_run_fonts(r2, F_LATIN, F_GOTHIC)
    r2.font.size = Pt(9)
    r2.font.color.rgb = C_GREY
    para_border(hp, "bottom", sz=6, color=C_LINE_HEX, space=2)


def build_footer(section, classification="社外秘"):
    fp = section.footer.paragraphs[0]
    fp.text = ""
    from docx.enum.text import WD_TAB_ALIGNMENT
    usable = section.page_width - section.left_margin - section.right_margin
    fp.paragraph_format.tab_stops.clear_all()
    fp.paragraph_format.tab_stops.add_tab_stop(int(usable / 2), WD_TAB_ALIGNMENT.CENTER)
    fp.paragraph_format.tab_stops.add_tab_stop(usable, WD_TAB_ALIGNMENT.RIGHT)
    r = fp.add_run(classification)
    set_run_fonts(r, F_LATIN, F_GOTHIC)
    r.font.size = Pt(9)
    r.font.color.rgb = C_GREY
    fp.add_run("\t")
    add_field(fp, " PAGE ")
    r2 = fp.add_run(" / ")
    set_run_fonts(r2, F_LATIN, F_GOTHIC)
    r2.font.size = Pt(9)
    r2.font.color.rgb = C_GREY
    add_field(fp, " NUMPAGES ")
    para_border(fp, "top", sz=6, color=C_LINE_HEX, space=2)


# ---------- インライン変換 ----------
TAG_LABEL = {"ok": "", "na": "", "dt": ""}


def inline_runs(node, paragraph, base_size=10.5, bold=False, ea=F_MINCHO):
    """HTML のインライン要素を Word のラン列に変換する。"""
    for child in node.children:
        if isinstance(child, NavigableString):
            text = str(child)
            text = re.sub(r"\s+", " ", text)
            if not text.strip():
                if text and paragraph.runs:
                    pass
                continue
            r = paragraph.add_run(text)
            set_run_fonts(r, F_LATIN, ea)
            r.font.size = Pt(base_size)
            r.font.bold = bold
        elif isinstance(child, Tag):
            if child.name in ("strong", "b"):
                r = paragraph.add_run(child.get_text(" ", strip=True))
                set_run_fonts(r, F_LATIN, F_GOTHIC)
                r.font.size = Pt(base_size)
                r.font.bold = True
            elif child.name == "code":
                r = paragraph.add_run(child.get_text("", strip=True))
                set_run_fonts(r, F_MONO, F_MONO)
                r.font.size = Pt(base_size - 1)
                r.font.bold = bold
            elif child.name == "span" and "tag" in (child.get("class") or []):
                label = child.get_text(" ", strip=True)
                if label:
                    r = paragraph.add_run("【" + label + "】")
                    set_run_fonts(r, F_LATIN, F_GOTHIC)
                    r.font.size = Pt(base_size - 0.5)
                    r.font.bold = True
                    r.font.color.rgb = C_ACCENT
            elif child.name == "a":
                txt = child.get_text(" ", strip=True)
                href = child.get("href", "")
                r = paragraph.add_run(txt)
                set_run_fonts(r, F_LATIN, ea)
                r.font.size = Pt(base_size)
                r.font.bold = bold
                if href.startswith("http"):
                    r.font.color.rgb = RGBColor(0x2B, 0x6C, 0xB0)
                    r.font.underline = True
            elif child.name == "br":
                paragraph.add_run().add_break()
            elif child.name == "sup":
                r = paragraph.add_run(child.get_text("", strip=True))
                set_run_fonts(r, F_LATIN, ea)
                r.font.size = Pt(base_size)
                r.font.superscript = True
            else:
                inline_runs(child, paragraph, base_size, bold, ea)


def cell_text(cell_tag, cell, size=8.5):
    """テーブルセルへ HTML の内容を流し込む。"""
    p = cell.paragraphs[0]
    p.paragraph_format.space_before = Pt(1)
    p.paragraph_format.space_after = Pt(1)
    p.paragraph_format.line_spacing_rule = WD_LINE_SPACING.MULTIPLE
    p.paragraph_format.line_spacing = 1.05
    inline_runs(cell_tag, p, base_size=size, ea=F_GOTHIC)
    if not p.runs:
        r = p.add_run(cell_tag.get_text(" ", strip=True))
        set_run_fonts(r, F_LATIN, F_GOTHIC)
        r.font.size = Pt(size)


# ---------- HTML → Word ----------
class DocBuilder:
    def __init__(self, doc, chapter_prefix=True):
        self.doc = doc
        self.chapter = 0
        self.table_seq = 0
        self.chapter_prefix = chapter_prefix

    def add_paragraph(self, tag, style=None, size=10.5):
        p = self.doc.add_paragraph(style=style)
        p.paragraph_format.space_after = Pt(6)
        inline_runs(tag, p, base_size=size)
        return p

    def add_list(self, tag, ordered=False):
        style = "List Number" if ordered else "List Bullet"
        for li in tag.find_all("li", recursive=False):
            p = self.doc.add_paragraph(style=style)
            p.paragraph_format.space_after = Pt(2)
            p.paragraph_format.left_indent = Mm(8)
            inline_runs(li, p, base_size=10)
            nested = li.find(["ul", "ol"], recursive=False)
            if nested:
                for nli in nested.find_all("li", recursive=False):
                    np = self.doc.add_paragraph(style="List Bullet 2")
                    np.paragraph_format.left_indent = Mm(14)
                    np.paragraph_format.space_after = Pt(2)
                    inline_runs(nli, np, base_size=10)

    def add_note(self, tag, kind="note"):
        label = "注 記" if kind == "note" else "注 意"
        fill = "EEF4FB" if kind == "note" else "FFF8E6"
        border = "2B6CB0" if kind == "note" else "C99A2E"
        t = self.doc.add_table(rows=1, cols=1)
        t.alignment = WD_TABLE_ALIGNMENT.CENTER
        cell = t.cell(0, 0)
        cell_borders(cell, {"top": (4, border), "left": (18, border),
                            "bottom": (4, border), "right": (4, border)})
        cell_shade(cell, fill)
        cell_margins(t, top=60, bottom=60, left=120, right=120)

        first = cell.paragraphs[0]
        r = first.add_run(label)
        set_run_fonts(r, F_LATIN, F_GOTHIC)
        r.font.size = Pt(9)
        r.font.bold = True
        r.font.color.rgb = RGBColor(0x1F, 0x4E, 0x79) if kind == "note" else RGBColor(0x7A, 0x5A, 0x12)
        first.paragraph_format.space_after = Pt(2)

        for child in tag.children:
            if isinstance(child, Tag) and child.name in ("p", "ul", "ol"):
                if child.name == "p":
                    p = cell.add_paragraph()
                    p.paragraph_format.space_after = Pt(2)
                    inline_runs(child, p, base_size=9.5)
                else:
                    for li in child.find_all("li", recursive=False):
                        p = cell.add_paragraph()
                        p.paragraph_format.space_after = Pt(1)
                        p.paragraph_format.left_indent = Mm(5)
                        r0 = p.add_run("・")
                        set_run_fonts(r0, F_LATIN, F_GOTHIC)
                        r0.font.size = Pt(9.5)
                        inline_runs(li, p, base_size=9.5)
        self.doc.add_paragraph().paragraph_format.space_after = Pt(2)

    def add_table(self, tag, caption=None):
        rows = tag.find_all("tr")
        if not rows:
            return
        head_cells = rows[0].find_all(["th", "td"])
        ncols = max(len(r.find_all(["th", "td"])) for r in rows)

        self.table_seq += 1
        cap = caption or self._guess_caption(tag)
        cp = self.doc.add_paragraph()
        cp.paragraph_format.space_before = Pt(6)
        cp.paragraph_format.space_after = Pt(2)
        keep_with_next(cp)
        label = f"表 {self.chapter}-{self.table_seq}" if self.chapter_prefix else f"表 {self.table_seq}"
        r = cp.add_run(label + ("　" + cap if cap else ""))
        set_run_fonts(r, F_LATIN, F_GOTHIC)
        r.font.size = Pt(9)
        r.font.bold = True
        r.font.color.rgb = C_ACCENT

        table = self.doc.add_table(rows=0, cols=ncols)
        table.alignment = WD_TABLE_ALIGNMENT.CENTER
        table_borders(table)
        cell_margins(table)

        has_header = rows[0].find("th") is not None
        for i, tr in enumerate(rows):
            cells = tr.find_all(["th", "td"])
            row = table.add_row()
            ci = 0
            for c in cells:
                if ci >= ncols:
                    break
                wcell = row.cells[ci]
                span = int(c.get("colspan", 1) or 1)
                cell_text(c, wcell, size=8.5)
                if has_header and i == 0:
                    cell_shade(wcell, C_ACCENT_HEX)
                    for p in wcell.paragraphs:
                        for run in p.runs:
                            run.font.color.rgb = C_HDRTEXT
                            run.font.bold = True
                elif span > 1:
                    cell_shade(wcell, "E8EEF5")
                elif i % 2 == 0:
                    cell_shade(wcell, "FAFBFD")
                if span > 1:
                    end = min(ci + span - 1, ncols - 1)
                    if end > ci:
                        wcell.merge(row.cells[end])
                    ci = end + 1
                else:
                    ci += 1
        if has_header:
            repeat_header(table.rows[0])
        self._set_widths(table, tag, ncols)
        self.doc.add_paragraph().paragraph_format.space_after = Pt(4)

    def _set_widths(self, table, tag, ncols):
        usable = Mm(210 - 22 - 18)
        head = tag.find("tr")
        widths = []
        for c in head.find_all(["th", "td"]):
            style = c.get("style", "")
            m = re.search(r"width:\s*(\d+)px", style)
            widths.append(int(m.group(1)) if m else 0)
        while len(widths) < ncols:
            widths.append(0)
        widths = widths[:ncols]
        total_fixed = sum(widths)
        if total_fixed == 0:
            widths = [1] * ncols
            total_fixed = ncols
        else:
            zero = [i for i, w in enumerate(widths) if w == 0]
            if zero:
                avg = max(1, int(total_fixed / max(1, (ncols - len(zero)))))
                for i in zero:
                    widths[i] = avg
                total_fixed = sum(widths)
        table.autofit = False  # python-docx が w:tblLayout(fixed) を正しい位置に書き出す
        for row in table.rows:
            for i, cell in enumerate(row.cells):
                if i < ncols:
                    cell.width = Emu(int(usable * widths[i] / total_fixed))

    def _guess_caption(self, tag):
        prev = tag.find_previous_sibling()
        while prev is not None and isinstance(prev, Tag) and prev.name in ("p", "div"):
            txt = prev.get_text(" ", strip=True)
            if txt and len(txt) < 60 and not txt.endswith("。"):
                return txt
            break
        return ""


def convert_body(doc, soup, builder, skip_ids=()):
    container = soup.find("div", class_="doc")
    for el in container.children:
        if not isinstance(el, Tag):
            continue
        if el.name in ("nav", "footer", "script"):
            continue
        if el.name == "div" and "docmeta" in (el.get("class") or []):
            continue
        if el.name == "div" and "toc" in (el.get("class") or []):
            continue
        handle_element(doc, el, builder, skip_ids)


def handle_element(doc, el, builder, skip_ids=()):
    cls = el.get("class") or []
    if el.name == "h2":
        text = el.get_text(" ", strip=True)
        m = re.match(r"^(\d+)\.", text)
        if m:
            builder.chapter = int(m.group(1))
            builder.table_seq = 0
        if builder.chapter > 1 or not m:
            doc.add_page_break() if m and builder.chapter > 1 else None
        h = doc.add_heading("", level=1)
        r = h.add_run(text)
        set_run_fonts(r, F_LATIN, F_GOTHIC)
        para_border(h, "bottom", sz=10, color=C_ACCENT_HEX, space=3)
    elif el.name == "h3":
        h = doc.add_heading("", level=2)
        r = h.add_run(el.get_text(" ", strip=True))
        set_run_fonts(r, F_LATIN, F_GOTHIC)
    elif el.name == "h4":
        h = doc.add_heading("", level=3)
        r = h.add_run(el.get_text(" ", strip=True))
        set_run_fonts(r, F_LATIN, F_GOTHIC)
    elif el.name == "p":
        if "tag" in cls or "kicker" in cls:
            p = doc.add_paragraph()
            p.paragraph_format.space_before = Pt(2)
            r = p.add_run(el.get_text(" ", strip=True))
            set_run_fonts(r, F_LATIN, F_GOTHIC)
            r.font.size = Pt(9)
            r.font.color.rgb = C_GREY
        else:
            builder.add_paragraph(el)
    elif el.name == "ul":
        builder.add_list(el, ordered=False)
    elif el.name == "ol":
        builder.add_list(el, ordered=True)
    elif el.name == "table":
        builder.add_table(el)
    elif el.name == "div":
        if "note" in cls:
            builder.add_note(el, "note")
        elif "warn" in cls:
            builder.add_note(el, "warn")
        elif "tbl-wrap" in cls:
            for t in el.find_all("table", recursive=False):
                builder.add_table(t)
        elif "cards" in cls:
            pass
        else:
            for child in el.children:
                if isinstance(child, Tag):
                    handle_element(doc, child, builder, skip_ids)


# ---------- 表紙・改訂履歴・目次 ----------
def build_cover(doc, meta):
    for _ in range(3):
        doc.add_paragraph()

    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    r = p.add_run(meta["kind"])
    set_run_fonts(r, F_LATIN, F_GOTHIC)
    r.font.size = Pt(13)
    r.font.bold = True
    r.font.color.rgb = C_ACCENT
    para_border(p, "bottom", sz=12, color=C_ACCENT_HEX, space=8)

    doc.add_paragraph()
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.space_after = Pt(4)
    r = p.add_run(meta["title_main"])
    set_run_fonts(r, F_LATIN, F_GOTHIC)
    r.font.size = Pt(26)
    r.font.bold = True
    r.font.color.rgb = RGBColor(0x16, 0x20, 0x2C)

    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    r = p.add_run(meta["title_sub"])
    set_run_fonts(r, F_LATIN, F_GOTHIC)
    r.font.size = Pt(16)
    r.font.bold = True
    r.font.color.rgb = C_ACCENT

    if meta.get("title_note"):
        p = doc.add_paragraph()
        p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        r = p.add_run(meta["title_note"])
        set_run_fonts(r, F_LATIN, F_MINCHO)
        r.font.size = Pt(11)
        r.font.color.rgb = C_GREY

    for _ in range(7):
        doc.add_paragraph()

    t = doc.add_table(rows=0, cols=2)
    t.alignment = WD_TABLE_ALIGNMENT.CENTER
    table_borders(t)
    cell_margins(t, top=60, bottom=60, left=110, right=110)
    for k, v in meta["fields"]:
        row = t.add_row()
        c0, c1 = row.cells
        cell_shade(c0, "F0F4F8")
        for cell, text, bold in ((c0, k, True), (c1, v, False)):
            p = cell.paragraphs[0]
            p.paragraph_format.space_after = Pt(0)
            r = p.add_run(text)
            set_run_fonts(r, F_LATIN, F_GOTHIC)
            r.font.size = Pt(10)
            r.font.bold = bold
    usable = Mm(210 - 22 - 18)
    for row in t.rows:
        row.cells[0].width = Emu(int(usable * 0.28))
        row.cells[1].width = Emu(int(usable * 0.72))
    t.autofit = False


def build_revision(doc, rows):
    h = doc.add_heading("", level=1)
    r = h.add_run("改訂履歴")
    set_run_fonts(r, F_LATIN, F_GOTHIC)
    para_border(h, "bottom", sz=10, color=C_ACCENT_HEX, space=3)

    t = doc.add_table(rows=1, cols=5)
    table_borders(t)
    cell_margins(t)
    heads = ["版数", "改訂日", "改訂内容", "作成", "承認"]
    for i, htext in enumerate(heads):
        c = t.cell(0, i)
        cell_shade(c, C_ACCENT_HEX)
        p = c.paragraphs[0]
        p.paragraph_format.space_after = Pt(0)
        run = p.add_run(htext)
        set_run_fonts(run, F_LATIN, F_GOTHIC)
        run.font.size = Pt(9)
        run.font.bold = True
        run.font.color.rgb = C_HDRTEXT
    for row_vals in rows:
        row = t.add_row()
        for i, v in enumerate(row_vals):
            p = row.cells[i].paragraphs[0]
            p.paragraph_format.space_after = Pt(0)
            run = p.add_run(v)
            set_run_fonts(run, F_LATIN, F_GOTHIC)
            run.font.size = Pt(9)
    usable = Mm(210 - 22 - 18)
    ratios = [0.10, 0.16, 0.48, 0.13, 0.13]
    for row in t.rows:
        for i, ratio in enumerate(ratios):
            row.cells[i].width = Emu(int(usable * ratio))
    t.autofit = False
    repeat_header(t.rows[0])


def exclude_from_toc(paragraph):
    """見出しスタイルのままアウトラインレベルを本文に落とし、目次に載せない。"""
    ppr = paragraph._p.get_or_add_pPr()
    old = ppr.find(qn("w:outlineLvl"))
    if old is not None:
        ppr.remove(old)
    e = OxmlElement("w:outlineLvl")
    e.set(qn("w:val"), "9")
    insert_ordered(ppr, e, ORDER_PPR)


def set_update_fields_on_open(doc):
    """Word で開いた時にフィールド（目次・ページ番号）を更新させる。"""
    settings = doc.settings.element
    old = settings.find(qn("w:updateFields"))
    if old is not None:
        settings.remove(old)
    e = OxmlElement("w:updateFields")
    e.set(qn("w:val"), "true")
    tail = [qn("w:hdrShapeDefaults"), qn("w:footnotePr"), qn("w:endnotePr"),
            qn("w:compat"), qn("w:docVars"), qn("w:rsids")]
    anchor = None
    for child in settings:
        if child.tag in tail:
            anchor = child
            break
    if anchor is not None:
        anchor.addprevious(e)
    else:
        settings.append(e)


def build_toc(doc, levels="1-3"):
    h = doc.add_heading("", level=1)
    r = h.add_run("目次")
    set_run_fonts(r, F_LATIN, F_GOTHIC)
    para_border(h, "bottom", sz=10, color=C_ACCENT_HEX, space=3)
    exclude_from_toc(h)
    p = doc.add_paragraph()
    add_toc_field(p, levels)


# ---------- メイン ----------
def build_document(src_html, out_path, meta, revisions, with_toc=True, toc_levels="1-3"):
    with open(src_html, encoding="utf-8") as f:
        soup = BeautifulSoup(f.read(), "html.parser")

    doc = Document()
    setup_styles(doc)

    sec0 = doc.sections[0]
    setup_section(sec0)
    build_cover(doc, meta)

    # --- 第2セクション（本文）: ヘッダー・フッター付き ---
    doc.add_section(WD_SECTION.NEW_PAGE)
    sec1 = doc.sections[1]
    setup_section(sec1)
    sec1.header.is_linked_to_previous = False
    sec1.footer.is_linked_to_previous = False
    build_header(sec1, meta["doc_no"], meta["header_title"])
    build_footer(sec1, meta.get("classification", "社外秘"))
    # 表紙側はヘッダー・フッターなし
    sec0.header.is_linked_to_previous = False
    sec0.footer.is_linked_to_previous = False
    # ページ番号を本文開始で 1 に戻す
    sectpr = sec1._sectPr
    pg = OxmlElement("w:pgNumType")
    pg.set(qn("w:start"), "1")
    insert_ordered(sectpr, pg, ORDER_SECTPR)

    build_revision(doc, revisions)
    if with_toc:
        doc.add_page_break()
        build_toc(doc, toc_levels)
        doc.add_page_break()

    builder = DocBuilder(doc, chapter_prefix=meta.get("chapter_prefix", True))
    convert_body(doc, soup, builder)

    set_update_fields_on_open(doc)
    doc.save(out_path)
    return out_path


def build_excerpt(src_html, out_path, chapters):
    """確認用: 指定章だけを抜き出した .docx を作る（レンダラの 3 ページ制限対策）。"""
    with open(src_html, encoding="utf-8") as f:
        soup = BeautifulSoup(f.read(), "html.parser")
    doc = Document()
    setup_styles(doc)
    sec = doc.sections[0]
    setup_section(sec)
    build_header(sec, "PP-SPEC-2026-01", "Microsoft Power Platform 技術仕様書")
    build_footer(sec, "社外秘")
    builder = DocBuilder(doc, chapter_prefix=True)
    current = 0
    for el in soup.find("div", class_="doc").children:
        if not isinstance(el, Tag):
            continue
        if el.name == "h2":
            m = re.match(r"^(\d+)\.", el.get_text(" ", strip=True))
            current = int(m.group(1)) if m else 0
        if current in chapters:
            handle_element(doc, el, builder)
    doc.save(out_path)
    return out_path


def main():
    if len(sys.argv) > 2 and sys.argv[1] == "--excerpt":
        chapters = {int(x) for x in sys.argv[2].split(",")}
        p = build_excerpt(os.path.join(BASE, "01_technical_spec.html"),
                          os.path.join(BASE, "build", "_excerpt.docx"), chapters)
        print("written:", p)
        return
    out_dir = BASE
    # --- 第I編 技術仕様書 ---
    meta1 = {
        "kind": "技 術 仕 様 書",
        "title_main": "Microsoft Power Platform",
        "title_sub": "技術仕様書",
        "title_note": "Power Apps／Power Automate／Power Pages／Copilot Studio／Dataverse",
        "doc_no": "PP-SPEC-2026-01",
        "header_title": "Microsoft Power Platform 技術仕様書",
        "classification": "社外秘",
        "chapter_prefix": True,
        "fields": [
            ("文書番号", "PP-SPEC-2026-01"),
            ("版数", "1.0"),
            ("作成年月日", "2026年9月20日"),
            ("最終更新日", "2026年9月20日"),
            ("適用範囲", "Power Platform を用いた業務システムの設計・構築・運用"),
            ("関連文書", "PP-PARAM-2026-01 パラメータシート／PP-SRC-2026-01 出典一覧表"),
            ("機密区分", "社外秘"),
        ],
    }
    rev = [["1.0", "2026-09-20", "初版作成（Microsoft 公式ドキュメント 39 件に基づき全 16 章を新規作成）", "－", "－"]]
    p1 = build_document(os.path.join(BASE, "01_technical_spec.html"),
                        os.path.join(out_dir, "01_Power_Platform技術仕様書.docx"),
                        meta1, rev, with_toc=True, toc_levels="1-3")
    print("written:", p1)

    # --- 別冊 出典一覧表 ---
    meta3 = {
        "kind": "別 冊",
        "title_main": "出典一覧表",
        "title_sub": "Microsoft Power Platform 技術仕様書 別冊",
        "title_note": "全 39 出典（Microsoft 公式ドキュメント・参照日 2026-09-19）",
        "doc_no": "PP-SRC-2026-01",
        "header_title": "Power Platform 技術仕様書 別冊 出典一覧表",
        "classification": "社外秘",
        "chapter_prefix": True,
        "fields": [
            ("文書番号", "PP-SRC-2026-01"),
            ("版数", "1.0"),
            ("作成年月日", "2026年9月20日"),
            ("参照日", "2026年9月19日（全件共通）"),
            ("収録出典数", "39 件（すべて一次情報：Microsoft 公式ドキュメント）"),
            ("関連文書", "PP-SPEC-2026-01 技術仕様書／PP-PARAM-2026-01 パラメータシート"),
            ("機密区分", "社外秘"),
        ],
    }
    rev3 = [["1.0", "2026-09-20", "初版作成（出典 39 件・参照日 2026-09-19）", "－", "－"]]
    p3 = build_document(os.path.join(BASE, "03_source_list.html"),
                        os.path.join(out_dir, "03_Power_Platform出典一覧表.docx"),
                        meta3, rev3, with_toc=True, toc_levels="1-2")
    print("written:", p3)


if __name__ == "__main__":
    main()
