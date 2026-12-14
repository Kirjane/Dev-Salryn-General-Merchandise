import { expect, test } from "@playwright/test";
import { installMockSalrynApi } from "./fixtures/mockApi";
import { SYNTHETIC_PRODUCT_ITEMS } from "./fixtures/syntheticData";

const shop = {
  id: "00000000-0000-0000-0000-000000000501",
  code: "MAIN-STORE",
  name: "Shop",
  locationType: "SellableStorage",
};

const warehouse = {
  id: "00000000-0000-0000-0000-000000000505",
  code: "WAREHOUSE",
  name: "Warehouse",
  locationType: "SellableStorage",
};

for (const scenario of [
  { destination: shop, quantity: 10, addToCart: true },
  { destination: warehouse, quantity: 100, addToCart: false },
  { destination: shop, quantity: 0, addToCart: false },
]) {
  test(
    `GM-01 Fast Add ${scenario.destination.code} quantity ${scenario.quantity}`,
    async ({ page }, testInfo) => {
      await installMockSalrynApi(page, {
        persona: "admin",
        hasOpenShift: true,
        u1Entitled: true,
      });

      await page.route(
        "**/api/products/fast-add/locations",
        route => route.fulfill({
          status: 200,
          json: [shop, warehouse],
        })
      );

      const createdProduct = {
        ...SYNTHETIC_PRODUCT_ITEMS[0],
        id: "00000000-0000-0000-0000-000000009901",
        name: "QA Fast Add Product",
        barcode: "9999999999901",
        sellingPrice: 25,
        stockOnHand: scenario.quantity,
        shopStockOnHand:
          scenario.destination.code === "MAIN-STORE"
            ? scenario.quantity
            : 0,
        trackStock: true,
        isActive: true,
      };

      await page.route(
        "**/api/products/fast-add",
        route => route.fulfill({
          status: 200,
          json: {
            code: "QA_FAST_ADD",
            message: "Product created.",
            product: createdProduct,
            initialStockMovementCreated: scenario.quantity > 0,
          },
        })
      );

      await page.goto("/?page=checkout");

      const scan = page.getByPlaceholder(
        "Scan barcode or search product name..."
      );

      await scan.fill(createdProduct.barcode);
      await scan.press("Enter");

      const dialog = page.getByRole("dialog", {
        name: "Fast Add Unknown Barcode",
      });

      await expect(dialog).toBeVisible();

      await dialog.locator("#fast-add-name")
        .fill(createdProduct.name);

      await dialog.locator("#fast-add-price").fill("25");

      await dialog.locator("#fast-add-stock")
        .fill(String(scenario.quantity));

      const create = dialog.getByRole("button", {
        name: /^Create Product/,
      });

      await expect(create).toBeDisabled();

      await dialog.locator("#fast-add-destination")
        .selectOption(scenario.destination.id);

      await expect(create).toBeEnabled();

      await page.screenshot({
        path: testInfo.outputPath("fast-add-destination.png"),
      });

      const request = page.waitForRequest(req =>
        req.method() === "POST" &&
        req.url().endsWith("/api/products/fast-add")
      );

      await create.click();

      expect((await request).postDataJSON())
        .toMatchObject({
          barcode: createdProduct.barcode,
          locationId: scenario.destination.id,
          initialStockQuantity: scenario.quantity,
        });

      await expect(dialog).not.toBeVisible();

      const cart = page.locator("section").filter({
        has: page.getByRole("heading", {
          name: "Active cart",
          exact: true,
        }),
      });

      if (scenario.addToCart) {
        await expect(
          cart.getByText(createdProduct.name, { exact: true })
        ).toBeVisible();

        await expect(cart.getByText("1 line · 1 item"))
          .toBeVisible();
      } else {
        await expect(
          cart.getByText(createdProduct.name, { exact: true })
        ).toHaveCount(0);

        await expect(cart.getByText("0 lines · 0 items"))
          .toBeVisible();
      }

      await page.screenshot({
        path: testInfo.outputPath("fast-add-result.png"),
      });
    }
  );
}
