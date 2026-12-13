import { expect, test, type Page } from "@playwright/test";
import { installMockSalrynApi } from "./fixtures/mockApi";
import { SYNTHETIC_PRODUCT_ITEMS } from "./fixtures/syntheticData";
import type {
  StockTransferRequest,
} from "../src/api/inventoryManagement";

const product = SYNTHETIC_PRODUCT_ITEMS[0];

const shop = "00000000-0000-0000-0000-000000000501";
const warehouse = "00000000-0000-0000-0000-000000000505";

async function prepare(page: Page) {
  await installMockSalrynApi(page, {
    persona: "admin",
    u1Entitled: true,
  });

  await page.route("**/api/inventory/locations", route =>
    route.fulfill({
      status: 200,
      json: [
        {
          id: shop,
          code: "MAIN-STORE",
          name: "Shop",
          locationType: "SellableStorage",
        },
        {
          id: warehouse,
          code: "WAREHOUSE",
          name: "Warehouse",
          locationType: "SellableStorage",
        },
      ],
    })
  );
}

async function fillTransfer(page: Page) {
  await page.getByRole("button", {
    name: "Stock Transfer",
    exact: true,
  }).click();

  await page.locator("#transfer-product").selectOption(product.id);
  await page.locator("#transfer-source").selectOption(warehouse);
  await page.locator("#transfer-destination").selectOption(shop);
  await page.locator("#transfer-quantity").fill("20");
  await page.locator("#transfer-reason").fill("QA replenishment");
}

test("GM-01 Stock-In requires an explicit destination",
  async ({ page }, testInfo) => {
    await prepare(page);

    await page.route("**/api/inventory/stock-in", route =>
      route.fulfill({
        status: 200,
        json: {
          code: "QA_STOCK_IN",
          message: "Stock-In recorded.",
          product: {
            ...product,
            stockOnHand: product.stockOnHand + 10,
          },
          movementType: "StockIn",
          quantityChange: 10,
          referenceType: "QA",
          reference: null,
        },
      })
    );

    await page.goto("/?page=inventory");

    await page.getByRole("button", {
      name: "Stock-In",
      exact: true,
    }).click();

    const dialog = page.getByRole("dialog");

    await dialog.getByRole("button")
      .filter({ hasText: product.name }).click();

    await dialog.getByPlaceholder("0", { exact: true })
      .fill("10");

    await dialog.getByPlaceholder("Required reason")
      .fill("QA warehouse receipt");

    const submit = dialog.getByRole("button", {
      name: "Record Stock-In",
    });

    await expect(submit).toBeDisabled();

    await page.locator("#stock-in-destination")
      .selectOption(warehouse);

    await expect(submit).toBeEnabled();

    await page.screenshot({
      path: testInfo.outputPath("warehouse-stock-in.png"),
    });

    const request = page.waitForRequest(req =>
      req.method() === "POST" &&
      req.url().endsWith("/api/inventory/stock-in")
    );

    await submit.click();

    expect((await request).postDataJSON())
      .toMatchObject({
        productId: product.id,
        locationId: warehouse,
        quantity: 10,
      });

    await expect(dialog).not.toBeVisible();
  }
);

test("GM-01 uncertain transfer retains exact request after reload",
  async ({ page }, testInfo) => {
    await prepare(page);

    const requests: StockTransferRequest[] = [];

    await page.route("**/api/inventory/transfer", async route => {
      const body = route.request().postDataJSON() as StockTransferRequest;

      requests.push(body);

      if (requests.length === 1) {
        await route.abort("failed");
        return;
      }

      await route.fulfill({
        status: 200,
        json: {
          requestId: body.requestId,
          code: "Inventory.TransferRecorded",
          message: "Stock transfer recorded.",
        },
      });
    });

    await page.goto("/?page=inventory");
    await fillTransfer(page);

    await page.getByRole("button", {
      name: "Confirm Transfer",
    }).click();

    await expect(page.getByRole("button", {
      name: "Retry same transfer",
    })).toBeEnabled();

    await expect(page.locator("#transfer-quantity"))
      .toBeDisabled();

    expect(requests).toHaveLength(1);

    await page.reload();

    await page.getByRole("button", {
      name: "Stock Transfer",
      exact: true,
    }).click();

    await expect(page.locator("#transfer-quantity"))
      .toHaveValue("20");

    await expect(page.locator("#transfer-quantity"))
      .toBeDisabled();

    await page.screenshot({
      path: testInfo.outputPath("pending-transfer-recovery.png"),
    });

    await page.getByRole("button", {
      name: "Retry same transfer",
    }).click();

    await expect(page.getByRole("dialog"))
      .not.toBeVisible();

    expect(requests).toHaveLength(2);
    expect(requests[1]).toEqual(requests[0]);
  }
);

test("GM-01 definitive transfer rejection permits correction",
  async ({ page }) => {
    await prepare(page);

    const requests: StockTransferRequest[] = [];

    await page.route("**/api/inventory/transfer", async route => {
      const body = route.request().postDataJSON() as StockTransferRequest;

      requests.push(body);

      if (requests.length === 1) {
        await route.fulfill({
          status: 409,
          json: {
            code: "Inventory.InsufficientSourceStock",
            error: "Insufficient source stock.",
          },
        });
        return;
      }

      await route.fulfill({
        status: 200,
        json: {
          requestId: body.requestId,
          code: "Inventory.TransferRecorded",
          message: "Stock transfer recorded.",
        },
      });
    });

    await page.goto("/?page=inventory");
    await fillTransfer(page);

    await page.getByRole("button", {
      name: "Confirm Transfer",
    }).click();

    await expect(page.getByText(
      /Transfer rejected. Correct the details/
    )).toBeVisible();

    await expect(page.locator("#transfer-quantity"))
      .toBeEnabled();

    await page.locator("#transfer-quantity").fill("5");

    await page.getByRole("button", {
      name: "Confirm Transfer",
    }).click();

    await expect(page.getByRole("dialog"))
      .not.toBeVisible();

    expect(requests).toHaveLength(2);
    expect(requests[1].quantity).toBe(5);

    expect(requests[1].requestId)
      .not.toBe(requests[0].requestId);
  }
);
