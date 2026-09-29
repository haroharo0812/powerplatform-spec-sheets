# -*- coding: utf-8 -*-
"""
閲覧アプリ（WinForms）用のデータファイルを HTML 版から生成する。

入力: 01_technical_spec.html / 02_parameter_sheet.html / 03_source_list.html / index.html
出力: viewer/src/PpSpecViewer.App/Resources/spec-data.json

HTML 版を唯一の正として解析するため、アプリの内容は常に HTML/Word/Excel と一致する。
"""
import json
import os
import re

from bs4 import BeautifulSoup, NavigableString, Tag

BASE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(BASE, "viewer", "src", "PpSpecViewer.App", "Resources", "spec-data.json")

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


def soup_of(name):
    with open(os.path.join(BASE, name), encoding="utf-8") as f:
        return BeautifulSoup(f.read(), "html.parser")


def plain_text(node):
    text = node.get_text(" ", strip=True) if isinstance(node, Tag) else str(node)
    text = text.replace(" ", " ")
    return re.sub(r"\s+", " ", text).strip()


def cell_text(td):
    """【非サポート】等のタグを文字に落としたセル文字列。"""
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
    text = "".join(parts).replace(" ", " ")
    return re.sub(r"\s+", " ", text).strip()


# ---------- 技術仕様書 ----------
def export_chapters():
    soup = soup_of("01_technical_spec.html")
    container = soup.find("div", class_="doc")
    chapters = []
    current = None
    sec_no = 0

    for el in container.children:
        if not isinstance(el, Tag):
            continue
        cls = el.get("class") or []
        if el.name in ("nav", "footer", "script"):
            continue
        if el.name == "div" and ("docmeta" in cls or "toc" in cls):
            continue

        if el.name == "h2":
            title = plain_text(el)
            m = re.match(r"^(\d+)\.", title)
            no = int(m.group(1)) if m else 0
            sec_no = 0
            current = {
                "no": no,
                "title": title,
                "anchor": el.get("id") or f"ch{no}",
                "sections": [],
                "htmlParts": [],
                "textParts": [],
            }
            chapters.append(current)
            continue

        if current is None:
            continue

        if el.name in ("h3", "h4"):
            sec_no += 1
            anchor = f"sec-{current['no']}-{sec_no}"
            el["id"] = anchor
            current["sections"].append({
                "level": 2 if el.name == "h3" else 3,
                "title": plain_text(el),
                "anchor": anchor,
            })

        current["htmlParts"].append(str(el))
        current["textParts"].append(plain_text(el))

    out = []
    for c in chapters:
        out.append({
            "no": c["no"],
            "title": c["title"],
            "anchor": c["anchor"],
            "sections": c["sections"],
            "html": "\n".join(c["htmlParts"]),
            "text": " ".join(t for t in c["textParts"] if t),
        })
    return out


# ---------- パラメータ ----------
def export_parameters():
    soup = soup_of("02_parameter_sheet.html")
    table = soup.find("table", id="ps")
    rows = []
    no = 0
    for tr in table.find("tbody").find_all("tr"):
        if "grp" in (tr.get("class") or []):
            continue
        tds = tr.find_all("td")
        if len(tds) < 7:
            continue
        no += 1
        pid = cell_text(tds[0])
        group = pid.split("-")[0]
        srcs = cell_text(tds[6])
        rows.append({
            "no": no,
            "id": pid,
            "group": group,
            "groupName": GROUP_MAP.get(group, ""),
            "name": cell_text(tds[1]),
            "default": cell_text(tds[2]),
            "range": cell_text(tds[3]),
            "unit": cell_text(tds[4]),
            "scope": cell_text(tds[5]),
            "sourceText": srcs,
            "sources": [s.strip() for s in re.split(r"[,、]", srcs) if s.strip()],
        })
    return rows


# ---------- 出典 ----------
def export_sources():
    soup = soup_of("03_source_list.html")
    table = soup.find("table", class_="tbl")
    out = []
    for tr in table.find("tbody").find_all("tr"):
        tds = tr.find_all("td")
        if len(tds) < 6:
            continue
        title_cell = tds[1]
        strong = title_cell.find("strong")
        title = plain_text(strong) if strong else ""
        desc = cell_text(title_cell)
        if title and desc.startswith(title):
            desc = desc[len(title):].strip()
        a = tds[4].find("a")
        updated = cell_text(tds[3])
        out.append({
            "id": cell_text(tds[0]),
            "title": title,
            "description": desc,
            "publisher": cell_text(tds[2]),
            "updated": updated,
            "url": a.get("href") if a else "",
            "references": cell_text(tds[5]),
        })
    return out


# ---------- 索引情報（index.html） ----------
def export_index_info():
    soup = soup_of("index.html")
    groups = []
    for table in soup.find_all("table", class_="tbl"):
        head = plain_text(table.find("thead"))
        if "区分" in head and "件数" in head:
            for tr in table.find("tbody").find_all("tr"):
                tds = tr.find_all("td")
                if len(tds) < 4:
                    continue
                groups.append({
                    "code": plain_text(tds[0]),
                    "name": plain_text(tds[1]),
                    "count": int(re.sub(r"\D", "", plain_text(tds[2])) or 0),
                    "summary": plain_text(tds[3]),
                })
            break

    key_points = []
    warn = soup.find("div", class_="warn")
    if warn:
        for li in warn.find_all("li"):
            ids = [plain_text(c) for c in li.find_all("code")]
            text = plain_text(li)
            text = re.sub(r"（[^（）]*?）$", "", text).strip()
            key_points.append({"ids": ids, "text": text})
    return groups, key_points


def main():
    chapters = export_chapters()
    parameters = export_parameters()
    sources = export_sources()
    groups, key_points = export_index_info()

    # 出典 → 参照パラメータの逆引き
    ref_map = {}
    for p in parameters:
        for s in p["sources"]:
            ref_map.setdefault(s, []).append(p["id"])
    for s in sources:
        s["usedBy"] = ref_map.get(s["id"], [])

    css_path = os.path.join(BASE, "assets", "style.css")
    with open(css_path, encoding="utf-8") as f:
        css = f.read()

    data = {
        "meta": {
            "title": "Microsoft Power Platform 技術仕様書・パラメータシート",
            "specDocNo": "PP-SPEC-2026-01",
            "paramDocNo": "PP-PARAM-2026-01",
            "sourceDocNo": "PP-SRC-2026-01",
            "version": "1.0",
            "createdOn": "2026-09-19",
            "referencedOn": "2026-09-19",
            "chapterCount": len(chapters),
            "parameterCount": len(parameters),
            "sourceCount": len(sources),
            "groupCount": len(groups),
        },
        "groups": groups,
        "keyPoints": key_points,
        "chapters": chapters,
        "parameters": parameters,
        "sources": sources,
        "css": css,
    }

    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, separators=(",", ":"))

    print("chapters :", len(chapters))
    print("sections :", sum(len(c["sections"]) for c in chapters))
    print("params   :", len(parameters))
    print("sources  :", len(sources))
    print("groups   :", len(groups), "keyPoints:", len(key_points))
    print("written  :", OUT, os.path.getsize(OUT), "bytes")


if __name__ == "__main__":
    main()
