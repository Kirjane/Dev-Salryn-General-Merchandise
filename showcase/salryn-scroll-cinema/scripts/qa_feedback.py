"""R5 browser verification: seekable pointer impact + opt-in Web Audio cue.

The audio signal is synthesized locally and may only begin after a real
user click on the sound-toggle button. No remote sample, API, or autoplay.
"""
from pathlib import Path
from urllib.request import urlopen
import json
from playwright.sync_api import sync_playwright

BASE = "http://127.0.0.1:5175/"
OUT = Path(__file__).resolve().parents[1] / "artifacts" / "feedback-qa"
OUT.mkdir(parents=True, exist_ok=True)
WEIGHTS = [1.5,1.1,1.1,1.1,1.1,1.8,1.1,1.2,1.1,1.1,1.2,1.2,1.0,1.5,1.25,1.2,1.4,1.2,1.2,1.5,1.3,1.2,2.0]

def seek(page,index,local):
    progress=(sum(WEIGHTS[:index])+WEIGHTS[index]*local)/sum(WEIGHTS)
    page.evaluate("""(progress) => {
      const e=document.getElementById('cinema');
      const top=e.getBoundingClientRect().top+window.scrollY;
      const distance=Math.max(0,e.getBoundingClientRect().height-innerHeight);
      window.scrollTo({top:top+distance*progress,behavior:'instant'});
    }""",progress)
    page.wait_for_timeout(170)

def cursor(page):
    return page.evaluate("""() => {
       const c=document.querySelector('.cinema-sticky > .film-fake-cursor');
       if(!c)return {visible:false};
       const ring=c.querySelector('.cinema-click-ring');
       const svg=c.querySelector('.cinema-cursor-arrow');
       return {
         visible:true,
         action:c.getAttribute('data-cinema-action'),
         target:c.getAttribute('data-cinema-pointer'),
         press:parseFloat(svg.getAttribute('data-cinema-press')),
         ripple:parseFloat(ring.getAttribute('data-cinema-ripple')),
         ringOpacity:parseFloat(getComputedStyle(ring).opacity),
         arrowTransform:getComputedStyle(svg).transform,
         ringTransform:getComputedStyle(ring).transform
       };
    }""")

