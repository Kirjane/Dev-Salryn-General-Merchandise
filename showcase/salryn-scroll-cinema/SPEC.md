<!-- Standalone experiment — canonical issue: https://github.com/Kirjane/Dev-Salryn-General-Merchandise/issues/6 -->
<!-- Frozen source main: dc5a6dcf713da7d4e9d0f47b47a685027eae45b9 -->

# KIRJANE / SALRYN CINEMA — Standalone Scroll Film R2

**MISSION:** `SALRYN-STANDALONE-SCROLL-CINEMA-R2`  
**STATUS:** `PLAN_ISSUED / ISOLATED_BRANCH_CREATED / IMPLEMENTATION_QA_PENDING / NO_MERGE`  
**TECHNICAL & CREATIVE AUTHORITY:** Kirch  
**TARGET:** `Kirjane/Dev-Salryn-General-Merchandise`  
**ISOLATED BRANCH:** `experiment/salryn-scroll-cinema-standalone-r2`  
**FROZEN SOURCE HEAD:** `dc5a6dcf713da7d4e9d0f47b47a685027eae45b9` (repository `main`, 2026-08-22 commit)  
**PREDECESSOR:** https://github.com/Kirch-Nairu/kirjane-site/issues/12  
**BOUNDARY:** Standalone static frontend experiment. Absolutely no changes to production application behavior, local API, business rules, licensing, receipts, financial persistence, installer, deployment, or `main`.

## 0. Executive decision: a product documentary, not a duplicate POS

Build a standalone, responsive, screen-accurate **scroll-controlled product film** that depicts the real Salryn General Merchandise Windows/web UI performing one coherent business day. The visitor supplies only **scroll direction/progress**, not pretend interaction with POS buttons. Cursor action, text typing, shift opening, checkout, receipt, stock updates, reports, audit, and the closing inquiry CTA are *scripted visual states*.

This is **not** a backend-connected demo, a transaction simulator, a full accounting app, or the corporate website. It is an independent static application eventually suitable for a standalone preview and optional later embed, but integration into Kirjane Website is a different approval. User may supply screenshots later; source-faithful DOM states, generated solely from sanitized fictional data, can be used initially.

### Corrections to R1 after directly reading the actual source

1. **Source is API-coupled.** `App.tsx` checks /api/bootstrap, /api/license, /api/session; `CheckoutPage.tsx` calls /api/shift, /api/checkout, product/receipt APIs; `InventoryPage.tsx` sends stock mutations; `AuditPage.tsx` reads/export logs; `AppShell.tsx` fetches branding/pairing status. We MUST NOT just import real page components into a public standalone project. We can reuse **source-faithful markup, visual components and CSS** only after severing ALL imports and active handlers from production API/session/hardware. Build tests must prove zero production networking.
2. **Source is dated.** Frozen `main` SHA from 2026-08-22 represents an actual visible UI, not necessarily Salryn's newest privately developed modules in Nov 2026. Screens/status from other versions must carry exact version/commit evidence, not be silently blended.
3. **Predictability is positional, not visitor-speed time.** "The film takes 3 minutes" cannot be guaranteed under arbitrary wheel/touch scrolling; a user can skip beats instantly. Give a deterministic *virtual director timeline* and an optional assisted playback clock, no forced wheel hijack.
4. **Maximal graphics stack is not a goal.** One authoritative scroll/timeline state. GSAP + ScrollTrigger are the core; Lenis is conditional; React Bits is selective; React Three Fiber/shaders are only for short nonessential transitions. No WebGL behind the legible Salryn interface if it hurts clarity/performance. Licensing of every third-party repo/assets must be checked before use.
5. **Rendering truth matters more than cinematic claims.** Use real UI artboards/screenshots/source-derived components, consistent synthetic store numbers, no fabrication of a deployed feature, no "full accounting"/BIR/payroll claims without version-specific acceptance.

## 1. Source audit (direct inspection, repository `main`)

**Verified paths:** `src/Salryn.App.Web/package.json`; `src/Salryn.App.Web/src/App.tsx`; `src/Salryn.App.Web/src/navigation.ts`; `src/Salryn.App.Web/src/components/{AppShell,RoleAwareAppShell}.tsx`; `src/Salryn.App.Web/src/pages/{Checkout,Dashboard,Products,Inventory,SalesHistory,OwnerReports,Audit}Page.tsx`; `src/Salryn.App.Web/src/api/{checkout,http}.ts`; `src/Salryn.App.Web/src/index.css`; `WEB_FRONTEND_FOUNDATION.md`.

