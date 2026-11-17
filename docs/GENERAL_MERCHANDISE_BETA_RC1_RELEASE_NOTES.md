# Salryn General Merchandise Beta RC1 — draft release notes

Status: **engineering candidate; not authorized for public distribution**.

## Product identity

Salryn General Merchandise is a flavor of the Salryn Kernel for offline-ready retail operations. This candidate introduces the approved General Merchandise identity across the application shell, desktop executable metadata and icon, Windows installer presentation, web favicon/PWA assets, and public documentation portal.

## Compatibility

- The Windows executable assembly name is unchanged.
- The stable Inno Setup AppId is unchanged, preserving upgrade recognition.
- Publisher, database identity, data directories, and license identity are unchanged.
- Existing accepted sales, inventory, procurement, receivables, reporting, PDF, backup, authentication, and authorization behavior is preserved.

## Installer authorization plan

1. Obtain independent exact-SHA source approval for the Draft integration PR.
2. Resolve Issue #91 independent Windows installer security acceptance.
3. Obtain explicit Engineer installer-build authorization for the approved SHA.
4. Build through the existing source-bound installer pipeline as `Salryn-General-Merchandise-BetaRC1-Setup.exe`.
5. Verify staged provenance, embedded product/icon metadata, stable AppId, clean-install and upgrade database/license retention, and installed-runtime acceptance in a disposable Windows laboratory.
6. Obtain authorized trusted Authenticode signing and RFC 3161 timestamping; publish SHA-256 and signed provenance.
7. Publish to the public portal only after explicit release authorization.

No installer build, signing, upload, or release is part of this branding change.
