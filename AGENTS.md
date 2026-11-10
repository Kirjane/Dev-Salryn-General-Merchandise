# Salryn POS — Maintainer Rules (Always On)

Applies to the `Kirjane/Salryn` workspace. This is the **base Salryn School Supplies/Retail POS**, not Café Yza or another project.

## Authority and scope
- Technical authority: Engineer. Antigravity is the sole implementation worker for the currently assigned slice. Do not invoke Codex or other agents, spawn sub-missions, switch products, or restart completed investigations.
- Treat the latest Engineer instruction and explicitly identified acceptance target as the active scope. Prior mission handoffs and old skills are context, **not** automatic orders to revisit all work.
- Current accepted R2.1 source baseline: `d07f73a21c2832257d48f5023d01047149e82003` on `antigravity/w5-contract-reconciliation-r21`, PR #32 (draft). The Windows QA installation is **not** evidence that the CEO's ZAY OFFICE AND SCHOOL SUPPLIES installation is upgraded. Verify actual target machine, store and version; never assume.
- CEO QA notes from the older Codex-installed build must be reproduced on the exact current candidate before labeling an R2.1 defect. Do not mark untested requirements PASS.

## Four-hour emergency delivery discipline
1. Start with one 10-line scope/status table: requirement, source location, observed/reported, current implementation, change/test, delivery cutline. Then execute. Do not write a broad architecture blueprint.
2. P0: correct a reproducible release blocker and preserve login, activation, checkout, PR→PO, receiving, stock/AP correctness. P1: only minimal navigation/labels and safe accessibility repairs if P0 is green. P2: new payment rails, multi-tender accounting, customer quotation canvases, client orders, signatures/printing and dashboard redesign **must not be silently squeezed into a hotfix**.
3. Use a narrow source read: entry UI → API payload → handler/permission → service → persistence → existing focused tests. No unrelated whole-codebase audit, broad grep of secrets, or re-reading every file. Use source refs and actual failure responses.
4. Single writer; existing branch/worktree unless authorized. No force push, unapproved PR merge, database reset, credential guessing, creation of surprise QA admin users, changes to signed licensing or testing on operator financial records.
5. Reuse existing PASS evidence on the **same SHA**. Run targeted regression after edits and one appropriate final acceptance gate. Do not run the entire solution build/CoreSmoke/installer for every minor edit. If SHA changes, specify which tests were actually rerun.
6. Work within the deadline. At the delivery cutoff, stop adding functionality; report exactly what passed, failed, remains deferred and which build/store was tested. Do not fabricate completion or keep exploring indefinitely.

## Data and security invariants
- Back up and verify recoverability before authorized installation. Preserve original database, migrations, license, ACLs, and hashes. Never reset operator data or de/activate licensing to get a green result.
- Test mutating checkout, inventory, procurement and AP flows exclusively on a proven disposable environment. Distinguish `MOCKED_UI`, `INTEGRATED_HOST`, `WINDOWS_INSTALLED_READ_ONLY` and `WINDOWS_TEST_DATABASE_MUTATIONS`.
- Role-based UI is not authorization. Update and test backend permissions, role seeds, frontend routing and negative 401/403 paths together where scope requires.
- CEO requested admin/manager PR self-confirmation, but current service denies it. Treat as a **policy change requiring audit and tests**, not a text/button tweak. Keep separate cashier shift, AR, AP, and treasury controls.
- Never invent handwritten signatures, supplier acceptance, payment confirmation, fiscal compliance, or verified customer data.

## Execution and reporting
- Begin by naming source SHA, active branch, target computer/store, bounded P0 and evidence tier. If unknown, mark UNVERIFIED; do not guess.
- When blocked, report **one** concise blocker: actual command/request, error, consequence, next safest action. No repeated 'waiting' or process narration. Do not poll stuck commands repeatedly; inspect once, choose stop/recovery/escalation.
- At finish, answer in <=20 lines by default: SHA, changed files, focused tests with exits, live observed results, before/after balance if relevant, artifact/hash, `PASS`/`BLOCKED`/`FIX_REQUIRED`, deferred work. Evidence links as needed.
- Never equate screenshot rendering with a completed financial workflow; never equate isolated installation with client acceptance. No source edits to the frozen packaged candidate without re-review/repackaging authority.

## Skills routing
- For this urgent CEO/client delivery, use `.agents/skills/salryn-deadline-delivery/SKILL.md`.
- The four legacy skills are **opt-in only** for their narrow explicit tasks; do not run a whole-frontend audit, multi-viewport snapshot campaign or premium redesign for a release blocker.
