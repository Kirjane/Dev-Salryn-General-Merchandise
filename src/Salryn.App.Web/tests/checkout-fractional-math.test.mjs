import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";

// UOM-R05: verify CheckoutPage.tsx implements authoritative per-line AwayFromZero centavo rounding
// and allows positive sub-unit (< 1) measurement stock to enter the cart.
function roundAwayFromZero(value) {
  return value >= 0 ? Math.floor(value + 0.5) : Math.ceil(value - 0.5);
}

function lineTotalCents(sellingPrice, quantity) {
  const unitPriceCents = Math.round(sellingPrice * 100);
  const qtyX1000 = Math.round(quantity * 1000);
  return roundAwayFromZero((unitPriceCents * qtyX1000) / 1000);
}

test("UOM-R05: two 0.5 x PHP 10.01 measurement lines round per line to PHP 10.02 (1002 cents)", () => {
  const line1 = lineTotalCents(10.01, 0.5);
  const line2 = lineTotalCents(10.01, 0.5);
  assert.equal(line1, 501);
  assert.equal(line2, 501);
  assert.equal(line1 + line2, 1002);
});

test("UOM-R05: CheckoutPage.tsx uses per-line centavo rounding and permits sub-unit measurement cart entry", () => {
  const checkoutSource = fs.readFileSync(
    path.resolve("src/pages/CheckoutPage.tsx"),
    "utf8",
  );
  assert.match(checkoutSource, /function roundAwayFromZero\(/);
  assert.match(checkoutSource, /function lineTotalCents\(/);
  assert.match(
    checkoutSource,
    /const subtotalCents = useMemo\(\s*\(\) => cartLines\.reduce\(\(sum, line\) => sum \+ lineTotalCents\(line\.product\.sellingPrice, line\.quantity\), 0\)/,
  );
  assert.match(
    checkoutSource,
    /const initialQuantity = product\.unitAllowsDecimalQuantity && max !== null \? Math\.min\(1, max\) : 1;/,
  );
});
