# GM-R1 POS Availability Qualification

Mode: L1_SUPERVISED

Baseline: d0df1112f5386e6acd7955f2feacc876c29be4ea

| Suite | Passed | Failed |
|---|---:|---:|
| Baseline mocked browser | 37 | 27 |
| Current mocked browser | 42 | 27 |
| Targeted mocked browser | 13 | 0 |
| Inventory backend | 130 | 0 |

Five additional checkout availability tests passed.
Named failure sets are identical. Root-cause equivalence and final release acceptance are not established.

## Evidence integrity

- Baseline SHA256: 92f7196387b60c433f044a80df99d6535b7a5796bfa6895755b2c4cbc2e3dbaa
- Current SHA256: 256dcc2e5f5932238d913af1563f657a9974aa023647ede9edc6ab2b2357c6d8

## Outstanding browser failures

- [mocked-ui] › e2e/jane-checkout-workstation.spec.ts:105:3 › @jane-layout checkout remains reachable on 1024x768
- [mocked-ui] › e2e/jane-checkout-workstation.spec.ts:105:3 › @jane-layout checkout remains reachable on 390x844
- [mocked-ui] › e2e/jane-checkout-workstation.spec.ts:23:3 › @jane-layout checkout review remains in viewport at 1366x768
- [mocked-ui] › e2e/jane-checkout-workstation.spec.ts:23:3 › @jane-layout checkout review remains in viewport at 1368x900
- [mocked-ui] › e2e/jane-checkout-workstation.spec.ts:23:3 › @jane-layout checkout review remains in viewport at 1440x900
- [mocked-ui] › e2e/jane-checkout-workstation.spec.ts:54:1 › @jane-layout U1 payment modes stay inside the payment card and preserve tender rules
- [mocked-ui] › e2e/jane-checkout-workstation.spec.ts:82:1 › @jane-layout no U1 entitlement means no credit-sale choices
- [mocked-ui] › e2e/mocked-ui-interactions-and-defects.spec.ts:130:3 › MOCKED_UI Keyboard, Navigation, Accessibility & UX Defect Verification › UX-001 & UX-002 FIXED: Utang mode disables Cash tendered and never shows false 'Insufficient cash' warning
- [mocked-ui] › e2e/mocked-ui-interactions-and-defects.spec.ts:9:3 › MOCKED_UI Keyboard, Navigation, Accessibility & UX Defect Verification › Verifies zero unexpected runtime pageerrors across core workflow navigation
- [mocked-ui] › e2e/mocked-ui-visual-baseline.spec.ts:135:3 › MOCKED_UI Visual Baseline & Screen Inventory @visual › 14 & 15 - Sales & Receipts list and Sale Detail / Receipt / Void modal
- [mocked-ui] › e2e/mocked-ui-visual-baseline.spec.ts:149:3 › MOCKED_UI Visual Baseline & Screen Inventory @visual › 16 - Utang Ledger (Accounts Receivable summary, customer list, customer ledger & collection)
- [mocked-ui] › e2e/mocked-ui-visual-baseline.spec.ts:162:3 › MOCKED_UI Visual Baseline & Screen Inventory @visual › 17 & 18 - Owner Reports & Financial Analytics (with U1 AR aging vs non-entitled 403)
- [mocked-ui] › e2e/mocked-ui-visual-baseline.spec.ts:177:3 › MOCKED_UI Visual Baseline & Screen Inventory @visual › 19 & 20 - Products catalog, detail card, and Create Product modal
- [mocked-ui] › e2e/mocked-ui-visual-baseline.spec.ts:190:3 › MOCKED_UI Visual Baseline & Screen Inventory @visual › 21 & 22 - Stock Movements page and Record Stock-In modal
- [mocked-ui] › e2e/mocked-ui-visual-baseline.spec.ts:203:3 › MOCKED_UI Visual Baseline & Screen Inventory @visual › 23 to 28 - Admin & Governance screens (Users, Audit, Store Settings, Backup/Restore, LAN Terminals, License)
- [mocked-ui] › e2e/mocked-ui-visual-baseline.spec.ts:244:3 › MOCKED_UI Visual Baseline & Screen Inventory @visual › 29 to 31 - Persona & Entitlement navigation matrices (Cashier, Manager, Non-U1 Admin)
- [mocked-ui] › e2e/mocked-ui-visual-baseline.spec.ts:264:3 › MOCKED_UI Visual Baseline & Screen Inventory @visual › 32 to 37 - Responsive viewport matrix and 125% / 150% scale stress tests
- [mocked-ui] › e2e/mocked-ui-visual-baseline.spec.ts:304:3 › MOCKED_UI Visual Baseline & Screen Inventory @visual › 38, 39 & 43 - Internal / Diagnostic Host surfaces (OfficialSetupPage, TraditionalReportingPage & ProductionReportsPage)
- [mocked-ui] › e2e/mocked-ui-visual-baseline.spec.ts:336:3 › MOCKED_UI Visual Baseline & Screen Inventory @visual › 40 to 42 & 44 - Terminal / Remote Client flow (TerminalActivationPage, RemoteClientLandingPage, RemotePosClientPage, RemoteReadOnlyClientPage)
- [mocked-ui] › e2e/mocked-ui-visual-baseline.spec.ts:39:3 › MOCKED_UI Visual Baseline & Screen Inventory @visual › 01 - Startup error gate (Host API unavailable)
- [mocked-ui] › e2e/mocked-ui-visual-baseline.spec.ts:46:3 › MOCKED_UI Visual Baseline & Screen Inventory @visual › 02 & 03 - Unlicensed Host gate and Activate License wizard modal
- [mocked-ui] › e2e/mocked-ui-visual-baseline.spec.ts:57:3 › MOCKED_UI Visual Baseline & Screen Inventory @visual › 04 - First-run Bootstrap Setup page
- [mocked-ui] › e2e/mocked-ui-visual-baseline.spec.ts:64:3 › MOCKED_UI Visual Baseline & Screen Inventory @visual › 05 & 06 - Login page (idle and invalid credentials error)
- [mocked-ui] › e2e/mocked-ui-visual-baseline.spec.ts:77:3 › MOCKED_UI Visual Baseline & Screen Inventory @visual › 07 & 08 - Dashboard page (healthy vs operational warnings)
- [mocked-ui] › e2e/mocked-ui-visual-baseline.spec.ts:90:3 › MOCKED_UI Visual Baseline & Screen Inventory @visual › 09 to 13 - Checkout workstation states (closed shift, Cash cart, Utang mode, Review modal, Fast Add modal)
- [mocked-ui] › e2e/w5-lpi-runtime-regressions.spec.ts:373:3 › W5 LPI runtime contract regressions › All eight procurement tabs render cleanly with zero errors, non-zero amounts, and modal stability
- [mocked-ui] › e2e/w5-lpi-runtime-regressions.spec.ts:453:3 › W5 LPI runtime contract regressions › Read-only manager persona with View permissions cannot see mutation controls

## Remaining qualification

- Actual sale transaction enforcement.
- Historical void location restoration.
- Concurrent stock changes and stale carts.
- Browser failure remediation and visual review.
- Authenticated integrated-host qualification.
- RC2 upgrade and native desktop compatibility.
