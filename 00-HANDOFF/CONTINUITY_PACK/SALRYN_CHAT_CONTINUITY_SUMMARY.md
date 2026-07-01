# Salryn General Continuity Guide

This file is intentionally general-purpose.

Current branch SHAs, active candidates, and temporary task state must live in a separate dated maintainer handoff, not in this continuity guide.

Use the continuity pack as reusable operating doctrine:

1. Read the general continuity guide.
2. Read the actor/workflow JSON.
3. Read the workflow architecture PDF.
4. Read the latest current maintainer handoff.
5. Fetch remote branch truth.
6. Compare stable branch against candidate branch.
7. State the source stamp before giving advice.

Core rule: repo truth beats chat memory.

Role summary:

- Owner/operator: final decision-maker and promotion authority.
- Maintainer chat: plans, audits, detects drift, and writes handoffs.
- Remote writer: writes scoped candidate-branch code only and never claims local verification.
- Local verifier: runs build, tests, smokes, and narrow repairs.
- Local IDE assistant: edits local files under the same branch and scope rules.

Promotion rule:

- Must-fix issues block promotion.
- Cheap known issues should usually be fixed before promotion.
- Cosmetic issues are owner decision.
- Future-scope gaps must be named as deferred.
- Architecture concerns must be fixed or explicitly deferred with a follow-up.

Study-only rule:

Study-only means no production code, no tests, no smokes, no implementation, and no feature commit. Only the study document may be created or updated. Then stop and wait for explicit approval.

Architecture rule:

Every handoff must state the UI target, API boundary, host/runtime boundary, storage owner, mutation authority, compliance boundary, and forbidden paths.

Verification rule:

Every candidate needs branch comparison, clean worktree, diff check, project build, tests, relevant smokes, and frontend build when applicable.

Reporting rule:

Maintainer reports should include source stamp, current state, drift/risk, decision, and next exact action.

This document is not the current project state. Read the latest maintainer handoff for that.
