import { expect, test, type Page } from "@playwright/test";
import { installMockSalrynApi } from "./fixtures/mockApi";

const HASH = "a".repeat(64);

async function prepare(page: Page) {
  await installMockSalrynApi(page, {
    persona: "admin",
    u1Entitled: true,
  });

  await page.route(
    "**/api/production-reports/catalog",
    route => route.fulfill({
      json: [
        {
          kind: "inventory-on-hand",
          title: "Inventory on Hand",
          priority: "P2",
          family: "OperationalManagement",
          requiredPermission: "Inventory.View",
          datasetAvailable: true,
          usesCanonicalM5Projection: false,
          rendererRequired: true,
          requiredFilters: [],
        },
        {
          kind: "stock-movement",
          title: "Stock Movement",
          priority: "P2",
          family: "OperationalManagement",
          requiredPermission: "Inventory.View",
          datasetAvailable: true,
          usesCanonicalM5Projection: false,
          rendererRequired: true,
          requiredFilters: ["rangeStart", "rangeEnd"],
        },
      ],
    }),
  );

  await page.route(
    "**/api/production-reports/dataset",
    route => route.fulfill({
      json: {
        reportKind: route.request().postDataJSON().reportKind,
        reportTitle: "Inventory on Hand",
        datasetSha256: HASH,
        summary: "Synthetic QA inventory preview.",
        generatedAt: "2026-12-15T00:00:00Z",
        scope: {
          registrationScopeCode: "LOCAL_SINGLE_STORE",
          rangeStart: "2026-12-15T00:00:00Z",
          rangeEnd: "2026-12-15T00:00:00Z",
        },
        safetyFlags: {
          datasetAvailable: true,
        },
        rows: [{
          rowType: "inventory-on-hand",
          sortOrdinal: 1,
          values: {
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
          },
        }],
      },
    }),
  );

  await page.goto("/?page=production-reports");

  await page.getByRole("row")
    .filter({ hasText: "Inventory on Hand" })
    .click();

  await expect(page.getByRole("button", {
    name: "Download CSV",
  })).toBeDisabled();

  await expect(page.getByRole("button", {
    name: "Download PDF",
  })).toBeDisabled();
}

async function generate(page: Page) {
  await page.getByRole("button", {
    name: "Generate dataset",
    exact: true,
  }).click();

  await expect(page.getByRole("button", {
    name: "Download CSV",
  })).toBeEnabled();

  await expect(page.getByRole("button", {
    name: "Download PDF",
  })).toBeEnabled();
}

test("Inventory CSV download uses exact preview", async ({
  page,
}, testInfo) => {
  await prepare(page);

  const previewRequest = page.waitForRequest(req =>
    req.url().endsWith("/api/production-reports/dataset")
  );

  await generate(page);

  await expect(
    page.getByRole("table", { name: "Inventory on Hand" })
  ).toBeVisible();

  const previewRow = page.getByRole("row")
    .filter({ hasText: "QA Inventory Product" });

  await expect(previewRow).toContainText("QA-001");
  await expect(previewRow).toContainText("20");
  await expect(previewRow).toContainText("80");
  await expect(previewRow).toContainText("100");
  await expect(previewRow).toContainText("Reconciled");

  const original = (await previewRequest).postDataJSON();

  expect(original.terminalId).toBeUndefined();

  await page.route(
    "**/api/production-reports/export/csv",
    async route => {
      expect(route.request().postDataJSON()).toEqual({
        ...original,
        previewDatasetSha256: HASH,
      });

      await route.fulfill({
        status: 200,
        headers: {
          "Content-Type": "text/csv; charset=utf-8",
          "X-Salryn-Dataset-Sha256": HASH,
        },
        body: "productName,shopQuantity\nQA Product,20\n",
      });
    },
  );

  const pending = page.waitForEvent("download");

  await page.getByRole("button", {
    name: "Download CSV",
  }).click();

  const download = await pending;

  expect(download.suggestedFilename())
    .toBe("inventory-on-hand.csv");

  expect(await download.failure()).toBeNull();

  await page.screenshot({
    path: testInfo.outputPath("inventory-csv-download.png"),
    fullPage: true,
  });
});

test("Inventory PDF download preserves preview identity", async ({
  page,
}) => {
  await prepare(page);
  await generate(page);

  await page.route(
    "**/api/production-reports/export/pdf",
    async route => {
      expect(route.request().postDataJSON().previewDatasetSha256)
        .toBe(HASH);

      // Synthetic transport fixture, not actual PDF rendering proof.
      await route.fulfill({
        status: 200,
        headers: {
          "Content-Type": "application/pdf",
          "X-Salryn-Dataset-Sha256": HASH,
        },
        body: "%PDF-1.4\nSynthetic transport fixture\n%%EOF",
      });
    },
  );

  const pending = page.waitForEvent("download");

  await page.getByRole("button", {
    name: "Download PDF",
  }).click();

  const download = await pending;

  expect(download.suggestedFilename())
    .toBe("inventory-on-hand.pdf");

  expect(await download.failure()).toBeNull();
});

