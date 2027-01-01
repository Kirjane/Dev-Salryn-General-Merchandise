import { useState } from "react";
import type {
  ProductionReportDatasetEnvelope,
} from "../../api/productionReports";

import {
  Alert,
  Button,
} from "../ui";

type ReportRow = {
  rowType: string;
  sortOrdinal: number;
  values: Record<string, string>;
};

type Column = {
  key: string;
  label: string;
  numeric?: boolean;
};

const balanceColumns: Column[] = [
  { key: "sku", label: "SKU" },
  { key: "productName", label: "Product" },
  { key: "uom", label: "UOM" },
  { key: "shopQuantity", label: "Shop", numeric: true },
  { key: "warehouseQuantity", label: "Warehouse", numeric: true },
  { key: "otherSellableQuantity", label: "Other", numeric: true },
  { key: "nonSellableQuantity", label: "Non-sellable", numeric: true },
  { key: "recordedTotalQuantity", label: "Recorded", numeric: true },
  { key: "sellableTotalQuantity", label: "Sellable", numeric: true },
  { key: "reconciliationStatus", label: "Reconciliation" },
];

const movementColumns: Column[] = [
  { key: "createdAtUtc", label: "Date / time" },
  { key: "sku", label: "SKU" },
  { key: "productName", label: "Product" },
  { key: "movementType", label: "Movement" },
  { key: "locationCode", label: "Location" },
  { key: "sourceLocationCode", label: "From" },
  { key: "destinationLocationCode", label: "To" },
  { key: "quantity", label: "Quantity", numeric: true },
  { key: "consolidatedQuantityChange", label: "Net change", numeric: true },
  { key: "uom", label: "UOM" },
  { key: "actorDisplayName", label: "Operator" },
  { key: "reason", label: "Reason" },
];

const reorderColumns: Column[] = [
  ...balanceColumns,
  { key: "reorderLevel", label: "Reorder", numeric: true },
  { key: "shortfallToReorderLevel", label: "Shortfall", numeric: true },
  { key: "lowStockStatus", label: "Stock status" },
  { key: "shopStockStatus", label: "Shop status" },
];

function asRecord(value: unknown): Record<string, unknown> | null {
  return value !== null &&
    typeof value === "object" &&
    !Array.isArray(value)
    ? value as Record<string, unknown>
    : null;
}

function validDate(value: unknown): value is string {
  return typeof value === "string" &&
    Number.isFinite(Date.parse(value));
}

function columnsFor(kind: string): Column[] {
  return kind === "stock-movement"
    ? movementColumns
    : kind === "low-stock-reorder"
      ? reorderColumns
      : balanceColumns;
}

export function validateInventoryPreview(
  dataset: ProductionReportDatasetEnvelope,
  expectedKind: string,
): boolean {
  const flags = asRecord(dataset.safetyFlags);
  const scope = asRecord(dataset.scope);

  if (
    dataset.reportKind !== expectedKind ||
    !/^[a-f0-9]{64}$/i.test(dataset.datasetSha256) ||
    flags?.datasetAvailable !== true ||
    scope?.registrationScopeCode !== "LOCAL_SINGLE_STORE" ||
    !validDate(scope.rangeStart) ||
    !validDate(scope.rangeEnd) ||
    !validDate(dataset.generatedAt) ||
    !Array.isArray(dataset.rows) ||
    dataset.rows.length > 5000
  ) {
    return false;
  }

  const ordinals = new Set<number>();

  return dataset.rows.every(value => {
    const row = asRecord(value);
    const fields = asRecord(row?.values);
    const ordinal = row?.sortOrdinal;

    if (
      !row ||
      !fields ||
      typeof row.rowType !== "string" ||
      typeof ordinal !== "number" ||
      !Number.isInteger(ordinal) ||
      ordinal < 1 ||
      ordinals.has(ordinal)
    ) return false;

    ordinals.add(ordinal);

    return columnsFor(expectedKind).every(
      column => typeof fields[column.key] === "string"
    );
  });
}

