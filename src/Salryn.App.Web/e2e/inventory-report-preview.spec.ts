import { expect, test, type Page } from "@playwright/test";
import { installMockSalrynApi } from "./fixtures/mockApi";

const HASH = "c".repeat(64);

const reports = [
  ["inventory-on-hand", "Inventory on Hand"],
  ["stock-movement", "Stock Movement"],
  ["low-stock-reorder", "Low Stock / Reorder"],
];

const balance = {
  sku: "QA-001",
  productName: "QA Inventory Product",
  uom: "Piece",
  shopQuantity: "20",
  warehouseQuantity: "80",
  otherSellableQuantity: "0",
  nonSellableQuantity: "0",
  recordedTotalQuantity: "100",
  sellableTotalQuantity: "100",
  reconciliationStatus: "RECONCILED",
};

function row(
  rowType: string,
  sortOrdinal: number,
  values: Record<string, string>,
) {
  return { rowType, sortOrdinal, values };
}

async function prepare(
  page: Page,
  kind: string,
  rows: unknown[],
) {
  await installMockSalrynApi(page, {
    persona: "admin",
    u1Entitled: true,
  });

  await page.route(
    "**/api/production-reports/catalog",
    route => route.fulfill({
      json: reports.map(([kind, title]) => ({
        kind,
        title,
        priority: "P2",
        family: "OperationalManagement",
        requiredPermission: "Inventory.View",
        datasetAvailable: true,
        usesCanonicalM5Projection: false,
        rendererRequired: true,
        requiredFilters: [],
      })),
    }),
  );

  const title = reports.find(report => report[0] === kind)![1];

  await page.route(
    "**/api/production-reports/dataset",
    route => route.fulfill({
      json: {
        reportKind: kind,
        reportTitle: title,
        datasetSha256: HASH,
        generatedAt: "2026-12-15T00:00:00Z",
        summary: "Synthetic QA report.",
        scope: {
          registrationScopeCode: "LOCAL_SINGLE_STORE",
          rangeStart: "2026-12-15T00:00:00Z",
          rangeEnd: kind === "stock-movement"
            ? "2026-12-16T00:00:00Z"
            : "2026-12-15T00:00:00Z",
        },
        safetyFlags: {
          datasetAvailable: true,
        },
        rows,
      },
    }),
  );

  await page.goto("/?page=production-reports");

  await page.getByRole("row")
    .filter({ hasText: title })
    .click();

  await page.getByRole("button", {
    name: "Generate dataset",
    exact: true,
  }).click();
}

test("Unknown quantities remain distinct from zero", async ({
  page,
}, testInfo) => {
  await prepare(page, "inventory-on-hand", [
    row("inventory-on-hand", 1, balance),
    row("inventory-on-hand", 2, {
      ...balance,
      sku: "QA-002",
      productName: "Unreconciled Product",
      shopQuantity: "",
      warehouseQuantity: "",
      otherSellableQuantity: "",
      nonSellableQuantity: "",
      sellableTotalQuantity: "",
      reconciliationStatus: "RECONCILIATION_REQUIRED",
    }),
  ]);

  const table = page.getByRole("table", {
    name: "Inventory on Hand",
  });

  await expect(table).toBeVisible();

  const unknown = table.getByRole("row")
    .filter({ hasText: "Unreconciled Product" });

  await expect(
    unknown.getByRole("cell", {
      name: "Unknown",
      exact: true,
    }),
  ).toHaveCount(5);

  await expect(unknown)
    .toContainText("Requires reconciliation");

  await expect(
    table.getByRole("row")
      .filter({ hasText: "QA Inventory Product" })
      .getByRole("cell", { name: "0", exact: true }),
  ).toHaveCount(2);

  await page.screenshot({
    path: testInfo.outputPath("inventory-unknown.png"),
    fullPage: true,
  });
});

