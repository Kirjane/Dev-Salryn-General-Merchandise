# GM-R1 Reporting Workspace Qualification

Mode: L1_SUPERVISED

Parent checkpoint: 1fedc0c677163188e91ebcbd4c2a75dae6b891f8

## Implemented

- Readable inventory report tables.
- Inventory on Hand, Stock Movement and Low Stock / Reorder.
- Product, SKU and barcode search.
- Shop and warehouse filters.
- Reconciliation status filters.
- Server-owned filtered datasets.
- Preview-consistent CSV and PDF downloads.
- Pagination without export scope loss.
- Explicit unknown inventory quantities.
- Applied filter metadata in exported reports.

## Qualification

> **Historical checkpoint note (`1b4bb68`)**: The `463/463` and `537/537` counts below reflect the `1b4bb68` checkpoint when `GM_PDF_OUTPUT` PDF-artifact assertions were enabled in `Salryn.InventoryLocationChecks`. Without `GM_PDF_OUTPUT`, the current `Salryn.InventoryLocationChecks` suite executes `444/444 PASS` (see `INTEGRATED-HOST-AND-WINDOWS-QUALIFICATION.md` and `RC2-UPGRADE-QUALIFICATION.md`).

| Suite | Result |
|---|---|
| Inventory and reporting | 463/463 PASS |
| Payment reporting | 39/39 PASS |
| Warehouse receiving | 35/35 PASS |
| Total backend assertions | 537/537 PASS |
| Existing procurement regression | PASS |
| Mocked browser regression | 13/13 PASS |
| Filtered PDF text verification | 5/5 PASS |

Runtime evidence SHA256: e03249aa431a9a31ae9ccc2b648b17d662816d2f5f2c578440439527f315e553

Filtered PDF SHA256: d418c236456d7cbaaf72873c0eec164dbfc522cd36cccf51b38eb0ef96bc50e7

Browser evidence SHA256:
3b28189636a667c9a3278eaa96fd0ae7624daba45c10a211439e6c144870e571

## Verification correction

The initial PDF text check failed because the barcode
wrapped across two lines. The corrected verification
recognizes the existing line break without changing the PDF,
application behavior or expected barcode.

## Outstanding qualification

- Authenticated HTTP integration.
- Native Windows WebView2 downloads.
- Physical printing.
- Populated RC2 upgrade and recovery.
- Inventory valuation coverage assessment.
- Full frontend visual rewrite and route parity.
- Independent technical acceptance.

Development checkpoint only. No release authorization.