**Current source stack:** React 19 / Vite 6 / TypeScript 5.8 / Tailwind 3.4 / TanStack Query 5 / lucide-react. No GSAP or Lenis presently declared in that application's package.json. Native business logic remains in C#/.NET and SQLite through the local API, not in React.

**Actual navigational UI terminology** from source: POS Checkout; Sales & Receipts; Dashboard; Reports; Product Catalog; Stock Movements; Users; Audit; Store Settings; License; Backup & Restore; Terminal Management. Advanced/internals are not general marketing demo claims. Shell uses 60px dark navy header, collapsible navy sidebar, white/gray operator workspace, blue primary state. Core styles in source CSS use `#0f1a2a`, `#162438`, `#2563eb`, `#f6f7f9`, standard Segoe/system UI and a restrained gray/blue POS aesthetic.

**Verified UI capabilities inferred from visible code, not promised commercial release:** Checkout has host shift opening/closing, product scan/search, fast add, cart, tender and receipt; product catalog has management and stock entry; inventory lists low stock/movements and supports reasoned stock changes; sale history includes receipt detail/reprint and authorized void; owner report includes top product, cashier/category summaries; audit includes filtering and export. These require **version-specific actual screenshot review** before final claims.

**Current source document boundaries:** `01-FEATURE-LOCK/FEATURE_LOCK.md` and `00-HANDOFF/FINAL_SCOPE_DECISIONS.md` exclude full accounting, payroll, full tax/BIR-certified official outputs, automatic cloud branch sync, and multiple unsupported peripherals for the retail beta. **Never convert estimated inventory value or cash/shift reports into a claim of full accounting.**

## 2. Film treatment: source-led editorial sequence

**Story:** a single fictional store day in a General Merchandise store. Same date/store/cashier/product/barcode/receipt/counts across every shot. Overlay is not an article; one claim or question per composition, with adequate hold and a clear cause → action → persisted result. Film production makes an actual operation *visually comprehensible*. Scrub backwards reverses the depiction.

| Act | Narrative | Authentic/Sanitized source-UI proof | Beat types |
|---|---|---|---|
| 00 | **"Manage your business with ease?"** | Editorial intro; no fake Salryn screens | typography, minimal procedural background |
| 01 | **"Sales? Inventory? Purchasing? Cash? Reports? Audit?"** | Fast fragments/real module screenshots | questions timed as discrete visual beats |
| 02 | **"We’ve got all that covered." → "Meet Salryn."** | Salryn identity + genuine dark shell framing | logo resolve → app-scale camera entry |
| 03 | **"One workspace."** | Dashboard/sidebar, store name, signed-in role | source-identical UI navigation |
| 04 | **"Every sale starts with accountability."** | Checkout shift gate/open shift | cursor → opening cash → shift confirmed |
| 05 | **"From scan to sale."** | POS checkout, product search/cart, quantity, tender, confirmation | scan → add → recalc → review → complete |
| 06 | **"The transaction is preserved."** | completion, receipt snapshot/preview, Sales & Receipts | receipt number and history continuity |
| 07 | **"And stock moves with it."** | Inventory low stock, movement ledger | before/after stock and sale-linked stock movement |
| 08 | **"Stay ahead of the shelf."** | Product Catalog + stock-in / adjustment with reason | add product → restock → adjustment → ledger |
| 09 | **"Close with the numbers."** | Shift close + actual Owner Reports UI | expected/count cash/variance, daily overview |
| 10 | **"Know what happened."** | Audits, user permissions, backup UI if photographed | audit event + authorized access + local continuity |
| 11 | **"See what Salryn can fit."** | Retain verified General Merchandise product; conditional Flavors only with evidence | modular capability montage, no invented accounting |
| 12 | **"Interested?"** | Product identity + real UI montage; actual contact target | "Book a demo. Make Salryn yours." |

Extended **purchasing/supplier/receiving/settlement** act and Cafe Yza Flavors are an opt-in director's cut only after source provenance matches the relevant version. The initial mandatory General Merchandise film remains correct without them.

**Default cut:** ~35–55 micro-beats across 13 acts, grouped by 8–12 meaningful chapters for navigation; no fixed wall-clock claim for scroll. A separate *assisted play* cut may target an editorial running time after copy/screenshot edit.

