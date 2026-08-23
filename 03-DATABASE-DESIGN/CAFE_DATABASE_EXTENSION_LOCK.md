# Salryn Cafe Database Extension Lock

Status: **Cafe M1A hardening foundation**

This file documents Cafe-specific database extensions without rewriting the existing Salryn database lock.

## Migration ownership and policy

```text
25  CashierSessionReportSchemaMigration
26  CashMovementLedgerSchemaMigration
```

Repository evidence established during the hardening review shows `main` is still configured only through migration 21 and migration 26 exists only on the unmerged M1A branch. There is no repository/release evidence that migration 26 has been applied to a real/client/release database, so the maintainer-approved development-only rule permits migration 26 to be amended in this pass.

This repository evidence cannot prove that no external database was manually initialized from an unmerged branch. If such a database exists, it must be disclosed before release migration history is frozen.

## `cash_movements`

Purpose: authoritative append-only evidence of physical drawer changes associated with a cashier session.

```text
id                         TEXT PRIMARY KEY
cashier_session_id         TEXT NOT NULL
actor_user_id              TEXT NOT NULL
movement_type              INTEGER NOT NULL
delta_cents                INTEGER NOT NULL, non-zero
reference_type             TEXT NOT NULL
reference_id               TEXT NOT NULL
reversal_of_movement_id    TEXT NULL
reason                     TEXT NULL
created_at_utc             TEXT NOT NULL
```

Positive `delta_cents` means physical cash enters the drawer. Negative means physical cash leaves the drawer. Money remains integer cents.

## Movement types

```text
1  SaleCashReceipt
2  ReceivableCashCollection
3  CashIn
4  InventoryPurchase
5  OperationalExpense
6  CashRefund
7  CashOut
8  Reversal
```

M1A actively posts `SaleCashReceipt` and `ReceivableCashCollection`.

`CashRefund` is reserved for a future real customer cash refund paid by the active refunding drawer.

`Reversal` is reserved for correcting a cash-ledger movement. It is not ordinary Sale Void or ordinary customer-refund semantics.

## Live open-session rule

Historical sale backfill runs before live enforcement is installed.

After backfill, every NEW `cash_movements` row requires:

```text
cashier_session.status = Open
```

The database trigger `trg_cash_movements_live_open_session` is authoritative. Historical migration-26 reconstruction is therefore allowed to populate already-closed sessions without weakening live runtime protection.

## Session-bound sale rule

`trg_sales_session_must_be_open_on_insert` protects every new sale whose `cashier_session_id` is non-null:

```text
cashier_session_id exists
cashier_session.user_id = sale.cashier_user_id
cashier_session.status = Open
```

This is the persistence-level backstop for the Core checkout preflight and prevents an AR-only sale from bypassing the drawer/session boundary.

Generic intentionally non-session Salryn sales remain outside this trigger.

## Sale cash receipt shape

`SaleCashReceipt` requires:

```text
delta_cents > 0
reference_type = SALE
source sale.status = Completed
source sale.cashier_session_id = movement.cashier_session_id
source sale.cashier_user_id = movement.actor_user_id
```

Exactly one original `SaleCashReceipt` is allowed per sale reference.

New sale cash is posted by `trg_payments_complete_sale_posts_cash_movement` when the final positive payment row makes persisted payment total equal `Sale.AmountPaid`. At that point retained cash is computed from persisted evidence:

```text
SUM(Cash payment amount) - Sale.Change
```

The payment insert is still inside the existing sale transaction, before stock/AR completion. Any downstream failure rolls sale, payments, cash movement, stock work, and AR work back together.

## AR collection cash behavior

The existing collection `Method` contract is string-valued, not an enum/closed whitelist.

Observed persistence behavior remains:

```text
blank/whitespace Method -> "Cash"
nonblank Method          -> trimmed text preserved
```

The current UI submits `Method = "Cash"` and exposes no method selector.

Only normalized case-insensitive `Cash` is treated as physical drawer cash by M1A:

```text
Cash collection
    -> collector must have an Open cashier session
    -> ReceivableCashCollection +amount
    -> reference_type = AR_COLLECTION
    -> reference_id = collection.id
    -> same SQLite transaction as collection + AR credit entry

Other Method text
    -> no cash movement
    -> no cashier-session requirement introduced by M1A
```

The database owns both the open-session guard and automatic movement insert for Cash collections. The service also preflights the collector's open session to return a normal conflict Result rather than relying on a trigger exception.

Collection void remains an AR accounting correction: it marks the collection voided and appends `CollectionReversal` to restore the receivable balance. M1A does not infer that physical cash was returned. If cash is actually refunded later, that must be an explicit `CashRefund` in the active refunding drawer.

## Sale Void is not a cash refund

Generic Sale Void does not create `CashRefund` or `Reversal` cash movements.

It continues to own:

```text
sale status/void metadata
stock reversal
applicable unpaid AR reversal
payment history preservation
receipt snapshot preservation
```

A later physical refund is a distinct operation and must belong to the cashier session that actually pays cash out.

## Historical backfill

Migration 26 reconstructs retained cash only for historical **Completed session sales**:

```text
SUM(Cash payment amount) - Sale.Change > 0
```

The migration aborts if a completed session sale implies negative retained cash.

Maintainer decision is locked: historical already-voided sales are not synthesized into cash receipt/refund pairs because old data does not prove physical refund behavior.

Historical pre-M1A AR Cash collections are not backfilled because the old collection schema does not store the cashier-session ID needed to assign physical cash to a specific drawer without inference. This remains an explicit M1B-entry consideration for databases containing such history.

## Immutability and backup consequence

`cash_movements` rejects UPDATE and DELETE. Corrections use separately posted compensating entries under their owning future workflow.

`cash_movements` is now financial state and must be included in release backup/restore integrity work before ledger-derived reconciliation is considered complete.

M1A still does not alter the immutable `cashier_session_reports` projection. M1B remains blocked pending maintainer acceptance of this hardening pass.
