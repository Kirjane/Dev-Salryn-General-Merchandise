---
name: salryn-deadline-delivery
description: Use for Salryn CEO QA urgent delivery, P0 operational defects, targeted source-backed fixes and timeboxed Windows release acceptance. Avoid broad audits and redundant tests.
---

# Salryn Four-Hour Delivery Skill

Use only for an explicitly time-limited client release/CEO QA request. Read root `AGENTS.md` first. This is an execution procedure, not authorization to deploy or alter data.

## First 10 minutes: reality check
- Identify exact repo/branch/SHA and currently installed machine/store/version. The photographed legacy CEO build and new Antigravity QA installation may be different targets; mark target unknown if unverified.
- Enumerate **only** release blockers named by operator plus source-backed conflicts. For each: exact screen, action, response/stack, UI→API→service path and severity.
- First P0 proof: PR Generate PO after approved PR and selected supplier. Legacy screenshot shows generic HTTP 400 and an apparently empty supplier selector. Do not assert root cause until reproducing actual response.

## Bounded fix loop
1. Reproduce on disposable test Host with accepted baseline, actual role and realistic fixture. Preserve full HTTP error details. Never run mutated business flows on live operator DB.
2. Make smallest cohesive correction: supplier choice/required guard/error text if confirmed; backend contract only when proof requires. Any permissions change must include backend role/negative-auth tests; no arbitrary widening to AP.
3. Run focused acceptance for the changed path and affected checkout/financial protection. Fix only proven regressions. Reserve one final build+smoke before packaging.
4. Bundle exactly one candidate, prove SHA, hashes, rollback backups; install only on explicitly authorized target. Observe real Windows client, licensing, checkout and relevant business path.

## CEO request routing — requirements stay visible but cannot fake delivery
- Critical at release: usable authentication/checkout, data integrity, PO generation or honest blocker, role access for functions actually promised to this client.
- Small if safe: rename `Utang Ledger` to `Accounts Receivables` in navigation and related presentation, keep data contracts; basic role menu grouping when underlying permissions already enforce it.
- Separate planned changes: admin/manager self-approve PR with immutable audit; printable PR/PO/RR with real approval attribution; multi-modal GCash/Maya/debit/mixed tender with non-cash reconciliation; price lookup/customer quotation not posting sale; client orders lifecycle; dashboard redesign. Do not silently implement these under a 4-hour hotfix.
- Client-specific formats are discovery/nonblocking for baseline, but printing itself cannot be marked delivered without a real functional document.

## Output template
- `TARGET`: machine/store, installed or isolated, SHA/version.
- `P0`: reproduced issue, exact response, fix, evidence.
- `TESTS`: commands and exit codes; do not re-run unchanged checks unnecessarily.
- `RELEASE`: candidate hash, backup status, Windows observed acceptance.
- `DEFERRED`: explicit CEO requirements not implemented.
- `STATE`: `PASS_SCOPED`, `BLOCKED` or `FIX_REQUIRED` (never generic all-feature PASS).

Stop at delivery cutoff and disclose the gap rather than begin another investigation.
