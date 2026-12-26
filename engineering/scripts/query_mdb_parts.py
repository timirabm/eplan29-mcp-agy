"""Read-only search over EPLAN 2.9 SP1 MS Access (.mdb) parts databases via 64-bit Access ODBC."""

from __future__ import annotations

import argparse
import json
import os
from pathlib import Path
import sys
import pyodbc

DEFAULT_MDB = r"E:\Users\Public\EPLAN\Data\部件\FAS\ESS_part001.mdb"


def query_parts(
    mdb_path: str,
    query: str = "",
    manufacturer: str = "",
    partnr: str = "",
    limit: int = 30,
) -> dict:
    path = Path(mdb_path)
    if not path.is_file():
        return {"ok": False, "error": f"Parts database not found: {path}"}

    conn_str = (
        "DRIVER={Microsoft Access Driver (*.mdb, *.accdb)};"
        f"DBQ={path};ReadOnly=1;"
    )
    conn = pyodbc.connect(conn_str)
    try:
        cur = conn.cursor()
        clauses: list[str] = []
        params: list[str] = []
        if partnr:
            clauses.append("partnr LIKE ?")
            params.append(f"%{partnr}%")
        if manufacturer:
            clauses.append("(manufacturer LIKE ? OR supplier LIKE ?)")
            params.extend([f"%{manufacturer}%", f"%{manufacturer}%"])
        if query:
            clauses.append(
                "(partnr LIKE ? OR typenr LIKE ? OR ordernr LIKE ? "
                "OR description1 LIKE ? OR description2 LIKE ? OR manufacturer LIKE ?)"
            )
            like = f"%{query}%"
            params.extend([like] * 6)

        where = (" WHERE " + " AND ".join(clauses)) if clauses else ""
        sql = (
            f"SELECT TOP {max(1, min(limit, 200))} "
            "partnr, manufacturer, typenr, ordernr, description1, description2, "
            "graphicmacro, macro3d, ecabinetmacro, picturefile, width, height, depth, "
            "productgroup, productsubgroup, codeletter "
            f"FROM tblPart{where} ORDER BY partnr"
        )
        cur.execute(sql, params)
        cols = [c[0] for c in cur.description]
        rows = []
        for r in cur.fetchall():
            item = {}
            for k, v in zip(cols, r):
                if v is not None and v != "":
                    item[k] = v
            rows.append(item)

        cur.execute(f"SELECT COUNT(*) FROM tblPart{where}", params)
        total = int(cur.fetchone()[0])
        return {
            "ok": True,
            "database": str(path),
            "totalMatches": total,
            "returned": len(rows),
            "parts": rows,
        }
    finally:
        conn.close()


def main(argv=None) -> int:
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--mdb", default=os.environ.get("EPLAN_PARTS_MDB", DEFAULT_MDB))
    parser.add_argument("--query", default="")
    parser.add_argument("--manufacturer", default="")
    parser.add_argument("--partnr", default="")
    parser.add_argument("--limit", type=int, default=30)
    args = parser.parse_args(argv)
    result = query_parts(args.mdb, args.query, args.manufacturer, args.partnr, args.limit)
    print(json.dumps(result, ensure_ascii=False, indent=2))
    return 0 if result.get("ok") else 1


if __name__ == "__main__":
    raise SystemExit(main())
