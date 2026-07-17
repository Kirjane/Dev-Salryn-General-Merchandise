# PRE-I Extreme Code Quality Audit Report

## 1. Branch / base / final SHA

| Item | Value |
| --- | --- |
| Audit branch | `KIRCH-PRE-I-EXTREME-CODE-QUALITY-AUDIT` |
| Base branch | `KIRCH-PRE-I-TERMINAL-LIFECYCLE-UX-REPAIR` |
| Base SHA | `bbcfab0822d71b8a49d347e7ace1c88d1982d6e6` |
| Final SHA | audit tip after report commit (see `git rev-parse HEAD`) |
| Protected refs | Untouched (`KIRCH-SANDBOX` @ `1f74cd8…`, `KIRCH-INSTALLER-M1` @ `6b9c466…`) |
| Product code changes | **None** (audit-only) |

## 2. Audit scope

Hostile, evidence-first review of Salryn at post–lifecycle-UX tip:

- Licensing landing / wizards / credits  
- Terminal Management lifecycle (Disable / Enable / Remove)  
- LAN terminal shell / Remote POS  
- Backup/restore / logo migration  
- Printer/scanner claim surfaces  
- Guards / CoreSmoke quality  
- Security / secrets scan  
- Packaging readiness (`tools/package`)  
- Handoff reports / capability matrix / locks  

No product implementation in this lane.

## 3. Commands / gates run

| Command | Result |
| --- | --- |
| `git rev-parse HEAD` (base) | `bbcfab0822d71b8a49d347e7ace1c88d1982d6e6` |
| `dotnet build Salryn.sln` | **PASS** (0 errors; pre-existing nullable warnings) |
| `dotnet run --project tools\Salryn.Tools.CoreSmoke` | **PASS** (`SALRYN Core smoke checks passed`) |
| `npm --prefix src\Salryn.App.Web run build` | **PASS** (vite; chunk size advisory only) |
| `git diff --check` | **PASS** (clean tree) |
| Secret/key file scan (`*.pem`/`*.p8`/`*.key` under repo, excluding node_modules) | **No hits** |
| Broad text searches (TODO/FIXME/mock/eSales/BIR/ESC/POS/console.log/eval/etc.) | Executed; findings classified below |

Not run: interactive browser QA, physical printer/scanner, full package publish dry-run.

## 4. Current codebase status

Honest snapshot:

- **Builds and full CoreSmoke are green** at the audited tip. That is real, not invented.  
- **License sell landing + activation wizards** exist and terms-gate first import in UI.  
- **Terminal lifecycle UX** (Disable / Enable / Remove + confirms) is present in Host web; backend Enable is real and refuses Revoked.  
- **Logo migration repair** and **portable backup** paths are present with safety design.  
- **Many quality gates are source-string reads.** They catch copy regressions and structural omissions; they **do not** fully prove operator behavior. Historical proof: lifecycle string gates could pass while primary buttons still said Disable/Revoke until a later UX repair.  
- **Internal official / eSales / report-artifact** surfaces still live in the web bundle, nav-gated and matrix-bounded — not sold as beta product, but still code weight and claim risk if mis-navigated.  
- **Ugly but often intentional:** diagnostics sections, LicensingOps admin wording, giant pages, dual restore confirm phrases.

## 5. Executive verdict

**No proven P0 product-breakers at this tip.**  
**Not “clean for package marketing.”** Several P1 items are real polish / honesty / guard-quality debt that should be cleaned before treating a package as client-ready.

**Decision:** `EXTREME_CODE_QUALITY_AUDIT_P1_CLEANUP_RECOMMENDED`

Recommendation for Lane I start:

- **OK to design/start Lane I package plumbing** after a short **P1 copy/guard honesty lane** (half-day to 1 day).  
- **Do not** claim “extreme quality sealed” or “illusion-free gates” without that cleanup.  
- **Do not** promote or ship as production BIR/eSales/installer-done.

## 6. Score by category