test("Changed date or report requires a matching preview", async ({
  page,
}) => {
  await prepare(page);
  await generate(page);

  await page.getByPlaceholder("Range start ISO")
    .fill("2026-12-01T00:00:00Z");

  await expect(page.getByRole("button", {
    name: "Download CSV",
  })).toBeDisabled();

  await expect(page.getByRole("button", {
    name: "Download PDF",
  })).toBeDisabled();

  await page.getByRole("row")
    .filter({ hasText: "Stock Movement" })
    .click();

  await expect(page.getByRole("button", {
    name: "Download CSV",
  })).toBeDisabled();
});

test("Expired preview displays server rejection", async ({
  page,
}) => {
  await prepare(page);
  await generate(page);

  let downloads = 0;

  page.on("download", () => {
    downloads++;
  });

  await page.route(
    "**/api/production-reports/export/csv",
    route => route.fulfill({
      status: 409,
      json: {
        code: "Reports.PreviewUnavailable",
        message: "Report preview expired. Generate a new preview.",
      },
    }),
  );

  await page.getByRole("button", {
    name: "Download CSV",
  }).click();

  await expect(page.getByText(
    "Report preview expired. Generate a new preview.",
    { exact: true },
  )).toBeVisible();

  expect(downloads).toBe(0);
});

test("Mismatched dataset cannot be downloaded", async ({
  page,
}) => {
  await prepare(page);
  await generate(page);

  let downloads = 0;

  page.on("download", () => {
    downloads++;
  });

  await page.route(
    "**/api/production-reports/export/pdf",
    route => route.fulfill({
      status: 200,
      headers: {
        "Content-Type": "application/pdf",
        "X-Salryn-Dataset-Sha256": "b".repeat(64),
      },
      body: "%PDF-1.4\nSynthetic fixture\n%%EOF",
    }),
  );

  await page.getByRole("button", {
    name: "Download PDF",
  }).click();

  await expect(page.getByText(
    "Report does not match the selected preview. Generate a new preview.",
    { exact: true },
  )).toBeVisible();

  expect(downloads).toBe(0);
});

test("Inventory filters reach preview and download requests", async ({
  page,
}) => {
  await prepare(page);

  await page.getByLabel("Product search")
    .fill("QA-001");

  await page.getByLabel("Stock location")
    .selectOption("WAREHOUSE");

  await page.getByLabel("Reconciliation status")
    .selectOption("RECONCILED");

  const pendingPreview = page.waitForRequest(request =>
    request.url().endsWith("/api/production-reports/dataset")
  );

  await generate(page);

  const preview = (await pendingPreview).postDataJSON();

  expect(preview.productSearch).toBe("QA-001");
  expect(preview.inventoryLocation).toBe("WAREHOUSE");
  expect(preview.reconciliationStatus).toBe("RECONCILED");

  await page.route(
    "**/api/production-reports/export/csv",
    async route => {
      expect(route.request().postDataJSON()).toEqual({
        ...preview,
        previewDatasetSha256: HASH,
      });

      await route.fulfill({
        status: 200,
        headers: {
          "Content-Type": "text/csv; charset=utf-8",
          "X-Salryn-Dataset-Sha256": HASH,
        },
        body: "sku,warehouseQuantity\nQA-001,80\n",
      });
    },
  );

  const pendingDownload = page.waitForEvent("download");

  await page.getByRole("button", {
    name: "Download CSV",
  }).click();

  expect(await (await pendingDownload).failure()).toBeNull();

  await page.getByLabel("Stock location")
    .selectOption("SHOP");

  await expect(page.getByRole("button", {
    name: "Download CSV",
  })).toBeDisabled();

  await expect(page.getByRole("button", {
    name: "Download PDF",
  })).toBeDisabled();
});

test("Clearing inventory filters invalidates preview", async ({
  page,
}) => {
  await prepare(page);

  await page.getByLabel("Product search")
    .fill("QA-001");

  await page.getByLabel("Stock location")
    .selectOption("WAREHOUSE");

  await generate(page);

  await page.getByRole("button", {
    name: "Clear filters",
  }).click();

  await expect(
    page.getByLabel("Product search")
  ).toHaveValue("");

  await expect(
    page.getByLabel("Stock location")
  ).toHaveValue("");

  await expect(
    page.getByRole("button", { name: "Download PDF" })
  ).toBeDisabled();

  await page.getByRole("row")
    .filter({ hasText: "Stock Movement" })
    .click();

  await expect(
    page.getByLabel("Reconciliation status")
  ).toHaveCount(0);
});
