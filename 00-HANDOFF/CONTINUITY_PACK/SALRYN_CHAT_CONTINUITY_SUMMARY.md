# Salryn Chat Continuity Summary

**Generated:** 2026-07-02  
**Repo:** `Kirch-Nairu/Salryn`  
**Local path used by Kirch/Codex/Cursor:** `C:\Users\kirch\Salryn`  
**Stable branch:** `KIRCH-SANDBOX`  
**Candidate branch:** `KIRCH-FREEHAND`

This document is the continuity handoff for a new Salryn maintainer chat, Freehand remote writer chat, or Codex local verification session. It exists because the prior maintainer chat became too long and began carrying too much implicit context. This file should be treated as the new session bootstrap record.

The new maintainer must not rely on memory alone. The new session must read this file, read `SALRYN_ACTOR_AND_WORKFLOW_CONTEXT.json`, read `SALRYN_WORKFLOW_ARCHITECTURE.pdf`, and then fetch GitHub remote truth for `KIRCH-SANDBOX` and `KIRCH-FREEHAND` before giving any repo advice.

---

## 1. Current Source Stamp

At the time this continuity pack was generated:

```text
KIRCH-SANDBOX  = 6e7444b93897b2414b9b203e378b464c17b3a0b2
KIRCH-FREEHAND = 6c8f67b7b6f8860604ede7ec5413f9de741743b8
```

Interpretation:

- `KIRCH-SANDBOX` is the verified stable branch.
- `KIRCH-SANDBOX` currently contains the LAN work promoted through **LAN-M8 React/WebView remote read-only shell**.
- `KIRCH-FREEHAND` currently contains an unpromoted **LAN-M9 through LAN-M13 combined candidate**.
- The LAN-M9 through LAN-M13 candidate was implemented accidentally in a task that was intended to be study-first.
- That candidate has already passed one local manual verification run by Kirch, including .NET build, tests, CoreSmoke, all listed infrastructure smokes, `remote-readonly-lan-usability`, `npm install`, and `npm run build`.
- Despite those passing checks, it is not yet stable. Codex has been asked to review, verify, repair if needed, rate the LAN series, and recommend GO or NO-GO.

Do not promote `KIRCH-FREEHAND` into `KIRCH-SANDBOX` until Codex review is complete and Kirch explicitly approves promotion.

---

## 2. Required Boot Protocol for Any New Maintainer Chat

Every new maintainer chat must start with this procedure before giving handoffs, review, promotion instructions, or code advice:

```text
1. Read 00-HANDOFF/CONTINUITY_PACK/SALRYN_CHAT_CONTINUITY_SUMMARY.md.
2. Read 00-HANDOFF/CONTINUITY_PACK/SALRYN_ACTOR_AND_WORKFLOW_CONTEXT.json.
3. Read 00-HANDOFF/CONTINUITY_PACK/SALRYN_WORKFLOW_ARCHITECTURE.pdf if available.
4. Fetch GitHub remote truth for KIRCH-SANDBOX and KIRCH-FREEHAND.
5. Compare KIRCH-SANDBOX...KIRCH-FREEHAND.
6. State the current source stamp:
   - Sandbox SHA
   - Freehand SHA
   - ahead/behind
   - last stable milestone
   - current candidate
   - GO/NO-GO status
7. Only then give a handoff, review, or next action.
```

This boot protocol exists to prevent context drift. If a new chat cannot fetch branch truth, it must clearly state that it is operating from stale context and ask Kirch for the latest branch stamp.

---

## 3. Role Map: Kirch, Maintainer, Freehand, Codex, Cursor

### 3.1 Kirch

Kirch is the repository owner/operator and final decision-maker. Kirch runs local PowerShell verification on `C:\Users\kirch\Salryn`, controls promotions, and decides whether a candidate becomes stable. Kirch often asks for concise but strict handoffs. Profanity in messages should be treated as intensity, not as a reason to soften the technical response.

### 3.2 Maintainer Chat

The maintainer chat is a planner, auditor, and handoff writer. It does not write code unless explicitly assigned. It does not claim local verification. It must protect Sandbox, detect branch drift, correct scope mistakes, and produce narrow, copy-paste-ready tasks for Freehand, Codex, Cursor, or specialist maintainers.

Default maintainer output should include:

```text
Source Stamp
Current State
Drift / Risk
Next Exact Action
Copy-paste task prompt if requested
```

### 3.3 Freehand Remote Writer