def main():
    assert urlopen(BASE,timeout=3).status == 200
    checks=[]; failures=[]
    with sync_playwright() as p:
        browser=p.chromium.launch(headless=True)
        for label,w,h in [("desktop",1536,864),("phone",390,844),("tall",1684,1798),("kirch-wide",2880,1690)]:
            context=browser.new_context(viewport={"width":w,"height":h},device_scale_factor=1)
            page=context.new_page()
            errors=[]; backend=[]
            page.on("pageerror",lambda e:errors.append(str(e)))
            page.on("request",lambda r:backend.append(r.url) if "/api/" in r.url or r.url.startswith("wss://") else None)
            page.goto(BASE,wait_until="networkidle",timeout=30000)
            sound=page.locator('[data-cinema-sound-toggle]')
            if sound.count()!=1 or sound.get_attribute("aria-pressed")!="false":
                failures.append(f"{label}: sound must be OFF by default")
            seek(page,7,.73)
            early=cursor(page)
            seek(page,7,.811)
            pressed=cursor(page)
            seek(page,7,.85)
            ring=cursor(page)
            seek(page,7,.92)
            released=cursor(page)
            for phase,result in [("before",early),("press",pressed),("ring",ring),("release",released)]:
                checks.append({"viewport":label,"phase":phase,"pointer":result})
            if not (early.get("visible") and pressed.get("visible") and ring.get("visible") and released.get("visible")):
                failures.append(f"{label}: calibrated pointer missing")
            else:
                if not pressed["press"]>.8:failures.append(f"{label}: pointer does not compress")
                if not ring["ringOpacity"]>.55:failures.append(f"{label}: expanding ring not visible")
                if not ring["ripple"]>.45:failures.append(f"{label}: ring has not expanded")
                if not released["press"]<.04:failures.append(f"{label}: pointer does not release")
                if not released["ringOpacity"]<.5:failures.append(f"{label}: ring does not dissipate")
                seek(page,7,.811)
                reverse=cursor(page)
                if abs(reverse.get("press",0)-pressed.get("press",1))>.004:
                    failures.append(f"{label}: reverse seek is not identical to forward click")
            seek(page,14,.85)
            if cursor(page).get("visible"):
                failures.append(f"{label}: receipt shows a phantom pointer")
            seek(page,7,.85)
            if label in ["desktop","phone","tall","kirch-wide"]:
                page.screenshot(path=str(OUT/(f"{label}-pointer-click.png")),animations="disabled")
            if errors:failures.extend([f"{label} JS: {e}" for e in errors])
            if backend:failures.extend([f"{label} API: {url}" for url in backend])
            context.close()

        # Instrument the genuine Web Audio APIs; no fake sound is injected.
        ctx=browser.new_context(viewport={"width":1536,"height":864})
        page=ctx.new_page()
        page.add_init_script("""(() => {
          window.__cinemaAudioProbe={contexts:0,starts:0};
          const Native=window.AudioContext;
          if(!Native)return;
          window.AudioContext=new Proxy(Native,{
            construct(target,args){
              window.__cinemaAudioProbe.contexts++;
              return Reflect.construct(target,args);
            }
          });
          // Chromium exposes each concrete source's own start() method.
          // Patching only AudioScheduledSourceNode misses BufferSourceNode.
          for(const ctor of [window.AudioBufferSourceNode,window.OscillatorNode]){
            if(!ctor)continue;
            const orig=ctor.prototype.start;
            ctor.prototype.start=function(...args){
              window.__cinemaAudioProbe.starts++;
              return orig.apply(this,args);
            };
          }
        })()""")
        page.goto(BASE,wait_until="networkidle",timeout=30000)
        before=page.evaluate("window.__cinemaAudioProbe")
        if before["contexts"] or before["starts"]:
            failures.append("Autoplay violation: audio constructed before enable gesture")
        seek(page,7,.70)
        page.locator('[data-cinema-sound-toggle]').click()
        page.wait_for_timeout(220)
        state=page.locator('[data-cinema-sound-toggle]').get_attribute("aria-pressed")
        if state!="true":
            failures.append("Enable Sound button did not unlock AudioContext")
        after_enable=page.evaluate("window.__cinemaAudioProbe")
        if after_enable["contexts"]!=1 or after_enable["starts"]!=0:
            failures.append(f"Audio toggling emitted a click retroactively: {after_enable}")
        seek(page,7,.75)
        seek(page,7,.82)
        first=page.evaluate("window.__cinemaAudioProbe")
        if first["starts"]!=2:
            failures.append(f"Expected one actual synthesized click (2 Web Audio sources), got {first}")
        # Reverse and cross the click point again; should not replay.
        seek(page,7,.72)
        seek(page,7,.84)
        replay=page.evaluate("window.__cinemaAudioProbe")
        if replay["starts"]!=first["starts"]:
            failures.append("Rewind triggered duplicate audio")
        # Move to next real CLICK scene via large skip, establish position first.
        seek(page,12,.73)
        seek(page,12,.82)
        second=page.evaluate("window.__cinemaAudioProbe")
        if second["starts"]!=4:
            failures.append(f"Expected second authored synthesized click, got {second}")
        page.locator('[data-cinema-sound-toggle]').click()
        page.wait_for_timeout(150)
        if page.locator('[data-cinema-sound-toggle]').get_attribute("aria-pressed")!="false":
            failures.append("Mute control failed")
        checks.append({"audio":{"initial":before,"enabled":after_enable,
                                 "first":first,"replay":replay,"second":second}})
        ctx.close()
        browser.close()
    manifest={"passed":not failures,"checks":len(checks),"failures":failures,
      "capture_sizes":[[1536,864],[390,844],[1684,1798],[2880,1690]],
      "audio":"Locally synthesized Web Audio click; explicit opt-in only; no downloaded assets"}
    (OUT/"manifest.json").write_text(json.dumps(manifest,indent=2),encoding="utf-8")
    print(json.dumps(manifest,indent=2))
    if failures:raise SystemExit(1)

if __name__=="__main__":
    main()