Scale: 1 = dangerous / lying · 5 = solid for beta · 3 = mixed.

| Category | Score | Notes |
| --- | --- | --- |
| Architecture | 3 | Host-local SQLite, LAN roles, registry lifecycle coherent; giant pages and dual shells (web/WinForms) tax maintainability |
| Licensing | 4 | Strong landing + wizard + terms on first path; replace path weaker; LicensingOps copy heavy |
| LAN terminal | 4 | Shell parity intent solid; diagnostics/product-ID advanced paths still “support-ish” |
| Backup/restore | 4 | Safety design good; UI/backend confirm string dual-layer is messy honesty |
| Printer/scanner | 4 | Claims largely bounded; hardware proof pending (honest) |
| Data safety | 4 | Restore confirm + archive intent; logo repair path; hide≠remove |
| Frontend UX | 3 | Landing improved; residual revoke/LicensingOps/debug words; huge pages |
| Security | 4 | No secrets found; loopback/operator LAN control; no eval/innerHTML in web app |
| Tests/guards | 2.5 | Volume high; many brittle string guards; source-only sr-only hack is test theater |
| Release readiness | 3 | Green gates + matrix; package script exists; P1 polish before client package claim |

**Overall (weighted, brutal):** **3.4 / 5** — shippable for **controlled beta packaging proof**, not for “quality-complete product seal.”

## 7. P0 blockers

**None proven** under the stated P0 definition at this SHA.

Explicit non-findings (checked):

- Full CoreSmoke does not fail  
- Web production build does not fail  
- No private signing key material found in tree  
- Enable path for Disabled terminals exists (not fake Restore button)  
- Remove uses revoke semantics under product label  
- Logo column repair path exists  
- Backup restore requires confirmation layer (UI + backend)  

If a P0 appears in Kirch screenshot QA (e.g. enable fails on real paired device), reclassify immediately — this audit did not run live multi-device.

## 8. P1 should-fix items

See findings table IDs **P1-001 … P1-013**. Highest impact before package:

1. **P1-001** — Remove TerminalActivation `sr-only` guard dump; stop shipping test theater.  
2. **P1-003 / P1-004** — Finish revoke→remove operator copy cleanup.  
3. **P1-007** — Soften LicensingOps-facing primary copy for store operators.  
4. **P1-005** — Confirm before Clear operator sessions.  
5. **P1-009** — Align restore confirmation string UI ↔ API honesty.  
6. **P1-002** — Add a few **behavioral** lifecycle/backup guards so source-only lies cannot pass again.

## 9. P2 do-later items

Giant components, code-split, WinForms wording parity, internal page lazy-load, vite chunk size, broader test architecture, report SHA stamp conventions — **P2-001 … P2-010**.

## 10. P3 acceptable limitations

No logo asset, no cloud activation, no BIR/eSales production, Windows queue printer only, keyboard-wedge scanner only, terms as UI state not legal ledger, hardware proof pending — **P3-001 … P3-010**. Capability matrix aligns.

## 11. Guard quality findings

| Pattern | Assessment |
| --- | --- |
| `RequireContains(file, exactPhrase)` | **Acceptable** for copy bans and structural markers; **brittle** for UX truth |
| `sr-only` phrase dump (TerminalActivation) | **Dangerous theater** — fix before trusting PRE-I terminal activation gates |
| Pre-I lifecycle source guards after real enable | **Improved** vs pre-enable era, still no API-level enable/disable runtime in those checks |
| Full CoreSmoke | **Strong regression net** for many historical bugs; not a substitute for screenshot QA |
| Forbidden-claim guards (eSales/RMO on license path) | **Useful**; sometimes force awkward negative wording |

## 12. Stale / dev copy findings

- **LicensingOps** as primary Host Terminal Management language (admin-adjacent, still internal brand).  
- **Revoked** vocabulary residual in help/history.  
- **Support/debug** on Remote POS product ID path.  
- Checkout **diagnostics** + Sale ID on completion surface.  
- Backup **schema** labels.  
- No `TODO`/`FIXME`/`HACK` in App.Web or Api.Local production TS/CS (good).  
- Official lab pages still contain eSales/BIR **bounded** internal wording (OK if not in standard nav).