Freehand is the remote code writer. In current usage this may be a ChatGPT 5.5 Max/freehand GitHub session or similar remote writer.

Freehand rules:

- It may write to `KIRCH-FREEHAND` only.
- It must never touch `KIRCH-SANDBOX`.
- It must never claim local build/test/smoke verification.
- It must stop if branch heads drift from expected stamps.
- It must stop if GitHub connector edits are blocked and a complete safe candidate cannot be produced.
- It must output a source stamp, files changed, implementation summary, scope confirmation, and verification disclaimer.
- It must not promote to Sandbox.

### 3.4 Codex

Codex is the local verifier and repair agent. Codex operates in the local repo at `C:\Users\kirch\Salryn`. Codex can run build/test/smoke checks and can apply narrow fixes on `KIRCH-FREEHAND`. Codex should not promote Sandbox unless Kirch explicitly asks. Codex must not launch the WinForms GUI manually unless explicitly assigned.

Codex is currently awake and has been given the task to review the accidental LAN-M9 through LAN-M13 candidate, fix narrow issues if needed, rate the LAN series coding quality, and recommend GO/NO-GO for Sandbox promotion.

### 3.5 Cursor

Cursor is the local IDE/code assistant. Cursor has previously been used as a local code writer. In this workflow Cursor should be treated as capable of editing local files, but not as the branch promoter unless Kirch explicitly runs/pushes the changes. Cursor may max out or be unavailable; do not assume it is active. Cursor should follow the same branch and verification rules as any local writer.

---

## 4. Branch Workflow Doctrine

### 4.1 Branch meanings

```text
KIRCH-SANDBOX  = stable, verified baseline
KIRCH-FREEHAND = candidate branch for remote writer / local repair
```

`KIRCH-SANDBOX` is not a playground. It receives only clean, verified promotion commits. `KIRCH-FREEHAND` may contain unverified or candidate work.

### 4.2 Standard Freehand candidate flow

```text
1. Confirm Sandbox and Freehand are aligned.
2. Remote writer writes candidate to KIRCH-FREEHAND only.
3. Kirch/Codex pulls Freehand locally.
4. Local verification runs.
5. If failures occur, repair on Freehand only.
6. When all gates pass and review is acceptable, Kirch performs clean squash promotion to Sandbox.
7. Freehand is reset to Sandbox after promotion.
```

### 4.3 Clean promotion method

Sandbox promotions should use a clean squash commit authored by Kirch. This avoids importing noisy remote-writer commit history into stable branch.

Promotion pattern:

```powershell
git fetch origin KIRCH-SANDBOX KIRCH-FREEHAND --prune
git switch KIRCH-SANDBOX
git reset --hard origin/KIRCH-SANDBOX
git merge --squash origin/KIRCH-FREEHAND
git diff --cached --check
git diff --cached --stat
git commit -m "Promote <milestone> to Sandbox" `
  -m "<scope summary>" `
  -m "<boundary summary>" `
  -m "No certification or accreditation claimed."
