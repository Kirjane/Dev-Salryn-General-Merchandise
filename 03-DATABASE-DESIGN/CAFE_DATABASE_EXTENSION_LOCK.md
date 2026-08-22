# Salryn Cafe Database Extension Lock

Status: **Cafe M1A foundation**

This file documents Cafe-specific database extensions without rewriting the existing Salryn database lock.

## Migration ownership

Cafe M1 currently owns:

```text
25  CashierSessionReportSchemaMigration
26  CashMovementLedgerSchemaMigration
```

Do not renumber, replace, or edit released/applied migration history silently. New Cafe schema work should continue additively unless migration policy is explicitly changed by the maintainer.

## `cash_movements`

Purpose: authoritative append-only history of physical drawer changes associated with a cashier session.

Columns:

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

Foreign keys:

```text
cashier_session_id      -> cashier_sessions(id) ON DELETE RESTRICT
actor_user_id           -> users(id)             ON DELETE RESTRICT
reversal_of_movement_id -> cash_movements(id)    ON DELETE RESTRICT
```

Money remains integer cents. Positive `delta_cents` means physical cash enters the drawer. Negative means physical cash leaves the drawer.

## Movement types introduced by M1A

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

M1A actively posts `SaleCashReceipt` and sale-void `Reversal`. Other types reserve stable domain meaning for their owning later milestones; M1A does not expose generic write APIs for them.

## Indexes

```text
idx_cash_movements_session_created
    (cashier_session_id, created_at_utc, id)

idx_cash_movements_reference
    (reference_type, reference_id)

idx_cash_movements_sale_cash_receipt UNIQUE PARTIAL
    (reference_id)
    WHERE movement_type = SaleCashReceipt

idx_cash_movements_single_reversal UNIQUE PARTIAL
    (reversal_of_movement_id)
    WHERE reversal_of_movement_id IS NOT NULL
```

The sale partial unique index is the database backstop for exactly-once drawer effect. It is keyed by the source sale ID rather than caller-provided reference text. Request-level idempotency remains required and is not replaced by this index.

## Integrity triggers

```text
trg_cash_movements_no_update
trg_cash_movements_no_delete
trg_cash_movements_sale_receipt_shape
trg_cash_movements_reversal_shape
trg_cash_movements_nonreversal_has_no_source
```

`trg_cash_movements_sale_receipt_shape` requires a `SaleCashReceipt` to use `reference_type = SALE` and to match an existing source sale's cashier session and cashier actor.

The reversal-shape trigger requires an existing non-reversal original movement in the same cashier session and an exact opposite delta.

## Source reference policy

M1A sale cash receipts use:

```text
reference_type = SALE
reference_id   = sale.id
```

Sale-void compensation uses:

```text
movement_type  = Reversal
reference_type = SALE_VOID
reference_id   = sale.id
reversal_of_movement_id = original SaleCashReceipt.id
```

Future modules must use stable source reference types and real domain IDs. Do not use display names or arbitrary text as financial linkage.

## Backfill policy

Migration 26 backfills retained cash only for historical rows where:

```text
sale.status = Completed
cashier_session_id IS NOT NULL
retained cash = SUM(Cash payment amount) - sale.change_cents > 0
```

Before inserting any backfill movement, the migration scans completed session sales for negative retained cash. If found, migration fails instead of silently normalizing the data.

Already-voided historical sales are deliberately not synthesized into paired movements in M1A because the old schema did not explicitly preserve the physical refund event. Maintainer/accounting review is required before any historical reconstruction policy is added.

## Transaction ownership

`SqliteCashMovementPersistence` is an internal low-level helper. It does not open or commit its own transaction.

The owning repository supplies the active SQLite connection and transaction so financial writes remain atomic.

For completed sale persistence the order is currently:

```text
sale
sale items
payments
sale cash movement, if retained cash > 0
stock movements
AR debit, if applicable
commit
```

If a later step fails, the caller rolls back the entire transaction.

## Immutability and backup consequence

`cash_movements` is now Salryn financial state. Cafe release backup/restore work must include it. A restore containing sales without their applicable cash ledger state is not internally complete once M1B starts deriving session reconciliation from this table.

M1A does not modify the immutable `cashier_session_reports` schema. Session report projection changes belong to M1B/M1C and require snapshot-version review.
