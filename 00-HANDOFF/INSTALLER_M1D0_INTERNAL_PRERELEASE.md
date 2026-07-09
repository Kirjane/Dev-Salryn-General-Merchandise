# INSTALLER-M1D0 — Internal GitHub Pre-release Workflow

**Date:** 2026-07-09  
**Branch:** `KIRCH-INSTALLER-M1`  
**Source commit at doc stamp:** `2181d94a` (docs-only follow-up may land after this file)  
**Mode:** Documentation + local MSI rebuild only. **No GitHub Release is created by this task.**

---

## 1. Purpose

Use **GitHub Releases** as a convenient **internal MSI download shelf** for Installer M1C3 real-machine testing.

| This is | This is not |
|---------|-------------|
| Internal pre-release artifact | Production release |
| Download convenience for testers | Sandbox promotion |
| Unsigned MSI test package | Customer-ready product |
| Input to M1C3 manual install tests | Auto-update / licensing / cloud |

Do **not** treat this release as stable or production-ready.

---

## 2. Release metadata

| Field | Value |
|-------|--------|
| Tag | `salryn-installer-m1c2-test.1` |
| Target branch | `KIRCH-INSTALLER-M1` |
| Target commit | `2181d94a` (or current `KIRCH-INSTALLER-M1` HEAD when uploading if only docs advanced) |
| Title | **Salryn Installer M1C2 Test Build** |
| Type | **Pre-release** (draft preferred in UI before publish) |
| Production-ready | **No** |

---

## 3. Assets (local only — do not commit to git)

Built on the repo machine under `artifacts/` (gitignored):

| Asset | Path |
|-------|------|
| MSI | `artifacts\installer\msi\Salryn-0.5.0-x64.msi` |
| SHA-256 text | `artifacts\installer\msi\Salryn-0.5.0-x64.msi.sha256.txt` |

### Rebuild before upload

```powershell
cd "C:\Users\kirch\Salryn"
.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0
```

### M1D0 rebuild record (this machine, final gate rebuild)

| Item | Value |
|------|--------|
| File size | 23 805 952 bytes (~22.7 MB) |
| SHA-256 | `E52CBC140F247DACF59A934DA2C6916A2E00399941813BDA95E405FC281810D4` |
| Signed | **Unsigned** |
| SHA file matches MSI | **Yes** (verified after rebuild) |

**Always recompute SHA after any rebuild** before pasting into the release body. Prior rebuilds in the same session produce different hashes (publish timestamps / web stamp).

---

## 4. Release notes template

Use `00-HANDOFF/INSTALLER_M1D0_RELEASE_NOTES.md` as the release body, or paste:

> **Internal installer test build only. Not production/customer-ready.**

Also state explicitly:

- Unsigned MSI
- Fresh install test **not yet completed**
- Upgrade test **not yet completed**
- ProgramData preservation actual test **not yet completed**
- Use only for **Installer M1C3** real-machine testing
- No auto-update, no licensing, no Vercel/cloud

---

## 5. Manual UI steps (preferred)

1. Open the repo on GitHub: `https://github.com/Kirch-Nairu/Salryn`
2. **Releases** → **Draft a new release** (or Create a new release)
3. **Choose a tag:** create `salryn-installer-m1c2-test.1` on publish
4. **Target:** `KIRCH-INSTALLER-M1` (not `main` / not Sandbox)
5. **Release title:** `Salryn Installer M1C2 Test Build`
6. **Description:** paste notes from `INSTALLER_M1D0_RELEASE_NOTES.md`
7. Check **Set as a pre-release**
8. Prefer **Save draft** first, then publish when ready; or publish immediately as pre-release
9. **Attach binaries:**
   - `Salryn-0.5.0-x64.msi`
   - `Salryn-0.5.0-x64.msi.sha256.txt`
10. Confirm assets appear; do **not** commit MSI into git

---

## 6. Optional `gh` CLI (do not run without Kirch approval)

If GitHub CLI is installed and authenticated:

```powershell
cd "C:\Users\kirch\Salryn"

# Rebuild first so assets and SHA match
.\tools\installer\Build-SalrynMsi.ps1 -Version 0.5.0

gh release create salryn-installer-m1c2-test.1 `
  artifacts\installer\msi\Salryn-0.5.0-x64.msi `
  artifacts\installer\msi\Salryn-0.5.0-x64.msi.sha256.txt `
  --target KIRCH-INSTALLER-M1 `
  --title "Salryn Installer M1C2 Test Build" `
  --notes-file 00-HANDOFF\INSTALLER_M1D0_RELEASE_NOTES.md `
  --prerelease
```

**M1D0 does not execute this command.** Kirch must run it (or use the UI) explicitly.

---

## 7. Next manual test (after release exists)

1. On a **clean / sacrificial Windows machine** (not production), open the pre-release page.
2. Download `Salryn-0.5.0-x64.msi` and verify SHA-256 against the `.sha256.txt` asset.
3. Run **INSTALLER-M1C3** real-machine tests:
   - Fresh install
   - Start Menu → Salryn Launcher
   - Loopback host + browser
   - Uninstall ProgramData preservation (marker file)
   - Optional upgrade 0.5.0 → 0.5.1
4. Report actual results; do not claim pass without running on the machine.

---

## 8. Explicit non-goals

- Do not touch `KIRCH-SANDBOX`
- Do not promote
- Do not mark release as Latest / stable production
- Do not start licensing / cloud / auto-update
- Do not commit MSI binaries into the repository
- Do not write customer-facing marketing release notes
