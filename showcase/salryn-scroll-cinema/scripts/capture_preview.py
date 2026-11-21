"""Deterministic browser capture/QA for a full-bleed Salryn product documentary.

Images are browser renders of the source-inspired fictional film, not screenshots
from Salryn's real production application. Reports GPU/render status honestly.
"""
import json
import os
import time
from pathlib import Path
from urllib.request import urlopen
from playwright.sync_api import sync_playwright

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "artifacts" / "visual-qa"
OUT.mkdir(parents=True, exist_ok=True)
BASE = "http://127.0.0.1:5175/"
RUNS = [
    ("desktop-receipt", 1536, 864, 14),
    ("desktop-pos", 1440, 900, 11),
    ("desktop-inventory", 1440, 900, 16),
    ("desktop-reports", 1440, 900, 19),
    ("desktop-opening", 1536, 864, 0),
    ("desktop-closing", 1440, 900, 22),
    ("phone-pos", 390, 844, 10),
    ("phone-receipt", 390, 844, 14),
    ("phone-reports", 390, 844, 19),
    ("small-phone-receipt", 320, 700, 14)
]
WEIGHTS = [1.5, 1.1, 1.1, 1.1, 1.1, 1.8, 1.1, 1.2, 1.1, 1.1, 1.2, 1.2,
           1.0, 1.5, 1.25, 1.2, 1.4, 1.2, 1.2, 1.5, 1.3, 1.2, 2.0]
assert len(WEIGHTS) == 23
def wait_server():
    for _ in range(120):
        try:
            if urlopen(BASE, timeout=1).status == 200: return
        except Exception:
            pass
        time.sleep(.2)
    raise RuntimeError("Vite preview did not start at " + BASE)

def seek(page, index, local=.62):
    progress = (sum(WEIGHTS[:index]) + WEIGHTS[index]*local) / sum(WEIGHTS)
    page.evaluate("""(progress) => {
        const film = document.querySelector('#cinema');
        if (!film) throw new Error('Missing cinema');
        const top = film.getBoundingClientRect().top + window.scrollY;
        const distance = Math.max(0,film.getBoundingClientRect().height-window.innerHeight);
        window.scrollTo({top:top+distance*progress,behavior:'instant'});
    }""", progress)
    page.wait_for_timeout(420)
    return progress

def capture(browser,name,width,height,index,failures,frames):
    context=browser.new_context(viewport={"width":width,"height":height},device_scale_factor=1,reduced_motion="no-preference")
    page=context.new_page()
    errors=[]
    remote=[]
    page.on("pageerror",lambda e:errors.append(str(e)[:300]))
    page.on("request",lambda r:remote.append(r.url) if "/api/" in r.url or r.url.startswith("wss://") else None)
    try:
        response=page.goto(BASE,wait_until="networkidle",timeout=30000)
        assert response and response.status == 200
        page.evaluate("document.fonts.ready")
        p=seek(page,index)
        data=page.evaluate("""() => {
          const node = document.querySelector('.cinema-camera');
          const app = document.querySelector('.salryn-window');
          const text = document.querySelector('.cinema-narrative');
          const headline = text?.querySelector('h1');
          const stage = document.querySelector('.cinema-sticky');
          const progress = document.querySelector('.cinema-progress');
          const rect = e => {if(!e)return null;const r=e.getBoundingClientRect();return {x:r.x,y:r.y,width:r.width,height:r.height,bottom:r.bottom};};
          return {
            scrollWidth:document.documentElement.scrollWidth,innerWidth:innerWidth,
            innerHeight:innerHeight,camera:rect(node),app:rect(app),overlay:rect(text),
            heading:headline?.innerText,headingRect:rect(headline),stage:rect(stage),
            progress:rect(progress),
            bodyText:document.querySelector('#documentary')?.innerText.slice(0,150)
          };
        }""")
        page.screenshot(path=str(OUT / (name+".png")),animations="disabled")
        # The app must cover all four edges of the viewport on non-intro scenes.
        if index != 0:
            a=data["app"]
            if a is None or a["x"] > 1 or a["y"] > 1 or a["x"]+a["width"] < width-1 or a["bottom"] < height-1:
                failures.append(name+" viewport cover failed: "+json.dumps(a))
        if data["scrollWidth"]>width+1:
            failures.append(name+" horizontal overflow: "+str(data["scrollWidth"])+"/"+str(width))
        if data["headingRect"] is None or data["headingRect"]["width"] < 20:
            failures.append(name+" missing main caption")
        if data["stage"] is None or abs(data["stage"]["height"]-height)>2:
            failures.append(name+" stage not full height "+json.dumps(data["stage"]))
        if errors or remote:
            failures.append(name+" errors="+json.dumps(errors)+" requests="+json.dumps(remote))
        frames.append({"name":name,"viewport":[width,height],"scene":index,
          "progress":round(p,6),"measured":data,"errors":errors,"apiRequests":remote})
    except Exception as e:
        failures.append(name+" "+repr(e))
    finally:
        context.close()

wait_server()
frames=[]
failures=[]
with sync_playwright() as p:
    browser=p.chromium.launch(headless=True,args=["--disable-gpu-sandbox"])
    for name,w,h,scene in RUNS: capture(browser,name,w,h,scene,failures,frames)
    browser.close()
report={"captures":len(frames),"expected":len(RUNS),"pass":not failures and len(frames)==len(RUNS),
        "failures":failures,"frames":frames,
        "source":"Source-inspired Salryn standalone experimental UI, NOT real Salryn screenshot captures.",
        "browser":"Playwright Chromium headless; hardware GPU quality not qualified."}
(OUT/"manifest.json").write_text(json.dumps(report,indent=2),encoding="utf-8")
print(json.dumps({"count":len(frames),"pass":report["pass"],"failures":failures},indent=2))
if not report["pass"]: raise SystemExit(1)