# run full verification again
git push origin KIRCH-SANDBOX
```

After promotion:

```powershell
git switch KIRCH-FREEHAND
git reset --hard origin/KIRCH-SANDBOX
git push --force-with-lease origin KIRCH-FREEHAND
```

### 4.4 Drift handling

If `KIRCH-FREEHAND` unexpectedly changes after a reset, assume an active remote writer is still pushing. Stop all remote writer sessions, then force-with-lease reset Freehand to Sandbox again. This happened during the bad initial LAN-M8 attempt.

---

## 5. Current Architecture Doctrine

### 5.1 Frontend target correction

A major correction happened in this chat: new operator UX must be React/WebView, not native WinForms.

Current frontend architecture:

```text
src/Salryn.App.Web         = React + TypeScript + Vite + Tailwind + TanStack Query
src/Salryn.Api.Local       = localhost-only ASP.NET Core local API
src/Salryn.Desktop.WebView = native WebView2 host for React frontend
src/Salryn.App.WinForms    = legacy/native composition/runtime/admin support, not new operator UX
```

Hard rule:

```text
Do not create new operator UX under:
src/Salryn.App.WinForms/Features/RemoteClient
```

Existing LAN-M7 App.WinForms service/composition files may remain because they are runtime/composition support, not new operator UX.

### 5.2 LAN/store authority doctrine

Store Host remains authoritative for:

- database access
- official sequence allocation
- official journal writes
- backup authority
- terminal registry
- remote transport gate

Clients must not open shared SQLite. Clients must not allocate official sequences. Clients must not write official journal entries. Remote terminals must go through approved host/API boundaries and remain fail-closed.

### 5.3 Api.Local doctrine

`Salryn.Api.Local` is localhost-bound by default. It should stay bound to `127.0.0.1` unless a later explicitly approved controlled bind milestone changes that under strict policy. No `0.0.0.0`. No default LAN bind. No network discovery.

### 5.4 RMO boundary

RMO/official-output concerns exist, but the active LAN series is not allowed to spiral into RMO work unless explicitly assigned. Never claim BIR certification, accreditation, legal approval, or full compliance. Official output text-file work remains separate from normal receipt printing and separate from LAN read-only usability.

---

## 6. LAN Milestone Timeline and Decisions

### 6.1 Stable LAN chain through LAN-M6 before this chat segment

The project had already completed and promoted earlier LAN foundation work:

- LAN-M1: deployment role foundation
- LAN-M2/M3: host command boundary and same-PC loopback boundary
- LAN-M4: terminal registry and pairing preparation
- LAN-M5: controlled remote transport gate
- LAN-M6: pairing activation and remote client handshake

These were eventually promoted as stable before LAN-M7.

### 6.2 LAN-M7: Safe Remote Read-Only Client

LAN-M7 added the safe remote read-only client foundation.

Key intended behavior:

- paired remote terminal can handshake
- safe read-only commands can pass
- mutation categories remain blocked after handshake
- no remote checkout
- no remote admin
- no shared SQLite
- no client official journal writes
- no client official sequence allocation

Initial LAN-M7 remote candidate failed CoreSmoke because `RemoteReadOnlyClientService.cs` leaked `Salryn.Host.Local` into a non-composition App.WinForms file. That violated the composition boundary.

Repair 1 introduced:

- `IRemoteHostCommandTransport` in Core
- `ControlledRemoteHostCommandTransport` in Host.Local
- `RemoteReadOnlyClientService` depending on Core abstraction only
- Host.Local concrete wiring kept in composition root

After that repair, CoreSmoke failed again because the LAN-M6 guard reported that remote mutation categories were not blocked after handshake.

Repair 2 updated the guard to validate the actual LAN-M7 fail-closed mutation gate: safe reads allowed, mutation categories blocked. Runtime transport still rejected non-safe-read categories before dispatcher execution.

Local verification then passed:

- build
- tests
- CoreSmoke
- full infrastructure smoke ladder
- safe remote read-only client smoke

LAN-M7 was promoted to Sandbox as:

```text
ab817d3 Promote LAN-M7 safe remote read-only client to Sandbox
```

Then `KIRCH-FREEHAND` was reset to Sandbox.

### 6.3 LAN-M8: React/WebView Remote Read-Only Client Shell

The first LAN-M8 handoff was wrong. It targeted WinForms UI/presenter/form/control work. Kirch stopped the process and corrected the maintainer: frontend is React inside a Chromium/WebView shell.

Repo study confirmed:

- `src/Salryn.App.Web/package.json` uses React, Vite, TypeScript, Tailwind, TanStack Query.
- `src/Salryn.Api.Local/Program.cs` binds to `http://127.0.0.1:5299` and serves the built React app when available.
- `src/Salryn.Desktop.WebView` is a WebView2 host and does not reference business projects.
- React shell owns navigation/page rendering through `App.tsx`, `navigation.ts`, and `AppShell.tsx`.

Bad Freehand drift occurred multiple times: remote writer sessions kept pushing WinForms RemoteClient files after Freehand was reset. Kirch had to force-with-lease reset Freehand to Sandbox until branch compare showed 0/0 and no file drift.

Corrected LAN-M8 targeted React/WebView:

- `src/Salryn.App.Web/src/pages/RemoteReadOnlyClientPage.tsx`
- React navigation entry
- React types/api/hook files
- CoreSmoke and infrastructure smoke guards
- doc `LAN_M8_REACT_REMOTE_READ_ONLY_CLIENT_SHELL.md`

LAN-M8 local verification passed:

- .NET build
- dotnet test
- CoreSmoke
- all infrastructure smokes
- `remote-readonly-web-shell`
- `npm install`
- `npm run build`

LAN-M8 was promoted to Sandbox as:

```text
6e7444b Promote LAN-M8 React remote read-only shell to Sandbox
```

Then `KIRCH-FREEHAND` was reset to Sandbox. This is the current stable baseline.