function formatDate(value: string): string {
  if (!validDate(value)) return "Not recorded";

  return new Intl.DateTimeFormat("en-PH", {
    timeZone: "Asia/Manila",
    dateStyle: "medium",
    timeStyle: "medium",
  }).format(new Date(value)) + " PHT";
}

function displayValue(
  value: string,
  column: Column,
): string {
  if (value.trim() === "") {
    return column.numeric ? "Unknown" : "—";
  }

  if (column.key === "createdAtUtc") {
    return formatDate(value);
  }

  const labels: Record<string, string> = {
    RECONCILED: "Reconciled",
    RECONCILIATION_REQUIRED: "Requires reconciliation",
    LEGACY_SHOP_POLICY: "Legacy shop allocation",
    LOW_STOCK: "Low stock",
    OUT_OF_STOCK: "Out of stock",
    AT_REORDER_LEVEL: "At reorder level",
    AVAILABLE: "Available",
    UNKNOWN: "Unknown",
  };

  return column.key.endsWith("Status")
    ? labels[value] ?? value
    : value;
}

export function InventoryReportPreview({
  dataset,
}: {
  dataset: ProductionReportDatasetEnvelope;
}) {
  const [page, setPage] = useState(0);

  if (!validateInventoryPreview(dataset, dataset.reportKind)) {
    return (
      <Alert tone="danger">
        Invalid inventory report. Generate a new preview.
      </Alert>
    );
  }

  const rows = dataset.rows as ReportRow[];
  const scope = dataset.scope as Record<string, string>;
  const columns = columnsFor(dataset.reportKind);
  const pageSize = 50;

  const totalPages = Math.max(
    1,
    Math.ceil(rows.length / pageSize),
  );

  const visible = rows.slice(
    page * pageSize,
    (page + 1) * pageSize,
  );

  const movement = dataset.reportKind === "stock-movement";

  return (
    <section aria-label="Inventory report preview" className="space-y-3">
      <div>
        <h3 className="font-semibold">{dataset.reportTitle}</h3>
        <p className="text-sm">
          {movement
            ? `Period: ${formatDate(scope.rangeStart)} to ${formatDate(scope.rangeEnd)} (end exclusive)`
            : `As of: ${formatDate(scope.rangeStart)}`}
        </p>
        <p className="text-sm">
          {rows.length} records · Local store
        </p>
      </div>

      {rows.length === 0 ? (
        <Alert tone="info">
          {movement
            ? "No stock movements found for the selected period."
            : "No products match this report."}
        </Alert>
      ) : (
        <>
          <div className="overflow-x-auto">
            <table className="w-full text-sm border-collapse">
              <caption className="sr-only">
                {dataset.reportTitle}
              </caption>
              <thead>
                <tr>
                  {columns.map(column => (
                    <th
                      key={column.key}
                      scope="col"
                      className={
                        "border-b p-2 whitespace-nowrap " +
                        (column.numeric ? "text-right" : "text-left")
                      }
                    >
                      {column.label}
                    </th>
                  ))}
                </tr>
              </thead>

              <tbody>
                {visible.map(row => (
                  <tr key={row.sortOrdinal}>
                    {columns.map(column => (
                      <td
                        key={column.key}
                        className={
                          "border-b p-2 align-top " +
                          (column.numeric ? "text-right tabular-nums" : "")
                        }
                      >
                        {displayValue(row.values[column.key], column)}
                      </td>
                    ))}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div className="flex flex-wrap items-center gap-3">
            <Button
              variant="secondary"
              disabled={page === 0}
              onClick={() => setPage(previous => previous - 1)}
            >
              Previous
            </Button>

            <span className="text-sm">
              Page {page + 1} of {totalPages}
            </span>

            <Button
              variant="secondary"
              disabled={page + 1 >= totalPages}
              onClick={() => setPage(previous => previous + 1)}
            >
              Next
            </Button>
          </div>

          <p className="text-xs">
            Downloads include all {rows.length} records in this preview.
            Pagination does not change the exported dataset.
            Unknown quantities are not zero.
          </p>
        </>
      )}
    </section>
  );
}