### Coherent fictional dataset (illustration, not asserted live record)

- Store: `Northline General Merchandise`, cashier: `Alex Cruz`, date: `2026-11-21` (fictional).
- SKU `NGM-1024`, product: `Notebook A5`, stock 30 → sell 2 → stock 28.
- Unit price ₱85.00, line total ₱170.00; received ₱200.00; change ₱30.00.
- Example receiving +5 → 33; manual adjustment −1 with reason `Damaged stock` → 32. The accounting records must match `30-2+5-1=32`.
- Shift opening cash ₱500.00; sale cash ₱170.00; absent other movements expected cash ₱670.00; counted cash ₱670.00; variance ₱0.00.
- Audit trace references a fictional receipt number and documents action source. All values stored as exact integer cents and integer milliquantities to avoid floating-point mismatch.
- **Data is invented expressly for a fictional showcase, NOT real customer/production data.**

## 3. Math-first authoritative cinematic director

### 3.1 Coordinate domains (three distinct clocks)

1. `scrollY` in CSS pixels: physical browser position.
2. `p ∈ [0,1]`: normalized *semantic film progress* from ScrollTrigger's actual scene bounds.
3. `τ ∈ [0,T]`: virtual director time in authored seconds, derived from progress—not Date.now or real user time.

**Equations:**

```text
p = clamp((scrollY - scrollStartPx) / (scrollEndPx - scrollStartPx), 0, 1)
T = Σ(duration_i)  [authored virtual seconds]
τ = p · T

beat_i = unique i such that start_i ≤ τ < end_i
u_i = clamp((τ - start_i) / duration_i, 0, 1)
```

Use half-open beat intervals (final beat inclusive) for exact boundary determinism. Never drive the canonical film from successive mutable `setTimeout` or accumulated frame delta. **Pure function:** `render(τ, viewportPreset, assetManifest) → full visual state`. A jump, reverse, reload, or fast scroll yields the same result without replaying preceding steps.

### 3.2 Authoring-time allocation and reading legibility

Define a manifest `Beat` with `duration` (virtual seconds, design weights) and portions `approach/act/settle/hold`. Suggested starting weights *subject to visual approval*:

- approach 0.25, action 0.20, result 0.20, hold 0.35, sum = 1.
- baseline readability clock `t_read ≥ max(1.1s, words / 3.0 words·s⁻¹)` for **assisted playback**; does *not* compel the visitor to scroll at that speed.
- scrolling distance is separately allocated by intended scroll ergonomics. `D_i = clamp(k·duration_i·viewportHeight, min_i·viewportHeight, max_i·viewportHeight)`; tune `k` with pilot recordings. A pure `p→τ` function over the whole film is insufficient when chapter scroll ranges intentionally differ; prefer piecewise `scrollSegment_i→beat_i` mapping so the act boundary is invariant across dynamic mobile/desktop section lengths.
- Hold means a **spatial plateau** on scrub: a range of scroll positions that produces the same legible result. It is NOT a timer-based pause.
- After all assets load/font settle or viewport changes, `ScrollTrigger.refresh()`; preserve current semantic chapter + local progress rather than letting scene progress drift.

### 3.3 C2 smoothstep and cursor path geometry

For a transition parameter `u∈[0,1]` use quintic smootherstep:

```text
S₅(u) = 6u⁵ − 15u⁴ + 10u³
S₅(0)=0, S₅(1)=1,
S₅'(0)=S₅'(1)=S₅''(0)=S₅''(1)=0.
```

This ensures zero velocity/acceleration at holds. For the fake cursor, define cubic Bézier control points in normalized *source artboard* coordinates:

```text
B(u) = (1-u)³ P₀ + 3(1-u)²u P₁ + 3(1-u)u² P₂ + u³ P₃.
```

For aesthetically constant cursor travel speed, precompute arc-length LUT `L(u)=∫₀ᵘ ||B'(v)||dv`, use monotone binary search and interpolate the inverse `L⁻¹`. Position is `C(t)=B(L⁻¹(S₅(t)·L(1)))`. All controls are derived from the source UI artboard's normalized coordinates and are mapped to responsive crop/scale using the **same** screen transform. No independently animated CSS cursor that diverges from the screenshot.

Clicks are a keyed 2–3 beat sequence: approach → click pulse → source-still transition. Never portray a click as a real transaction.

### 3.4 Camera framing / zoom / focus math