### 6.4 LAN-M9 through LAN-M13: Accidental full implementation candidate

Kirch asked to batch the next LAN items but wanted the writer to study first:

- LAN-M9: Remote Read-Only API Bridge / Live Session Plumbing
- LAN-M10: Pairing + Session UX in React
- LAN-M11: Controlled Host LAN Enablement / Explicit Bind Policy
- LAN-M12: Remote Product Browse Polish
- LAN-M13: Remote Operator Audit Visibility

The maintainer handoff said "study first" but also contained implementation phases. The remote writer interpreted that as study first, then implement in the same run. This was a process-control mistake. Future study-only tasks must explicitly say: no production code, no tests, no smokes, only a study doc, then stop.

The accidental full candidate landed on `KIRCH-FREEHAND` as:

```text
6c8f67b LAN-M9 through LAN-M13 combined candidate
```

Candidate characteristics:

- added `LAN_M9_M13_REMOTE_READ_ONLY_STUDY.md`
- added `LAN_M9_M13_REMOTE_READ_ONLY_LAN_USABILITY.md`
- added `/api/remote-readonly/*` Api.Local endpoints
- added read-only API contracts and service
- updated React remote read-only client page, hooks, api, and types
- added bind policy/readiness display
- added product browse polish using existing safe product reads
- added audit visibility as deferred read-only state
- kept live remote transport dispatch from Api.Local deferred because LAN-M7 concrete implementation remains under App.WinForms runtime support
- kept pairing activation deferred
- kept real runtime LAN bind deferred
- added CoreSmoke and infrastructure smoke coverage including `remote-readonly-lan-usability`

Kirch ran local verification and it passed:

- .NET build passed
- dotnet test passed
- CoreSmoke passed
- all listed infrastructure smokes passed
- `remote-readonly-web-shell` passed
- `remote-readonly-lan-usability` passed
- `npm install` passed
- `npm run build` passed

Despite passing, this candidate is not promoted. Codex has been instructed to audit, verify, fix if needed, and rate it before Sandbox promotion.

---

## 7. Current Codex Assignment

Codex has been given a task titled:

```text
SALRYN LAN-M9 THROUGH LAN-M13 CANDIDATE REVIEW / FIX / RATING
```

Codex must:

1. Fetch and inspect branch truth.
2. Read the M9-M13 study and implementation docs.
3. Audit Api.Local endpoints, React page, hooks, types, guards, and smokes.
4. Verify that endpoints are read-only and require auth.
5. Verify Api.Local does not reference App.WinForms.
6. Verify React does not call Host.Local, SQLite, DB paths, arbitrary LAN IPs, or unsafe endpoints.
7. Verify no remote mutation, no LAN default bind, no QR, no discovery, no mobile/cloud.
8. Run full .NET verification and React build.
9. Fix narrow issues on `KIRCH-FREEHAND` if needed.
10. Rate the LAN series by category.
11. Return GO / GO AFTER FIXES / NO-GO.
12. Not promote Sandbox.

If Codex returns GO, Kirch can perform clean squash promotion to Sandbox. If Codex returns GO AFTER FIXES, fix first. If Codex returns NO-GO, reset or redesign.

---

## 8. Verification Ladder

The full verification ladder used repeatedly in this chat:

```powershell
git fetch origin KIRCH-SANDBOX KIRCH-FREEHAND --prune
git switch KIRCH-FREEHAND
git pull --ff-only origin KIRCH-FREEHAND
git status --short
git rev-parse HEAD
git rev-parse origin/KIRCH-SANDBOX
git rev-parse origin/KIRCH-FREEHAND
git diff --check
dotnet build .\Salryn.sln --no-restore
dotnet test .\Salryn.sln --no-build
dotnet run --no-build --project .\tools\Salryn.Tools.CoreSmoke\Salryn.Tools.CoreSmoke.csproj
dotnet run --no-build --project .\tools\Salryn.Tools.InfrastructureSmoke\Salryn.Tools.InfrastructureSmoke.csproj -- pos-phase-b-regression
dotnet run --no-build --project .\tools\Salryn.Tools.InfrastructureSmoke\Salryn.Tools.InfrastructureSmoke.csproj -- official-output-text-file
dotnet run --no-build --project .\tools\Salryn.Tools.InfrastructureSmoke\Salryn.Tools.InfrastructureSmoke.csproj -- pos-checkout-application-repository
dotnet run --no-build --project .\tools\Salryn.Tools.InfrastructureSmoke\Salryn.Tools.InfrastructureSmoke.csproj -- rmo-engineering-candidate
dotnet run --no-build --project .\tools\Salryn.Tools.InfrastructureSmoke\Salryn.Tools.InfrastructureSmoke.csproj -- host-command-loopback
dotnet run --no-build --project .\tools\Salryn.Tools.InfrastructureSmoke\Salryn.Tools.InfrastructureSmoke.csproj -- terminal-registry-pairing
dotnet run --no-build --project .\tools\Salryn.Tools.InfrastructureSmoke\Salryn.Tools.InfrastructureSmoke.csproj -- controlled-remote-transport-gate
dotnet run --no-build --project .\tools\Salryn.Tools.InfrastructureSmoke\Salryn.Tools.InfrastructureSmoke.csproj -- pairing-activation-handshake
dotnet run --no-build --project .\tools\Salryn.Tools.InfrastructureSmoke\Salryn.Tools.InfrastructureSmoke.csproj -- safe-remote-readonly-client
dotnet run --no-build --project .\tools\Salryn.Tools.InfrastructureSmoke\Salryn.Tools.InfrastructureSmoke.csproj -- remote-readonly-web-shell
dotnet run --no-build --project .\tools\Salryn.Tools.InfrastructureSmoke\Salryn.Tools.InfrastructureSmoke.csproj -- remote-readonly-lan-usability
```

React/WebView verification:

```powershell
cd .\src\Salryn.App.Web
npm install
npm run build
```

Do not treat a candidate as stable only because it builds. CoreSmoke and all relevant infrastructure smokes must pass. For React work, TypeScript/Vite build must also pass.

---

## 9. Hard Prohibitions

The following must remain prohibited unless Kirch explicitly opens a scoped milestone:

- remote checkout
- remote sales mutation
- remote inventory mutation
- remote product mutation
- remote user/admin mutation
- remote backup/restore
- client-side official journal writes
- client-side official sequence allocation
- shared SQLite over LAN
- exposing SQLite paths to clients
- `0.0.0.0` bind
- default LAN bind
- network discovery
- QR pairing
- mobile/cloud endpoints
- BIR certification claim
- full RMO compliance claim
- PDF/Crystal/ESC-POS/printer work unless assigned
- launching Salryn.App.WinForms manually during smoke verification unless explicitly assigned

---

## 10. Study-Only Task Template

This template exists because the M9-M13 task accidentally implemented after study.

```text
STUDY-ONLY TASK.

Do not edit production code.
Do not add tests.
Do not add smokes.
Do not implement.
Do not push feature code.

Only create or update:
00-HANDOFF/<study-doc>.md

Then stop and report:
- repo branch source stamp
- repo shape
- safe plan
- risks
- files that would be touched
- exact recommendation
- explicit deferred items

No implementation until Kirch approves the study.
```

Use this exact wording when Kirch asks for study first.

---

## 11. Maintainer Quality Lessons From This Chat

1. Do not assume the frontend target. Study the repo. The correct target is React/WebView.
2. Do not write WinForms UX handoffs unless Kirch explicitly asks for native WinForms work.
3. If remote writer keeps pushing after reset, stop all remote sessions before repeating force reset.
4. "Study first" is ambiguous. Use "study-only, then stop" when implementation is not approved yet.
5. Build success is not enough. Smoke gates and architecture review matter.
6. Do not treat RMO smoke pass as certification. It is only an engineering candidate gate.
7. Keep official output and LAN work separated unless a task explicitly joins them.
8. Freehand writes candidates. Codex verifies/repairs. Kirch promotes. Maintainer plans and audits.
9. Sandbox is sacred. Promotion should be clean, squash, verified, and explicit.
10. The new maintainer chat must always fetch branch truth first.

---

## 12. Next Expected Action

The next expected action is not another Freehand handoff. The next expected action is Codex review of the accidental M9-M13 candidate.

Expected decision path:

```text
Codex reviews candidate -> Codex fixes narrow issues if needed -> Codex rates LAN series -> Codex recommends GO/NO-GO -> Kirch decides whether to promote -> if GO, Kirch performs clean squash promotion -> reset Freehand to Sandbox.
```

Until Codex returns its report:

```text
Do not promote KIRCH-FREEHAND.
Do not start LAN-M14.
Do not start checkout.
Do not start RMO repairs unless explicitly assigned.
```
