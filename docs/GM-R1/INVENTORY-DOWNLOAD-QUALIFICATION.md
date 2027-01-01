# GM-R1 Inventory Download Qualification

Mode: L1_SUPERVISED

## Implemented

- Inventory CSV and PDF download endpoints.
- Existing report authorization preserved.
- Server-owned preview dataset retention.
- Session-isolated preview storage.
- Ten-minute preview expiration.
- Bounded preview cache.
- CSV and PDF dataset identity verification.
- Frontend download controls.
- Changed report/date preview invalidation.
- Expired and mismatched preview error handling.

## Observed qualification

| Check | Result |
|---|---|
| Inventory runtime assertions | 430/430 PASS |
| TypeScript and Vite build | PASS |
| Mocked browser download tests | 5/5 PASS |

Browser evidence SHA256:
7d448f6673fdf3b124ca45099a691bcd8098cd894251dd4d6b6c4c65dcfa84cd

Frontend build evidence SHA256:
167dd78a3d9aa381b8596aabc0b9dd86137683cf6febc77a7daac6d53aad4f2d

## Limitations

- Browser tests use synthetic API fixtures.
- Actual authenticated HTTP downloads remain unverified.
- Windows WebView2 downloads remain unverified.
- Physical printing remains NOT_RUN.
- Inventory reporting workspace and filters remain outstanding.
- Full frontend visual rewrite has not started.
- Independent acceptance remains pending.

Development checkpoint only. No release authorization.
