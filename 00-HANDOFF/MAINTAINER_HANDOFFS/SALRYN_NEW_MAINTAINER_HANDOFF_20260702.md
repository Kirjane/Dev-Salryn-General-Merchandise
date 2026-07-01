# Salryn New Maintainer Handoff - Current State

**Date:** 2026-07-02  
**Audience:** new maintainer chat  
**Purpose:** current operational state only. General doctrine lives in the continuity pack.

---

## 1. Read This First

This handoff contains current state. The general reusable rules are in:

```text
00-HANDOFF/CONTINUITY_PACK/SALRYN_CHAT_CONTINUITY_SUMMARY.md
00-HANDOFF/CONTINUITY_PACK/SALRYN_ACTOR_AND_WORKFLOW_CONTEXT.json
00-HANDOFF/CONTINUITY_PACK/SALRYN_WORKFLOW_ARCHITECTURE.pdf
```

Those files have been revised to be general-purpose. They should not carry current SHAs or active candidate decisions. Current context belongs here.

---

## 2. Required First Action for the New Maintainer

Before responding to Kirch, do this:

```text
1. Read the general continuity pack.
2. Read this current handoff.
3. Fetch GitHub remote truth for KIRCH-SANDBOX and KIRCH-FREEHAND.
4. Compare KIRCH-SANDBOX...KIRCH-FREEHAND.
5. State the source stamp.
6. Only then give next action.
```

Do not rely only on this file. Branch truth can change while Freehand or Codex is working.

---

## 3. Current Branch State When This Handoff Was Written

```text
Repo: Kirch-Nairu/Salryn
Local path: C:\Users\kirch\Salryn
Stable branch: KIRCH-SANDBOX
Candidate branch: KIRCH-FREEHAND

KIRCH-SANDBOX  = 6e7444b93897b2414b9b203e378b464c17b3a0b2
KIRCH-FREEHAND = 6c8f67b7b6f8860604ede7ec5413f9de741743b8 before Freehand cleanup
```

Important: Freehand is currently working on a post-Codex cleanup task. The `KIRCH-FREEHAND` SHA may change after this handoff. Always fetch before speaking.

---

## 4. Stable Baseline

`KIRCH-SANDBOX` is stable through:

```text
LAN-M8 - React/WebView remote read-only client shell
```

Stable Sandbox commit:

```text
6e7444b93897b2414b9b203e378b464c17b3a0b2
```

Meaning of stable baseline:

- LAN-M1 through LAN-M8 are accepted stable.
- React/WebView is the correct operator UX path.
- `src/Salryn.App.Web` is the frontend target.
- `src/Salryn.Api.Local` is the localhost API target.
- `src/Salryn.Desktop.WebView` is the native WebView host.
- Do not add new operator UX under `src/Salryn.App.WinForms/Features/RemoteClient`.

---

## 5. Current Candidate Background

A combined LAN-M9 through LAN-M13 task was intended to be study-first, but the handoff wording was ambiguous. The remote writer studied and implemented in the same run.

The accidental candidate on `KIRCH-FREEHAND` added:

```text
LAN-M9  Remote Read-Only API Bridge / Live Session Plumbing
LAN-M10 Pairing + Session UX in React
LAN-M11 Controlled Host LAN Enablement / Explicit Bind Policy
LAN-M12 Remote Product Browse Polish
LAN-M13 Remote Operator Audit Visibility
```

It did not implement the unsafe/runtime-heavy parts. It kept several parts deferred.

Key files in the candidate:

```text
00-HANDOFF/LAN_M9_M13_REMOTE_READ_ONLY_STUDY.md
00-HANDOFF/LAN_M9_M13_REMOTE_READ_ONLY_LAN_USABILITY.md
src/Salryn.Api.Local/Contracts/RemoteReadOnlyApiContracts.cs
src/Salryn.Api.Local/Program.cs
src/Salryn.Api.Local/RemoteReadOnlyApiEndpoints.cs
src/Salryn.Api.Local/Services/RemoteReadOnlyApiService.cs
src/Salryn.App.Web/src/api/remoteReadOnlyClient.ts
src/Salryn.App.Web/src/hooks/useRemoteReadOnlyClient.ts
src/Salryn.App.Web/src/pages/RemoteReadOnlyClientPage.tsx
src/Salryn.App.Web/src/types/remoteReadOnlyClient.ts
tests/Salryn.Tests/LanM9M13RemoteReadOnlyLanUsabilityChecks.cs
tools/Salryn.Tools.InfrastructureSmoke/RemoteReadOnlyLanUsabilitySmokeChecks.cs
```

---

## 6. Codex Review Result

Codex reviewed the accidental LAN-M9 through LAN-M13 candidate.

Codex reported:

```text
Build: passed
Tests: passed
CoreSmoke: passed
All listed infrastructure smokes: passed
remote-readonly-web-shell: passed
remote-readonly-lan-usability: passed
npm install: passed
npm run build: passed
```

Codex found the candidate generally safe:

- Api.Local remains bound to `http://127.0.0.1:5299`.
- `/api/remote-readonly/*` endpoints are GET-only.
- Endpoints call `GetRequiredSession`.
- React calls relative localhost API paths only.
- No direct Host.Local, SQLite, DB path, arbitrary LAN IP, QR, discovery, or mobile/cloud route found.
- No RMO/official-output impact found.
- Prior LAN-M5/M6/M7/M8 guards still pass.

