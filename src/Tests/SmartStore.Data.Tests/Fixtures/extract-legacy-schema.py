#!/usr/bin/env python3
"""Extracts the schema of a legacy SmartStoreNET SQL Server database into the test fixtures.

Writes, into --out (default: this script's directory):
  legacy-schema.sqlserver.sql   DDL of the empty schema: tables, columns, defaults, PKs,
                                indexes, FKs with cascade rules, functions and procedures
  legacy-migrationhistory.sql   the __MigrationHistory rows of every ContextKey, Model blob left out
  legacy-columns.json           tables -> columns, primary key, foreign keys and indexes,
                                plus the head MigrationId of every ContextKey

Reads only the catalog and __MigrationHistory, never row data.
Connects with sqlcmd (go-sqlcmd) as sa, using the dev service settings from
.agents/dev-services.env; --server, --user and $SQLSERVER_SA_PASSWORD override them.

Usage: extract-legacy-schema.py [--database SmartStore] [--out DIR]
"""

import argparse
import base64
import gzip
import json
import os
import re
import shlex
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[3]

CATALOG_QUERY = r"""
SET NOCOUNT ON;
SELECT (SELECT
  (SELECT CAST(DATABASEPROPERTYEX(DB_NAME(), 'Collation') AS nvarchar(128))) AS collation,
  (SELECT t.name AS [table],
     (SELECT c.name, c.column_id AS ordinal, ty.name AS type, c.max_length, c.precision, c.scale,
             c.is_nullable AS nullable, c.is_identity AS [identity],
             CAST(ic.seed_value AS bigint) AS seed, CAST(ic.increment_value AS bigint) AS increment,
             c.collation_name AS collation, dc.definition AS [default]
      FROM sys.columns c
      JOIN sys.types ty ON ty.user_type_id = c.user_type_id
      LEFT JOIN sys.identity_columns ic ON ic.object_id = c.object_id AND ic.column_id = c.column_id
      LEFT JOIN sys.default_constraints dc ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
      WHERE c.object_id = t.object_id
      ORDER BY c.column_id FOR JSON PATH, INCLUDE_NULL_VALUES) AS columns,
     (SELECT i.name, i.is_primary_key AS pk, i.is_unique AS [unique], i.type_desc AS kind,
             i.filter_definition AS filter,
             (SELECT c.name, ic.is_descending_key AS descending, ic.is_included_column AS included
              FROM sys.index_columns ic JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
              WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
              ORDER BY ic.is_included_column, ic.key_ordinal, c.name FOR JSON PATH) AS columns
      FROM sys.indexes i
      WHERE i.object_id = t.object_id AND i.type > 0
      ORDER BY i.name FOR JSON PATH) AS indexes,
     (SELECT fk.name, OBJECT_NAME(fk.referenced_object_id) AS referencedTable,
             fk.delete_referential_action_desc AS onDelete, fk.update_referential_action_desc AS onUpdate,
             fk.is_disabled AS disabled, fk.is_not_trusted AS notTrusted,
             (SELECT pc.name AS [column], rc.name AS referenced
              FROM sys.foreign_key_columns fkc
              JOIN sys.columns pc ON pc.object_id = fkc.parent_object_id AND pc.column_id = fkc.parent_column_id
              JOIN sys.columns rc ON rc.object_id = fkc.referenced_object_id AND rc.column_id = fkc.referenced_column_id
              WHERE fkc.constraint_object_id = fk.object_id
              ORDER BY fkc.constraint_column_id FOR JSON PATH) AS columns
      FROM sys.foreign_keys fk
      WHERE fk.parent_object_id = t.object_id
      ORDER BY fk.name FOR JSON PATH) AS foreignKeys
   FROM sys.tables t
   WHERE t.is_ms_shipped = 0
   ORDER BY t.name FOR JSON PATH) AS tables,
  (SELECT o.name, o.type_desc AS kind, m.definition,
     (SELECT DISTINCT d.referenced_entity_name AS name FROM sys.sql_expression_dependencies d
      WHERE d.referencing_id = o.object_id AND d.referenced_id IS NOT NULL FOR JSON PATH) AS dependsOn
   FROM sys.objects o JOIN sys.sql_modules m ON m.object_id = o.object_id
   WHERE o.is_ms_shipped = 0 AND o.type IN ('P', 'FN', 'IF', 'TF', 'V')
   ORDER BY o.name FOR JSON PATH) AS modules,
  (SELECT u.kind, u.name FROM (
     SELECT o.type_desc AS kind, o.name FROM sys.objects o
     WHERE o.is_ms_shipped = 0 AND o.type NOT IN ('U', 'P', 'FN', 'IF', 'TF', 'V', 'PK', 'F', 'D')
     UNION ALL
     SELECT 'USER_DEFINED_TYPE', name FROM sys.types WHERE is_user_defined = 1) u
   FOR JSON PATH) AS unsupported,
  (SELECT h.ContextKey AS contextKey, h.MigrationId AS migrationId, h.ProductVersion AS productVersion,
          CASE WHEN h.MigrationId = (SELECT MAX(x.MigrationId) FROM dbo.__MigrationHistory x WHERE x.ContextKey = h.ContextKey)
               THEN h.Model END AS headModel
   FROM dbo.__MigrationHistory h
   ORDER BY h.ContextKey, h.MigrationId FOR JSON PATH) AS migrations
FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES)
"""

