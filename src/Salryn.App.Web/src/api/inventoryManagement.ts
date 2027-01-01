import { readJson } from "./http";
import type { ProductListItem } from "./products";

export type InventoryLocation = {
  id: string;
  code: string;
  name: string;
  locationType: string;
};

export type StockTransferRequest = {
  requestId: string;
  productId: string;
  sourceLocationId: string;
  destinationLocationId: string;
  quantity: number;
  reason: string;
};

export type StockTransferResponse = {
  requestId: string;
  code: string;
  message: string;
};

export type StockInRequest = {
  locationId?: string;
  productId: string;
  quantity: number;
  reason: string;
  reference: string | null;
};

export type StockAdjustmentRequest = {
  productId: string;
  direction: "add" | "remove";
  quantity: number;
  reason: string;
  reference: string | null;
};

export type StockWriteResponse = {
  code: string;
  message: string;
  product: ProductListItem;
  movementType: string;
  quantityChange: number;
  referenceType: string;
  reference: string | null;
};

export async function submitStockIn(request: StockInRequest): Promise<StockWriteResponse> {
  const response = await fetch("/api/inventory/stock-in", {
    method: "POST",
    credentials: "include",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(request),
  });
  return readJson<StockWriteResponse>(response);
}

export async function submitStockAdjustment(request: StockAdjustmentRequest): Promise<StockWriteResponse> {
  const response = await fetch("/api/inventory/adjustment", {
    method: "POST",
    credentials: "include",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(request),
  });
  return readJson<StockWriteResponse>(response);
}


export async function fetchInventoryLocations(): Promise<InventoryLocation[]> {
  const response = await fetch("/api/inventory/locations", {
    credentials: "include",
  });

  return readJson<InventoryLocation[]>(response);
}

export async function submitStockTransfer(
  request: StockTransferRequest,
): Promise<StockTransferResponse> {
  const response = await fetch("/api/inventory/transfer", {
    method: "POST",
    credentials: "include",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(request),
  });

  return readJson<StockTransferResponse>(response);
}