Track meaningful focus rectangles normalized relative to a reference UI artboard of width `W`, height `H`. Given target focus rect center `(cx,cy)` and UI viewport `(vw,vh)`, solve aspect-preserving scale:

```text
z_fit = min(vw/W, vh/H)
z_focus = min(maxZoom, max(vw/(focusW+2padX), vh/(focusH+2padY)))
z(u) = exp((1-S₅(u))·ln z0 + S₅(u)·ln z1)
```

**Guard:** `z_focus` must also respect maximum crop and source pixel density; if important action text would be cut, choose a smaller zoom. Frame translation centers on the focus rect while clamped to visible safe bounds. On mobile use authored per-shot portrait crops/reflows, not illegibly shrink a full Windows screen. Camera and fake cursor must share one world-to-screen transformation matrix.

### 3.5 Deterministic UI state transitions, holds and reverse

Manifest references `before`, `during`, `after` views of an operation. Static state is chosen from **completed event thresholds**, not side effects. Dissolves use `S₅(u)` on a defined interval. Number counters animate visually from exact integer-cents source to target without changing the underlying case ledger. All prior/next values must be reproducible from initial case data.

**Invariant:** For every progress `p`, direct seek → render, forward seek → reverse seek, and hard page refresh produce equivalent visual state at the same viewport/asset readiness, within rendering tolerance.

### 3.6 Timeline stability and velocity

A single `requestAnimationFrame` may render decorative material, but the canonical state MUST be derived from `τ`, not integrated `dt`. No competing nested wheel handlers. Lenis (if enabled) drives ScrollTrigger's update; never also update independently with another scroll RAF. Pinning follows native scroll or ScrollTrigger, respecting keyboard/touch. `prefers-reduced-motion` shows an ordered static documentary with no rapid camera/cursor motion.

Do not add "physics" just to look advanced. If spring/critical damping is used for *nonsemantic decoration*, define `x''+2ζω₀x'+ω₀²(x-target)=0` with `ζ≈1`; it must not alter semantic timing, checkout totals, camera focus correctness, or reversible keyframes. All physical constants are subject to visual QA.

## 4. Standalone implementation architecture

**Create all new code only under `showcase/salryn-scroll-cinema/` on the isolated branch.** Keep `src/Salryn.App.Web`, `src/Salryn.Api.Local`, business logic, migrations, installers, CI release code and `main` byte-for-byte untouched.

```text
showcase/salryn-scroll-cinema/
  README.md
  package.json / package-lock.json / tsconfig.json / vite.config.ts
  index.html
  src/
    main.tsx
    App.tsx
    design/SourceTokens.css
    director/{model,progress,schedule,camera,bezier,cursor,assertions}.ts
    scenes/{manifest,copy,caseData,claims}.ts
    components/{CinemaViewport,SalrynScreen,CursorStage,CaptionRail,ChapterNav,DemoCTA}.tsx
    screens/{Shell,ShiftGate,POSCheckout,Receipt,Inventory,ProductCatalog,Reports,Audit}.tsx
    assets/{manifest,source-receipts}.json
    styles/{cinema,accessibility,mobile}.css
  tests/{director.spec,reverse.spec,ledger.spec,network-isolation.spec}.ts
  e2e/{desktop-mobile-scroll,a11y-contrast,reduced-motion,cta}.spec.ts
  docs/{SOURCE_AUDIT,STORYBOARD,MATH_SPEC,SHOT_LEDGER,CLAIM_MATRIX,QA_EVIDENCE}.md
```

**Source extraction policy:**
- Freeze exact source SHA; record file/provenance for each adapted visual component.
- Extract *presentational* shell, UI tokens, navigation labels, and screen layouts into a standalone read-only component library. Delete backend hooks, TanStack Query, write handlers, licensing/session imports and network calls. Do not stub actual prod fetch with a fake network just to render; pass typed `SceneState` props.
- Screenshot mode can overlay *sanitized approved source screenshots* for close visual fidelity. DOM mode can use source-adapted presentation components for crisp text and responsive closeups. Choose mode shot-by-shot and document fidelity differences. UI interactions remain visually directed only by director.
- Keep real Salryn shell/nav/terminology, not generic neon glass dashboard replacement. Cinematic effects live *outside* source UI, not on top of critical data.
- Use only locally bundled fictional data. Block network calls in build/tests (`fetch`, WebSocket, EventSource, beacon; no `/api` proxy or runtime API base). Anchor hashes, external fonts, and third-party scripts audited before any public export.
- No production licensing bypass/clone; showcase never initializes a live host shell or accesses authentication.
- Standalone export must build to static assets with a separate base path and no backend requirements; no inherited `src/Salryn.App.Web/vite.config.ts` proxy.