# Types whose declaration carries a length or a precision and scale.
LENGTH_TYPES = {"nvarchar", "nchar", "varchar", "char", "varbinary", "binary"}
UNICODE_TYPES = {"nvarchar", "nchar"}
DECIMAL_TYPES = {"decimal", "numeric"}
SCALE_TYPES = {"datetime2", "time", "datetimeoffset"}


def read_env():
    env = {}
    path = REPO / ".agents" / "dev-services.env"
    if path.exists():
        for line in path.read_text().splitlines():
            m = re.match(r"^([A-Z_]+)=(.*)$", line.strip())
            if m:
                env[m.group(1)] = (shlex.split(m.group(2)) or [""])[0]
    return env


def query_catalog(args):
    env = read_env()
    server = args.server or f"localhost,{env.get('SQLSERVER_PORT', '1433')}"
    proc_env = dict(os.environ)
    proc_env["SQLCMDPASSWORD"] = os.environ.get("SQLSERVER_SA_PASSWORD") or env.get("SQLSERVER_SA_PASSWORD", "")
    out = subprocess.run(
        ["sqlcmd", "-S", server, "-U", args.user, "-C", "-b", "-d", args.database,
         "-h", "-1", "-y", "0", "-Q", CATALOG_QUERY],
        env=proc_env, capture_output=True, text=True)
    if out.returncode != 0:
        sys.exit(f"sqlcmd failed:\n{out.stdout}{out.stderr}")
    return json.loads(out.stdout)


def q(name):
    return "[" + name.replace("]", "]]") + "]"


def column_shape(c):
    t = c["type"]
    max_length = None
    if t in LENGTH_TYPES:
        max_length = -1 if c["max_length"] == -1 else c["max_length"] // (2 if t in UNICODE_TYPES else 1)
    precision = c["precision"] if t in DECIMAL_TYPES else None
    scale = c["scale"] if t in DECIMAL_TYPES | SCALE_TYPES else None
    return max_length, precision, scale


def type_sql(c):
    t = c["type"]
    max_length, precision, scale = column_shape(c)
    if t in LENGTH_TYPES:
        return f"{t}({'max' if max_length == -1 else max_length})"
    if t in DECIMAL_TYPES:
        return f"{t}({precision}, {scale})"
    if t in SCALE_TYPES:
        return f"{t}({scale})"
    return t


def key_columns(index):
    return [c for c in index["columns"] if not c["included"]]


def column_list(cols):
    return ", ".join(f"{q(c['name'])} {'DESC' if c['descending'] else 'ASC'}" for c in cols)


