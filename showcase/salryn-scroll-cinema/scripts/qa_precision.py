"""R4 cinematic precision browser gate.

Zero guessed coordinates: checks synthetic cursor against actual rendered
[data-cinema-target] element bounds at the authored click phase. Also verifies
passive beats have no phantom pointer, and unusual/tall viewports have no
horizontal overflow or blank stage. No real Salryn backend is connected.
"""
from __future__ import annotations
import json
from pathlib import Path
from urllib.request import urlopen
from playwright.sync_api import sync_playwright

BASE = "http://127.0.0.1:5175/"
OUT = Path(__file__).resolve().parents[1] / "artifacts" / "precision-qa"
OUT.mkdir(parents=True, exist_ok=True)
WEIGHTS = [1.5,1.1,1.1,1.1,1.1,1.8,1.1,1.2,1.1,1.1,1.2,1.2,1.0,1.5,1.25,1.2,1.4,1.2,1.2,1.5,1.3,1.2,2.0]
assert len(WEIGHTS) == 23
CASES = [
    ("shift-click",7,.85,"shift-open","CLICK"),
    ("checkout-confirm-click",12,.85,"checkout-confirm","CLICK"),
    ("barcode-target",9,.62,"checkout-barcode","FOCUS"),
    ("tender-target",11,.62,"checkout-cash","FOCUS"),
    ("inventory-row",16,.62,"inventory-movement","FOCUS"),
    ("sales-history-row",15,.62,"history-row","FOCUS"),
    ("audit-row",20,.62,"audit-sale","FOCUS"),
    ("receipt-passive",14,.64,None,"HIDDEN"),
    ("shift-open-passive",8,.64,None,"HIDDEN"),
    ("offline-passive",21,.64,None,"HIDDEN"),
    ("pre-shift-dashboard",5,.64,None,"HIDDEN"),
    ("after-day-dashboard",22,.64,None,"HIDDEN"),
]
VIEWS = [(1536,864),(390,844),(320,700),(1684,1798),(2880,1690)]

def seek(page,index,local):
    progress=(sum(WEIGHTS[:index])+WEIGHTS[index]*local)/sum(WEIGHTS)
    page.evaluate("""p => {
      const e=document.getElementById('cinema');
      if(!e)throw new Error('cinema missing');
      const top=e.getBoundingClientRect().top+window.scrollY;
      window.scrollTo({top:top+Math.max(0,e.getBoundingClientRect().height-innerHeight)*p,behavior:'instant'});
    }""",progress)
    page.wait_for_timeout(180)
    return progress

