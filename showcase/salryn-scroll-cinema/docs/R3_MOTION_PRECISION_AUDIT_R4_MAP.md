# SALRYN SCROLL CINEMA — R3 MOTION PRECISION AUDIT / R4 CORRECTION MAP

**Mission:** SALRYN-CINEMA-MOTION-PRECISION-R4  
**Audit-only report:** 2026-11-21. No runtime implementation is authorized by this document alone.  
**Audited exact R3 runtime SHA:** \`7b2a25d7ff92f93252416064a9baedc4e9cd8324\`  
**Source:** \`Kirjane/Dev-Salryn-General-Merchandise\`, isolated branch \`experiment/salryn-scroll-cinema-standalone-r2\`.  
**Draft PR:** #7; Issue #6. **NO MERGE / NO DEPLOY.**  
**Reference UI:** React/Vite source at \`dc5a6dcf713da7d4e9d0f47b47a685027eae45b9\` (not guaranteed current retail production build).  
**Evidence:** GitHub Actions run #44899655396: 12/12 mathematical tests, 10/10 headless Chromium captures, TS/Vite and no-API scan PASS. Artifact ID 14705136852. Those tests do NOT establish cursor hit accuracy, visual smoothness over time, frame pacing, screen provenance, or physical-device GPU quality. Visual screenshots reviewed: desktop receipt and 390/320px phone receipt (from that run).

## A. Current R3 pipeline — exact source mapping

\`\`\`
Native user scroll
  -> App.tsx#cinema .film-scroll (height = ACTS.length * 98svh)
  -> App.tsx useEffect scroll / resize / pageshow -> requestAnimationFrame
  -> progress = clamp01(-filmRect.top / (filmRect.height - innerHeight))
  -> math.mjs locateBeat(progress, ACTS.map(weight))
     -> index + local + eased
  -> manifest.js ACTS[index] (screen, title/body, arbitrary from/to percentages)
       + cursorBetween(from,to,local) -> arc-length Bezier point
       + storyFocus(screen,cursor,width) -> focus with 42% cursor weight desktop / 15% phone
       + cameraForViewport(width,height,focus,1.02+eased*(0.055/0.12))
       + beatClickPulse(local) -> click ring near EVERY beat's local 0.47–0.69
       + revealAt(text,local) -> partial barcode/opening/tender text for specific screens
       + transitionMix(local) -> incoming screen dissolve in last 17% of beat
  -> React re-renders camera transforms, SalrynWindow, WorkspaceScreen and captions
  -> CSS fullscreen overlays/gradients, responsive framing and fixed 920×555 artboard
\`\`\`

**Relevant exact files:**  
- \`src/App.tsx\` line ~98 SalrynWindow cursor wrapper, ~113–154 scroll/director, ~156–200 fullscreen scene rendering, ~29–95 source-inspired UI screens.  
- \`src/director/math.mjs\` smootherstep, locateBeat, Bezier, arc-length lookup and fictionalLedger.  
- \`src/director/camera.mjs\` SCREEN_SUBJECTS, storyFocus, cameraForViewport, transitionMix, beatClickPulse, revealAt.  
- \`src/scenes/manifest.js\` 23 untyped declarative shot objects.  
- \`src/cinema-fullscreen.css\` overlay contrast, 920×555 scene, responsive crop and reduced-motion rules.  
- \`src/styles.css\` original 13 KB minified base styles (some selectors retained but no longer used).  
- \`scripts/capture_preview.py\` ten stills at local=0.62 only; no video, end-to-end interaction or reverse-seek assertions.  
- \`src/director/{math,camera}.test.mjs\` pure math checks, but no semantic action targets.

## B. Confirmed issues, evidence, root causes, repairs and gates

| ID | Priority | Problem / actual impact | Exact code cause | Corrective requirement | Proof gate |
|---|---|---|---|---|---|
| MP-01 | **P0** | Cursor click-ring appears over meaningless screen space, e.g., receipt cursor near its text rather than a real actionable button | \`manifest.js\` \`from/to\` pairs arbitrary percentages; \`App.tsx\` places cursor by \`left/top\` percentages of 920×555 artboard; \`beatClickPulse\` fires every beat | Replace coordinates with measured \`targetId\`, \`targetRect\`, calibrated hotspot; explicit \`MOVE/TYPE/CLICK/FOCUS/HOLD/NO_CURSOR\` action. No click for passive receipt, summary, identity, audit read-only unless genuinely selecting an item | Cursor tip lies within approved target rect at the authored click phase; passive shots have no click ring; screenshot + trace |
| MP-02 | **P0** | Camera zoom snaps at every beat boundary despite C2 easing inside each beat | \`App.tsx\` uses \`1.02 + current.eased*(mobile ? 0.12 : 0.055)\`. At each new beat \`current.eased\` resets from 1 to 0; desktop multiplier snaps ~1.075→1.02, phone ~1.14→1.02 | Pre-author \`enter/inspect/exit\` camera keyframes per shot, connect \`out(i)\` to \`in(i+1)\`; global seekable timeline interpolates camera transform through overlap and only uses intentional cuts explicitly labeled as cuts | Sample camera at boundary ±epsilon; screen-space transform delta below agreed tolerance (ideally 0) on seamless cuts; continuous-scroll film reviewed |
| MP-03 | **P0** | UI consequence, click, typing, and title are not causally locked | \`beatClickPulse\` fixed .47–.69 for ALL shots; \`revealAt\` has separate arbitrary .15/.19/.26 phases; \`WorkspaceScreen\` pre-renders totals/change on scene type and \`shot\` title changes instantly | Make each operation an event in the manifest: \`focus→type→click→commit→hold\`; UI state derived from crossed event thresholds; no calculated change until tender valid; receipt/success only after completed action | Scene-level negative tests for no premature state changes and positive tests for exact payment/stock values |
| MP-04 | **P0** | Cursor and camera can jump between shots, including when scrolling backward | \`cursorBetween\` uses each shot's independent \`from\`/\`to\`; next shot's start isn't constrained to prior end; camera \`storyFocus\` and zoom are recomputed per beat | Model global cursor path endpoints, continuity, optional fade/teleport on explicit cuts; define one \`renderAt(globalProgress,viewport)\` with deterministic screen, camera, pointer, copy and payload | Compare direct seek vs forward/reverse vs reload at same progress; continuity checks at every one of 22 joins |
| MP-05 | **P1** | Crossfade masks only screenshots; text/camera/state not a single cinematic transition | \`transitionMix\` begins last 17%; current/next SalrynWindow opacity blended, title switches at next beat boundary, camera has separate focus/zoom, no overall transition schema; opening 'none' never crossfades into app | Author transition packets including outgoing/incoming UI, camera, cursor, lighting, captions and readability hold; preserve one semantic action per beat | Before/boundary/after screenshots plus forward/backwards video for each scene type |
| MP-06 | **P1** | Mobile closeup can show clipped cursor and UI under narration | \`cameraForViewport\` always COVER scales 920×555 artboard and positions approximate percentages; \`storyFocus\` mixes 15% cursor into subject, while text occupies top screen; visual 320/390px receipt captures show cut-off pointer ring at left and faint underlying UI heading | Define per-shot normalized \`focusRect\`, mobile safe text region and pointer-visibility policy; keep important receipt totals and action area in lower visible frame; prefer intentional reposition or hide pointer to offscreen halo | 320/390px screenshots of all 23 scenes at 0/.25/.5/.75/.99 with caption/safe-zone/target-in-frame assertions |
| MP-07 | **P1** | Full sequence consumes about 21.5 viewport heights of actual scrolling; visitors can lose their place | \`#cinema\` length \`23*98svh\` before sticky subtraction; weights influence beat proportions but not semantic scroll distance; no per-chapter jumps, scrubber, or skip-to-CTA until last scene | Author independently controlled scrollUnits/hold widths per action; add accessible chapter navigation, clear skip-film/skip-to-CTA, optional narrated playback; avoid forced wheel intercept | Human review at mouse wheel, trackpad, PageDown and touch; preserve deep link and back/forward |
| MP-08 | **P1** | Reduced motion isn't meaningfully reduced | CSS hides click ring/orbit, but JS still moves camera and cursor as scroll progresses, composites transitions, and renders pinned >20-screen film | Detect prefers-reduced-motion in JS; render stable documentary chapter stills and no animated pointer/camera, regular native document flow; preserve all content and CTA | OS reduced-motion Playwright + actual keyboard scroll, no sticky trap |
| MP-09 | **P1** | React renders source-inspired DOM every animation update, increasingly expensive with complex art | \`scroll\` schedules RAF which calls React \`setProgress\`; all \`App\`, SalrynWindow and large WorkspaceScreen render per progress update; two complete windows during blend; arc-length table recomputed for each frame in \`cursorAtArcFraction\` | Precompile director geometry/LUTs once, separate infrequently changing semantic scene state from GPU/compositor-only transforms; use one render clock and avoid duplicate complex app layers where possible | Chrome performance p50/p95/p99 frame times on 60/30fps-class target, no long tasks/sustained memory growth and actual mobile review |
| MP-10 | **P1** | Screenshots can pass despite incorrect actions, smoothness and UI | \`capture_preview.py\` captures ten frames at \`local=.62\` and asserts stage size, overflow, existence of heading and absence of errors/API calls, not cursor accuracy or transitions. .62 is within the generic click pulse on every scene | Add instrumentation and tests for per-action targets, reverse, boundaries, scroll-velocity changes, semantic state, overlay contrast, full phone matrix, real film recording | Explicit negative/positive functional test matrix, video and screenshot evidence |
| MP-11 | **P2** | Product-film trace labels and references are inconsistent | Receipt references include \`NGM-FICTIONAL-0001\`, while inventory/audit rows use \`NGM-0001\`; records repeated as inline strings | One synthetic store scenario file with id references; derive all UI state from same typed, integer-based ledger | Single receipt ID and consistent totals/stock/cash in every frame, unit tests |
| MP-12 | **P2** | Motion technologies not fully integrated, CSS maintenance cost increasing | GSAP/ScrollTrigger, Lenis, React Bits and R3F are NOT declared in standalone \`package.json\` currently. \`styles.css\` is a ~13 KB minified line plus overlay CSS. Many manifest objects and \`WorkspaceScreen\` branches are hand-authored | Do NOT blindly import all repos. Introduce GSAP/ScrollTrigger as one optional declarative director after core state schema works; factor styles and scene components, keep visual asset/license registry | Motion/asset proof by actual import, live result, performance measurements and license records |
| MP-13 | **P2** | Simulated UI still not exact to real Salryn | Hand-built \`WorkspaceScreen\` React replicas, not captured Salryn UI or source-extracted presentational components | Owner-supplied sanitized source screens or reviewed source-only presentational adaptation must be the visual authority; provenance SHA, target rects and layout variants versioned together | Before/after source UI fidelity checks with matched viewports and nonfabricated claims |

### Evidence boundary

R3 test success means ten sampled frames rendered with no reported browser exceptions, no local /api requests, no horizontal overflow and full-cover app art. It **does not** mean a click landed on the intended Salryn action, video transitions were smooth, or the filmed UI reflects a verified product release. Artifacts from run #44899655396 can be re-used for comparison but must not be renamed as R4 evidence.

## C. Authoritative semantic shot/action map (23 beats)

Targets in the table are **intended selectors/artboard regions to author**. They are NOT present as validated \`data-cinema-target\` IDs in R3. Implementation must instrument source-faithful UI or calibrate sanitized screenshots.

| Index | Current ID | Target UI / action meaning | Proposed pointer mode | State / transition checkpoint |
|---|---|---|---|---|
| 00 | opening | Kirjane/Salryn visual identity | HIDDEN | Intro still → first real UI reveal |
| 01 | q-pos | POS Checkout navigation | FOCUS/HOVER only | Present sales capability |
| 02 | q-stock | Stock Movements navigation | FOCUS/HOVER only | Present stock capability |
| 03 | q-finance | Reports navigation | FOCUS/HOVER only | Present financial visibility, not full accounting |
| 04 | q-audit | Audit navigation | FOCUS/HOVER only | Present traceability |
| 05 | promise | One coherent source-inspired Salryn interface | HIDDEN | Promise “We've got the work covered” without simulated button press |
| 06 | overview | Dashboard summary and modules | FOCUS/HOVER | Identify main operational workspace |
| 07 | shift-gate | Opening cash field, then Open Shift control | MOVE → TYPE → CLICK | Shift still locked before commit |
| 08 | shift-open | Shift-open success status | HIDDEN/HOLD | Shift becomes open after previous validated click |
| 09 | scan | Barcode/search field | MOVE → FOCUS → TYPE | Complete SKU before product resolves |
| 10 | cart | Cart product row + quantity | HOVER / ADJUST | Two units, ₱170.00 subtotal |
| 11 | tender | Cash received field | MOVE → FOCUS → TYPE | ₱200.00 tender, ₱30.00 change only after completion |
| 12 | review | Confirm Checkout button | MOVE → CLICK | Confirmation → state commit |
| 13 | complete | Saved-sale status | HIDDEN/HOLD | Completed sale, receipt created in fictional film only |
| 14 | receipt | Actual receipt body + amount | HIDDEN/FOCUS | Hold printed detail, never click random receipt text |
| 15 | history | Matching sales history row | FOCUS/HOVER | Same receipt ID and amount |
| 16 | stock | Sale-linked inventory movement | FOCUS/HOVER | 30 − 2 = 28 |
| 17 | receiving | Stock-in entry + ledger row | MOVE → TYPE → CLICK (if screenshot represents controls) | 28 + 5 = 33 |
| 18 | adjustment | Quantity and reason, confirm | MOVE → TYPE → CLICK (if controls exist) | 33 − 1 = 32 |
| 19 | shift-close | Expected/count cash and variance | FOCUS/HOLD; only CLICK if close-shift UI is present | ₱500 opening + ₱170 cash sale = ₱670; variance 0 |
| 20 | audit | Sale-completion audit record | FOCUS/HOVER | Same receipt/event reference, correct operator |
| 21 | offline | Local data/backup capability | HIDDEN/FOCUS | Qualified informational story; no fake backup execution |
| 22 | end | **Actual** final CTA \`#demo-inquiry\` | HIDDEN | “Interested? Make Salryn yours.” |

### Why generic cursor-from/to pairs fail

R3 values like \`receipt: from:[18,18],to:[52,52]\` describe a path through **window percentages**; they do not identify a real button, field, receipt amount, or clickable target. A one-size-fits-all \`beatClickPulse(local)\` therefore adds “click” affordances to passive documentation scenes. R4 needs semantic actions first and geometry second.

## D. R4 deterministic architecture proposal

\`\`\`ts
type ActionKind = "NO_CURSOR" | "MOVE" | "FOCUS" | "TYPE" | "CLICK" |
                  "HOVER" | "STATE_COMMIT" | "HOLD";
type ScreenRect = { x:number; y:number; width:number; height:number };
type MeasuredTarget = { id:string; rect:ScreenRect; hotspot?:[number,number];
                        provenance:"DOM_MEASURED"|"IMAGE_CALIBRATED" };
type Key = { at:number; kind:ActionKind; target?:string; payload?:unknown };
type Shot = { id:string; screen:string; copy:{title:string;body:string};
              actions:Key[]; targets:MeasuredTarget[];
              camera:{enter:ScreenRect; focus:ScreenRect; exit:ScreenRect};
              scrollUnits:number; breakpointProfile?:string;
              cut?:"CONTINUOUS"|"INTENTIONAL_CUT" };
type FilmState = { shotIndex:number; local:number; camera:Mat3;
                   cursor:{x:number;y:number;visible:boolean;pressed:boolean};
                   visibleScreen:string; uiState:Readonly<Record<string,unknown>>;
                   title:string; caption:string };
function renderAt(progress:number, viewport:Viewport, film:Shot[]):FilmState;
\`\`\`

The canonical \`renderAt\` should be a **pure function**, making any scroll jump/reverse/reload reproducible without wall-clock frame integration. A scene must have distinct "before", "action", "committed", and "hold" phases; the UI source state is an event-derivative of the initial fictional ledger, not hand-coded scene labels.

### Pointer geometry

Given measured target rect in the 920×555 artboard, pick an interior action point \`q\`. With camera transform \`M\` and cursor hotspot offset \`h\`, the screen pointer tip must be

\`tip_screen = M · q = cursor_drawn_screen + M · h\`.

Measure from \`.salryn-window\` DOM bounding boxes for source-derived screens; for actual screenshots use image-pixel calibration including crop/letterbox transforms. Keep hotspot consistent between desktop and phone. Click only when the target is both in the visible viewport and the action type is CLICK.

### Continuity constraints

A continuous join between shot \`i\` and \`i+1\` needs:

\`camera_i(1) = camera_(i+1)(0)\`,
\`cursor_i(1) = cursor_(i+1)(0)\` (when shown),
and the UI event state must preserve committed values. C2 easing *inside* shots does not make their separate endpoints meet. Intentional cuts may break visual continuity but must be authored and visually covered by a proper cut/fade.

At every join use \`transitionT = smootherstep(clamp01((local-cutStart)/(cutEnd-cutStart)))\` and drive camera, screen layers, caption and pointer from that **same** transition packet. Do not crossfade screens while resetting zoom independently.

### Pacing

Current scroll range: \`23*98svh - 100svh = 2154svh\` ≈ **21.5 viewport heights** at constant viewport. The normalized weights determine the allocation of that distance per beat, not actual seconds. Do not claim fixed real playback time for a scroll-controlled film. Define per-action authored **spatial holds**, a fast-scroll policy, chapter navigation and a reduced-motion fallback; evaluate on wheel, trackpad and touch rather than tuning purely from screenshots.

## E. Implementation order — bounded, independently testable

**R4-M0 / Freeze baseline:** exact current SHA, 23-shot manifest, 10 browser screenshot artifacts; add screenshot phase/viewport metadata, and label all existing visual coordinates UNCALIBRATED. No code edits in this audit.

**R4-M1 / Semantic target schema (P0):** define every shot's action kind, target ID/rect, UI state inputs, cue/commit/hold thresholds, source provenance; no fake clicks for holds; 23/23 action contracts.

**R4-M2 / Pure global director (P0):** compile all shot geometry/timing into a shared seekable \`renderAt(p, viewport)\`; prove C0 continuity or authored cut across 22 joins, bounded zoom and pointer hit constraints, random seek/reverse/reload equivalence. Do NOT build another independent animation clock.

**R4-M3 / Causal screen updates (P0):** shift→cart→tender→receipt→stock→report→audit derives from one typed synthetic ledger and committed events. Assert no change before click, invalid partial tender cannot show valid change, no preemptive receipt. Fix fictional receipt-ID divergence.

**R4-M4 / Responsive art direction (P1):** per-shot focus rectangles and safe areas for 320/390/768/1440; reliable visible pointer or intentionally hidden pointer, no UI text leakage behind headline, readable amount and receipt. Reduced-motion documentary as a distinct presentation.

**R4-M5 / Compositor and performance (P1):** decouple high-frequency transform writes from full React tree render where possible; memoize compiled Bezier arc-length LUT; keep one scroll owner and avoid duplicate windows except within short transitions. Import GSAP/ScrollTrigger ONLY when one source of truth is established; Lenis/React Bits/Three require measurable value and license/source evidence.

**R4-M6 / Visual QA & owner gate (P1):** 23 × phase 0/.25/.5/.75/.99 in at least desktop+phone (plus random seeks and boundary ε), continuous forward/reverse captures, no API calls, no x-overflow, viewport coverage, pointer target-hit assert, caption occlusion tests, valid CTA, CPU/heap and p95 frame-time on measured hardware. Independent exact-SHA review and owner visual acceptance. No merge/deploy.

### Minimum required tests to add

1. **Pointer hit registry:** each authored CLICK target is present, visible and tip inside target rectangle at action phase.
2. **No phantom click:** passive shots never render active pulse.
3. **Camera and pointer joins:** evaluate positions, scale, velocity before and after all 22 boundaries; intentional cuts must be explicitly marked.
4. **UI causality:** early/late progress yields correct before/after persisted states; no premature cash change or receipt.
5. **Seek equivalence:** direct from empty -> p, forward -> p, reverse -> p, refresh -> p produce same FilmState and screenshot (within anti-alias tolerance).
6. **Responsive safe zones:** every principal target remains visible outside overlay occlusion across breakpoints.
7. **Reduced motion:** stable, readable stage stills without active cursor/camera motion and without a 21.5-screen sticky trap.
8. **Performance:** record JS/paint costs and actual frame intervals; don't infer smoothness from still PNGs.
9. **Production boundary:** static scan plus browser network interception must continue to prove no active /api/license/auth/sale writes.

## F. Final disposition

**R3 is a successful fullscreen prototype, not a precision-calibrated cinematic director.** Existing CI is green but tests are too shallow for cursor action accuracy or continuous motion. Formal R4 implementation should first address MP-01..MP-04, with semantic action/cursor coordinates and globally continuous camera math, before adding shader/CGI spectacle.

**REVIEW ONLY / CORRECTION_MAP_READY / NO R4 IMPLEMENTATION IN THIS DOCUMENT / NO MERGE / NO DEPLOY.**