def build_json(cat):
    tables = {}
    for t in cat["tables"]:
        cols = {}
        for c in t["columns"]:
            max_length, precision, scale = column_shape(c)
            cols[c["name"]] = {
                "type": c["type"],
                "nullable": c["nullable"],
                "maxLength": max_length,
                "precision": precision,
                "scale": scale,
                "identity": c["identity"],
                "default": c["default"],
            }
        pk = next((i for i in t.get("indexes", []) if i["pk"]), None)
        tables[t["table"]] = {
            "columns": cols,
            "primaryKey": pk and {
                "name": pk["name"],
                "columns": [c["name"] for c in key_columns(pk)],
                "clustered": pk["kind"] == "CLUSTERED",
            },
            "foreignKeys": {
                fk["name"]: {
                    "columns": [c["column"] for c in fk["columns"]],
                    "referencedTable": fk["referencedTable"],
                    "referencedColumns": [c["referenced"] for c in fk["columns"]],
                    "onDelete": fk["onDelete"],
                    "onUpdate": fk["onUpdate"],
                }
                for fk in t.get("foreignKeys", [])
            },
            "indexes": {
                i["name"]: {
                    "columns": [c["name"] + (" DESC" if c["descending"] else "") for c in key_columns(i)],
                    "unique": i["unique"],
                    "clustered": i["kind"] == "CLUSTERED",
                    "include": [c["name"] for c in i["columns"] if c["included"]],
                    "filter": i.get("filter"),
                }
                for i in t.get("indexes", []) if not i["pk"]
            },
        }
    contexts = {}
    for m in cat.get("migrations", []):
        ctx = contexts.setdefault(m["contextKey"], {"migrations": 0})
        ctx["migrations"] += 1
        ctx["head"] = m["migrationId"]
        ctx["headProductVersion"] = m["productVersion"]
    return {
        "source": "Legacy SmartStoreNET 4.2 SQL Server schema. Generated by extract-legacy-schema.py; do not edit.",
        "collation": cat["collation"],
        "contexts": contexts,
        "routines": {m["name"]: m["kind"] for m in cat.get("modules", [])},
        "tables": tables,
    }


def ordered_modules(modules):
    by_name = {m["name"]: m for m in modules}
    done, order = set(), []

    def visit(m, stack=()):
        if m["name"] in done or m["name"] in stack:
            return
        for d in m.get("dependsOn", []):
            if d["name"] in by_name:
                visit(by_name[d["name"]], stack + (m["name"],))
        done.add(m["name"])
        order.append(m)

    for m in modules:
        visit(m)
    return order


def build_ddl(cat):
    lines = [
        "-- Schema of the legacy SmartStoreNET 4.2 SQL Server database, without data.",
        "-- Generated by extract-legacy-schema.py from the legacy reference database; do not edit.",
        f"-- Database collation: {cat['collation']}",
        "-- Default constraints are unnamed: the legacy ones carry SQL Server's generated names.",
        "",
        "SET ANSI_NULLS ON;",
        "SET QUOTED_IDENTIFIER ON;",
        "GO",
        "",
    ]
    for t in cat["tables"]:
        defs = []
        for c in t["columns"]:
            d = f"    {q(c['name'])} {type_sql(c)}"
            if c["collation"] and c["collation"] != cat["collation"]:
                d += f" COLLATE {c['collation']}"
            if c["identity"]:
                d += f" IDENTITY({c['seed']}, {c['increment']})"
            d += " NULL" if c["nullable"] else " NOT NULL"
            if c["default"] is not None:
                d += f" DEFAULT {c['default']}"
            defs.append(d)
        pk = next((i for i in t.get("indexes", []) if i["pk"]), None)
        if pk:
            defs.append(f"    CONSTRAINT {q(pk['name'])} PRIMARY KEY {pk['kind']} ({column_list(key_columns(pk))})")
        lines.append(f"CREATE TABLE [dbo].{q(t['table'])} (")
        lines.append(",\n".join(defs))
        lines.append(");")
        lines.append("")
    lines.append("GO")
    lines.append("")
    for t in cat["tables"]:
        for i in t.get("indexes", []):
            if i["pk"]:
                continue
            s = (f"CREATE {'UNIQUE ' if i['unique'] else ''}{i['kind']} INDEX {q(i['name'])} "
                 f"ON [dbo].{q(t['table'])} ({column_list(key_columns(i))})")
            inc = [c for c in i["columns"] if c["included"]]
            if inc:
                s += " INCLUDE (" + ", ".join(q(c["name"]) for c in inc) + ")"
            if i.get("filter"):
                s += f" WHERE {i['filter']}"
            lines.append(s + ";")
    lines.append("GO")
    lines.append("")
    for t in cat["tables"]:
        for fk in t.get("foreignKeys", []):
            if fk["disabled"] or fk["notTrusted"]:
                sys.exit(f"foreign key {fk['name']} is disabled or not trusted; the DDL cannot reproduce that")
            cols = ", ".join(q(c["column"]) for c in fk["columns"])
            refs = ", ".join(q(c["referenced"]) for c in fk["columns"])
            lines.append(
                f"ALTER TABLE [dbo].{q(t['table'])} ADD CONSTRAINT {q(fk['name'])} FOREIGN KEY ({cols}) "
                f"REFERENCES [dbo].{q(fk['referencedTable'])} ({refs}) "
                f"ON DELETE {fk['onDelete'].replace('_', ' ')} ON UPDATE {fk['onUpdate'].replace('_', ' ')};")
    lines.append("GO")
    lines.append("")
    for m in ordered_modules(cat.get("modules", [])):
        body = m["definition"].replace("\r\n", "\n").replace("\r", "\n").strip()
        body = "\n".join(l.rstrip() for l in body.split("\n"))
        lines.append(body)
        lines.append("GO")
        lines.append("")
    return "\n".join(lines)


