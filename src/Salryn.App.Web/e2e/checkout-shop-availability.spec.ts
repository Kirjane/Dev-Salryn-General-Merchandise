import { expect, test } from "@playwright/test";
import { installMockSalrynApi } from "./fixtures/mockApi";
import { SYNTHETIC_PRODUCT_ITEMS } from "./fixtures/syntheticData";

const scenarios = [
  {
    name: "Warehouse only",
    shop: 0,
    tracked: true,
    allowed: false,
    label: "Out of stock",
  },
  {
    name: "Unknown availability",
    shop: null,
    tracked: true,
    allowed: false,
    label: "Stock unavailable",
  },
  {
    name: "Missing availability",
    shop: undefined,
    tracked: true,
    allowed: false,
    label: "Stock unavailable",
  },
  {
    name: "Replenished shop",
    shop: 20,
    tracked: true,
    allowed: true,
    label: "In stock",
  },
  {
    name: "Untracked product",
    shop: null,
    tracked: false,
    allowed: true,
    label: "Untracked",
  },
];

for (const scenario of scenarios) {
  test(`GM-01 Checkout: ${scenario.name}`, async ({ page }, testInfo) => {
    await installMockSalrynApi(page, {
      persona: "admin",
      hasOpenShift: true,
      u1Entitled: true,
    });

    const product = {
      ...SYNTHETIC_PRODUCT_ITEMS[0],
      name: `QA ${scenario.name}`,
      stockOnHand: 100,
      shopStockOnHand: scenario.shop,
      reorderLevel: 5,
      trackStock: scenario.tracked,
      isActive: true,
      unitAllowsDecimalQuantity: false,
    };

    await page.route(
      /\/api\/products(?:\?.*)?$/,
      route => route.fulfill({
        status: 200,
        json: {
          items: [product],
          totalCount: 1,
          pageNumber: 1,
          pageSize: 25,
          totalPages: 1,
        },
      }),
    );

    await page.goto("/?page=checkout");

    const card = page.getByText(product.name, { exact: true })
      .locator(
        "xpath=ancestor::div[.//button[normalize-space(.)='Add']][1]"
      );

    await expect(card).toBeVisible();
    await expect(card.getByText(scenario.label, {
      exact: true,
    })).toBeVisible();

    const add = card.getByRole("button", {
      name: "Add",
      exact: true,
    });

    const cart = page.locator("section").filter({
      has: page.getByRole("heading", {
        name: "Active cart",
        exact: true,
      }),
    });

    if (!scenario.allowed) {
      await expect(add).toBeDisabled();

      const scan = page.getByPlaceholder(
        "Scan barcode or search product name..."
      );

      await scan.fill(product.barcode!);
      await scan.press("Enter");

      await expect(
        page.getByText(/cannot be added:/).first()
      ).toBeVisible();

      await expect(
        cart.getByText("0 lines · 0 items")
      ).toBeVisible();
    } else {
      await expect(add).toBeEnabled();
      await add.click();

      const quantity = cart.getByRole("spinbutton", {
        name: `Quantity for ${product.name}`,
      });

      await expect(quantity).toHaveValue("1");

      if (scenario.tracked) {
        await expect(quantity).toHaveAttribute("max", "20");

        await quantity.fill("21");

        await expect(quantity).toHaveValue("20");
      } else {
        await expect(quantity).not.toHaveAttribute("max", /.+/);
      }
    }

    await page.screenshot({
      path: testInfo.outputPath("checkout-shop-availability.png"),
    });
  });
}
