# Legacy SQL Server schema fixture

The exact schema of a SmartStoreNET 4.2 shop on SQL Server, taken from the legacy reference
database: a real install of the old app with installer sample data, generated reference data and the
Shipping, ShippingByWeight, Tax, GoogleMerchantCenter and Web API plugins. The EF Core model is
checked against it, so an existing shop opens without schema changes.

| File | Contents |
| --- | --- |
| `legacy-schema.sqlserver.sql` | DDL of the empty schema: 129 tables with column types, nullability, identity and defaults, primary keys, 295 indexes, 143 foreign keys with their cascade rules, 3 functions and 1 stored procedure. |
| `legacy-migrationhistory.sql` | The 105 `__MigrationHistory` rows of all five ContextKeys. `Model` is `0x` instead of EF6's compressed model. |
| `legacy-columns.json` | `contexts`: migration count and head MigrationId per ContextKey. `tables`: per table its `columns` (`type`, `nullable`, `maxLength` in characters, -1 for max, `precision`, `scale`, `identity`, `default`), `primaryKey`, `foreignKeys` by name (columns, referenced table and columns, `onDelete`, `onUpdate`), and `indexes` by name (key columns in order, `unique`, `clustered`, `include`, `filter`). |
| `extract-legacy-schema.py` | Writes the three files above from a database. |

No row data is here besides the `__MigrationHistory` ids. Never commit the `.bak` or the sign-ins in
`tools/legacy/reference-shop.env`.

## ContextKeys and their tables

| ContextKey | Head MigrationId | Tables |
| --- | --- | --- |
| `SmartStore.Core` | `202112171231491_V420Resources` | the other 124 tables |
| `SmartStore.FeedGoogle` (GoogleMerchantCenter) | `201705250945238_Indexes` | `GoogleProduct` |
| `SmartStore.ShippingByTotal` (Shipping) | `201403072202413_Initial` | `ShippingByTotal` |
| `SmartStore.ShippingByWeight` | `201506290747117_ZipCode` | `ShippingByWeight` |
| `SmartStore.TaxCountryStateZip` (Tax) | `201403112350417_Initial` | `TaxRate` |

The Web API plugin has no DbContext, so it has no tables and no `__MigrationHistory` rows; it keeps its
settings in `Setting` and its API keys in `GenericAttribute`. The tables of each ContextKey come from
the EF6 model of its head migration, which the script prints when it reads the reference database.
`__MigrationHistory` is the 129th table.

## Regenerating

1. Get a reference backup. The artifact `legacy-reference-db` of
   [run 46591246068](https://github.com/JEdelstein25/SmartStoreNET/actions/runs/46591246068) expires on
   2027-03-01. A fresh copy comes from starting the "Legacy reference" workflow
   (`.github/workflows/legacy-reference.yml`) manually on `4.x`, then downloading its
   `legacy-reference-db` artifact into an empty directory outside the repository:
   `gh run download <run id> -R JEdelstein25/SmartStoreNET -n legacy-reference-db -D <dir>`.
2. `amp orb services ensure`, then `.agents/restore-reference-db <dir>/SmartStore.bak`.
3. `python3 src/Tests/SmartStore.Data.Tests/Fixtures/extract-legacy-schema.py`
   (`--database`, `--server`, `--user` and `--out` change the defaults; the sa password comes from
   `.agents/dev-services.env` or `$SQLSERVER_SA_PASSWORD`).

To check the fixture, apply it to an empty database and extract it again; the JSON must not change:

```sh
source .agents/dev-services.env
F=src/Tests/SmartStore.Data.Tests/Fixtures
S="sqlcmd -S localhost,1433 -U sa -P $SQLSERVER_SA_PASSWORD -C -b"
$S -Q "DROP DATABASE IF EXISTS LegacyFixture; CREATE DATABASE LegacyFixture"
$S -d LegacyFixture -i $F/legacy-schema.sqlserver.sql
$S -d LegacyFixture -i $F/legacy-migrationhistory.sql
python3 $F/extract-legacy-schema.py --database LegacyFixture --out /tmp/legacy-fixture
diff $F/legacy-columns.json /tmp/legacy-fixture/legacy-columns.json
```