def sql_str(s):
    return "N'" + s.replace("'", "''") + "'"


def build_history(cat, contexts):
    lines = [
        "-- __MigrationHistory rows of the legacy SmartStoreNET 4.2 database, for every ContextKey.",
        "-- Generated by extract-legacy-schema.py from the legacy reference database; do not edit.",
        "-- The Model column holds an empty value (0x) instead of EF6's compressed model.",
        "-- Head MigrationId per ContextKey:",
    ]
    for key, ctx in contexts.items():
        lines.append(f"--   {key}: {ctx['head']} ({ctx['migrations']} migrations)")
    lines.append("")
    lines.append("INSERT INTO [dbo].[__MigrationHistory] ([MigrationId], [ContextKey], [Model], [ProductVersion]) VALUES")
    rows = [f"    ({sql_str(m['migrationId'])}, {sql_str(m['contextKey'])}, 0x, {sql_str(m['productVersion'])})"
            for m in cat["migrations"]]
    lines.append(",\n".join(rows) + ";")
    lines.append("")
    return "\n".join(lines)


def context_tables(cat):
    """Tables each ContextKey's head model maps, read from EF6's Model blob when it is there."""
    result = {}
    for m in cat.get("migrations", []):
        if m.get("headModel"):
            edmx = gzip.decompress(base64.b64decode(m["headModel"])).decode("utf-8")
            storage = edmx[edmx.find("StorageModels"):]
            result[m["contextKey"]] = sorted(set(re.findall(r'<EntitySet [^>]*?Table="([^"]*)"', storage)))
    return result


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--database", default="SmartStore")
    p.add_argument("--server", help="sqlcmd server, default localhost,$SQLSERVER_PORT")
    p.add_argument("--user", default="sa")
    p.add_argument("--out", type=Path, default=HERE)
    args = p.parse_args()

    cat = query_catalog(args)
    unsupported = cat.get("unsupported")
    if unsupported:
        sys.exit(f"objects the extractor does not script: {unsupported}")

    doc = build_json(cat)
    args.out.mkdir(parents=True, exist_ok=True)
    (args.out / "legacy-columns.json").write_text(json.dumps(doc, indent=2) + "\n")
    (args.out / "legacy-schema.sqlserver.sql").write_text(build_ddl(cat))
    (args.out / "legacy-migrationhistory.sql").write_text(build_history(cat, doc["contexts"]))

    print(f"{len(doc['tables'])} tables, {len(doc['routines'])} routines, "
          f"{sum(len(t['foreignKeys']) for t in doc['tables'].values())} foreign keys, "
          f"{sum(len(t['indexes']) for t in doc['tables'].values())} indexes")
    owned = context_tables(cat)
    for key, ctx in doc["contexts"].items():
        tables = owned.get(key)
        mapped = "" if tables is None else (
            f", maps {len(tables)} tables" + (f": {', '.join(tables)}" if len(tables) <= 5 else ""))
        print(f"{key}: head {ctx['head']}, {ctx['migrations']} migrations{mapped}")


if __name__ == "__main__":
    main()