## 13. Forbidden-claim findings

- Standard Host nav does **not** lead with BIR production / ESC/POS support claims.  
- Store Settings explicitly states **No ESC/POS, cash drawer, cutter**.  
- Capability matrix seals FORBIDDEN claims.  
- Internal TraditionalReporting / ProductionReports / OfficialSetup still mention eSales/BIR in **internal** framing — must stay non-default nav (`VITE_SALRYN_INTERNAL_SURFACES`).  
- No evidence of positive “cloud activation ready” on License landing.

## 14. Security / secrets findings

- No committed private keys / pem / p8 found.  
- Licensing signature material documented as outside POS repo.  
- No `dangerouslySetInnerHTML` / `eval` / `new Function` in App.Web.  
- LAN control endpoints use local operator authorization patterns.  
- Host admin pages not mounted in `RemoteClientApp` (source boundary).  
- Residual risk: large production bundle includes internal official pages (nav-gated) — P2 hygiene, not proven RCE/secret leak.

## 15. Migration / data safety findings

- Logo v20 idempotent + startup ensure: **adequate** for prior `logo_content_type` crash class.  
- Backup package path traversal checks present; restore confirmation constant enforced server-side.  
- Soft hide of terminals is browser-local only (not durable delete) — correct if labeled.  
- Replace license without re-terms is product policy debt, not DB corruption.

## 16. Packaging readiness findings

| Item | Status |
| --- | --- |
| `tools/package/Publish-I1Package.ps1` | Exists; builds web dist, publishes API, stages `dist` |
| Vite dist required | Explicit failure if missing `index.html` |
| Package = installer done? | **No** — script is I1 package/publish proof, not public MSI claim |
| Green build + CoreSmoke | Yes at tip |
| Client-facing polish | P1 debt remains |
| Secret scan in package script | Not fully re-audited as automated gate in this pass |

Lane I can start **after** short P1 cleanup, or **in parallel** only if package proof is explicitly non-client-marketing.

## 17. Exact recommendation

**NEEDS_P1_CLEANUP_BEFORE_I** (for client-facing package claim)  
**OK_TO_START_LANE_I** only for package engineering proof **if** Kirch accepts residual P1 as known debt and does not market the package as polished.

Primary decision enum:

### `EXTREME_CODE_QUALITY_AUDIT_P1_CLEANUP_RECOMMENDED`

## 18. Proposed next repair lane

**Lane name:** `KIRCH-PRE-I-P1-COPY-GUARD-HONESTY` (suggested)

Scope (small, no crypto, no I1 scope creep):

1. Delete TerminalActivation `sr-only` string dump; ensure visible strings satisfy guards.  
2. Finish Remove/Revoked operator copy cleanup on HostLanControl.  
3. ConfirmDialog on Clear operator sessions.  
4. Align restore confirmation UI string with backend (or explicit dual-label).  
5. Soften LicensingOps primary copy.  
6. Optional: 1–2 behavioral CoreSmoke steps for enable/disable (temp DB + registry).  
7. Re-run full CoreSmoke + web build.

**What not to touch:** protected refs, crypto/signing, BIR spine productization, cloud activation, installer promotion, Lane I packaging claims until P1 done if client-facing.

## 19. What not to touch

- `KIRCH-SANDBOX`, `KIRCH-INSTALLER-M1`  
- Licensing signature verification design  
- Official/RMO implementation as “product complete”  
- Fake hardware claims to silence docs  
- Mass refactors of OfficialSetup during P1  

## 20. Companion artifact

Full row-level findings: `00-HANDOFF/PRE_I_EXTREME_CODE_QUALITY_FINDINGS.md`

---

**Final decision string:**  
`EXTREME_CODE_QUALITY_AUDIT_P1_CLEANUP_RECOMMENDED`
