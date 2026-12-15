import { expect, test } from "@playwright/test";
import { installMockSalrynApi } from "./fixtures/mockApi";
import {
  SYNTHETIC_SALES_HISTORY_ITEMS,
  toPagedResponse,
} from "./fixtures/syntheticData";

test("GM-03 Payment Mix drill-down preserves payment and status filters", async ({ page }, testInfo) => {
  await installMockSalrynApi(page, {
    persona: "admin",
    u1Entitled: true,
  });

  const mixed = {
    ...SYNTHETIC_SALES_HISTORY_ITEMS[2],
    receiptNo: "QA-MIXED-001",
    total: 1000,
    amountPaid: 1000,
    change: 0,
    status: "Completed",
    payments: [
      {
        id: "qa-cash",
        method: "Cash",
        amount: 400,
        paidAt: "2026-04-18T07:45:00Z",
      },
      {
        id: "qa-gcash",
        method: "GCash",
        amount: 600,
        paidAt: "2026-04-18T07:45:00Z",
      },
    ],
  };

  await page.route("**/api/sales/history*", async route => {
    await route.fulfill({
      status: 200,
      contentType: "application/json",
      body: JSON.stringify(toPagedResponse([mixed])),
    });
  });

  await page.goto("/?page=owner-reports");

  await expect(
    page.getByRole("heading", { name: "Reports", exact: true })
  ).toBeVisible();

  const request = page.waitForRequest(req =>
    req.url().includes("/api/sales/history") &&
    new URL(req.url()).searchParams.get("paymentMethod") === "GCash"
  );

  await page.getByRole("button", {
    name: "GCash",
    exact: true,
  }).click();

  const url = new URL((await request).url());

  expect(url.searchParams.get("paymentMethod")).toBe("GCash");
  expect(url.searchParams.get("status")).toBe("Completed");
  expect(url.searchParams.get("from")).toBeTruthy();
  expect(url.searchParams.get("to")).toBeTruthy();

  await expect(
    page.getByRole("heading", { name: "Sales & Receipts" })
  ).toBeVisible();

  await expect(
    page.getByLabel("Payment method filter")
  ).toHaveValue("GCash");

  const row = page.getByRole("row").filter({
    hasText: "QA-MIXED-001",
  });

  await expect(row).toContainText("GCash");
  await expect(row).toContainText("600.00");
  await expect(row).toContainText("400.00");

  await page.screenshot({
    path: testInfo.outputPath("payment-drilldown.png"),
    fullPage: true,
  });
});

test("GM-03 CSV export preserves selected payment method", async ({ page }, testInfo) => {
  await installMockSalrynApi(page, {
    persona: "admin",
    u1Entitled: true,
  });

  await page.goto("/?page=owner-reports");

  await page.getByLabel("CSV payment method")
    .selectOption("GCash");

  const link = page.getByRole("link", {
    name: "Export completed payment CSV",
  });

  await expect(link).toBeVisible();

  const href = await link.getAttribute("href");
  const url = new URL(href!, page.url());

  expect(url.pathname)
    .toBe("/api/owner-analytics/export/sales.csv");

  expect(url.searchParams.get("paymentMethod"))
    .toBe("GCash");

  expect(url.searchParams.get("from")).toBeTruthy();
  expect(url.searchParams.get("to")).toBeTruthy();

  await page.screenshot({
    path: testInfo.outputPath("payment-csv.png"),
    fullPage: true,
  });

  await page.getByLabel("CSV payment method")
    .selectOption("");

  await expect(
    page.getByRole("link", {
      name: "Export sales CSV",
      exact: true,
    })
  ).toBeVisible();
});
