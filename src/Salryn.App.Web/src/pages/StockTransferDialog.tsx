import { useRef, useState } from "react";
import { ApiError } from "../api/http";
import { useQuery } from "@tanstack/react-query";
import {
  fetchInventoryLocations,
  submitStockTransfer,
  type StockTransferRequest,
} from "../api/inventoryManagement";
import { fetchProducts } from "../api/products";
import {
  Alert,
  Button,
  Dialog,
  TextInput,
  LoadingState,
  ErrorState,
} from "../components/ui";

// Only recognized business refusals permit editing and resubmission.
const definitiveRefusals = new Set([
  "Inventory.InvalidTransfer",
  "Inventory.InvalidTransferQuantity",
  "Inventory.InvalidTransferProduct",
  "Inventory.FractionalQuantityNotAllowed",
  "Inventory.InvalidTransferLocation",
  "Inventory.InsufficientSourceStock",
  "Inventory.StockLocationMismatch",
]);

type Props = {
  operatorId: string;
  onClose: () => void;
  onSuccess: () => void;
};

export function StockTransferDialog({
  operatorId,
  onClose,
  onSuccess,
}: Props) {
  const storageKey =
    "salryn.pending-stock-transfer.v1." + operatorId;

  const [recovery] = useState(() => {
    try {
      const raw = localStorage.getItem(storageKey);
      return {
        request: raw
          ? JSON.parse(raw) as StockTransferRequest
          : null,
        error: "",
      };
    } catch {
      return {
        request: null,
        error: "Pending transfer recovery is unavailable.",
      };
    }
  });

  const [pending, setPending] =
    useState<StockTransferRequest | null>(recovery.request);

  const [search, setSearch] = useState("");
  const [productId, setProductId] =
    useState(pending?.productId ?? "");
  const [source, setSource] =
    useState(pending?.sourceLocationId ?? "");
  const [destination, setDestination] =
    useState(pending?.destinationLocationId ?? "");
  const [quantity, setQuantity] =
    useState(pending ? String(pending.quantity) : "");
  const [reason, setReason] =
    useState(pending?.reason ?? "");
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState(recovery.error);
  const inFlight = useRef(false);

  const locationsQuery = useQuery({
    queryKey: ["inventory-storage-locations"],
    queryFn: fetchInventoryLocations,
  });

  const productsQuery = useQuery({
    queryKey: ["inventory-transfer-products", search],
    queryFn: () => fetchProducts({
      search: search.trim() || undefined,
      isActive: true,
      page: 1,
      pageSize: 25,
    }),
  });

  const locations = locationsQuery.data ?? [];
  const products = productsQuery.data?.items ?? [];

  const valid =
    products.some((item) => item.id === productId) &&
    locations.some((item) => item.id === source) &&
    locations.some((item) => item.id === destination) &&
    source !== destination &&
    Number.isFinite(Number(quantity)) &&
    Number(quantity) > 0 &&
    /^[0-9]+(?:[.][0-9]{1,3})?$/.test(quantity.trim()) &&
    reason.trim().length > 0;

  async function submit() {
    if (inFlight.current || recovery.error)
      return;

    if (!pending && !valid) {
      setError("Complete all required transfer details.");
      return;
    }

    inFlight.current = true;
    setSaving(true);
    setError("");

    let sentRequest: StockTransferRequest | null = null;

    try {
      const request: StockTransferRequest = pending ?? {
        requestId: crypto.randomUUID(),
        productId,
        sourceLocationId: source,
        destinationLocationId: destination,
        quantity: Number(quantity),
        reason: reason.trim(),
      };

      const stored = localStorage.getItem(storageKey);

      if (stored &&
          JSON.parse(stored).requestId !== request.requestId) {
        throw new Error(
          "Another unresolved transfer exists. Reopen this dialog."
        );
      }

      // Save the exact request before sending it.
      // Retries must not generate a new request identity.
      localStorage.setItem(
        storageKey, JSON.stringify(request)
      );

      setPending(request);

      sentRequest = request;

      const response = await submitStockTransfer(request);

      if (response.requestId !== request.requestId)
        throw new Error("Transfer confirmation could not be matched.");

      localStorage.removeItem(storageKey);
      setPending(null);
      onSuccess();
    } catch (failure) {
      if (
        sentRequest &&
        failure instanceof ApiError &&
        (failure.status === 400 || failure.status === 409) &&
        definitiveRefusals.has(failure.code ?? "")
      ) {
        try {
          const stored = localStorage.getItem(storageKey);

          if (stored === JSON.stringify(sentRequest)) {
            localStorage.removeItem(storageKey);
            setPending(null);
            setError(
              failure.message +
              " Transfer rejected. Correct the details before submitting again."
            );
            return;
          }
        } catch {
          // Preserve recovery state if local storage is unavailable.
        }
      }

      setError(
        failure instanceof Error
          ? failure.message
          : "Transfer confirmation unavailable."
      );
    } finally {
      inFlight.current = false;
      setSaving(false);
    }
  }

  return (
    <Dialog
      open={true}
      title="Stock Transfer"
      subtitle="Move stock between storage locations without changing total inventory."
      size="xl"
      onClose={() => {
        if (!saving) onClose();
      }}
      footer={
        <>
          <Button
            variant="secondary"
            disabled={saving}
            onClick={onClose}
          >
            Close
          </Button>
          <Button
            variant="success"
            disabled={
              saving ||
              !!recovery.error ||
              (!pending && (
                !valid ||
                locationsQuery.isFetching ||
                locationsQuery.isError ||
                productsQuery.isFetching ||
                productsQuery.isError
              ))
            }
            onClick={() => void submit()}
          >
            {saving
              ? "Saving..."
              : pending
                ? "Retry same transfer"
                : "Confirm Transfer"}
          </Button>
        </>
      }
    >
      <div className="space-y-4 text-sm">
        {error ? (
          <Alert tone="danger" title="Transfer needs attention">
            {error}
          </Alert>
        ) : null}

        {pending ? (
          <Alert tone="warning" title="Pending transfer confirmation">
            Request: {pending.requestId}. Retry the same request.
            Do not create a replacement until the original
            transaction has been reconciled.
          </Alert>
        ) : null}

        {locationsQuery.isLoading || productsQuery.isLoading ? (
          <LoadingState label="Loading inventory..." />
        ) : null}

        {locationsQuery.isError || productsQuery.isError ? (
          <ErrorState message="Unable to load inventory details." />
        ) : null}

        <fieldset
          disabled={saving || !!pending}
          className="space-y-4"
        >
          <div>
            <label htmlFor="transfer-search">Find product</label>
            <TextInput
              id="transfer-search"
              value={search}
              placeholder="Product name or barcode"
              onChange={(event) => {
                setSearch(event.target.value);
                setProductId("");
              }}
            />
          </div>

          <div>
            <label htmlFor="transfer-product">Product</label>
            <select
              id="transfer-product"
              className="h-10 w-full rounded-md border px-3"
              value={productId}
              onChange={(event) => setProductId(event.target.value)}
            >
              <option value="">Select product</option>
              {pending && !products.some((p) => p.id === productId) ? (
                <option value={productId}>{productId}</option>
              ) : null}
              {products.map((product) => (
                <option key={product.id} value={product.id}>
                  {product.name}
                </option>
              ))}
            </select>
          </div>

          <div className="grid gap-3 sm:grid-cols-2">
            <div>
              <label htmlFor="transfer-source">Source location</label>
              <select
                id="transfer-source"
                className="h-10 w-full rounded-md border px-3"
                value={source}
                onChange={(event) => setSource(event.target.value)}
              >
                <option value="">Select source</option>
                {locations.map((location) => (
                  <option key={location.id} value={location.id}>
                    {location.code}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label htmlFor="transfer-destination">
                Destination location
              </label>
              <select
                id="transfer-destination"
                className="h-10 w-full rounded-md border px-3"
                value={destination}
                onChange={(event) => setDestination(event.target.value)}
              >
                <option value="">Select destination</option>
                {locations.map((location) => (
                  <option key={location.id} value={location.id}>
                    {location.code}
                  </option>
                ))}
              </select>
            </div>
          </div>

          <div>
            <label htmlFor="transfer-quantity">Quantity</label>
            <TextInput
              id="transfer-quantity"
              value={quantity}
              inputMode="decimal"
              onChange={(event) => setQuantity(event.target.value)}
            />
          </div>

          <div>
            <label htmlFor="transfer-reason">Reason</label>
            <TextInput
              id="transfer-reason"
              value={reason}
              onChange={(event) => setReason(event.target.value)}
              placeholder="Reason for transferring stock"
            />
          </div>
        </fieldset>

        <Alert tone="info">
          A successful transfer decreases source stock and
          increases destination stock by the same quantity.
          Product cost and total inventory remain unchanged.
        </Alert>
      </div>
    </Dialog>
  );
}
