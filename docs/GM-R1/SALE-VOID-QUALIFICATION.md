# GM-R1 Sale and Void Qualification

Mode: L1_SUPERVISED

Baseline: 89cdd742a059bcd343a196a79dddc0d84735bab2

## Implementation

- Transactional shop-stock enforcement.
- Explicit selling-location persistence.
- Historical void location restoration.
- Exact reversal quantity and historical cost matching.
- Rejection of unreconciled inventory.
- Duplicate restoration prevention.
- Legacy location-less movement compatibility.

## Runtime Evidence

| Suite | Result |
|---|---|
| Inventory, sale and void | 229/229 PASS |
| Payment reporting | 39/39 PASS |
| Warehouse receiving | 35/35 PASS |
| Existing procurement runtime | PASS |
| Total counted assertions | 303/303 PASS |
| Location lineage | 2/2 VERIFIED |

Evidence SHA256:
266b46892f48ba2f13e2385f9f843a286fca98cb150ceab7757cae435023393b

## Remaining Qualification

- Concurrent transaction and stale-cart behavior.
- Authenticated integrated-host testing.
- Complete populated RC2 database upgrade.
- Native Windows desktop compatibility.
- Existing 27 mocked-browser failures.
- Independent technical acceptance.

This is an intermediate implementation checkpoint,
not final release acceptance.