test("Stock movement preserves transfer and sale semantics", async ({
  page,
}, testInfo) => {
  const movement = {
    createdAtUtc: "2026-12-15T01:00:00Z",
    sku: "QA-003",
    productName: "Transfer Product",
    movementType: "TRANSFER",
    locationCode: "",
    sourceLocationCode: "WAREHOUSE",
    destinationLocationCode: "MAIN-STORE",
    quantity: "20",
    consolidatedQuantityChange: "0",
    uom: "Piece",
    actorDisplayName: "QA Operator",
    reason: "Replenishment",
  };

  await prepare(page, "stock-movement", [
    row("stock-transfer", 1, movement),
    row("stock-movement", 2, {
      ...movement,
      productName: "Sale Product",
      movementType: "Sale",
      locationCode: "MAIN-STORE",
      sourceLocationCode: "",
      destinationLocationCode: "",
      quantity: "-5",
      consolidatedQuantityChange: "-5",
      reason: "QA sale",
    }),
  ]);

  const table = page.getByRole("table", {
    name: "Stock Movement",
  });

  const transfer = table.getByRole("row")
    .filter({ hasText: "Transfer Product" });

  await expect(transfer).toContainText("WAREHOUSE");
  await expect(transfer).toContainText("MAIN-STORE");

  await expect(
    transfer.getByRole("cell", { name: "0", exact: true }),
  ).toHaveCount(1);

  await expect(
    table.getByRole("row")
      .filter({ hasText: "Sale Product" })
      .getByRole("cell", { name: "-5", exact: true }),
  ).toHaveCount(2);

  await expect(
    page.getByLabel("Inventory report preview"),
  ).toContainText("end exclusive");

  await page.screenshot({
    path: testInfo.outputPath("stock-movement-preview.png"),
    fullPage: true,
  });
});

test("Reorder preview preserves threshold and shortfall", async ({
  page,
}, testInfo) => {
  await prepare(page, "low-stock-reorder", [
    row("low-stock-reorder", 1, {
      ...balance,
      productName: "Low Stock Product",
      shopQuantity: "0",
      warehouseQuantity: "50",
      recordedTotalQuantity: "50",
      sellableTotalQuantity: "50",
      reorderLevel: "60",
      shortfallToReorderLevel: "10",
      lowStockStatus: "LOW_STOCK",
      shopStockStatus: "OUT_OF_STOCK",
    }),
  ]);

  const table = page.getByRole("table", {
    name: "Low Stock / Reorder",
  });

  await expect(table).toContainText("60");
  await expect(table).toContainText("10");
  await expect(table).toContainText("Low stock");
  await expect(table).toContainText("Out of stock");

  await page.screenshot({
    path: testInfo.outputPath("reorder-preview.png"),
    fullPage: true,
  });
});

test("Empty movement report remains a valid preview", async ({
  page,
}) => {
  await prepare(page, "stock-movement", []);

  await expect(page.getByText(
    "No stock movements found for the selected period.",
    { exact: true },
  )).toBeVisible();

  await expect(page.getByRole("button", {
    name: "Download CSV",
  })).toBeEnabled();
});

test("Pagination retains complete export scope", async ({
  page,
}) => {
  const rows = Array.from({ length: 51 }, (_, index) =>
    row("inventory-on-hand", index + 1, {
      ...balance,
      sku: `QA-${index + 1}`,
      productName: `Synthetic Product ${index + 1}`,
    }),
  );

  await prepare(page, "inventory-on-hand", rows);

  const preview = page.getByLabel("Inventory report preview");
  const table = preview.getByRole("table");

  await expect(table.getByRole("row")).toHaveCount(51);
  await expect(preview).toContainText("Page 1 of 2");

  await preview.getByRole("button", {
    name: "Next",
    exact: true,
  }).click();

  await expect(table.getByRole("row")).toHaveCount(2);
  await expect(table).toContainText("Synthetic Product 51");

  await expect(preview).toContainText(
    "Downloads include all 51 records",
  );

  await expect(page.getByRole("button", {
    name: "Download PDF",
  })).toBeEnabled();
});

test("Malformed report cannot enable downloads", async ({
  page,
}) => {
  await prepare(page, "inventory-on-hand", [
    row("inventory-on-hand", 1, {
      sku: "QA-INCOMPLETE",
    }),
  ]);

  await expect(page.getByText(
    "Invalid inventory report. Generate a new preview.",
    { exact: true },
  )).toBeVisible();

  await expect(page.getByRole("button", {
    name: "Download CSV",
  })).toBeDisabled();

  await expect(page.getByRole("button", {
    name: "Download PDF",
  })).toBeDisabled();
});