Codex rating summary:

```text
LAN-M1 to LAN-M8 stable baseline: 8/10
LAN-M9 to LAN-M13 candidate: 8/10
Overall LAN architecture: 8/10
Test/smoke quality: 7/10
Security/fail-closed posture: 8/10
Frontend/backend separation: 8/10
Maintainability: 7/10
Readiness for real LAN runtime work: 7/10
```

Codex gave: `GO for Sandbox promotion`.

Kirch challenged the promotion decision because Codex still listed known issues. The maintainer corrected the rule: known cheap issues should be cleaned before promotion if Kirch wants a stricter stable branch.

---

## 7. Current Freehand Task In Progress

Freehand has been given a narrow post-Codex cleanup task.

Purpose:

```text
Do not promote yet.
Clean cheap/non-invasive known issues first.
Codex verifies after Freehand patch.
```

Freehand task goals:

1. Fix mojibake-style `Â·` separator in React product rows.
2. Strengthen static/source guard coverage around remote-readonly endpoints.
3. Add HTTP-level unauthenticated endpoint tests only if existing infrastructure supports it cleanly.
4. If no clean API integration harness exists, explicitly defer HTTP endpoint tests and strengthen static/session guards.
5. Update the LAN-M9-M13 doc with a short post-Codex cleanup note.

Freehand must not implement:

- live Api.Local remote transport dispatch
- React/WebView pairing activation
- runtime LAN host bind
- network discovery
- QR pairing
- real audit plumbing unless a safe existing read endpoint is confirmed
- checkout/admin/sales/inventory/product/backup mutation
- RMO behavior
- official output behavior

Expected next step after Freehand reports:

```text
Codex verifies the updated Freehand candidate.
Then maintainer classifies result.
If clean, Kirch may do clean squash promotion.
```

---

## 8. Continuity Pack Revision Context

A branch was created for documentation/bootstrap work:

```text
KIRCH-CONTINUITY-PACK-20260702
```

Initial continuity pack was too current-state-specific. Kirch requested revision so the MD, JSON, and PDF are general-purpose and reusable.

Corrected design:

```text
General doctrine lives in continuity pack.
Current branch/candidate state lives in this handoff.
```

The continuity pack branch should remain separate from `KIRCH-FREEHAND` unless Kirch explicitly asks to merge or promote documentation.

Do not confuse:

```text
KIRCH-FREEHAND = active LAN-M9-M13 code candidate and cleanup work
KIRCH-CONTINUITY-PACK-20260702 = documentation/bootstrap pack
KIRCH-SANDBOX = stable baseline
```

---

## 9. Promotion Rule Correction

The corrected promotion rule:

```text
Must-fix problem = block promotion.
Deferred risk = promote only if Kirch accepts the risk.
Cosmetic issue = promote or fix first depending on discipline level.
Cheap known issue = usually fix before promotion.
Architecture concern = fix or explicitly defer with named follow-up.
```

Codex may say GO, but Kirch can still decide to patch known issues before promotion. That is what happened here.

Current decision:

```text
Do not promote LAN-M9-M13 yet.
Wait for Freehand cleanup.
Then let Codex verify.
Then decide promotion.
```

---

## 10. New Maintainer Default Response Shape

When the new maintainer starts, it should respond like this:

```text
# Source Stamp
- Repo:
- KIRCH-SANDBOX:
- KIRCH-FREEHAND:
- ahead/behind:
- continuity branch, if relevant:
- current active task:

# Current State

# Risk / Drift

# Next Exact Action
```

Do not start a new LAN batch. Do not promote. Do not ask Freehand for another task until the current cleanup report is received.

---

## 11. Verification Ladder For The Next Codex Pass

After Freehand finishes cleanup, Codex should run the usual full ladder:

```powershell
git fetch origin KIRCH-SANDBOX KIRCH-FREEHAND --prune
git switch KIRCH-FREEHAND
git pull --ff-only origin KIRCH-FREEHAND
git status --short
git rev-parse HEAD
git rev-parse origin/KIRCH-SANDBOX
git rev-parse origin/KIRCH-FREEHAND
git rev-list --left-right --count origin/KIRCH-SANDBOX...origin/KIRCH-FREEHAND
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

cd .\src\Salryn.App.Web
npm install
npm run build
```

---

## 12. Hard Boundaries Still Active

Do not enable or ask for:

- remote cashier checkout
- remote admin execution
- sales mutation
- inventory mutation
- product mutation
- backup mutation
- official journal writes from clients
- official sequence allocation from clients
- shared SQLite
- SQLite path exposure
- `0.0.0.0` bind
- default LAN bind
- QR pairing
- network discovery
- mobile/cloud
- RMO/certification/accreditation claim

---

## 13. Immediate Next Action

Wait for Freehand's post-Codex cleanup report.

When it arrives:

1. Fetch/compare `KIRCH-SANDBOX...KIRCH-FREEHAND`.
2. Check what Freehand changed.
3. Give Codex a verification-only task.
4. If Codex passes, give Kirch clean squash promotion command.
5. After promotion, reset Freehand to the new Sandbox baseline.

Do not start LAN-M14 before this is resolved.
