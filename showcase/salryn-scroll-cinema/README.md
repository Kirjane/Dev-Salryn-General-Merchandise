# Salryn Scroll Cinema — isolated R2 vertical slice

Standalone experiment for [Issue #6](https://github.com/Kirjane/Dev-Salryn-General-Merchandise/issues/6).

**This is not the Salryn POS and does not connect to its APIs or license service.** It is a fictional, source-inspired scroll walkthrough. The shell and product terminology refer to source commit \`dc5a6dcf713da7d4e9d0f47b47a685027eae45b9\`; exact screenshot/pixel fidelity, real UI captures, full chapter production, GSAP/Lenis/React Bits/3D enhancements, CI/browser testing, and product marketing approval remain outstanding.

## Run

\`\`\`sh
npm ci
npm test
npm run build
npm run dev
\`\`\`

Open the local Vite URL (\`127.0.0.1:5175\`). Build output is \`dist/\` and requires no backend.

## Non-negotiable boundaries

- No fetch, WebSocket, license, printer, store database, \`/api\` proxy, app session, or transaction operations.
- Source-inspired demonstrative screens are *not* verified screenshots of a release-ready app. Every datum is fictional.
- Code is isolated to \`showcase/salryn-scroll-cinema\`; no changes to \`src/Salryn.App.Web\`, host, installer or release.
- This is an **M01–M02 technical vertical slice**, not completed 13-act production quality or approval to deploy.

See [SPEC.md](./SPEC.md) for mathematics, full storyboard, version/claims, quality gates and release boundaries.