def main():
    assert urlopen(BASE,timeout=3).status == 200
    errors=[]; rows=[]
    with sync_playwright() as engine:
        browser=engine.chromium.launch(headless=True)
        for w,h in VIEWS:
            ctx=browser.new_context(viewport={"width":w,"height":h},device_scale_factor=1)
            page=ctx.new_page()
            pageerrors=[]; backend=[]
            page.on("pageerror",lambda e:pageerrors.append(str(e)))
            page.on("request",lambda r:backend.append(r.url) if "/api/" in r.url or r.url.startswith("wss://") else None)
            page.goto(BASE,wait_until="networkidle",timeout=30000)
            for label,index,local,target,kind in CASES:
                seek(page,index,local)
                result=page.evaluate("""({target}) => {
                    const current=document.querySelector('.cinema-ui-layer[data-cinema-current]');
                    const windowNode=current?.querySelector('.salryn-window');
                    const pointer=document.querySelector('.cinema-sticky > .film-fake-cursor');
                    const elem=target?windowNode?.querySelector('[data-cinema-target="'+target+'"]'):null;
                    const rect=e=>e?e.getBoundingClientRect():null;
                    const pr=rect(pointer),tr=rect(elem);
                    const tip=pr?{x:pr.left+3,y:pr.top+2}:null;
                    return {
                        pointerExists:!!pointer,
                        pointerWidth:pr?.width||null,
                        pointerHeight:pr?.height||null,
                        pointerTarget:pointer?.dataset.cinemaPointer||null,
                        pointerKind:pointer?.dataset.cinemaAction||null,
                        tip,
                        targetExists:!!elem,
                        targetRect:tr?{x:tr.left,y:tr.top,right:tr.right,bottom:tr.bottom}:null,
                        clickOpacity:pointer?getComputedStyle(pointer.querySelector('.cinema-click-halo')).opacity:null,
                        title:document.querySelector('.cinema-narrative h1')?.textContent,
                        scrollWidth:document.documentElement.scrollWidth,
                        innerWidth:innerWidth
                    };
                }""",{"target":target})
                if result["scrollWidth"] > w+1:
                    errors.append(f"{w}x{h}/{label}: horizontal overflow {result['scrollWidth']}")
                if target is None:
                    if result["pointerExists"]:
                        errors.append(f"{w}x{h}/{label}: phantom cursor in passive scene")
                else:
                    if not result["targetExists"]:
                        errors.append(f"{w}x{h}/{label}: missing target {target}")
                    if not result["pointerExists"]:
                        errors.append(f"{w}x{h}/{label}: no measured pointer")
                    elif result["pointerTarget"]!=target:
                        errors.append(f"{w}x{h}/{label}: pointer did not resolve target {target}")
                    if result["pointerExists"] and not (23 <= result["pointerWidth"] <= 29 and 29 <= result["pointerHeight"] <= 33):
                        errors.append(f"{w}x{h}/{label}: pointer size changes with app zoom: {result['pointerWidth']}x{result['pointerHeight']}")
                    if result["tip"]:
                        tip=result["tip"]
                        if not (0 <= tip["x"] <= w and 0 <= tip["y"] <= h):
                            errors.append(f"{w}x{h}/{label}: correctly targeted cursor is OUTSIDE VISIBLE VIEWPORT")
                    if result["tip"] and result["targetRect"]:
                        x,y=result["tip"]["x"],result["tip"]["y"]
                        t=result["targetRect"]
                        # The actual path tip must strike the visual rectangle.
                        if not (t["x"]<=x<=t["right"] and t["y"]<=y<=t["bottom"]):
                            errors.append(f"{w}x{h}/{label}: tip outside UI hit area")
                    if kind=="FOCUS" and result["clickOpacity"] is not None and float(result["clickOpacity"])>0.01:
                        errors.append(f"{w}x{h}/{label}: phantom click pulse in focus-only scene")
                    if kind=="CLICK" and result["clickOpacity"] is not None and float(result["clickOpacity"])<0.5:
                        errors.append(f"{w}x{h}/{label}: click confirmation pulse absent")
                if label in ["pre-shift-dashboard","after-day-dashboard"]:
                    value=page.locator('.cinema-ui-layer[data-cinema-current] [data-cinema-target="dashboard-sales"]').inner_text()
                    expected="₱0.00" if label=="pre-shift-dashboard" else "₱170.00"
                    if expected not in value:
                        errors.append(f"{w}x{h}/{label}: store-day sequence is causally wrong: {value}")
                rows.append({"viewport":[w,h],"case":label,"target":target,"state":result})
                if w==1684 and label in ["shift-click","checkout-confirm-click","receipt-passive"]:
                    page.screenshot(path=str(OUT/(f"tall-{label}.png")),animations="disabled")
                if w==2880 and label in ["shift-click","checkout-confirm-click","receipt-passive"]:
                    page.screenshot(path=str(OUT/(f"wide-2880-{label}.png")),animations="disabled")
            # Chronology test: typed values are absent until the cursor reaches
            # the proper field, and change is not calculated before tender entry.
            for index,target,early,late,firstExpected,lastExpected in [
              (7,"shift-cash",.23,.72,"0.00","500.00"),
              (9,"checkout-barcode",.23,.90,"Scan barcode","NGM-1024"),
              (11,"checkout-cash",.23,.90,"0.00","200.00"),
            ]:
                for local,expected in [(early,firstExpected),(late,lastExpected)]:
                    seek(page,index,local)
                    node=page.locator('.cinema-ui-layer[data-cinema-current] [data-cinema-target="'+target+'"]')
                    value=node.inner_text()
                    if expected not in value:
                        errors.append(f"{w}x{h}/timing shot {index} @ {local}: expected {expected!r}, saw {value!r}")
            for local,expected in [(.72,"₱0.00"),(.91,"₱30.00")]:
                seek(page,11,local)
                change=page.evaluate("""() => {
                  const root=document.querySelector('.cinema-ui-layer[data-cinema-current]');
                  return Array.from(root?.querySelectorAll('.ui-summary-row')||[])
                     .find(n=>n.textContent.includes('Change'))?.textContent||'';
                }""")
                if expected not in change:
                    errors.append(f"{w}x{h}/tender @ {local}: premature or missing change: {change!r}")

            if pageerrors:errors.extend([f"{w}x{h} JS: {e}" for e in pageerrors])
            if backend:errors.extend([f"{w}x{h} API: {url}" for url in backend])
            ctx.close()
        # True reduced-motion path must not require scrolling through a
        # pinned animated screen, and it must retain the documentary and CTA.
        reduced=browser.new_context(viewport={"width":390,"height":844},reduced_motion="reduce")
        rp=reduced.new_page()
        rp.goto(BASE,wait_until="networkidle",timeout=30000)
        if rp.locator('.cinema-reduced').count()!=1:
            errors.append("reduced motion: static documentary introduction missing")
        if rp.locator('.film-scroll').count()!=0:
            errors.append("reduced motion: long pinned film must be absent")
        if rp.locator('#documentary').count()!=1 or rp.locator('#demo-inquiry').count()!=1:
            errors.append("reduced motion: semantic overview or CTA missing")
        if rp.locator('.film-fake-cursor').count()!=0:
            errors.append("reduced motion: synthetic cursor still active")
        reduced.close()
        browser.close()
    report={
        "run":"R4 semantic cursor precision + tall-window browser gate",
        "pass":not errors,
        "viewport_count":len(VIEWS),
        "cases_per_viewport":len(CASES),
        "checks":len(rows),
        "errors":errors,
        "evidence":rows,
        "scope":"fictional, source-inspired standalone film; not actual POS operations"
    }
    (OUT/"manifest.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
    print(json.dumps({"pass":not errors,"cases":len(rows),"failures":errors},indent=2))
    if errors:raise SystemExit(1)

if __name__=="__main__":
    main()
