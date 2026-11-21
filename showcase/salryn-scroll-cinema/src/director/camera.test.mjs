import test from "node:test";
import assert from "node:assert/strict";
import { ARTBOARD, cameraForViewport, phraseVisibility, beatClickPulse, revealAt } from "./camera.mjs";

test("cover camera fills viewport without black void at target resolutions", () => {
  for (const [width, height] of [[1920,1080],[1536,864],[1440,900],[1024,768],[768,1024],[390,844],[320,700]]) {
    for (const focus of [[5,10],[50,50],[95,95],[70,29]]) {
      const c = cameraForViewport(width,height,focus,1.12);
      assert.ok(c.scale>0 && c.artWidth >= width - 1e-7 && c.artHeight>=height - 1e-7);
      assert.ok(c.left<=1e-7 && c.top<=1e-7);
      assert.ok(c.left+c.artWidth>=width-1e-7 && c.top+c.artHeight>=height-1e-7);
      assert.deepEqual(c,cameraForViewport(width,height,focus,1.12));
    }
  }
});

test("camera source dimensions and multi-resolution crop are intentionally stable",()=>{
  assert.deepEqual(ARTBOARD,{width:920,height:555});
  assert.equal(cameraForViewport(390,844,[60,50]).mobile,true);
  assert.equal(cameraForViewport(1536,864,[60,50]).mobile,false);
});

test("text is readable at every scroll phase and pulse is reversible",()=>{
  for(let i=0;i<=100;i++)assert.ok(phraseVisibility(i/100)>=.88);
  assert.equal(beatClickPulse(0),0);
  assert.equal(beatClickPulse(1),0);
  assert.ok(beatClickPulse(.58)>.9);
  assert.equal(beatClickPulse(.58),beatClickPulse(.58));
});

test("typed UI state is a pure function of scroll",()=>{
  assert.equal(revealAt("NGM-1024",0),"");
  assert.equal(revealAt("NGM-1024",1),"NGM-1024");
  const first=revealAt("200.00",.54);
  assert.equal(first,revealAt("200.00",.54));
  assert.equal(revealAt("200.00",.4).length<=revealAt("200.00",.5).length,true);
});
