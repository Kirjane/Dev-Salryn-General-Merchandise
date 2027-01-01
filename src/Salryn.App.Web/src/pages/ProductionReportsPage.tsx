import { useMemo, useState } from "react";
import {
  InventoryReportPreview,
  validateInventoryPreview,
} from "../components/reports/InventoryReportPreview";
import { useQuery } from "@tanstack/react-query";
import { Database, FileCheck2, FileText, RefreshCw, ShieldCheck } from "lucide-react";
import {
  exportProductionReportNativePdf,
  downloadInventoryReport,
  fetchProductionReportCatalog,
  fetchProductionReportRendererStatus,
  generateProductionReportDataset,
  type ProductionReportArtifactExportResult,
  type ProductionReportArtifactManifest,
  type ProductionReportCatalogItem,
  type ProductionReportDatasetEnvelope,
  type ProductionReportDatasetRequest,
} from "../api/productionReports";
import {
  Alert,
  Button,
  Card,
  CardBody,
  CardHeader,
  CardTitle,
  CommandBar,
  DataTable,
  LoadingState,
  StatusPill,
  TextInput,
  type DataTableColumn,
} from "../components/ui";

function defaultRange(): { start: string; end: string } {
  const end = new Date();
  const start = new Date(end.getTime() - 24 * 60 * 60 * 1000);
  return { start: start.toISOString(), end: end.toISOString() };
}

function priorityLabel(value: string | number): string {
  return typeof value === "number" ? `P${value}` : value;
}

function asRecord(value: unknown): Record<string, unknown> | null {
  return value && typeof value === "object" && !Array.isArray(value) ? value as Record<string, unknown> : null;
}

function readString(source: Record<string, unknown> | null | undefined, ...keys: string[]): string | null {
  if (!source) {
    return null;
  }

  for (const key of keys) {
    const value = source[key];
    if (typeof value === "string" && value.trim()) {
      return value;
    }
  }

  return null;
}

function readBoolean(source: Record<string, unknown> | null | undefined, ...keys: string[]): boolean | null {
  if (!source) {
    return null;
  }

  for (const key of keys) {
    const value = source[key];
    if (typeof value === "boolean") {
      return value;
    }
  }

  return null;
}

function readNumber(source: Record<string, unknown> | null | undefined, ...keys: string[]): number | null {
  if (!source) {
    return null;
  }

  for (const key of keys) {
    const value = source[key];
    if (typeof value === "number") {
      return value;
    }
  }

  return null;
}

function readManifest(result: ProductionReportArtifactExportResult | null): ProductionReportArtifactManifest | null {
  const root = asRecord(result);
  if (!root) {
    return null;
  }

  return (
    asRecord(root.manifest) ??
    asRecord(root.Manifest) ??
    asRecord(root.artifactManifest) ??
    asRecord(root.ArtifactManifest) ??
    root
  ) as ProductionReportArtifactManifest;
}

function formatBytes(value: number | null): string {
  if (value === null) {
    return "Not available";
  }

  if (value < 1024) {
    return `${value} B`;
  }

  if (value < 1024 * 1024) {
    return `${(value / 1024).toFixed(1)} KB`;
  }

  return `${(value / (1024 * 1024)).toFixed(1)} MB`;
}

function safeText(value: string | number | boolean | null | undefined): string {
  if (value === null || value === undefined || value === "") {
    return "Not available";
  }

  return String(value);
}

type MetadataRow = {
  key: string;
  label: string;
  value: string;
  monospace?: boolean;
};

function buildMetadataRows(manifest: ProductionReportArtifactManifest | null): MetadataRow[] {
  const record = asRecord(manifest);
  if (!record) {
    return [];
  }

  return [
    { key: "artifact", label: "Artifact ID", value: safeText(readString(record, "artifactId", "ArtifactId")), monospace: true },
    { key: "file", label: "Safe file name", value: safeText(readString(record, "fileName", "FileName")), monospace: true },
    { key: "kind", label: "Report kind", value: safeText(readString(record, "reportKind", "ReportKind")) },
    { key: "created", label: "Created", value: safeText(readString(record, "createdAt", "CreatedAt")) },
    { key: "bytes", label: "Size", value: formatBytes(readNumber(record, "byteLength", "ByteLength")) },
    { key: "pdfhash", label: "PDF SHA-256", value: safeText(readString(record, "pdfSha256", "PdfSha256")), monospace: true },
    { key: "datasethash", label: "Dataset SHA-256", value: safeText(readString(record, "datasetSha256", "DatasetSha256")), monospace: true },
    { key: "manifest", label: "Manifest", value: safeText(readString(record, "relativeManifestPath", "RelativeManifestPath")), monospace: true },
    { key: "artifactPath", label: "Relative artifact", value: safeText(readString(record, "relativeArtifactPath", "RelativeArtifactPath")), monospace: true },
    { key: "renderer", label: "Renderer", value: safeText(readString(record, "rendererName", "RendererName")) },
    { key: "callerPath", label: "Caller path accepted", value: safeText(readBoolean(record, "callerPathAccepted", "CallerPathAccepted")) },
  ];
}