## 5. Tech decision matrix — practical, not "use everything"

| Technology | Decision | Rationale |
|---|---|---|
| React + TypeScript + Vite | **Required** | Source-adjacent, independent static build; typed manifest, pure tests |
| GSAP + ScrollTrigger | **Required for cinematic chronology** | One authoritative pinned scene progress and timelines |
| Lenis | **Conditional; disable on mobile/reduced-motion by default** | Smoother desktop feel if browser profiling shows no lag/pin drift; ScrollTrigger integration tested |
| React Bits | **Selective at editorial intro/finale** | Only approved effects with license/provenance; not for POS text or data |
| React Three Fiber + Three.js | **Optional isolated hero/closing scene** | Must lazy-load, release WebGL context, provide still fallback |
| ShaderGradient | **Blocked until explicit compatible version/license/a11y/perf audit** | No unverified licensing or duplicative GPU visual stack |
| Liquid Glass JS / Liquid Logo | **Optional visual studies, not both as defaults** | Only when supported by approved repo/license and visually distinct purpose |
| CSS/SVG/Canvas2D | **Default film rendering** | Source-faithful, accessible, cheap keyframe transforms |
| TanStack Query / Salryn API client | **Forbidden in runtime** | Film is not a production system |

Pin exact dependency versions after npm lockfile creation, record source URLs and licenses. Render truth must prevail over shaders.

## 6. Two-layer narrative architecture

**Layer A (semantic):** ordinary HTML document explains Salryn features, anchors, forms, captions, accessibility. All core messaging present without JS.  
**Layer B (cinematic):** synchronized pinned editor frame, camera/cursor overlay, motion FX. JS enhances Layer A; never sole access to essential feature claims.

- Intro/declaration → modules → Salryn reveal → shift → sale → receipt → inventory → stock changes → reports → audit → CTA.
- Persistent chapter progress UI with chapter names and skip-to-next/skip-to-CTA controls; must work on keyboard.
- Desktop: pinned UI artboard + editorial copy rail + caption safe zone.
- Mobile: portrait frame composition or selected zoomed crops; readable product fields and totals.
- No click-driven fake POS. CTA is the only commercial click path.
- Source-valid claims always visible or accessible with a plain text story variant.
- No silent fake booking service; end CTA links to a verified contact/demo inquiry endpoint (or clearly marked contact placeholder until integration).

## 7. Asset, fidelity, legal and feature proof ledger

Capture only from an authorized test build with demo/fake records. For each shot record: `shot_id`, `src_sha/version`, `source_path/screenshot`, `artboard`, `focus_rect`, `before/after`, `cursor_path`, `transition_type`, `copy`, `feature_status`, `checksum`, `approved_by`. Never include real store financials, client IDs/phones, addresses, license keys, account identifiers, production URLs or private logs.

`feature_status`: `PROVEN_SOURCE`, `PROVEN_CAPTURE`, `CONDITIONAL`, `OMIT`. No `CONDITIONAL` capability is marketed as available. Product truth independently reviewed before publishing.

**Fidelity QA:** For each canonical screen, compare source and presentation at reference desktop size, check layout hierarchy, labels, element placement and typography. Require line legibility and accessible overlays at 320/390/768/1024/1440/1920 widths; screenshot pixel diffs may be used as diagnostic evidence but should exclude antialiasing/render variations and redacted fictional contents.

## 8. Acceptance and performance gates (targets to measure, not claims)

