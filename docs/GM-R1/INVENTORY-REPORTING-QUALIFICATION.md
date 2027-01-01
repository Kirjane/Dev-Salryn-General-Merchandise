# GM-R1 Inventory Reporting Dataset Qualification

Mode: L1_SUPERVISED

Baseline: 2734e67683f92d07f311d85b8697c108606162dc

## Implemented datasets

- Inventory on Hand.
- Stock Movement.
- Low Stock / Reorder.
- Shop and warehouse balance reconciliation.
- Non-sellable inventory isolation.
- Historical transaction location preservation.
- Explicit unknown historical locations.
- Exact timestamp filtering.
- Deterministic dataset integrity hashes.

## Runtime verification

| Suite | Result |
|---|---|
| Inventory and reporting | 365/365 PASS |
| Payment reporting | 39/39 PASS |
| Warehouse receiving | 35/35 PASS |
| Existing procurement runtime | PASS |
| Total counted assertions | 439/439 PASS |

Evidence SHA256: 23555dc4206b315dde0a1a05bc6ae118914cc3cdc8f436d0b31cd84a42263068

## Remaining scope

- CSV export.
- Native PDF rendering.
- Print integration.
- Product and location filters.
- Inventory valuation coverage.
- Inventory reporting workspace.
- Full frontend UI/UX rewrite.
- Integrated-host and native Windows qualification.
- Populated RC2 upgrade qualification.
- Independent technical acceptance.

This checkpoint is not final release acceptance.