export function ProductionReportsPage() {
  const initial = useMemo(() => defaultRange(), []);
  const [selectedKind, setSelectedKind] = useState("traditional-x-reading");
  const [rangeStart, setRangeStart] = useState(initial.start);
  const [rangeEnd, setRangeEnd] = useState(initial.end);
  const [busy, setBusy] = useState(false);
  const [exporting, setExporting] = useState(false);
  const [previewKey, setPreviewKey] = useState<string | null>(null);
  const [productSearch, setProductSearch] = useState("");
  const [inventoryLocation, setInventoryLocation] = useState("");
  const [reconciliationStatus, setReconciliationStatus] = useState("");
  const [message, setMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [dataset, setDataset] = useState<ProductionReportDatasetEnvelope | null>(null);
  const [exportResult, setExportResult] = useState<ProductionReportArtifactExportResult | null>(null);

  const catalogQuery = useQuery({ queryKey: ["production-report-catalog"], queryFn: fetchProductionReportCatalog });
  const rendererStatusQuery = useQuery({
    queryKey: ["production-report-renderer-status"],
    queryFn: fetchProductionReportRendererStatus,
  });
  const selected: ProductionReportCatalogItem | undefined = catalogQuery.data?.find((item) => item.kind === selectedKind);
  const exportManifest = useMemo(() => readManifest(exportResult), [exportResult]);
  const metadataRows = useMemo(() => buildMetadataRows(exportManifest), [exportManifest]);

  const inventoryReport = [
    "inventory-on-hand",
    "stock-movement",
    "low-stock-reorder",
  ].includes(selectedKind);

  const body: ProductionReportDatasetRequest = {
    reportKind: selectedKind,
    rangeStart,
    rangeEnd,
    registrationScopeCode: "LOCAL_SINGLE_STORE",
    documentKind: "OFFICIAL_INVOICE",
    terminalId: inventoryReport ? undefined : "HOST-UI",
    productSearch: inventoryReport
      ? productSearch.trim() || undefined
      : undefined,
    inventoryLocation: inventoryReport
      ? inventoryLocation || undefined
      : undefined,
    reconciliationStatus:
      inventoryReport && selectedKind !== "stock-movement"
        ? reconciliationStatus || undefined
        : undefined,
  };

  const requestKey = JSON.stringify(body);

  const previewReady =
    inventoryReport &&
    dataset !== null &&
    dataset.reportKind === selectedKind &&
    previewKey === requestKey &&
    validateInventoryPreview(dataset, selectedKind);

  function invalidateInventoryPreview() {
    setDataset(null);
    setPreviewKey(null);
    setExportResult(null);
    setMessage(null);
    setError(null);
  }

  async function generateDataset() {
    setDataset(null);
    setPreviewKey(null);
    setBusy(true);
    setError(null);
    setMessage(null);
    setExportResult(null);
    try {
      const result = await generateProductionReportDataset(body);
      if (inventoryReport &&
          !validateInventoryPreview(result, selectedKind)) {
        throw new Error("Invalid inventory report. Generate a new preview.");
      }
      setDataset(result);
      setPreviewKey(requestKey);
      setMessage(`${result.reportTitle}: ${result.summary}`);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }

  async function downloadPreview(format: "csv" | "pdf") {
    if (!previewReady || !dataset || busy || exporting) return;

    setExporting(true);
    setError(null);
    setMessage(null);

    try {
      await downloadInventoryReport(
        {
          ...body,
          previewDatasetSha256: dataset.datasetSha256,
        },
        format,
      );

      setMessage(
        format === "pdf"
          ? "PDF download requested. Open the downloaded PDF to print."
          : "CSV download requested.",
      );
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setExporting(false);
    }
  }

  async function exportNativePdf() {
    setExporting(true);
    setError(null);
    setMessage(null);
    try {
      const result = await exportProductionReportNativePdf({ ...body, requestedOutputKind: "pdf" });
      const manifest = readManifest(result);
      setExportResult(result);
      setDataset(null);
      setMessage(`Native PDF artifact export completed: ${safeText(readString(asRecord(manifest), "fileName", "FileName"))}`);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setExporting(false);
    }
  }

  const catalogColumns: DataTableColumn<ProductionReportCatalogItem>[] = [
    {
      key: "title",
      header: "Report",
      render: (item) => (
        <div>
          <p className="font-semibold text-slate-900">{item.title}</p>
          <p className="mt-1 text-xs text-slate-500">{item.kind}</p>
        </div>
      ),
    },
    {
      key: "priority",
      header: "Priority",
      render: (item) => <StatusPill tone="neutral">{priorityLabel(item.priority)}</StatusPill>,
    },
    {
      key: "permission",
      header: "Guard",
      render: (item) => <span className="font-mono text-xs">{item.requiredPermission}</span>,
    },
    {
      key: "state",
      header: "Dataset",
      render: (item) => (
        <StatusPill tone={item.datasetAvailable ? "success" : "warning"}>
          {item.datasetAvailable ? "Available" : "Unavailable"}
        </StatusPill>
      ),
    },
  ];

  const metadataColumns: DataTableColumn<MetadataRow>[] = [
    { key: "label", header: "Metadata", render: (row) => row.label },
    {
      key: "value",
      header: "Value",
      render: (row) => <span className={row.monospace ? "font-mono text-xs" : ""}>{row.value}</span>,
    },
  ];

  const selectedCanRun = Boolean(selected?.datasetAvailable) && !busy && !exporting;

  return (
    <div className="space-y-6">
      <CommandBar
        title="Report Artifacts"
        subtitle="Internal report dataset and native PDF artifact proof. Not legal submission, not eSales production transmission, and not BIR approval."
        status={(
          <div className="flex flex-wrap gap-2">
            <StatusPill tone="success">Native PDF renderer</StatusPill>
            <StatusPill tone="warning">Crystal parked</StatusPill>
            <StatusPill tone="neutral">Internal artifacts only</StatusPill>
          </div>
        )}
        actions={(
          <Button variant="secondary" onClick={() => void Promise.all([catalogQuery.refetch(), rendererStatusQuery.refetch()])}>
            <RefreshCw aria-hidden="true" size={16} />
            Refresh
          </Button>
        )}
      />

      <Alert tone="warning" title="Internal artifact boundary">
        This surface prepares local reporting/export proof. It does not enable Crystal Reports, SAP runtime, printer integration,
        arbitrary output paths, cloud upload, BIR approval, eSales production transmission, or legal production submission.
      </Alert>

      <div className="grid gap-4 lg:grid-cols-3">
        <Card>
          <CardBody className="flex items-start gap-3">
            <FileText className="mt-1 text-blue-700" aria-hidden="true" size={22} />
            <div>
              <p className="text-xs font-semibold uppercase tracking-wide text-slate-500">Renderer</p>
              <p className="mt-1 text-sm font-semibold text-slate-900">
                {rendererStatusQuery.data?.reportingEngine ?? "native-pdf-primary"}
              </p>
              <p className="mt-1 text-xs text-slate-500">{rendererStatusQuery.data?.note ?? "Renderer status loads from the local API."}</p>
            </div>
          </CardBody>
        </Card>
        <Card>
          <CardBody className="flex items-start gap-3">
            <ShieldCheck className="mt-1 text-green-700" aria-hidden="true" size={22} />
            <div>
              <p className="text-xs font-semibold uppercase tracking-wide text-slate-500">Safety</p>
              <p className="mt-1 text-sm font-semibold text-slate-900">Controlled artifact root</p>
              <p className="mt-1 text-xs text-slate-500">No caller path input is exposed by this page.</p>
            </div>
          </CardBody>
        </Card>
        <Card>
          <CardBody className="flex items-start gap-3">
            <Database className="mt-1 text-slate-700" aria-hidden="true" size={22} />
            <div>
              <p className="text-xs font-semibold uppercase tracking-wide text-slate-500">Crystal compatibility</p>
              <p className="mt-1 text-sm font-semibold text-slate-900">
                {safeText(readString(asRecord(rendererStatusQuery.data?.crystalCompatibility), "mode"))}
              </p>
              <p className="mt-1 text-xs text-slate-500">
                Disabled by default: {safeText(readBoolean(asRecord(rendererStatusQuery.data?.crystalCompatibility), "disabledByDefault"))}
              </p>
            </div>
          </CardBody>
        </Card>
      </div>

      <div className="grid gap-6 xl:grid-cols-[minmax(0,1.1fr)_minmax(380px,520px)]">
        <Card>
          <CardHeader>
            <CardTitle>Report catalog</CardTitle>
          </CardHeader>
          <CardBody className="space-y-4">
            {catalogQuery.isLoading ? <LoadingState label="Loading report catalog…" /> : null}
            {catalogQuery.isError ? <Alert tone="danger">{(catalogQuery.error as Error).message}</Alert> : null}
            <DataTable
              columns={catalogColumns}
              rows={catalogQuery.data ?? []}
              getRowKey={(item) => item.kind}
              selectedRowKey={selectedKind}
              onRowClick={(item) => {
                if (busy || exporting) return;
                setSelectedKind(item.kind);
                setProductSearch("");
                setInventoryLocation("");
                setReconciliationStatus("");
                setPreviewKey(null);
                setDataset(null);
                setExportResult(null);
                setMessage(null);
                setError(null);
              }}
              emptyTitle="No report catalog"
              emptyDescription="The local API did not return any report definitions."
            />
          </CardBody>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>Native PDF artifact export</CardTitle>
          </CardHeader>
          <CardBody className="space-y-4">
            {selected ? (
              <Alert tone={selected.datasetAvailable ? "success" : "warning"} title={selected.title}>
                {selected.datasetAvailable
                  ? "This report can generate a dataset and internal native PDF artifact through the guarded local API."
                  : selected.unavailableReason ?? "Dataset unavailable."}
              </Alert>
            ) : (
              <Alert tone="info" title="Select a report">
                Choose a report catalog row before generating a dataset or export.
              </Alert>
            )}

            <div className="grid gap-3">
              <TextInput disabled={busy || exporting} value={rangeStart} onChange={(e) => setRangeStart(e.target.value)} placeholder="Range start ISO" />
              <TextInput disabled={busy || exporting} value={rangeEnd} onChange={(e) => setRangeEnd(e.target.value)} placeholder="Range end ISO" />
            </div>

            {inventoryReport ? (
              <fieldset
                disabled={busy || exporting}
                className="space-y-3"
              >
                <legend className="text-sm font-semibold">
                  Inventory filters
                </legend>

                <label className="block space-y-1">
                  <span className="text-sm">Product search</span>
                  <TextInput
                    value={productSearch}
                    maxLength={100}
                    placeholder="Product name, SKU or barcode"
                    onChange={event => {
                      setProductSearch(event.target.value);
                      invalidateInventoryPreview();
                    }}
                  />
                </label>

                <label className="block space-y-1">
                  <span className="text-sm">Stock location</span>
                  <select
                    className="w-full rounded-md border p-2 text-sm"
                    value={inventoryLocation}
                    onChange={event => {
                      setInventoryLocation(event.target.value);
                      invalidateInventoryPreview();
                    }}
                  >
                    <option value="">All locations</option>
                    <option value="SHOP">Shop</option>
                    <option value="WAREHOUSE">Warehouse</option>
                  </select>
                </label>

                {selectedKind !== "stock-movement" ? (
                  <label className="block space-y-1">
                    <span className="text-sm">Reconciliation status</span>
                    <select
                      className="w-full rounded-md border p-2 text-sm"
                      value={reconciliationStatus}
                      onChange={event => {
                        setReconciliationStatus(event.target.value);
                        invalidateInventoryPreview();
                      }}
                    >
                      <option value="">All statuses</option>
                      <option value="RECONCILED">Reconciled</option>
                      <option value="LEGACY_SHOP_POLICY">
                        Legacy shop allocation
                      </option>
                      <option value="RECONCILIATION_REQUIRED">
                        Requires reconciliation
                      </option>
                    </select>
                  </label>
                ) : null}

                <Button
                  variant="secondary"
                  disabled={
                    !productSearch &&
                    !inventoryLocation &&
                    !reconciliationStatus
                  }
                  onClick={() => {
                    setProductSearch("");
                    setInventoryLocation("");
                    setReconciliationStatus("");
                    invalidateInventoryPreview();
                  }}
                >
                  Clear filters
                </Button>

                <p className="text-xs">
                  {selectedKind === "stock-movement"
                    ? "Location filters include transfers entering or leaving the selected location."
                    : "Location filters include positive known stock only. Consolidated quantities remain unchanged."}
                </p>
              </fieldset>
            ) : null}

            <div className="rounded-md border border-slate-200 bg-slate-50 p-3 text-xs text-slate-600">
              <p className="font-semibold text-slate-700">Fixed safe request fields</p>
              <p className="mt-1">Registration scope: LOCAL_SINGLE_STORE · Document kind: {inventoryReport ? "Operational inventory" : "OFFICIAL_INVOICE"} · Terminal: {inventoryReport ? "Not applicable" : "HOST-UI"}</p>
              <p className="mt-1">Output kind: PDF. No caller-controlled output path or filename field is sent.</p>
            </div>

            <div className="flex flex-wrap gap-2">
              <Button disabled={!selectedCanRun} onClick={() => void generateDataset()}>
                Generate dataset
              </Button>
              <Button disabled={!selectedCanRun} variant="success" onClick={() => void exportNativePdf()}>
                <FileCheck2 aria-hidden="true" size={16} />
                {inventoryReport ? "Export fresh PDF artifact" : "Export native PDF artifact"}
              </Button>
            </div>

            {inventoryReport ? (
              <div className="flex flex-wrap gap-2">
                <Button
                  variant="secondary"
                  disabled={!previewReady || busy || exporting}
                  onClick={() => void downloadPreview("csv")}
                >
                  Download CSV
                </Button>
                <Button
                  variant="secondary"
                  disabled={!previewReady || busy || exporting}
                  onClick={() => void downloadPreview("pdf")}
                >
                  Download PDF
                </Button>
                {!previewReady ? (
                  <p className="text-xs">
                    Generate a preview for the current report and date range
                    before downloading.
                  </p>
                ) : null}
              </div>
            ) : null}

            {busy || exporting ? <LoadingState label={exporting ? "Exporting native PDF artifact…" : "Generating dataset…"} /> : null}
            {message ? <Alert tone="success">{message}</Alert> : null}
            {error ? <Alert tone="danger">{error}</Alert> : null}
          </CardBody>
        </Card>
      </div>

      {dataset && (!inventoryReport || previewReady) ? (
        <Card>
          <CardHeader>
            <CardTitle>Dataset readiness</CardTitle>
          </CardHeader>
          <CardBody className="space-y-3">
            <div className="grid gap-3 md:grid-cols-3">
              <div className="rounded-md border border-slate-200 bg-white p-3">
                <p className="text-xs font-semibold uppercase tracking-wide text-slate-500">Report</p>
                <p className="mt-1 text-sm font-semibold text-slate-900">{dataset.reportTitle}</p>
              </div>
              <div className="rounded-md border border-slate-200 bg-white p-3">
                <p className="text-xs font-semibold uppercase tracking-wide text-slate-500">Dataset SHA-256</p>
                <p className="mt-1 break-all font-mono text-xs text-slate-700">{dataset.datasetSha256}</p>
              </div>
              <div className="rounded-md border border-slate-200 bg-white p-3">
                <p className="text-xs font-semibold uppercase tracking-wide text-slate-500">Summary</p>
                <p className="mt-1 text-sm text-slate-700">{dataset.summary}</p>
              </div>
            </div>
            {inventoryReport ? (
              <InventoryReportPreview
                key={dataset.datasetSha256}
                dataset={dataset}
              />
            ) : null}
            <details className="rounded-md border border-slate-200 bg-slate-50 p-3">
              <summary className="cursor-pointer text-sm font-semibold text-slate-700">Raw dataset envelope</summary>
              <pre className="mt-3 max-h-96 overflow-auto rounded border border-slate-200 bg-white p-3 text-xs">
                {JSON.stringify(dataset, null, 2)}
              </pre>
            </details>
          </CardBody>
        </Card>
      ) : null}

      {exportManifest ? (
        <Card>
          <CardHeader>
            <CardTitle>Export artifact metadata</CardTitle>
          </CardHeader>
          <CardBody className="space-y-4">
            <Alert tone="success" title="Native PDF artifact created">
              Metadata below is returned by the existing local API. Paths are displayed as safe file names or relative artifact labels only.
            </Alert>
            <DataTable
              columns={metadataColumns}
              rows={metadataRows}
              getRowKey={(row) => row.key}
              emptyTitle="No artifact metadata"
              emptyDescription="The API response did not include manifest fields."
            />
          </CardBody>
        </Card>
      ) : null}
    </div>
  );
}