- **Determinism:** `render(p)` independent of seek history; reverse/same-progress equivalence; exact boundary selection on half-open intervals.
- **Timing:** author time/weight and spatial scroll ranges validated by manual director review; holds remain readable at ordinary wheel and touch speeds; rapid scroll skips cleanly instead of showing stale state.
- **Ledger:** deterministic integer-cents and milliquantities; example stock `30→28→33→32`, cash `₱500+₱170=₱670`; every figure cross-consistent.
- **Network isolation:** zero outgoing `/api`, WebSocket, license/activation/host requests; no fetched private content, no active payment/storage side effects.
- **Resilience:** reload mid-film, hash chapter seek, resize/rotate, BFCache, rapid forward/reverse, hidden tab, missing image, delayed font, offline file fallback, reduced motion.
- **UI:** reference screenshots on Chromium + Firefox + WebKit and actual mobile touch review; all CTA routes valid; no accidental clicks beneath cinematic frame.
- **Accessibility:** WCAG 2.2 AA target, skip-link, true document headings, legible captions, focus-visible, semantic non-cinematic alternative.
- **Performance (qualification targets):** Chrome desktop aim 60fps/p95 ≤16.7ms frame budget after asset readiness; budget mobile for 30fps/p95 ≤33ms rather than claiming 60fps; avoid long main-thread tasks >50ms in primary sequence; treat image decode/prefetch as separately measured. Define route initial JS/media budgets after first baseline build, optimize with responsive WebP/AVIF and per-act lazy preloads. GPU effects must degrade gracefully and not prevent text/API-free rendering.
- **Governance:** no changes outside `showcase/salryn-scroll-cinema/`, except deliberate branch-local spec/QA docs. No installer, database, native host, release workflow, prod environment or `main` touched. No merge/deployment without Kirch approval.

**Testing:** pure unit tests on progress, easing derivatives, arc-length inverse, focus matrices, atomic state selection, exact financial case data, reverse invariance; browser tests for geometry, screenshot fidelity, scrolling both ways, reduced motion and CTA. Independent reviewer must inspect exact candidate SHA and documented artifacts.

## 9. Milestones and review gates

- **M00 — Architecture proof:** snapshot source SHA and title/claim matrix, isolate branch, record this spec, pass no-write boundary review.
- **M01 — Director engine:** typed manifests and math-only pure functions + unit tests; no source UI.
- **M02 — Source-faithful viewport:** static Salryn shell/checkout frame extracted as pure presentational components, 0 network requests.
- **M03 — First vertical slice:** sequence **Open Shift → Scan → Cart → Tender → Complete Sale → Receipt**, forward/reverse deterministic, source-accurate.
- **M04 — Inventory extension:** traced sale movement → add/adjust stock, coherent fictional quantities/ledger.
- **M05 — Reporting/Audit:** shift close, financial visibility, source-valid reports/permissions/audit.
- **M06 — Editorial + transition work:** intro questions, final claim, reveal, camera, real CTA, optional select visual effects.
- **M07 — Mobile/reduced-motion performance:** full browser matrix; accessibility and budgets.
- **M08 — Independent review:** exact SHA, build, visual capture, source-fidelity/feature-claim verification and license review.
- **M09 — Owner creative signoff:** standalone preview only with approval; separate explicit PR/merge/release decision if intended.

### Nonnegotiable sequence

Do not skip M01 purity/geometry math tests to jump to visually impressive but untestable effects. Do not copy working checkout handlers or share Salryn private API code to a public deployment. Do not manufacture accounting capabilities. Do not merge this experiment into production Salryn. Finishing a source file or issue is **not evidence** of rendering/performance qualification.

## 10. Immediate implementation acceptance checklist

- [x] Actual Salryn source inspected: dependencies, shell, route map, affected pages, network boundaries.
- [x] Frozen repository commit established from GitHub.
- [x] Isolated branch created from `main` commit, without production edits.
- [x] Review-driven architecture corrections and mathematical director spec issued.
- [ ] Branch-local full engineering specification committed and verified.
- [ ] Standalone app implementation started/committed.
- [ ] Reversible director pure/unit tests pass.
- [ ] Authentic source-faithful UI states verified.
- [ ] Functional standalone build passes with no backend.
- [ ] Complete 13-act film and fallback approved.
- [ ] Cross-browser/mobile/reduced-motion measurements recorded.
- [ ] Independent exact-SHA review and owner signoff.

**Issue is the authoritative standalone scope.** Any future website issue must link to this without replacing it. **Status until evidence exists: `SPEC_ISSUED / EXPERIMENT_BRANCH / NOT_RELEASE_READY`.**


### QA refinement / narrow branch-only CI exception

The isolated experiment may have **one dedicated GitHub Actions qualification workflow** at `.github/workflows/salryn-cinema-standalone.yml`, in this branch only. It is restricted to this branch and the showcase subtree, uses read-only repository permissions, runs standalone npm tests, a no-production-network static scanner, and the static build, and uploads an artifact **without deployment**. This is the only permitted change outside the `showcase/salryn-scroll-cinema/` subtree, besides the already frozen production code.
